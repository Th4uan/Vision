using System.Xml.Linq;

namespace Vision.Desktop.Core.Tests;

public class LocalizationFileTests
{
    private static readonly string[] Cultures = ["pl", "fr", "de", "es", "pt", "it", "cs", "tr", "ja", "zh-Hans", "zh-Hant", "ko", "nl", "sk", "hu", "ro", "id", "vi", "hi"];

    [Fact]
    public void EveryLanguageHasEveryKeyWithAValue()
    {
        string folder = Path.Combine(RepositoryRoot(), "src", "Vision.Desktop.Core", "Localization");
        var english = Read(Path.Combine(folder, "Strings.resx"));
        Assert.NotEmpty(english);

        foreach (var culture in Cultures)
        {
            var translated = Read(Path.Combine(folder, $"Strings.{culture}.resx"));
            Assert.Empty(english.Keys.Except(translated.Keys).Select(k => $"{culture}: missing {k}"));
            Assert.Empty(translated.Keys.Except(english.Keys).Select(k => $"{culture}: extra {k}"));
            Assert.Empty(translated.Where(p => string.IsNullOrWhiteSpace(p.Value)).Select(p => $"{culture}: empty {p.Key}"));
        }
    }

    private static Dictionary<string, string> Read(string file) =>
        XDocument.Load(file).Root!.Elements("data")
            .ToDictionary(e => (string)e.Attribute("name")!, e => (string?)e.Element("value") ?? string.Empty);

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Vision.Desktop.Core")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
