using System.Text.Json.Serialization;

namespace Vision.Desktop.Core.Settings;

public sealed class PairedPhone
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Key { get; set; }

    public DateTime PairedAt { get; set; }
}
