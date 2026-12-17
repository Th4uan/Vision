using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.Interop;

namespace Vision.Desktop.MacOS.Platform.VirtualCam;

internal readonly record struct CmioStreamInfo(uint Id, uint Direction);

internal readonly record struct CmioDeviceInfo(uint Id, string Uid, string Name, IReadOnlyList<CmioStreamInfo> Streams)
{
    /// <summary>The first stream Vision can push frames into, or null for a source-only camera.</summary>
    public uint? SinkStreamId
    {
        get
        {
            foreach (var stream in Streams)
            {
                if (stream.Direction == CoreMediaIO.StreamDirectionOutput)
                    return stream.Id;
            }

            return null;
        }
    }

    public bool HasUid(VirtualCameraTarget target) => string.Equals(Uid, target.DeviceUid, StringComparison.OrdinalIgnoreCase);

    public bool HasName(VirtualCameraTarget target) => string.Equals(Name.Trim(), target.Name, StringComparison.OrdinalIgnoreCase);
}

internal readonly record struct CmioSinkEndpoint(uint DeviceId, uint StreamId);

/// <summary>Finds a camera extension device and its sink stream through the CoreMediaIO hardware API.</summary>
internal static class CmioDeviceLocator
{
    /// <summary>
    /// The first of <paramref name="preference"/> that can be opened, from a single device enumeration.
    /// When none can, the error describes the last target, the fallback the user is told to install.
    /// </summary>
    public static (VirtualCameraTarget Target, CmioSinkEndpoint Endpoint) Locate(params IReadOnlyList<VirtualCameraTarget> preference) =>
        Resolve(EnumerateDevices(), preference);

    /// <summary>True when <paramref name="target"/> is installed and exposes a sink stream.</summary>
    public static bool IsPresent(VirtualCameraTarget target) => FindEndpoint(EnumerateDevices(), target) is not null;

    /// <inheritdoc cref="Locate"/>
    public static (VirtualCameraTarget Target, CmioSinkEndpoint Endpoint) Resolve(
        IReadOnlyList<CmioDeviceInfo> devices, IReadOnlyList<VirtualCameraTarget> preference)
    {
        if (preference.Count == 0) throw new ArgumentException("At least one virtual camera target is required.", nameof(preference));

        if (TryResolve(devices, preference) is { } resolved)
            return resolved;

        var fallback = preference[^1];
        throw devices.Any(device => device.HasUid(fallback) || device.HasName(fallback))
            ? new VirtualCameraException(
                VirtualCameraError.UnsupportedDevice,
                $"{fallback.Name} does not expose a sink stream.")
            : new VirtualCameraException(
                VirtualCameraError.MissingDevice,
                $"{fallback.Name} not found (device UID {fallback.DeviceUid}). Make sure its camera extension is installed and enabled.");
    }

    /// <summary>The first of <paramref name="preference"/> that can be opened, or null when none can.</summary>
    public static (VirtualCameraTarget Target, CmioSinkEndpoint Endpoint)? TryResolve(
        IReadOnlyList<CmioDeviceInfo> devices, IEnumerable<VirtualCameraTarget> preference)
    {
        foreach (var target in preference)
        {
            if (FindEndpoint(devices, target) is { } endpoint)
                return (target, endpoint);
        }

        return null;
    }

    /// <summary>
    /// The sink of <paramref name="target"/>: its device matched by UID first, by name otherwise. Only devices with a
    /// sink stream count, so an unrelated camera that happens to share the name never shadows the next target.
    /// </summary>
    public static CmioSinkEndpoint? FindEndpoint(IReadOnlyList<CmioDeviceInfo> devices, VirtualCameraTarget target) =>
        FindSink(devices, device => device.HasUid(target)) ?? FindSink(devices, device => device.HasName(target));

    private static CmioSinkEndpoint? FindSink(IReadOnlyList<CmioDeviceInfo> devices, Func<CmioDeviceInfo, bool> matches)
    {
        foreach (var device in devices)
        {
            if (matches(device) && device.SinkStreamId is { } streamId)
                return new CmioSinkEndpoint(device.Id, streamId);
        }

        return null;
    }

    public static IReadOnlyList<CmioDeviceInfo> EnumerateDevices() =>
        CoreMediaIO.GetUInt32Array(CoreMediaIO.SystemObject, CoreMediaIO.HardwarePropertyDevices)
            .Select(id => new CmioDeviceInfo(
                id,
                CoreMediaIO.GetString(id, CoreMediaIO.DevicePropertyDeviceUID) ?? string.Empty,
                CoreMediaIO.GetString(id, CoreMediaIO.ObjectPropertyName) ?? string.Empty,
                EnumerateStreams(id)))
            .ToList();

    private static IReadOnlyList<CmioStreamInfo> EnumerateStreams(uint deviceId)
    {
        var streams = new List<CmioStreamInfo>();
        foreach (uint id in CoreMediaIO.GetUInt32Array(deviceId, CoreMediaIO.DevicePropertyStreams))
        {
            if (CoreMediaIO.TryGetUInt32(id, CoreMediaIO.StreamPropertyDirection, out uint direction))
                streams.Add(new CmioStreamInfo(id, direction));
        }

        return streams;
    }
}
