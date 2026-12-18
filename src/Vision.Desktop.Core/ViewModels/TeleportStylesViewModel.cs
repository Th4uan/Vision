using CommunityToolkit.Mvvm.ComponentModel;

using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Effects.Teleport.Styles;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Settings;

namespace Vision.Desktop.Core.ViewModels;

public sealed class TeleportStyleItem(ITeleportStyle style) : LocalizedText(() => style.Name)
{
    private static readonly Dictionary<string, string> Inspirations = new()
    {
        ["blink"] = "Dragon Ball Z",
        ["crows"] = "Naruto",
        ["beam"] = "Power Rangers",
        ["substitution"] = "Naruto",
        ["vortex"] = "Naruto",
        ["windup"] = "Naruto",
        ["bamf"] = "X-Men",
        ["flash"] = "Naruto",
        ["portal"] = "Doctor Strange",
        ["leaves"] = "Naruto",
        ["apparition"] = "Harry Potter",
        ["lightning"] = "Thor",
        ["speed"] = "The Flash",
        ["rain"] = "The Matrix",
        ["snap"] = "Avengers: Infinity War",
        ["sand"] = "Naruto",
    };

    public string Id => style.Id;
    public string Glyph => style.Glyph;
    public string Inspiration => Inspirations.GetValueOrDefault(style.Id, string.Empty);
    public string Tooltip => string.IsNullOrEmpty(Inspiration) ? Name : $"{Name}\n{Loc.T("Ui.InspiredBy", Inspiration)}";
}

public sealed class TeleportColorItem(BeamColor color, object brush) : LocalizedText(() => color.Name)
{
    public BeamColor Color => color;
    public object Brush => brush;
    public bool IsRainbow => color.IsRainbow;
}

public sealed partial class TeleportStylesViewModel(
    TeleportEffect teleport,
    AppSettings settings,
    Func<byte, byte, byte, object> createBrush) : ObservableObject
{
    private readonly Dictionary<string, IReadOnlyList<TeleportColorItem>> _colors = teleport.Styles
        .OfType<IColoredTeleportStyle>()
        .ToDictionary(
            s => s.Id,
            s => (IReadOnlyList<TeleportColorItem>)s.Colors
                .Select(c => new TeleportColorItem(c, createBrush((byte)c.Bgr.Val2, (byte)c.Bgr.Val1, (byte)c.Bgr.Val0)))
                .ToList());

    private IColoredTeleportStyle? _colored;

    public IReadOnlyList<TeleportStyleItem> Items { get; } =
        teleport.Styles.Select(s => new TeleportStyleItem(s)).ToList();

    public IReadOnlyList<TeleportColorItem> Colors => _colored is null ? [] : _colors[_colored.Id];

    public string ColorTitle => Loc.T(_colored?.ColorTitleKey ?? "Ui.BeamColor");

    public TeleportStyleItem? SelectedItem
    {
        get;
        set
        {
            if (!SetProperty(ref field, value) || value is null) return;

            var style = teleport.Styles.First(s => s.Id == value.Id);
            teleport.Style = style;
            _colored = style as IColoredTeleportStyle;
            settings.TeleportStyle = value.Id;
            settings.Save();
            OnPropertyChanged(nameof(Colors));
            OnPropertyChanged(nameof(ColorTitle));
            OnPropertyChanged(nameof(HasColors));
            SelectedColor = _colored is null ? null : Colors.FirstOrDefault(c => c.Color.Id == _colored.Color.Id) ?? Colors[0];
        }
    }

    public TeleportColorItem? SelectedColor
    {
        get;
        set
        {
            if (!SetProperty(ref field, value) || value is null || _colored is null) return;

            _colored.Color = value.Color;
            settings.TeleportColors[_colored.Id] = value.Color.Id;
            if (_colored is LightBeamTeleportStyle)
                settings.TeleportColor = value.Color.Id;
            settings.Save();
        }
    }

    public bool HasColors => _colored is not null;

    public void Load()
    {
        settings.TeleportColors ??= new();
        foreach (var style in teleport.Styles.OfType<IColoredTeleportStyle>())
        {
            var id = settings.TeleportColors.GetValueOrDefault(style.Id)
                ?? (style is LightBeamTeleportStyle ? settings.TeleportColor : null);
            style.Color = style.Colors.FirstOrDefault(c => c.Id == id) ?? style.Colors[0];
        }

        Loc.LanguageChanged += () => OnPropertyChanged(nameof(ColorTitle));
        SelectedItem = Items.FirstOrDefault(i => i.Id == settings.TeleportStyle) ?? Items[0];
    }
}
