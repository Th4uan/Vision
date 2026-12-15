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
        ["bamf"] = "X-Men",
        ["flash"] = "Naruto",
        ["portal"] = "Doctor Strange",
        ["leaves"] = "Naruto",
        ["apparition"] = "Harry Potter",
        ["lightning"] = "Thor",
        ["speed"] = "The Flash",
        ["rain"] = "The Matrix",
        ["rinnegan"] = "Naruto",
        ["izanagi"] = "Naruto",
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
}

public sealed partial class TeleportStylesViewModel(
    TeleportEffect teleport,
    AppSettings settings,
    Func<byte, byte, byte, object> createBrush) : ObservableObject
{
    private readonly LightBeamTeleportStyle? _beam = teleport.Styles.OfType<LightBeamTeleportStyle>().FirstOrDefault();

    public IReadOnlyList<TeleportStyleItem> Items { get; } =
        teleport.Styles.Select(s => new TeleportStyleItem(s)).ToList();

    public IReadOnlyList<TeleportColorItem> Colors { get; } =
        LightBeamTeleportStyle.Colors
            .Select(c => new TeleportColorItem(c, createBrush((byte)c.Bgr.Val2, (byte)c.Bgr.Val1, (byte)c.Bgr.Val0)))
            .ToList();

    public TeleportStyleItem? SelectedItem
    {
        get;
        set
        {
            if (!SetProperty(ref field, value) || value is null) return;

            teleport.Style = teleport.Styles.First(s => s.Id == value.Id);
            settings.TeleportStyle = value.Id;
            settings.Save();
            OnPropertyChanged(nameof(HasColors));
        }
    }

    public TeleportColorItem? SelectedColor
    {
        get;
        set
        {
            if (!SetProperty(ref field, value) || value is null) return;

            if (_beam is not null)
                _beam.Color = value.Color;
            settings.TeleportColor = value.Color.Id;
            settings.Save();
        }
    }

    public bool HasColors => _beam is not null && SelectedItem?.Id == _beam.Id;

    public void Load()
    {
        SelectedItem = Items.FirstOrDefault(i => i.Id == settings.TeleportStyle) ?? Items[0];
        SelectedColor = Colors.FirstOrDefault(c => c.Color.Id == settings.TeleportColor) ?? Colors[0];
    }
}
