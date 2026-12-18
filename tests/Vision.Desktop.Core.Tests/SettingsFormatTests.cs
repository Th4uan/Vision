using System.Text.Json;

using Vision.Desktop.Core.Settings;

namespace Vision.Desktop.Core.Tests;

public class SettingsFormatTests
{
    [Fact]
    public void PairedPhone_WithoutKey_DoesNotWriteAKey()
    {
        var json = JsonSerializer.Serialize(new PairedPhone { Id = "p1", Name = "Pixel", PairedAt = DateTime.UnixEpoch });

        Assert.DoesNotContain("Key", json);
    }

    [Fact]
    public void PairedPhone_FromOldSettings_StillReadsTheKey()
    {
        var phone = JsonSerializer.Deserialize<PairedPhone>("{\"Id\":\"p1\",\"Name\":\"Pixel\",\"Key\":\"abc=\"}");

        Assert.NotNull(phone);
        Assert.Equal("abc=", phone.Key);
    }

    [Fact]
    public void OldSettings_HaveNoSchemaVersion()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("{\"TeleportStyle\":\"snap\"}");

        Assert.NotNull(settings);
        Assert.Equal(0, settings.SchemaVersion);
        Assert.Equal(2, AppSettings.CurrentSchema);
    }
}
