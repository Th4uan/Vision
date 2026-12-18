using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vision.Mobile.Networking;

public sealed class PairedComputer
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Key { get; set; }

    public string? LastHost { get; set; }

    public int LastPort { get; set; }

    public DateTime LastUsed { get; set; }

    public byte[]? KeyBytes() => PairedComputers.KeyFor(Id);
}

[JsonSerializable(typeof(List<PairedComputer>))]
internal sealed partial class MobileJson : JsonSerializerContext;

public static class PairedComputers
{
    private const string StorageKey = "paired_computers";
    private const string SecretPrefix = "pc_key_";
    private const int KeySize = 32;

    private static readonly ConcurrentDictionary<string, byte[]> Keys = new();
    private static readonly Lock Gate = new();
    private static Task? _ready;

    public static Task EnsureReadyAsync()
    {
        lock (Gate)
            return _ready ??= LoadKeysAsync();
    }

    public static byte[]? KeyFor(string id) => Keys.TryGetValue(id, out var key) ? key : null;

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

    public static void Save(PairedComputer computer, byte[] key)
    {
        var all = Load();
        foreach (var old in all.Where(c => c.Id == computer.Id || string.Equals(c.Name, computer.Name, StringComparison.OrdinalIgnoreCase)))
            if (old.Id != computer.Id)
                ForgetKey(old.Id);
        all.RemoveAll(c => c.Id == computer.Id || string.Equals(c.Name, computer.Name, StringComparison.OrdinalIgnoreCase));

        Keys[computer.Id] = key;
        computer.Key = SaveSecret(computer.Id, key) ? null : Convert.ToBase64String(key);
        all.Add(computer);
        Store(all);
    }

    public static void Remove(string id)
    {
        var all = Load();
        ForgetKey(id);
        if (all.RemoveAll(c => c.Id == id) > 0)
            Store(all);
    }

    private static async Task LoadKeysAsync()
    {
        var all = Load();
        bool migrated = false;

        foreach (var computer in all)
        {
            if (Decode(computer.Key) is { } legacy)
            {
                Keys[computer.Id] = legacy;
                if (SaveSecret(computer.Id, legacy))
                {
                    computer.Key = null;
                    migrated = true;
                }
                continue;
            }

            try
            {
                if (Decode(await SecureStorage.Default.GetAsync(SecretPrefix + computer.Id)) is { } key)
                    Keys[computer.Id] = key;
            }
            catch (Exception)
            {
            }
        }

        if (migrated)
            Store(all);
    }

    private static bool SaveSecret(string id, byte[] key)
    {
        try
        {
            SecureStorage.Default.SetAsync(SecretPrefix + id, Convert.ToBase64String(key)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void ForgetKey(string id)
    {
        Keys.TryRemove(id, out _);
        try
        {
            SecureStorage.Default.Remove(SecretPrefix + id);
        }
        catch (Exception)
        {
        }
    }

    private static byte[]? Decode(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        try
        {
            var key = Convert.FromBase64String(text);
            return key.Length == KeySize ? key : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static void Store(List<PairedComputer> all) =>
        Preferences.Default.Set(StorageKey, JsonSerializer.Serialize(all, MobileJson.Default.ListPairedComputer));
}
