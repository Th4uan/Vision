using System.IO;

using Vision.Desktop.Core.Sources;

namespace Vision.Desktop.Core.VirtualCam;

public static class V4L2DeviceLocator
{
    public const string CardLabel = "Vision";
    public const string DeviceOverrideVariable = "VISION_V4L2_DEVICE";
    public const string DefaultSysfsRoot = Video4LinuxSysfs.DefaultRoot;
    public const string DefaultDevRoot = Video4LinuxSysfs.DefaultDevRoot;

    public static string FindVirtualCameraDevice() =>
        FindVirtualCameraDevice(
            Environment.GetEnvironmentVariable(DeviceOverrideVariable),
            DefaultSysfsRoot,
            DefaultDevRoot);

    public static string FindVirtualCameraDevice(string? explicitDevice, string sysfsRoot, string devRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitDevice))
        {
            if (!File.Exists(explicitDevice))
                throw new VirtualCameraException(
                    VirtualCameraError.MissingDevice,
                    $"V4L2 device does not exist: {explicitDevice}");
            return explicitDevice;
        }

        if (!Directory.Exists(sysfsRoot))
            throw MissingDevice($"No {CardLabel} v4l2loopback device found ({sysfsRoot} is missing).");

        var candidates = new List<(int Order, string DevicePath)>();
        foreach (var (order, nodeName, _, name) in Video4LinuxSysfs.EnumerateNodes(sysfsRoot))
        {
            if (!IsVirtualCardLabel(name)) continue;

            var devicePath = Path.Combine(devRoot, nodeName);
            if (!File.Exists(devicePath)) continue;
            candidates.Add((order, devicePath));
        }

        if (candidates.Count == 0)
            throw MissingDevice(
                $"No {CardLabel} v4l2loopback device found. Load v4l2loopback with card_label=\"{CardLabel}\" (see README).");

        return candidates.OrderBy(candidate => candidate.Order).First().DevicePath;
    }

    public static bool IsVirtualCardLabel(string name) =>
        name.Trim().Equals(CardLabel, StringComparison.OrdinalIgnoreCase) ||
        name.Contains("v4l2loopback", StringComparison.OrdinalIgnoreCase);

    private static VirtualCameraException MissingDevice(string message) =>
        new(VirtualCameraError.MissingDevice, message);
}
