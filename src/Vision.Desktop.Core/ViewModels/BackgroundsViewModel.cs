using System.Collections.ObjectModel;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Segmentation;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.ViewModels;

public sealed class KeyColorItem(KeyColor color, object brush) : LocalizedText(() => color.Name)
{
    public KeyColor Color => color;
    public object Brush => brush;
}

public sealed partial class BackgroundsViewModel(
    FramePipeline pipeline,
    AppSettings settings,
    IFilePickerService filePicker,
    Func<byte, byte, byte, object> createBrush) : ObservableObject, IDisposable
{
    private const string BlurKey = "blur";
    private const string ColorKey = "color";

    private readonly SemaphoreSlim _applyLock = new(1, 1);
    private BackgroundCompositor? _compositor;
    private bool _suppressApply;

    public event Action<string>? StatusChanged;

    public ObservableCollection<BackgroundItem> Items { get; } = [];

    public BackgroundItem? SelectedItem
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;

            OnPropertyChanged(nameof(IsBlurSelected));
            OnPropertyChanged(nameof(IsColorSelected));
            OnPropertyChanged(nameof(IsMaskSelected));
            OnPropertyChanged(nameof(TeleportAvailability));
            if (!_suppressApply)
                _ = ApplyAsync(value ?? BackgroundItem.None);
        }
    }

    public TeleportAvailability TeleportAvailability =>
        Availability(SelectedItem ?? BackgroundItem.None, pipeline.HasBackgroundCompositor, pipeline.RoomState);

    public bool IsBlurSelected => SelectedItem is { IsBlur: true };

    public bool IsColorSelected => SelectedItem is { IsColor: true };

    public bool IsMaskSelected => SelectedItem is { IsNone: false };

    public IReadOnlyList<KeyColorItem> KeyColors { get; } =
        KeyColor.All.Select(c => new KeyColorItem(c, createBrush(c.Red, c.Green, c.Blue))).ToList();

    public KeyColorItem? SelectedKeyColor
    {
        get => KeyColors.FirstOrDefault(c => c.Color.Id == KeyColor.Find(settings.KeyColor).Id);
        set
        {
            if (value is null || settings.KeyColor == value.Color.Id) return;
            settings.KeyColor = value.Color.Id;
            settings.Save();
            if (_compositor is not null && IsColorSelected)
                _compositor.ReplaceBackground(new SolidColorBackground(value.Color))?.Dispose();
            OnPropertyChanged();
        }
    }

    public int MaskFill
    {
        get => settings.MaskFill;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (settings.MaskFill == value) return;
            settings.MaskFill = value;
            settings.Save();
            if (_compositor is not null)
                _compositor.MaskFill = value;
            OnPropertyChanged();
        }
    }

    public int EdgeSmoothing
    {
        get => settings.EdgeSmoothing;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (settings.EdgeSmoothing == value) return;
            settings.EdgeSmoothing = value;
            settings.Save();
            if (_compositor is not null)
                _compositor.EdgeSmoothing = value;
            OnPropertyChanged();
        }
    }

    public int BlurStrength
    {
        get => settings.BlurStrength;
        set
        {
            value = Math.Clamp(value, 1, 100);
            if (settings.BlurStrength == value) return;
            settings.BlurStrength = value;
            settings.Save();
            if (_compositor is not null && IsBlurSelected)
                _compositor.BlurStrength = value;
            OnPropertyChanged();
        }
    }

    public void Load()
    {
        foreach (var item in BackgroundLibrary.Load())
            Items.Add(item);

        var last = settings.LastBackground == BlurKey ? BackgroundItem.Blur
            : settings.LastBackground == ColorKey ? BackgroundItem.Color
            : Items.FirstOrDefault(i => i.IsImage &&
                string.Equals(i.FilePath, settings.LastBackground, StringComparison.OrdinalIgnoreCase));

        if (last is { IsNone: false })
            SelectedItem = last;
        else
            SelectWithoutApplying(BackgroundItem.None);
    }

    public void Reset()
    {
        SelectWithoutApplying(BackgroundItem.None);
        OnPropertyChanged(nameof(TeleportAvailability));
        OnPropertyChanged(nameof(IsColorSelected));
        OnPropertyChanged(nameof(IsMaskSelected));
    }

    /// <summary>
    /// Teleport needs the model and something to show where the person was: the chosen image, video or color, or
    /// else the empty room of the video source.
    /// </summary>
    internal static TeleportAvailability Availability(BackgroundItem selected, bool modelRunning, RoomState room) =>
        (selected.IsImage || selected.IsColor, room) switch
        {
            (false, RoomState.Missing) => TeleportAvailability.NeedsRoom,
            (false, RoomState.Stale) => TeleportAvailability.RoomChanged,
            _ => modelRunning ? TeleportAvailability.Ready : TeleportAvailability.LoadingModel,
        };

    /// <summary>
    /// Follows the empty room of the video source: with No background the model is loaded only while there is one.
    /// </summary>
    public async Task ApplyRoomAsync()
    {
        await _applyLock.WaitAsync();
        try
        {
            bool hasRoom = pipeline.Room is not null;
            if (SelectedItem is null or { IsNone: true } && pipeline.HasBackgroundCompositor != hasRoom)
                await UseNoBackgroundAsync();
        }
        catch (Exception ex)
        {
            pipeline.SetBackgroundCompositor(null);
            StatusChanged?.Invoke(Loc.T("Backgrounds.SetFailed", ex.Message));
        }
        finally
        {
            OnPropertyChanged(nameof(TeleportAvailability));
            _applyLock.Release();
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var path = await filePicker.PickFileAsync(Loc.T("Backgrounds.PickTitle"), BackgroundLibrary.DialogFilter);
        if (path is null) return;

        try
        {
            var item = BackgroundLibrary.Import(path);
            Items.Add(item);
            SelectedItem = item;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusChanged?.Invoke(Loc.T("Backgrounds.AddFailed", ex.Message));
        }
    }

    private async Task ApplyAsync(BackgroundItem item)
    {
        await _applyLock.WaitAsync();
        try
        {
            if (item.IsNone)
            {
                await UseNoBackgroundAsync();
                Save(null);
                StatusChanged?.Invoke(Loc.T("Backgrounds.Off"));
                return;
            }

            await EnsureCompositorAsync();

            if (item.IsBlur)
            {
                ComposeWithoutBackground(settings.BlurStrength);
                Save(BlurKey);
                StatusChanged?.Invoke(Loc.T("Backgrounds.BlurActive", _compositor!.Provider));
                return;
            }

            if (item.IsColor)
            {
                var color = KeyColor.Find(settings.KeyColor);
                _compositor!.BlurStrength = 0;
                _compositor.ProduceAlpha = true;
                _compositor.ReplaceBackground(new SolidColorBackground(color))?.Dispose();
                pipeline.SetBackgroundCompositor(_compositor);
                Save(ColorKey);
                StatusChanged?.Invoke(Loc.T("Backgrounds.ColorActive", color.Name, _compositor.Provider));
                return;
            }

            IBackgroundSource source = await Task.Run<IBackgroundSource>(() => item.IsVideo
                ? new VideoBackground(item.FilePath!)
                : new StaticBackground(item.FilePath!));

            _compositor!.BlurStrength = 0;
            _compositor.ProduceAlpha = false;
            _compositor.ReplaceBackground(source)?.Dispose();
            pipeline.SetBackgroundCompositor(_compositor);

            Save(item.FilePath);
            StatusChanged?.Invoke(Loc.T("Backgrounds.Active", item.Name, _compositor!.Provider));
        }
        catch (Exception ex)
        {
            if (_compositor is not null && pipeline.Room is not null)
                ComposeWithoutBackground(blurStrength: 0);
            else
                pipeline.SetBackgroundCompositor(null);
            SelectWithoutApplying(BackgroundItem.None);
            StatusChanged?.Invoke(Loc.T("Backgrounds.SetFailed", ex.Message));
        }
        finally
        {
            OnPropertyChanged(nameof(TeleportAvailability));
            _applyLock.Release();
        }
    }

    /// <summary>
    /// No background: the camera frame as it is, composed only while teleporting over the empty room, so the
    /// model is loaded only when there is one.
    /// </summary>
    private async Task UseNoBackgroundAsync()
    {
        if (pipeline.Room is null)
        {
            pipeline.SetBackgroundCompositor(null);
            _compositor?.ReplaceBackground(null)?.Dispose();
            return;
        }

        await EnsureCompositorAsync(announce: false);
        ComposeWithoutBackground(blurStrength: 0);
    }

    /// <summary>Composes without an image, video or color: blurred behind the person, or not at all when <paramref name="blurStrength"/> is 0.</summary>
    private void ComposeWithoutBackground(int blurStrength)
    {
        _compositor!.ProduceAlpha = false;
        _compositor.ReplaceBackground(null)?.Dispose();
        _compositor.BlurStrength = blurStrength;
        pipeline.Teleport.Reset();
        pipeline.SetBackgroundCompositor(_compositor);
    }

    public async Task ReloadModelAsync()
    {
        await _applyLock.WaitAsync();
        try
        {
            pipeline.SetBackgroundCompositor(null);
            _compositor?.Dispose();
            _compositor = null;
        }
        finally
        {
            _applyLock.Release();
        }

        OnPropertyChanged(nameof(TeleportAvailability));
        if (SelectedItem is { IsNone: false } item)
            await ApplyAsync(item);
        else
            await ApplyRoomAsync();
    }

    private void SelectWithoutApplying(BackgroundItem item)
    {
        _suppressApply = true;
        SelectedItem = item;
        _suppressApply = false;
    }

    private void Save(string? path)
    {
        settings.LastBackground = path;
        settings.Save();
    }

    public void Dispose()
    {
        pipeline.SetBackgroundCompositor(null);
        _compositor?.Dispose();
        _applyLock.Dispose();
    }

    private async Task EnsureCompositorAsync(bool announce = true)
    {
        if (_compositor is not null) return;

        if (announce)
            StatusChanged?.Invoke(Loc.T("Backgrounds.LoadingModel"));
        var matter = await Task.Run(() => new BackgroundMatter(AppPaths.MattingModel, settings.UseGpu));
        _compositor = new BackgroundCompositor(matter) { EdgeSmoothing = settings.EdgeSmoothing, MaskFill = settings.MaskFill };
        if (announce)
            StatusChanged?.Invoke(Loc.T("Backgrounds.ModelReady", _compositor.Provider));
    }
}