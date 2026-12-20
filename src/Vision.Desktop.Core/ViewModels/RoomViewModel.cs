using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using OpenCvSharp;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.ViewModels;

/// <summary>
/// The empty room of each video source: teleport shows it where the person was when no background image, video or
/// color is chosen.
/// </summary>
public sealed partial class RoomViewModel(FramePipeline pipeline, RoomSnapshotStore store) : ObservableObject
{
    private const int CountdownSeconds = 3;
    private static readonly TimeSpan FrameTimeout = TimeSpan.FromSeconds(2);

    private string? _sourceId;
    private CancellationTokenSource? _capture;
    private int _secondsLeft;

    public event Action<string>? StatusChanged;

    /// <summary>The capture button's text: what it does, or the seconds left to leave the frame.</summary>
    public string CaptureLabel => _secondsLeft > 0 ? Loc.T("Room.Countdown", _secondsLeft) : Loc.T("Room.Capture");

    /// <summary>Switches to the empty room stored for <paramref name="sourceId"/>, cancelling a capture in progress.</summary>
    public void Load(string sourceId)
    {
        _capture?.Cancel();
        _sourceId = sourceId;
        pipeline.SetRoom(store.Load(sourceId));
        CaptureCommand.NotifyCanExecuteChanged();
    }

    public void RefreshLanguage() => OnPropertyChanged(nameof(CaptureLabel));

    /// <summary>
    /// Counts down so the person can leave the frame, then keeps the next frame as the empty room of the video
    /// source, replacing the one captured before.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCapture))]
    private async Task CaptureAsync()
    {
        string sourceId = _sourceId!;
        using var capture = new CancellationTokenSource();
        _capture = capture;
        try
        {
            for (_secondsLeft = CountdownSeconds; _secondsLeft > 0; _secondsLeft--)
            {
                ShowSecondsLeft();
                await Task.Delay(TimeSpan.FromSeconds(1), capture.Token);
            }

            OnPropertyChanged(nameof(CaptureLabel));
            var room = await pipeline.CaptureRoomAsync().WaitAsync(FrameTimeout, capture.Token);
            capture.Token.ThrowIfCancellationRequested();

            pipeline.SetRoom(room);
            await Task.Run(() => store.Save(sourceId, room));
            StatusChanged?.Invoke(Loc.T("Room.Captured"));
        }
        catch (OperationCanceledException)
        {
        }
        catch (TimeoutException)
        {
            StatusChanged?.Invoke(Loc.T("Room.NoPicture"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            StatusChanged?.Invoke(Loc.T("Room.SaveFailed", ex.Message));
        }
        finally
        {
            _capture = null;
            _secondsLeft = 0;
            OnPropertyChanged(nameof(CaptureLabel));
        }
    }

    private bool CanCapture() => _sourceId is not null;

    private void ShowSecondsLeft()
    {
        OnPropertyChanged(nameof(CaptureLabel));
        StatusChanged?.Invoke(CaptureLabel);
    }
}
