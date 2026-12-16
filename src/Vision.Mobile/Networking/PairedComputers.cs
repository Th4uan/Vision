using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vision.Mobile.Networking;

public sealed class PairedComputer
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string? LastHost { get; set; }

    public int LastPort { get; set; }

    public DateTime LastUsed { get; set; }

    public byte[]? KeyBytes()
    {
        try
        {
            var key = Convert.FromBase64String(Key);
            return key.Length == 32 ? key : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

[JsonSerializable(typeof(List<PairedComputer>))]
internal sealed partial class MobileJson : JsonSerializerContext;

public static class PairedComputers
{
    private const string StorageKey = "paired_computers";

    public static List<PairedComputer> Load()
    {
        try
        {
            var json = Preferences.Default.Get(StorageKey, string.Empty);
            var all = json.Length == 0 ? [] : JsonSerializer.Deserialize(json, MobileJson.Default.ListPairedComputer) ?? [];
            var unique = all
                .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(c => c.LastUsed).First())
                .ToList();
            if (unique.Count != all.Count)
                Store(unique);
            return unique;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static PairedComputer? Find(string id) => Load().FirstOrDefault(c => c.Id == id);

    public static void Save(PairedComputer computer)
    {
        var all = Load();
        all.RemoveAll(c => c.Id == computer.Id || string.Equals(c.Name, computer.Name, StringComparison.OrdinalIgnoreCase));
        all.Add(computer);
        Store(all);
    }

    public static void Remove(string id)
    {
        var all = Load();
        if (all.RemoveAll(c => c.Id == id) > 0)
            Store(all);
    }

    private static void Store(List<PairedComputer> all) =>
        Preferences.Default.Set(StorageKey, JsonSerializer.Serialize(all, MobileJson.Default.ListPairedComputer));
}
