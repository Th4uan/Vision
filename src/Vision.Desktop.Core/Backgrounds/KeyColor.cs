using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Backgrounds;

public sealed record KeyColor(string Id, string NameKey, byte Red, byte Green, byte Blue)
{
    public static IReadOnlyList<KeyColor> All { get; } =
    [
        new("green", "KeyColor.Green", 0, 255, 0),
        new("blue", "KeyColor.Blue", 0, 0, 255),
        new("magenta", "KeyColor.Magenta", 255, 0, 255),
    ];

    public static KeyColor Default => All[0];

    public string Name => Loc.T(NameKey);

    public static KeyColor Find(string? id) => All.FirstOrDefault(c => c.Id == id) ?? Default;
}
