using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.Interop;

namespace Vision.Desktop.MacOS.Platform.VirtualCam;

internal readonly record struct CmioDeviceInfo(uint Id, string Uid, string Name);

internal readonly record struct CmioStreamInfo(uint Id, uint Direction);

internal readonly record struct CmioSinkEndpoint(uint DeviceId, uint StreamId);

/// <summary>Finds a camera extension device and its sink stream through the CoreMediaIO hardware API.</summary>
internal static class CmioDeviceLocator
{
    public static CmioSinkEndpoint Locate(VirtualCameraTarget target)
    {
        var device = Match(EnumerateDevices(), target)
            ?? throw new VirtualCameraException(
                VirtualCameraError.MissingDevice,
                $"{target.Name} not found (device UID {target.DeviceUid}). Make sure its camera extension is installed and enabled.");

        uint streamId = FindSinkStream(EnumerateStreams(device.Id))
            ?? throw new VirtualCameraException(
                VirtualCameraError.UnsupportedDevice,
                $"{target.Name} does not expose a sink stream.");

        return new CmioSinkEndpoint(device.Id, streamId);
    }

    public static bool IsPresent(VirtualCameraTarget target) => Match(EnumerateDevices(), target) is not null;

    public static CmioDeviceInfo? Match(IEnumerable<CmioDeviceInfo> devices, VirtualCameraTarget target)
    {
        var candidates = devices.ToList();
        foreach (var device in candidates)
        {
            if (string.Equals(device.Uid, target.DeviceUid, StringComparison.OrdinalIgnoreCase))
                return device;
        }

        foreach (var device in candidates)
        {
            if (string.Equals(device.Name.Trim(), target.Name, StringComparison.OrdinalIgnoreCase))
                return device;
        }

        return null;
    }

    public static uint? FindSinkStream(IEnumerable<CmioStreamInfo> streams)
    {
        foreach (var stream in streams)
        {
            if (stream.Direction == CoreMediaIO.StreamDirectionOutput)
                return stream.Id;
        }

        return null;
    }

    public static IEnumerable<CmioDeviceInfo> EnumerateDevices()
    {
        foreach (uint id in CoreMediaIO.GetUInt32Array(CoreMediaIO.SystemObject, CoreMediaIO.HardwarePropertyDevices))
        {
            yield return new CmioDeviceInfo(
                id,
                CoreMediaIO.GetString(id, CoreMediaIO.DevicePropertyDeviceUID) ?? string.Empty,
                CoreMediaIO.GetString(id, CoreMediaIO.ObjectPropertyName) ?? string.Empty);
        }
    }

    public static IEnumerable<CmioStreamInfo> EnumerateStreams(uint deviceId)
    {
        foreach (uint id in CoreMediaIO.GetUInt32Array(deviceId, CoreMediaIO.DevicePropertyStreams))
        {
            if (CoreMediaIO.TryGetUInt32(id, CoreMediaIO.StreamPropertyDirection, out uint direction))
                yield return new CmioStreamInfo(id, direction);
        }
    }
}
