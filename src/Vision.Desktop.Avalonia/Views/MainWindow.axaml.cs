using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.Media;
using Avalonia.VisualTree;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Avalonia.Localization;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Avalonia.Platform;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Avalonia.Services;
using Vision.Desktop.Core.ViewModels;
using Vision.Desktop.Core.Settings;

namespace Vision.Desktop.Avalonia.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly IGlobalHotkey _hotkey = HostPlatform.CreateHotkey();
    private TrayIcon? _tray;
    private PixelPoint _normalPosition;
    private Size _normalSize;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel(HostPlatform.Create(
            new AvaloniaFilePickerService(this),
            () => PreviewImage.InvalidateVisual()));
        DataContext = _viewModel;
        RestorePlacement();

        if (_viewModel.StartMinimized)
            WindowState = WindowState.Minimized;

        CreateTrayIcon();
        _hotkey.Pressed += () => Dispatcher.UIThread.Post(Teleport);
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        Loc.LanguageChanged += UpdateMaximizedState;

        PropertyChanged += (_, e) =>
        {
            if (WindowState == WindowState.Normal && (e.Property == ClientSizeProperty || e.Property == BoundsProperty))
                _normalSize = ClientSize;
            if (e.Property == WindowStateProperty)
            {
                UpdateMaximizedState();
                if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray && _tray is not null)
                    Hide();
            }
        };
        PositionChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal)
                _normalPosition = Position;
        };
        Closing += (_, _) => SavePlacement();
        Opened += (_, _) =>
        {
            UpdateHotkey();
            _viewModel.Start();
        };
        Closed += (_, _) =>
        {
            Loc.LanguageChanged -= UpdateMaximizedState;
            Loc.LanguageChanged -= BuildTrayMenu;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _hotkey.Dispose();
            if (Application.Current is { } app)
                TrayIcon.SetIcons(app, new TrayIcons());
            _tray?.Dispose();
            _viewModel.Dispose();
        };
        KeyDown += OnKeyDown;
        UpdateMaximizedState();
    }

    private void RestorePlacement()
    {
        _normalSize = new Size(Width, Height);
        if (_viewModel.SavedWindow is not { } saved || saved.Width < MinWidth || saved.Height < MinHeight) return;

        var position = new PixelPoint((int)saved.Left, (int)saved.Top);
        try
        {
            if (Screens.All.Count > 0 && !Screens.All.Any(s => s.WorkingArea.Contains(position + new PixelPoint(40, 40))))
                return;
        }
        catch (Exception)
        {
        }

        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = position;
        _normalPosition = position;
        Width = saved.Width;
        Height = saved.Height;
        _normalSize = new Size(saved.Width, saved.Height);
        if (saved.Maximized && !_viewModel.StartMinimized)
            WindowState = WindowState.Maximized;
    }

    private void SavePlacement()
    {
        if (WindowState == WindowState.Normal)
        {
            _normalPosition = Position;
            _normalSize = ClientSize;
        }
        if (_normalSize.Width <= 0) return;

        _viewModel.SaveWindow(new WindowPlacement(
            _normalPosition.X, _normalPosition.Y, _normalSize.Width, _normalSize.Height,
            WindowState == WindowState.Maximized));
    }

    private void CreateTrayIcon()
    {
        if (Application.Current is not { } app) return;

        _tray = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Vision/Assets/appicon.png"))),
            ToolTipText = "Vision",
            IsVisible = true,
        };
        _tray.Clicked += (_, _) => ShowFromTray();
        BuildTrayMenu();
        Loc.LanguageChanged += BuildTrayMenu;
        TrayIcon.SetIcons(app, new TrayIcons { _tray });
    }

    private void BuildTrayMenu()
    {
        if (_tray is null) return;

        var show = new NativeMenuItem(Loc.T("Tray.Show"));
        show.Click += (_, _) => ShowFromTray();
        var teleport = new NativeMenuItem(Loc.T("Ui.TeleportButton"));
        teleport.Click += (_, _) => Teleport();
        var exit = new NativeMenuItem(Loc.T("Tray.Exit"));
        exit.Click += (_, _) => Close();

        _tray.Menu = new NativeMenu { Items = { show, teleport, new NativeMenuItemSeparator(), exit } };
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
        if (!_hotkey.TrySetEnabled(_viewModel.GlobalTeleportHotkey))
            _viewModel.ReportHotkeyFailed();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.T && _viewModel.TeleportCommand.CanExecute(null))
        {
            _viewModel.TeleportCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void UpdateMaximizedState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        if (Application.Current is { } app &&
            app.TryGetResource(maximized ? "IconRestore" : "IconMaximize", app.ActualThemeVariant, out var resource) &&
            resource is Geometry geometry)
        {
            MaximizeIcon.Data = geometry;
        }
        ToolTip.SetTip(MaximizeButton, Loc.T(maximized ? "Window.Restore" : "Window.Maximize"));
    }

    private void OnMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object? sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object? sender, RoutedEventArgs e) => Close();

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is Visual visual &&
            (visual.FindAncestorOfType<Button>() is not null || visual.FindAncestorOfType<ComboBox>() is not null))
            return;

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        BeginMoveDrag(e);
    }

    private void OnResizeGripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (sender is not Control { Tag: string tag }) return;
        if (Enum.TryParse<WindowEdge>(tag, out var edge))
        {
            BeginResizeDrag(edge, e);
            e.Handled = true;
        }
    }
}
