using CommunityToolkit.Mvvm.ComponentModel;

using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Backgrounds;

public sealed class BackgroundItem : ObservableObject
{
    public static BackgroundItem None { get; } = new() { Name = string.Empty };

    public static BackgroundItem Blur { get; } = new() { Name = string.Empty, IsBlur = true };

    public static BackgroundItem Color { get; } = new() { Name = string.Empty, IsColor = true };

    private string _name = string.Empty;

    static BackgroundItem()
    {
        Loc.LanguageChanged += () =>
        {
            None.OnPropertyChanged(nameof(Name));
            Blur.OnPropertyChanged(nameof(Name));
            Color.OnPropertyChanged(nameof(Name));
        };
    }

    public required string Name
    {
        get => IsBlur ? Loc.T("Backgrounds.Blur") : IsColor ? Loc.T("Backgrounds.Color") : IsNone ? Loc.T("Backgrounds.None") : _name;
        init => _name = value;
    }

    public string? FilePath { get; init; }
    public bool IsVideo { get; init; }
    public bool IsUserAdded { get; init; }

    public byte[]? Thumbnail { get; init; }

    public bool IsBlur { get; init; }

    public bool IsColor { get; init; }

    public bool IsNone => FilePath is null && !IsBlur && !IsColor;

    public bool IsImage => FilePath is not null;
}
