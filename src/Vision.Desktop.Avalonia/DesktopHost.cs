using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Avalonia;

/// <summary>
/// The OS-specific services a desktop head hands to the shared Avalonia UI.
/// </summary>
/// <param name="CreatePlatform">
/// Builds the platform for the main window from its file picker and a callback that repaints the preview.
/// </param>
/// <param name="CreateGlobalHotkey">Creates the system-wide teleport shortcut; the main window disposes it.</param>
/// <param name="Help">Localization keys of the help texts that differ per OS.</param>
public sealed record DesktopHost(
    Func<IFilePickerService, Action, IDesktopPlatform> CreatePlatform,
    Func<IGlobalHotkey> CreateGlobalHotkey,
    PlatformHelpKeys Help);

/// <param name="VirtualCamPick">How to choose the virtual camera in a calling app.</param>
/// <param name="LocalCameraPrivacy">What to check when the computer camera shows no picture.</param>
/// <param name="PhonePorts">
/// Which ports the phone uses; formatted with the TCP frames port in use (<c>{0}</c>), which a text may omit.
/// </param>
public sealed record PlatformHelpKeys(string VirtualCamPick, string LocalCameraPrivacy, string PhonePorts);
