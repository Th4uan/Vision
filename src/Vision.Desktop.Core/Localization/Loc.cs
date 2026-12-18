using System.Globalization;
using System.Resources;

namespace Vision.Desktop.Core.Localization;

public sealed record LanguageInfo(string Code, string NativeName);

public static class Loc
{
    public const string Polish = "pl";
    public const string English = "en";
    private const string Chinese = "zh-Hans";
    private const string TraditionalChinese = "zh-Hant";

    public static IReadOnlyList<LanguageInfo> Languages { get; } =
    [
        new(Polish, "Polski"),
        new(English, "English"),
        new("fr", "Français"),
        new("de", "Deutsch"),
        new("es", "Español"),
        new("pt", "Português"),
        new("it", "Italiano"),
        new("cs", "Čeština"),
        new("tr", "Türkçe"),
        new("ja", "日本語"),
        new(Chinese, "简体中文"),
        new(TraditionalChinese, "繁體中文"),
        new("ko", "한국어"),
        new("nl", "Nederlands"),
        new("sk", "Slovenčina"),
        new("hu", "Magyar"),
        new("ro", "Română"),
        new("id", "Bahasa Indonesia"),
        new("vi", "Tiếng Việt"),
        new("hi", "हिन्दी"),
    ];

    private static readonly ResourceManager Resources = new("Vision.Desktop.Core.Localization.Strings", typeof(Loc).Assembly);
    private static readonly CultureInfo SystemCulture = CultureInfo.CurrentUICulture;

    public static CultureInfo Culture { get; private set; } = CultureInfo.CurrentUICulture;

    public static event Action? LanguageChanged;

    public static void Initialize(string? language) => Apply(language);

    public static void SetLanguage(string? language)
    {
        if (Apply(language))
        {
            LocSource.Instance.Refresh();
            LanguageChanged?.Invoke();
        }
    }

    private static readonly string? PlatformSuffix =
        OperatingSystem.IsMacOS() ? ".Mac" : OperatingSystem.IsLinux() ? ".Linux" : null;

    public static string T(string key) =>
        (PlatformSuffix is null ? null : Resources.GetString(key + PlatformSuffix, Culture))
        ?? Resources.GetString(key, Culture)
        ?? key;

    public static string T(string key, params object?[] args) => string.Format(Culture, T(key), args);

    private static bool Apply(string? language)
    {
        var culture = CultureInfo.GetCultureInfo(Resolve(language));
        if (Equals(culture, Culture)) return false;

        Culture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
        return true;
    }

    private static string Resolve(string? language)
    {
        if (language is not null && Languages.Any(l => l.Code == language))
            return language;

        var system = SystemCulture.TwoLetterISOLanguageName;
        if (system == "zh")
            return IsTraditional(SystemCulture.Name) ? TraditionalChinese : Chinese;

        return Languages.Any(l => l.Code == system) ? system : English;
    }

    private static bool IsTraditional(string name) =>
        name.Contains("Hant", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith("-TW", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith("-HK", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith("-MO", StringComparison.OrdinalIgnoreCase);
}
