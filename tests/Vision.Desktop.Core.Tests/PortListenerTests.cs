using System.Net;
using System.Net.Sockets;

using Vision.Desktop.Core.Networking;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.Core.Tests;

public class PortListenerTests
{
    [Fact]
    public void StartFirstAvailable_UsesPreferredPortWhenFree()
    {
        int free = FreePort();

        using var listener = PortListener.StartFirstAvailable(IPAddress.Loopback, free);

        Assert.Equal(free, LocalPort(listener));
    }

    [Fact]
    public void StartFirstAvailable_FallsBackWhenPreferredPortIsTaken()
    {
        using var occupied = Occupy(IPAddress.Loopback);
        int taken = LocalPort(occupied);

        using var listener = PortListener.StartFirstAvailable(IPAddress.Loopback, taken);

        Assert.InRange(LocalPort(listener), taken + 1, taken + PortListener.MaxAttempts - 1);
    }

    [Fact]
    public void FrameReceiver_ByDefault_ListensOnExactlyTheGivenPort()
    {
        int free = FreePort();
        using var receiver = new FrameReceiver(free);

        receiver.Start();

        Assert.Equal(free, receiver.Port);
    }

    [Fact]
    public void FrameReceiver_ByDefault_ThrowsWhenPortIsTaken()
    {
        using var occupied = Occupy(IPAddress.Any);
        using var receiver = new FrameReceiver(LocalPort(occupied));

        var error = Assert.Throws<SocketException>(receiver.Start);

        Assert.Equal(SocketError.AddressAlreadyInUse, error.SocketErrorCode);
    }

    [Fact]
    public void FrameReceiver_WithFallback_MovesToNextFreePortWhenTaken()
    {
        using var occupied = Occupy(IPAddress.Any);
        int taken = LocalPort(occupied);
        using var receiver = new FrameReceiver(taken, fallBackToFreePort: true);

        receiver.Start();

        Assert.InRange(receiver.Port, taken + 1, taken + PortListener.MaxAttempts - 1);
    }

    [Fact]
    public void Platform_DoesNotFallBackUnlessItOptsIn()
    {
        IDesktopPlatform platform = new MinimalPlatform();

        Assert.False(platform.FallBackToFreeFramesPort);
    }

    private static TcpListener Occupy(IPAddress address)
    {
        var listener = new TcpListener(address, 0);
        listener.Start();
        return listener;
    }

    private static int FreePort()
    {
        using var probe = Occupy(IPAddress.Any);
        return LocalPort(probe);
    }

    private static int LocalPort(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    /// <summary>Implements only the required members, like a platform that does not override the defaults.</summary>
    private sealed class MinimalPlatform : IDesktopPlatform
    {
        public IPreviewSurface Preview => throw new NotSupportedException();
        public IFilePickerService FilePicker => throw new NotSupportedException();
        public bool IsStartupEnabled => false;
        public string TeleportHotkeyText => string.Empty;
        public void Post(Action action) => action();
        public Task<IReadOnlyList<CameraInfo>> FindCamerasAsync() => throw new NotSupportedException();
        public ICameraSource CreateCamera() => throw new NotSupportedException();
        public IVirtualCamera CreateVirtualCamera() => throw new NotSupportedException();
        public string DescribeVirtualCameraError(Exception error) => error.Message;
        public object CreateColorBrush(byte red, byte green, byte blue) => new();
        public void SetStartupEnabled(bool enabled) { }
    }
}
