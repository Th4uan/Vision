using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Effects.Teleport.Styles;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Services;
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
        ["rinnegan"] = "Naruto",
        ["izanagi"] = "Naruto",
    };

    public string Id => style.Id;
    public string Glyph => style.Glyph;
    public string Inspiration => Inspirations.GetValueOrDefault(style.Id, string.Empty);
    public string Tooltip => string.IsNullOrEmpty(Inspiration) ? Name : $"{Name}\n{Loc.T("Ui.InspiredBy", Inspiration)}";

    private IReadOnlyList<byte[]> _frames = [];
    private int _frame;

    public byte[]? Preview => _frames.Count == 0 ? null : _frames[_frame % _frames.Count];

    public void SetPreview(IReadOnlyList<byte[]> frames)
    {
        _frames = frames;
        _frame = 0;
        OnPropertyChanged(nameof(Preview));
    }

    public void NextFrame()
    {
        if (_frames.Count < 2) return;
        _frame = (_frame + 1) % _frames.Count;
        OnPropertyChanged(nameof(Preview));
    }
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
    Func<byte, byte, byte, object> createBrush,
    IFilePickerService filePicker,
    Action<Action> post) : ObservableObject, IDisposable
{
    private const string ImageFilter = "|*.png;*.jpg;*.jpeg;*.bmp;*.webp";
    private const int PreviewInterval = 125;

    private Timer? _animation;
    private bool _previewsVisible;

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
            OnPropertyChanged(nameof(IsPortal));
            SelectedColor = _colored is null ? null : Colors.FirstOrDefault(c => c.Color.Id == _colored.Color.Id) ?? Colors[0];
        }
    }

    public TeleportColorItem? SelectedColor
    {
        get;
        set
        {
            if (!SetProperty(ref field, value) || value is null || _colored is null) return;

            if (value.Color.Id == PortalTeleportStyle.CustomId && string.IsNullOrEmpty(settings.PortalImage))
            {
                _ = ChooseCustomAsync();
                return;
            }

            _colored.Color = value.Color;
            settings.TeleportColors[_colored.Id] = value.Color.Id;
            if (_colored is LightBeamTeleportStyle)
                settings.TeleportColor = value.Color.Id;
            settings.Save();
        }
    }

    public bool HasColors => _colored is not null && !settings.TeleportRandom;

    public bool IsPortal => HasColors && _colored is PortalTeleportStyle;

    public bool CanPickStyle => !settings.TeleportRandom;

    public double StylesOpacity => settings.TeleportRandom ? 0.45 : 1.0;

    public bool RandomMode
    {
        get => settings.TeleportRandom;
        set
        {
            if (settings.TeleportRandom == value) return;
            settings.TeleportRandom = value;
            teleport.RandomMode = value;
            settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanPickStyle));
            OnPropertyChanged(nameof(StylesOpacity));
            SelectedItem = value ? null : Items.FirstOrDefault(i => i.Id == settings.TeleportStyle) ?? Items[0];
            OnPropertyChanged(nameof(HasColors));
            OnPropertyChanged(nameof(IsPortal));
        }
    }

    public bool PreviewsVisible
    {
        get => _previewsVisible;
        set
        {
            if (_previewsVisible == value) return;
            _previewsVisible = value;
            _animation?.Change(value ? PreviewInterval : Timeout.Infinite, value ? PreviewInterval : Timeout.Infinite);
        }
    }

    [RelayCommand]
    private async Task PickPortalImageAsync()
    {
        var portal = teleport.Styles.OfType<PortalTeleportStyle>().FirstOrDefault();
        if (portal is null) return;

        var path = await filePicker.PickFileAsync(Loc.T("Teleport.PortalImageTitle"), Loc.T("Teleport.ImageFilter") + ImageFilter);
        if (string.IsNullOrEmpty(path)) return;

        settings.PortalImage = path;
        portal.CustomImage = path;
        portal.Color = PortalTeleportStyle.Palette.First(c => c.Id == PortalTeleportStyle.CustomId);
        settings.TeleportColors[portal.Id] = PortalTeleportStyle.CustomId;
        settings.Save();
        if (_colored == portal)
        {
            SelectedColor = Colors.FirstOrDefault(c => c.Color.Id == PortalTeleportStyle.CustomId);
            OnPropertyChanged(nameof(SelectedColor));
        }
    }

    private async Task ChooseCustomAsync()
    {
        await PickPortalImageAsync();
        if (string.IsNullOrEmpty(settings.PortalImage) && _colored is not null)
            SelectedColor = Colors.FirstOrDefault(c => c.Color.Id == _colored.Color.Id);
    }

    private void StartPreviews()
    {
        Task.Run(() =>
        {
            var styles = TeleportStyleCatalog.CreateAll();
            try
            {
                foreach (var style in styles)
                {
                    var item = Items.FirstOrDefault(i => i.Id == style.Id);
                    if (item is null) continue;
                    IReadOnlyList<byte[]> frames;
                    try { frames = TeleportPreviewRenderer.Render(style); }
                    catch (Exception) { continue; }
                    post(() => item.SetPreview(frames));
                }
            }
            finally
            {
                foreach (var style in styles)
                    style.Dispose();
            }
        });

        _animation = new Timer(_ => post(() =>
        {
            foreach (var item in Items)
                item.NextFrame();
        }), null, _previewsVisible ? PreviewInterval : Timeout.Infinite, PreviewInterval);
    }

    public void Dispose() => _animation?.Dispose();

    public void Load()
    {
        settings.TeleportColors ??= new();
        foreach (var style in teleport.Styles.OfType<IColoredTeleportStyle>())
        {
            var id = settings.TeleportColors.GetValueOrDefault(style.Id)
                ?? (style is LightBeamTeleportStyle ? settings.TeleportColor : null);
            style.Color = style.Colors.FirstOrDefault(c => c.Id == id) ?? style.Colors[0];
        }

        var portal = teleport.Styles.OfType<PortalTeleportStyle>().FirstOrDefault();
        if (portal is not null && !string.IsNullOrEmpty(settings.PortalImage))
            portal.CustomImage = settings.PortalImage;
        teleport.RandomMode = settings.TeleportRandom;

        Loc.LanguageChanged += () => OnPropertyChanged(nameof(ColorTitle));
        StartPreviews();
        SelectedItem = Items.FirstOrDefault(i => i.Id == settings.TeleportStyle) ?? Items[0];
        if (settings.TeleportRandom)
            SelectedItem = null;
    }
}
