using System.ComponentModel;

using Vision.Mobile.Camera;
using Vision.Mobile.Localization;
using Vision.Mobile.Services;
using Vision.Mobile.ViewModels;
using Vision.Protocol.Session;

namespace Vision.Mobile.Views;

public partial class MainPage : ContentPage, ICameraHost, IPageServices
{
    private readonly MainViewModel _viewModel;
    private CameraPreview? _camera;
    private bool _useFrontCamera;
    private bool? _landscape;
    private int _sheetVersion;
    private bool _pastCloseThreshold;

    public MainPage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new MainViewModel(this, this);
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        DeviceDisplay.Current.MainDisplayInfoChanged += (_, _) => _camera?.UpdateRotation();
    }

    public async Task<bool> StartCameraAsync()
    {
        if (_camera is not null) return true;

        var status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted) return false;

        DeviceDisplay.Current.KeepScreenOn = true;

        _camera = new CameraPreview(_useFrontCamera);
        _camera.FrameReady += _viewModel.OnFrame;
        _camera.Focused += OnCameraFocused;
        _camera.ZoomChanged += OnCameraZoomChanged;
        _camera.SetZoom(_viewModel.Zoom);
        PreviewHost.Children.Clear();
        PreviewHost.Children.Add(_camera);
        return true;
    }

    public void StopCamera()
    {
        if (_camera is null) return;

        var camera = _camera;
        _camera = null;
        _useFrontCamera = camera.UseFrontCamera;
        camera.FrameReady -= _viewModel.OnFrame;
        camera.Focused -= OnCameraFocused;
        camera.ZoomChanged -= OnCameraZoomChanged;
        PreviewHost.Children.Remove(camera);
        camera.Handler?.DisconnectHandler();
        DeviceDisplay.Current.KeepScreenOn = false;
    }

    public void SwitchCamera() => _camera?.SwitchCamera();

    public void ApplyCameraSettings() => _camera?.ApplySettings();

    public void SetZoom(double zoom) => _camera?.SetZoom(zoom);

    private void OnCameraZoomChanged(double zoom) => MainThread.BeginInvokeOnMainThread(() => _viewModel.OnPinchZoom(zoom));

    public Task<string?> PromptPinAsync(string computerName) =>
        DisplayPromptAsync(
            Loc.T("Pin_Title", computerName), Loc.T("Pin_Message"), Loc.T("Pin_Accept"), Loc.T("Button_Cancel"),
            "000000", PairingSecrets.PinLength, Keyboard.Numeric);

    public async Task<string?> ScanQrAsync()
    {
        var page = new ScanPage();
        await Navigation.PushModalAsync(page);
        return await page.Result;
    }

    private void OnComputerTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is ComputerItem item)
            _viewModel.SelectComputerCommand.Execute(item);
    }

    private void OnForgetComputerClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is PairedComputerItem item)
            _viewModel.ForgetComputerCommand.Execute(item);
    }

    private void OnCameraFocused(double x, double y) => MainThread.BeginInvokeOnMainThread(async () =>
    {
        Haptics.Play(HapticKind.Tick);
        FocusRing.CancelAnimations();
        FocusRing.TranslationX = x * PreviewHost.Width - FocusRing.WidthRequest / 2;
        FocusRing.TranslationY = y * PreviewHost.Height - FocusRing.HeightRequest / 2;
        FocusRing.Scale = 1.3;
        FocusRing.Opacity = 1;
        await FocusRing.ScaleToAsync(1, 180, Easing.CubicOut);
        await Task.Delay(700);
        await FocusRing.FadeToAsync(0, 250);
    });

    protected override bool OnBackButtonPressed()
    {
        if (_viewModel.IsBlackScreen)
        {
            _viewModel.ToggleBlackScreenCommand.Execute(null);
            return true;
        }

        if (_viewModel.IsPickerOpen)
        {
            _viewModel.ClosePickerCommand.Execute(null);
            return true;
        }

        if (!_viewModel.IsSettingsOpen) return base.OnBackButtonPressed();

        _viewModel.CloseSettingsCommand.Execute(null);
        return true;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsSettingsOpen)) return;

        if (_viewModel.IsSettingsOpen)
            _ = ShowSettingsAsync();
        else
            _ = HideSettingsAsync();
    }

    private async Task ShowSettingsAsync()
    {
        ++_sheetVersion;
        SettingsOverlay.IsVisible = true;
        SettingsDim.Opacity = 0;
        SettingsSheet.TranslationX = IsSide ? Width : 0;
        SettingsSheet.TranslationY = IsSide ? 0 : Height;

        await Task.WhenAll(
            SettingsDim.FadeToAsync(1, 180),
            SettingsSheet.TranslateToAsync(0, 0, 260, Easing.CubicOut));
    }

    private async Task HideSettingsAsync()
    {
        var version = ++_sheetVersion;

        await Task.WhenAll(
            SettingsDim.FadeToAsync(0, 160),
            IsSide
                ? SettingsSheet.TranslateToAsync(SettingsSheet.Width, 0, 200, Easing.CubicIn)
                : SettingsSheet.TranslateToAsync(0, SettingsSheet.Height + SettingsSheet.Margin.Top, 200, Easing.CubicIn));

        if (version == _sheetVersion)
            SettingsOverlay.IsVisible = false;
    }

    private bool IsSide => _landscape == true;

    private double CloseThreshold => Math.Min(140, (IsSide ? SettingsSheet.Width : SettingsSheet.Height) * 0.25);

    private void OnSettingsOverlayTapped(object? sender, TappedEventArgs e)
    {
        if (e.GetPosition(SettingsOverlay) is { } point && !SettingsSheet.Frame.Contains(point))
            _viewModel.CloseSettingsCommand.Execute(null);
    }

    private void OnSettingsPan(object? sender, PanUpdatedEventArgs e)
    {
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                SettingsSheet.CancelAnimations();
                SettingsDim.CancelAnimations();
                _pastCloseThreshold = false;
                Haptics.Play(HapticKind.Click);
                break;

            case GestureStatus.Running:
                var offset = Math.Max(0, IsSide ? e.TotalX : e.TotalY);
                if (IsSide)
                    SettingsSheet.TranslationX = offset;
                else
                    SettingsSheet.TranslationY = offset;
                SettingsDim.Opacity = 1 - Math.Min(1, offset / Math.Max(1, IsSide ? SettingsSheet.Width : SettingsSheet.Height));

                bool past = offset > CloseThreshold;
                if (past != _pastCloseThreshold)
                {
                    _pastCloseThreshold = past;
                    Haptics.Play(HapticKind.Tick);
                }
                break;

            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                if ((IsSide ? SettingsSheet.TranslationX : SettingsSheet.TranslationY) > CloseThreshold)
                {
                    _viewModel.CloseSettingsCommand.Execute(null);
                }
                else
                {
                    _ = SettingsSheet.TranslateToAsync(0, 0, 180, Easing.CubicOut);
                    _ = SettingsDim.FadeToAsync(1, 180);
                }
                break;
        }
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0) return;

        bool landscape = width > height;
        if (landscape == _landscape) return;
        _landscape = landscape;

        if (landscape)
        {
            SettingsSheet.HorizontalOptions = LayoutOptions.End;
            SettingsSheet.VerticalOptions = LayoutOptions.Fill;
            SettingsSheet.WidthRequest = Math.Min(440, width * 0.55);
            SettingsSheet.Margin = new Thickness(0);
            SettingsSheet.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(28, 0, 28, 0) };
            SheetHandle.IsVisible = false;
            BottomControls.MaximumWidthRequest = 340;
            BottomControls.HorizontalOptions = LayoutOptions.End;
        }
        else
        {
            SettingsSheet.HorizontalOptions = LayoutOptions.Fill;
            SettingsSheet.VerticalOptions = LayoutOptions.End;
            SettingsSheet.WidthRequest = -1;
            SettingsSheet.Margin = new Thickness(0, 48, 0, 0);
            SettingsSheet.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(28, 28, 0, 0) };
            SheetHandle.IsVisible = true;
            BottomControls.MaximumWidthRequest = double.PositiveInfinity;
            BottomControls.HorizontalOptions = LayoutOptions.Fill;
        }
    }
}
