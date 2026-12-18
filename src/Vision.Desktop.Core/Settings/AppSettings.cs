using System.IO;
using System.Text.Json;

namespace Vision.Desktop.Core.Settings;

public sealed class AppSettings
{
    public const int CurrentSchema = 2;
    private static readonly Lock SaveLock = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public int SchemaVersion { get; set; }

    public string? LastBackground { get; set; }

    public string? TeleportStyle { get; set; }

    public string? TeleportColor { get; set; }

    public Dictionary<string, string> TeleportColors { get; set; } = new();

    public bool TeleportRandom { get; set; }

    public string? PortalImage { get; set; }

    public bool GestureTeleportEnabled { get; set; }

    public int TeleportGesture { get; set; }

    public string? LastSource { get; set; }

    public bool MirrorCameras { get; set; } = true;

    public bool MirrorPhone { get; set; }

    public bool StartMinimized { get; set; }

    public bool MinimizeToTray { get; set; } = true;

    public bool GlobalTeleportHotkey { get; set; } = true;

    public bool RememberSession { get; set; } = true;

    public bool UseGpu { get; set; } = true;

    public string? Language { get; set; }

    public string? LastRunVersion { get; set; }

    public int BlurStrength { get; set; } = 60;

    public string KeyColor { get; set; } = "green";

    public int EdgeSmoothing { get; set; }

    public int MaskFill { get; set; } = 50;

    public bool SpoutEnabled { get; set; }

    public bool AutoAdjust { get; set; }

    public int Brightness { get; set; }

    public int Contrast { get; set; }

    public int WhiteBalance { get; set; }

    public bool AutoFrame { get; set; }

    public int Zoom { get; set; } = 100;

    public int PanX { get; set; }

    public int PanY { get; set; }

    public int UpdateMode { get; set; }

    public DateTime? LastUpdateCheck { get; set; }

    public string? SkippedVersion { get; set; }

    public string? DeviceId { get; set; }

    public List<PairedPhone> PairedPhones { get; set; } = [];

    public bool UsbEnabled { get; set; } = true;

    public int Theme { get; set; }

    public WindowPlacement? Window { get; set; }

    public string? LastPanel { get; set; }

    public static AppSettings Load()
    {
        var settings = Read(AppPaths.SettingsFile) ?? Read(BackupFile) ?? new AppSettings();
        settings.Upgrade();
        return settings;
    }

    private static string BackupFile => AppPaths.SettingsFile + ".bak";

    private static string TemporaryFile => AppPaths.SettingsFile + ".tmp";

    private static AppSettings? Read(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file));
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Upgrade()
    {
        TeleportColors ??= new();
        PairedPhones ??= [];
        SchemaVersion = CurrentSchema;
    }

    public void SaveClean()
    {
        Save();
        Save();
    }

    public void Save()
    {
        lock (SaveLock)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.UserData);
                using (var stream = new FileStream(TemporaryFile, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, this, Options);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(AppPaths.SettingsFile))
                    File.Replace(TemporaryFile, AppPaths.SettingsFile, BackupFile, ignoreMetadataErrors: true);
                else
                    File.Move(TemporaryFile, AppPaths.SettingsFile);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
            }
        }
    }
}