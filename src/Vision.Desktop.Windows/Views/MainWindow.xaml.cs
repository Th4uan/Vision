using System.ComponentModel;
using System.Windows;
using System.Windows.Markup;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Windows.Localization;
using Vision.Desktop.Core.ViewModels;
using Vision.Desktop.Windows.Services;
using Vision.Desktop.Windows.ViewModels;

namespace Vision.Desktop.Windows.Views;

public partial class MainWindow : Window
{
    private const double MaximizedInset = 4;

    private readonly WindowsMainViewModel _viewModel = new();
    private readonly TrayIcon _tray;
    private GlobalHotkey? _hotkey;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        RestorePlacement();

        _tray = new TrayIcon(() => _viewModel.TeleportCommand.CanExecute(null));
        _tray.ShowRequested += ShowFromTray;
        _tray.NotificationClicked += ShowFromTray;
        _tray.TeleportRequested += Teleport;
        _tray.ExitRequested += Close;
        _viewModel.Updates.NotificationRequested += _tray.ShowNotification;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        if (_viewModel.StartMinimized)
            WindowState = WindowState.Minimized;

        ApplyLanguage();
        Loc.LanguageChanged += ApplyLanguage;

        StateChanged += (_, _) => OnStateChanged();
        Loaded += (_, _) =>
        {
            _hotkey = new GlobalHotkey(this);
            _hotkey.Pressed += Teleport;
            UpdateHotkey();
            _viewModel.Start();
            if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray)
            {
                Hide();
                if (_viewModel.IsUpdatedBannerVisible)
                    _tray.ShowNotification(Loc.T("Update.NotifyTitle"), _viewModel.UpdatedText);
            }
        };
        Closing += (_, _) => SavePlacement();
        Closed += (_, _) =>
        {
            Loc.LanguageChanged -= ApplyLanguage;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _hotkey?.Dispose();
            _tray.Dispose();
            _viewModel.Dispose();
        };
    }

    private void RestorePlacement()
    {
        if (_viewModel.SavedWindow is not { } saved || saved.Width < MinWidth || saved.Height < MinHeight) return;

        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var window = new Rect(saved.Left, saved.Top, saved.Width, saved.Height);
        if (!screen.IntersectsWith(window)) return;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = saved.Left;
        Top = saved.Top;
        Width = saved.Width;
        Height = saved.Height;
        if (saved.Maximized && !_viewModel.StartMinimized)
            WindowState = WindowState.Maximized;
    }

    private void SavePlacement()
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (bounds.IsEmpty || bounds.Width <= 0) return;
        _viewModel.SaveWindow(new Core.Settings.WindowPlacement(
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized));
    }

    private void OnStateChanged()
    {
        UpdateMaximizedState();
        if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray)
            Hide();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    private void Teleport()
    {
        if (_viewModel.TeleportCommand.CanExecute(null))
            _viewModel.TeleportCommand.Execute(null);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.GlobalTeleportHotkey))
            UpdateHotkey();
    }

    private void UpdateHotkey()
    {
        if (_hotkey is null) return;
        if (!_hotkey.TrySetEnabled(_viewModel.GlobalTeleportHotkey))
            _viewModel.ReportHotkeyFailed();
    }

    private void ApplyLanguage()
    {
        Language = XmlLanguage.GetLanguage(Loc.Culture.IetfLanguageTag);
        UpdateMaximizedState();
    }

    private void UpdateMaximizedState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        var frame = SystemParameters.WindowResizeBorderThickness;

        RootBorder.Margin = maximized
            ? new Thickness(frame.Left + MaximizedInset, frame.Top + MaximizedInset, frame.Right + MaximizedInset, frame.Bottom + MaximizedInset)
            : new Thickness(0);
        RootBorder.BorderThickness = new Thickness(maximized ? 0 : 1);

        MaximizeButton.Content = maximized ? "" : "";
        MaximizeButton.ToolTip = Loc.T(maximized ? "Window.Restore" : "Window.Maximize");
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximize(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void OnClose(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);
}
