using Vision.Mobile.Camera;
using Vision.Mobile.Localization;
using Vision.Mobile.Services;
using Vision.Protocol.Session;

namespace Vision.Mobile.Views;

public partial class ScanPage : ContentPage
{
    private readonly TaskCompletionSource<string?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CameraPreview? _camera;
    private int _closed;

    public ScanPage() => InitializeComponent();

    public Task<string?> Result => _result.Task;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_camera is not null) return;

        var permission = await Permissions.RequestAsync<Permissions.Camera>();
        if (permission != PermissionStatus.Granted)
        {
            await CloseAsync(null);
            return;
        }

        _camera = new CameraPreview(scanMode: true);
        _camera.CodeDetected += OnCodeDetected;
        PreviewHost.Children.Add(_camera);
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync(null);
        return true;
    }

    private void OnCodeDetected(string text) => MainThread.BeginInvokeOnMainThread(async () =>
    {
        if (PairingInvite.TryParse(text) is null)
        {
            Hint.Text = Loc.T("Scan_Invalid");
            return;
        }

        Haptics.Play(HapticKind.Heavy);
        await CloseAsync(text);
    });

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        Haptics.Play();
        await CloseAsync(null);
    }

    private async Task CloseAsync(string? text)
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;

        if (_camera is { } camera)
        {
            _camera = null;
            camera.CodeDetected -= OnCodeDetected;
            PreviewHost.Children.Remove(camera);
            camera.Handler?.DisconnectHandler();
        }

        _result.TrySetResult(text);
        await Navigation.PopModalAsync();
    }
}
