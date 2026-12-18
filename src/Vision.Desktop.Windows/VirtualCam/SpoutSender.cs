using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;

using Microsoft.Win32;

using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.Windows.VirtualCam;

public sealed class SpoutSender : IFrameSender
{
    private const string NamesMapName = "SpoutSenderNames";
    private const string ActiveMapName = "ActiveSenderName";
    private const int NameLength = 256;
    private const int InfoSize = 280;
    private const int DefaultMaxSenders = 10;
    private const int Width = OutputFormat.Width;
    private const int Height = OutputFormat.Height;
    private const int Pitch = Width * 4;
    private const uint BgraFormat = 87;

    private readonly Lock _gate = new();
    private readonly string _name;
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly ID3D11Texture2D _texture;
    private readonly MemoryMappedFile _info;
    private readonly MemoryMappedFile _names;
    private readonly MemoryMappedFile _active;
    private readonly int _namesSize;
    private readonly Mutex _access;
    private readonly byte[] _bgra = new byte[Pitch * Height];
    private readonly GCHandle _pin;
    private bool _disposed;

    public SpoutSender(string name)
    {
        _name = name;

        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport,
            [FeatureLevel.Level_11_0, FeatureLevel.Level_10_1], out _device, out _context).CheckError();

        _texture = _device.CreateTexture2D(new Texture2DDescription
        {
            Width = Width,
            Height = Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget,
            CPUAccessFlags = CpuAccessFlags.None,
            MiscFlags = ResourceOptionFlags.Shared,
        });

        IntPtr sharedHandle;
        using (var resource = _texture.QueryInterface<IDXGIResource>())
            sharedHandle = resource.SharedHandle;

        _pin = GCHandle.Alloc(_bgra, GCHandleType.Pinned);
        _access = new Mutex(false, _name + "_SpoutAccessMutex");

        _info = MemoryMappedFile.CreateOrOpen(_name, InfoSize);
        WriteInfo((uint)sharedHandle.ToInt64());

        (_names, _namesSize) = OpenNames();
        UpdateNames(names =>
        {
            if (!names.Contains(_name))
                names.Add(_name);
        });

        _active = MemoryMappedFile.CreateOrOpen(ActiveMapName, NameLength);
        WriteName(_active, 0, _name);
    }

    public void Send(byte[] frame, byte[]? alpha)
    {
        lock (_gate)
        {
            if (_disposed) return;

            for (int pixel = 0, source = 0, target = 0; pixel < Width * Height; pixel++, source += 3, target += 4)
            {
                _bgra[target] = frame[source];
                _bgra[target + 1] = frame[source + 1];
                _bgra[target + 2] = frame[source + 2];
                _bgra[target + 3] = alpha is null ? (byte)255 : alpha[pixel];
            }

            bool locked = false;
            try
            {
                try
                {
                    locked = _access.WaitOne(10);
                }
                catch (AbandonedMutexException)
                {
                    locked = true;
                }

                _context.UpdateSubresource(_texture, 0, null, _pin.AddrOfPinnedObject(), Pitch, 0);
                _context.Flush();
            }
            finally
            {
                if (locked)
                    _access.ReleaseMutex();
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                UpdateNames(names => names.Remove(_name));
                if (ReadName(_active, 0) == _name)
                    WriteName(_active, 0, string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            _active.Dispose();
            _names.Dispose();
            _info.Dispose();
            _access.Dispose();
            _texture.Dispose();
            _context.Dispose();
            _device.Dispose();
            _pin.Free();
        }
    }

    private void WriteInfo(uint sharedHandle)
    {
        using var view = _info.CreateViewAccessor(0, InfoSize);
        view.Write(0, sharedHandle);
        view.Write(4, (uint)Width);
        view.Write(8, (uint)Height);
        view.Write(12, BgraFormat);
        view.Write(16, 0u);
        var description = new byte[256];
        var host = Encoding.ASCII.GetBytes(Environment.ProcessPath ?? "Vision");
        Array.Copy(host, description, Math.Min(host.Length, description.Length - 1));
        view.WriteArray(20, description, 0, description.Length);
        view.Write(276, 0u);
    }

    private static (MemoryMappedFile Map, int Size) OpenNames()
    {
        int maxSenders = DefaultMaxSenders;
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Leading Edge\Spout"))
        {
            if (key?.GetValue("MaxSenders") is int value && value > 0)
                maxSenders = value;
        }

        var map = MemoryMappedFile.CreateOrOpen(NamesMapName, maxSenders * NameLength);
        foreach (var count in new[] { maxSenders, DefaultMaxSenders })
        {
            try
            {
                using var probe = map.CreateViewAccessor(0, count * NameLength);
                return (map, count * NameLength);
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (IOException)
            {
            }
        }

        map.Dispose();
        throw new IOException("Spout sender list is not available.");
    }

    private void UpdateNames(Action<List<string>> change)
    {
        using var mutex = new Mutex(false, NamesMapName + "_mutex");
        bool locked;
        try
        {
            locked = mutex.WaitOne(100);
        }
        catch (AbandonedMutexException)
        {
            locked = true;
        }

        try
        {
            var names = new List<string>();
            for (int offset = 0; offset < _namesSize; offset += NameLength)
            {
                var name = ReadName(_names, offset);
                if (name.Length == 0) break;
                names.Add(name);
            }

            change(names);

            for (int offset = 0, index = 0; offset < _namesSize; offset += NameLength, index++)
                WriteName(_names, offset, index < names.Count ? names[index] : string.Empty);
        }
        finally
        {
            if (locked)
                mutex.ReleaseMutex();
        }
    }

    private static string ReadName(MemoryMappedFile map, int offset)
    {
        using var view = map.CreateViewAccessor(offset, NameLength);
        var bytes = new byte[NameLength];
        view.ReadArray(0, bytes, 0, NameLength);
        int end = Array.IndexOf(bytes, (byte)0);
        return Encoding.ASCII.GetString(bytes, 0, end < 0 ? NameLength : end);
    }

    private static void WriteName(MemoryMappedFile map, int offset, string name)
    {
        using var view = map.CreateViewAccessor(offset, NameLength);
        var bytes = new byte[NameLength];
        var text = Encoding.ASCII.GetBytes(name);
        Array.Copy(text, bytes, Math.Min(text.Length, NameLength - 1));
        view.WriteArray(0, bytes, 0, NameLength);
    }
}
