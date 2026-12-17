using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.Media;
using Avalonia.VisualTree;

using Vision.Desktop.Avalonia.Localization;
using Vision.Desktop.Avalonia.Services;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.ViewModels;

namespace Vision.Desktop.Avalonia.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly IGlobalHotkey _hotkey;
    private TrayIcon? _tray;

    public MainWindow(DesktopHost host)
    {
        InitializeComponent();

        VirtualCamPickHelp.Bind(TextBlock.TextProperty, TExtension.CreateBinding(host.Help.VirtualCamPick));
        LocalCameraPrivacyHelp.Bind(TextBlock.TextProperty, TExtension.CreateBinding(host.Help.LocalCameraPrivacy));
        PhonePortsHelp.Bind(TextBlock.TextProperty, new MultiBinding
        {
            Bindings = { TExtension.CreateBinding(host.Help.PhonePorts), new Binding(nameof(MainViewModel.FramesPort)) },
            Converter = LocalizedFormatConverter.Instance,
        });

        _hotkey = host.CreateGlobalHotkey();
        _viewModel = new MainViewModel(host.CreatePlatform(
            new AvaloniaFilePickerService(this),
            () => PreviewImage.InvalidateVisual()));
        DataContext = _viewModel;

        if (_viewModel.StartMinimized)
            WindowState = WindowState.Minimized;

        CreateTrayIcon();
        _hotkey.Pressed += () => Dispatcher.UIThread.Post(Teleport);
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        Loc.LanguageChanged += UpdateMaximizedState;

        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty)
            {
                UpdateMaximizedState();
                if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray && _tray is not null)
                    Hide();
            }
        };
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

    private void CreateTrayIcon()
    {
        if (Application.Current is not { } app) return;

        _tray = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Vision.Desktop.Avalonia/Assets/appicon.png"))),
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

    /// <summary>Shows the window again after minimize-to-tray hid it, restores it and brings it to the front.</summary>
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
