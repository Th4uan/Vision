using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Security;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Gestures;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Networking;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;
using Vision.Protocol;
using Vision.Protocol.Session;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan StatsInterval = TimeSpan.FromSeconds(1);
    private const int VirtualCameraRetryTicks = 3;
    private static readonly string?[] LanguageCodes = [null, .. Loc.Languages.Select(l => l.Code)];

    private readonly IDesktopPlatform _platform;
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly PairingService _pairing;
    private readonly FrameReceiver _receiver;
    private TeleportEffect.State _remoteTeleportState;
    private readonly AdbBridge _usb;
    private DiscoveryResponder? _discovery;
    private readonly FramePipeline _pipeline = new();
    private readonly GestureTeleportService _gestures = new();
    private readonly SemaphoreSlim _switchLock = new(1, 1);
    private readonly Timer _statsTimer;
    private readonly byte[] _previewBuffer = new byte[OutputFormat.BufferSize];
    private readonly byte[] _blankFrame = new byte[OutputFormat.BufferSize];
    private readonly byte[] _transparentAlpha = new byte[OutputFormat.Width * OutputFormat.Height];
    private IFrameSender? _spout;

    private IVirtualCamera? _virtualCamera;
    private int _virtualCameraRetryTicks;
    private ICameraSource? _camera;
    private volatile VideoSourceItem _source = VideoSourceItem.Phone;
    private volatile CameraPixelFormat _cameraFormat;
    private Func<string> _phoneStatus = () => string.Empty;
    private volatile bool _phoneOverUsb;
    private Func<string> _virtualCameraText = () => string.Empty;
    private int _previewPending;
    private int _frameCount;
    private long _byteCount;
    private volatile bool _outputEnabled;
    private volatile bool _phoneConnected;
    private volatile bool _cameraRunning;
    private volatile bool _disposed;

    public MainViewModel(IDesktopPlatform platform)
    {
        _platform = platform;
        _pairing = new PairingService(_settings, platform.Secrets);
        _receiver = new FrameReceiver(platform.FramePorts, _pairing.Identity, _pairing);
        platform.ThemeChanged += () => _platform.Post(() => OnPropertyChanged(nameof(IsDarkTheme)));
        _usb = new AdbBridge(() => _receiver.Port);
        Phone = new PhoneViewModel(_pairing, () => _receiver.Port, _settings, _usb);
        _usb.Changed += () => _platform.Post(Phone.RefreshUsb);
        Phone.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PhoneViewModel.UsbEnabled) && !Phone.UsbEnabled && _phoneOverUsb)
                _receiver.DisconnectPhone();
        };
        _pairing.Changed += () => _platform.Post(Phone.Refresh);
        _statsTimer = new Timer(_ => _platform.Post(OnStatsTick));

        Status = Loc.T("App.Starting");
        Stats = string.Empty;
        VirtualCameraStatus = string.Empty;

        Sources = new SourcesViewModel(_settings, platform.FindCamerasAsync);
        Sources.StatusChanged += s => _platform.Post(() => Status = s);
        Sources.SourceChanged += item => _ = SwitchSourceAsync(item);

        Backgrounds = new BackgroundsViewModel(_pipeline, _settings, platform.FilePicker, platform.CreateColorBrush);
        Backgrounds.StatusChanged += s => _platform.Post(() => Status = s);
        Backgrounds.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BackgroundsViewModel.TeleportAvailability))
                OnTeleportAvailabilityChanged();
        };

        Room = new RoomViewModel(_pipeline, new RoomSnapshotStore());
        Room.StatusChanged += s => _platform.Post(() => Status = s);
        _pipeline.RoomStateChanged += () => _platform.Post(() => _ = Backgrounds.ApplyRoomAsync());

        TeleportStyles = new TeleportStylesViewModel(_pipeline.Teleport, _settings, platform.CreateColorBrush, platform.FilePicker, platform.Post);

        _gestures.IsEnabled = _settings.GestureTeleportEnabled;
        _gestures.TargetGesture = ParseGesture(_settings.TeleportGesture);
        _gestures.UseGpu = _settings.UseGpu;
        _gestures.LoadFailed += message => _platform.Post(() => Status = Loc.T("Gesture.LoadFailed", message));

        ApplyImageSettings();
        _pipeline.Cropper.TrackerFailed += message => _platform.Post(() => Status = Loc.T("Image.TrackerFailed", message));

        _pipeline.PreBackgroundFrame += frame => _gestures.Submit(frame, _pipeline.Teleport);
        _pipeline.FrameReady += OnFrameComposed;
        _pipeline.StageFailed += message => _platform.Post(() =>
        {
            Backgrounds.Reset();
            Status = message;
        });

        _receiver.FrameReceived += OnFrameReceived;
        _receiver.Connected += hello =>
        {
            _phoneConnected = true;
            _phoneOverUsb = hello.Mode == HandshakeMode.Usb;
            NotifySourceState();
            var name = hello.PhoneName;
            var key = hello.Mode == HandshakeMode.Usb ? "Phone.ConnectedUsb" : "Phone.Connected";
            SetPhoneStatus(() => Loc.T(key, name));
            _platform.Post(SendRemoteState);
        };
        _receiver.Paired += (hello, key) => _pairing.Remember(hello, key);
        _receiver.Disconnected += () =>
        {
            _phoneConnected = false;
            _platform.Post(() => Phone.UpdateStatus(null));
            NotifySourceState();
            if (_source.IsPhone)
                ClearOutput();
            SetPhoneStatus(() => Loc.T("Phone.Disconnected"));
        };
        _receiver.Rejected += reason => SetPhoneStatus(() => Loc.T("Phone.Rejected", DescribeRejection(reason)));
        _receiver.Failed += message => SetPhoneStatus(() => Loc.T("Phone.Error", message));
        _receiver.RemoteCommandReceived += command => _platform.Post(() => OnRemoteCommand(command));
        TeleportStyles.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(TeleportStylesViewModel.SelectedItem) or nameof(TeleportStylesViewModel.RandomMode))
                SendRemoteState();
        };
        _receiver.PhoneStatusReceived += status => _platform.Post(() =>
        {
            Phone.UpdateStatus(status);
            OnPropertyChanged(nameof(IsPhoneInfoVisible));
        });

        Loc.LanguageChanged += OnLanguageChanged;
        ActivePanel = _settings.LastPanel;
    }

    protected AppSettings Settings => _settings;

    public SourcesViewModel Sources { get; }

    public BackgroundsViewModel Backgrounds { get; }

    public RoomViewModel Room { get; }

    public TeleportStylesViewModel TeleportStyles { get; }

    public PhoneViewModel Phone { get; }

    public object Preview => _platform.Preview.Image;

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string Stats { get; set; }

    [ObservableProperty]
    public partial string VirtualCameraStatus { get; set; }

    [ObservableProperty]
    public partial bool IsVirtualCameraActive { get; set; }

    [ObservableProperty]
    public partial bool IsVirtualCameraInUse { get; set; }

    [ObservableProperty]
    public partial bool IsUpdatedBannerVisible { get; set; }

    public string UpdatedText => Loc.T("Update.Updated", VersionNumber);

    public string? ActivePanel
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;

            if (_settings.LastPanel != value)
            {
                _settings.LastPanel = value;
                _settings.Save();
            }
            OnPropertyChanged(nameof(IsPanelOpen));
            OnPropertyChanged(nameof(IsBackgroundsPanel));
            OnPropertyChanged(nameof(IsImagePanel));
            OnPropertyChanged(nameof(IsTeleportPanel));
            if (TeleportStyles is not null)
                TeleportStyles.PreviewsVisible = IsTeleportPanel;
            OnPropertyChanged(nameof(IsHelpPanel));
            OnPropertyChanged(nameof(IsSettingsPanel));
            OnPropertyChanged(nameof(IsPhonePanel));
        }
    }

    public bool IsPanelOpen => ActivePanel is not null;
    public bool IsBackgroundsPanel => ActivePanel == "Backgrounds";
    public bool IsImagePanel => ActivePanel == "Image";
    public bool IsTeleportPanel => ActivePanel == "Teleport";
    public bool IsHelpPanel => ActivePanel == "Help";
    public bool IsSettingsPanel => ActivePanel == "Settings";
    public bool IsPhonePanel => ActivePanel == "Phone";

    public bool IsSourceConnected => _source.IsPhone ? _phoneConnected : _cameraRunning;

    public bool IsPhoneInfoVisible => _source.IsPhone && _phoneConnected && Phone.HasInfo;

    public string TeleportHint => Loc.T(Backgrounds.TeleportAvailability switch
    {
        TeleportAvailability.Ready => "Teleport.HintReady",
        TeleportAvailability.LoadingModel => "Backgrounds.LoadingModel",
        TeleportAvailability.NeedsRoom => "Teleport.HintNeedsBackground",
        _ => "Teleport.HintRecapture",
    });

    public string VersionNumber { get; } = Assembly.GetEntryAssembly()?
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? string.Empty;

    public string AppVersion => "Vision " + VersionNumber;

    public bool MirrorCameras
    {
        get => _settings.MirrorCameras;
        set
        {
            if (_settings.MirrorCameras == value) return;
            _settings.MirrorCameras = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool MirrorPhone
    {
        get => _settings.MirrorPhone;
        set
        {
            if (_settings.MirrorPhone == value) return;
            _settings.MirrorPhone = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool StartWithSystem
    {
        get => _platform.IsStartupEnabled;
        set
        {
            try
            {
                _platform.SetStartupEnabled(value);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
            {
                Status = Loc.T("Startup.Failed", ex.Message);
            }
            OnPropertyChanged();
        }
    }

    public bool StartMinimized
    {
        get => _settings.StartMinimized;
        set
        {
            if (_settings.StartMinimized == value) return;
            _settings.StartMinimized = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool MinimizeToTray
    {
        get => _settings.MinimizeToTray;
        set
        {
            if (_settings.MinimizeToTray == value) return;
            _settings.MinimizeToTray = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool GlobalTeleportHotkey
    {
        get => _settings.GlobalTeleportHotkey;
        set
        {
            if (_settings.GlobalTeleportHotkey == value) return;
            _settings.GlobalTeleportHotkey = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public string GlobalTeleportHotkeyLabel => Loc.T("Settings.GlobalTeleport", _platform.TeleportHotkeyText);

    public string TeleportHotkeyText => _platform.TeleportHotkeyText;

    public string GlobalTeleportHelp => Loc.T("Help.GlobalTeleport", _platform.TeleportHotkeyText);

    public void ReportHotkeyFailed() => Status = Loc.T("Hotkey.Failed", _platform.TeleportHotkeyText);

    public bool SupportsSpout => _platform.SupportsSpout;

    public bool SpoutEnabled
    {
        get => _settings.SpoutEnabled && _platform.SupportsSpout;
        set
        {
            if (_settings.SpoutEnabled == value) return;
            _settings.SpoutEnabled = value;
            _settings.Save();
            if (value)
                StartSpout();
            else
                StopSpout();
            OnPropertyChanged();
        }
    }

    public bool RememberSession
    {
        get => _settings.RememberSession;
        set
        {
            if (_settings.RememberSession == value) return;
            _settings.RememberSession = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool AutoAdjust
    {
        get => _settings.AutoAdjust;
        set => UpdateImageSetting(_settings.AutoAdjust, value, v => _settings.AutoAdjust = v);
    }

    public int Brightness
    {
        get => _settings.Brightness;
        set => UpdateImageSetting(_settings.Brightness, Math.Clamp(value, -100, 100), v => _settings.Brightness = v);
    }

    public int Contrast
    {
        get => _settings.Contrast;
        set => UpdateImageSetting(_settings.Contrast, Math.Clamp(value, -100, 100), v => _settings.Contrast = v);
    }

    public int WhiteBalance
    {
        get => _settings.WhiteBalance;
        set => UpdateImageSetting(_settings.WhiteBalance, Math.Clamp(value, -100, 100), v => _settings.WhiteBalance = v);
    }

    public bool AutoFrame
    {
        get => _settings.AutoFrame;
        set
        {
            UpdateImageSetting(_settings.AutoFrame, value, v => _settings.AutoFrame = v);
            OnPropertyChanged(nameof(IsManualFraming));
        }
    }

    public bool IsManualFraming => !_settings.AutoFrame;

    public int Zoom
    {
        get => _settings.Zoom;
        set => UpdateImageSetting(_settings.Zoom, Math.Clamp(value, 100, 300), v => _settings.Zoom = v);
    }

    public int PanX
    {
        get => _settings.PanX;
        set => UpdateImageSetting(_settings.PanX, Math.Clamp(value, -100, 100), v => _settings.PanX = v);
    }

    public int PanY
    {
        get => _settings.PanY;
        set => UpdateImageSetting(_settings.PanY, Math.Clamp(value, -100, 100), v => _settings.PanY = v);
    }

    public IReadOnlyList<LocalizedText> GestureOptions { get; } =
    [
        new(() => Loc.T("Gesture.Peace")),
        new(() => Loc.T("Gesture.OpenPalm")),
        new(() => Loc.T("Gesture.ThumbsUp")),
    ];

    public bool GestureTeleportEnabled
    {
        get => _settings.GestureTeleportEnabled;
        set
        {
            if (_settings.GestureTeleportEnabled == value) return;
            _settings.GestureTeleportEnabled = value;
            _settings.Save();
            _gestures.IsEnabled = value;
            if (value)
                _ = _gestures.EnsureLoadedAsync();
            else
                _gestures.ResetTracking();
            OnPropertyChanged();
        }
    }

    public int GestureOptionIndex
    {
        get => (int)ParseGesture(_settings.TeleportGesture);
        set
        {
            if (value < 0 || value >= GestureOptions.Count || _settings.TeleportGesture == value) return;
            _settings.TeleportGesture = value;
            _settings.Save();
            _gestures.TargetGesture = ParseGesture(value);
            _gestures.ResetTracking();
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<LocalizedText> MattingDevices { get; } =
    [
        new(() => Loc.T("Matting.Gpu")),
        new(() => Loc.T("Matting.Cpu")),
    ];

    public int MattingDeviceIndex
    {
        get => _settings.UseGpu ? 0 : 1;
        set
        {
            if (value < 0) return;
            bool useGpu = value == 0;
            if (_settings.UseGpu == useGpu) return;
            _settings.UseGpu = useGpu;
            _settings.Save();
            OnPropertyChanged();
            _gestures.UseGpu = useGpu;
            _pipeline.Cropper.UseGpu = useGpu;
            _pipeline.Cropper.ReloadModel();
            _ = Backgrounds.ReloadModelAsync();
            _ = _gestures.ReloadModelAsync();
        }
    }

    public bool IsDarkTheme => _platform.IsDarkTheme;

    [RelayCommand]
    private void ToggleTheme()
    {
        _settings.Theme = (int)(_platform.IsDarkTheme ? AppTheme.Light : AppTheme.Dark);
        _settings.Save();
        _platform.ApplyTheme((AppTheme)_settings.Theme);
        OnPropertyChanged(nameof(IsDarkTheme));
    }

    public WindowPlacement? SavedWindow => _settings.Window;

    public void SaveWindow(WindowPlacement placement)
    {
        _settings.Window = placement;
        _settings.Save();
    }

    public IReadOnlyList<LocalizedText> Languages { get; } =
    [
        new(() => Loc.T("Language.Auto")),
        .. Loc.Languages.Select(l => new LocalizedText(() => l.NativeName)),
    ];

    public int LanguageIndex
    {
        get => Math.Max(0, Array.IndexOf(LanguageCodes, _settings.Language));
        set
        {
            if (value < 0 || value >= LanguageCodes.Length || LanguageCodes[value] == _settings.Language) return;
            _settings.Language = LanguageCodes[value];
            _settings.Save();
            OnPropertyChanged();
            Loc.SetLanguage(_settings.Language);
        }
    }

    public virtual void Start()
    {
        if (!_settings.RememberSession)
        {
            _settings.LastBackground = null;
            _settings.LastSource = null;
        }

        CheckUpdated();
        StartVirtualCamera();
        if (SpoutEnabled)
            StartSpout();
        StartPhoneServer();
        _statsTimer.Change(StatsInterval, StatsInterval);
        Backgrounds.Load();
        TeleportStyles.Load();
        TeleportStyles.PreviewsVisible = IsTeleportPanel;
        _ = Sources.LoadAsync();
    }

    private void StartPhoneServer()
    {
        try
        {
            _receiver.Start();
            var port = _receiver.Port;
            _phoneStatus = () => Loc.T("Phone.WaitingPort", port);
            if (_source.IsPhone)
                Status = _phoneStatus();
            _discovery = new DiscoveryResponder(() =>
                new DiscoveryReply(_pairing.Identity.PcId, _pairing.Identity.PcName, _receiver.Port, _pairing.IsOpen));
            _discovery.Start();
            _usb.Start(_settings.UsbEnabled);
        }
        catch (SocketException ex)
        {
            _phoneStatus = () => Loc.T("Phone.Error", ex.Message);
            Status = _phoneStatus();
        }
    }

    private void SetPhoneStatus(Func<string> text) => _platform.Post(() =>
    {
        _phoneStatus = text;
        if (_source.IsPhone)
            Status = text();
    });

    private static string DescribeRejection(string reason) => reason switch
    {
        HandshakeException.UnknownPhone => Loc.T("Reject.UnknownPhone"),
        HandshakeException.PairingClosed => Loc.T("Reject.PairingClosed"),
        HandshakeException.WrongSecret => Loc.T("Reject.WrongSecret"),
        HandshakeException.NotLocal => Loc.T("Reject.NotLocal"),
        HandshakeException.UsbDisabled => Loc.T("Reject.UsbDisabled"),
        HandshakeException.Version => Loc.T("Reject.Version"),
        _ => Loc.T("Reject.Other"),
    };

    [RelayCommand]
    private void RotateRight() => _pipeline.RotateClockwise();

    [RelayCommand]
    private void RotateLeft() => _pipeline.RotateCounterClockwise();

    [RelayCommand]
    private void Mirror() => _pipeline.ToggleMirror();

    [RelayCommand]
    private void ResetImage()
    {
        _pipeline.ResetRotation();
        _pipeline.SetMirror(DefaultMirror(_source));
    }

    [RelayCommand]
    private void ResetAdjustments()
    {
        _settings.AutoAdjust = false;
        _settings.Brightness = 0;
        _settings.Contrast = 0;
        _settings.WhiteBalance = 0;
        _settings.Save();
        ApplyImageSettings();
        OnPropertyChanged(nameof(AutoAdjust));
        OnPropertyChanged(nameof(Brightness));
        OnPropertyChanged(nameof(Contrast));
        OnPropertyChanged(nameof(WhiteBalance));
    }

    [RelayCommand]
    private void ResetFraming()
    {
        _settings.AutoFrame = false;
        _settings.Zoom = 100;
        _settings.PanX = 0;
        _settings.PanY = 0;
        _settings.Save();
        ApplyImageSettings();
        OnPropertyChanged(nameof(AutoFrame));
        OnPropertyChanged(nameof(IsManualFraming));
        OnPropertyChanged(nameof(Zoom));
        OnPropertyChanged(nameof(PanX));
        OnPropertyChanged(nameof(PanY));
    }

    [RelayCommand]
    private void TogglePanel(string panel) => ActivePanel = ActivePanel == panel ? null : panel;

    [RelayCommand]
    private void OpenRepository() => OpenUrl("https://github.com/adamosmanski/Vision");

    [RelayCommand]
    private void OpenReleaseNotes()
    {
        IsUpdatedBannerVisible = false;
        OpenUrl($"https://github.com/adamosmanski/Vision/releases/tag/v{VersionNumber}");
    }

    [RelayCommand]
    private void DismissUpdated() => IsUpdatedBannerVisible = false;

    [RelayCommand]
    private void OpenSupport() => OpenUrl("https://buycoffee.to/laos144");

    [RelayCommand(CanExecute = nameof(CanTeleport))]
    private void Teleport() => _pipeline.Teleport.Toggle();

    private bool CanTeleport() => Backgrounds.TeleportAvailability == TeleportAvailability.Ready;

    private void CheckUpdated()
    {
        if (!Version.TryParse(VersionNumber.Split('-')[0], out var current)) return;
        if (_settings.LastRunVersion == VersionNumber) return;

        bool updated = _settings.LastRunVersion is null
            ? File.Exists(AppPaths.SettingsFile)
            : Version.TryParse(_settings.LastRunVersion.Split('-')[0], out var previous) && previous < current;
        _settings.LastRunVersion = VersionNumber;
        _settings.Save();
        IsUpdatedBannerVisible = updated;
    }

    private static void OpenUrl(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private static TeleportGesture ParseGesture(int value) =>
        Enum.IsDefined(typeof(TeleportGesture), value) ? (TeleportGesture)value : TeleportGesture.Peace;

    private void UpdateImageSetting<T>(T current, T value, Action<T> store, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value)) return;
        store(value);
        _settings.Save();
        ApplyImageSettings();
        OnPropertyChanged(name);
    }

    private void ApplyImageSettings()
    {
        var adjuster = _pipeline.Adjuster;
        adjuster.Auto = _settings.AutoAdjust;
        adjuster.Brightness = _settings.Brightness;
        adjuster.Contrast = _settings.Contrast;
        adjuster.WhiteBalance = _settings.WhiteBalance;

        var cropper = _pipeline.Cropper;
        cropper.UseGpu = _settings.UseGpu;
        cropper.AutoFrame = _settings.AutoFrame;
        cropper.Zoom = _settings.Zoom;
        cropper.PanX = _settings.PanX;
        cropper.PanY = _settings.PanY;
    }

    private bool DefaultMirror(VideoSourceItem source) => source.IsPhone ? _settings.MirrorPhone : _settings.MirrorCameras;

    private void OnRemoteCommand(RemoteCommand command)
    {
        switch (command.Action)
        {
            case RemoteActions.Teleport when TeleportCommand.CanExecute(null):
                TeleportCommand.Execute(null);
                break;
            case RemoteActions.Select when !TeleportStyles.RandomMode
                                           && TeleportStyles.Items.FirstOrDefault(i => i.Id == command.Effect) is { } item:
                TeleportStyles.SelectedItem = item;
                break;
            case RemoteActions.Random:
                TeleportStyles.RandomMode = true;
                break;
            case RemoteActions.Fixed:
                TeleportStyles.RandomMode = false;
                break;
        }
        SendRemoteState();
    }

    private void SendRemoteState()
    {
        if (!_phoneConnected || _disposed) return;
        var state = _pipeline.Teleport.Current;
        _remoteTeleportState = state;
        _receiver.SendRemoteState(new RemoteState(
            [.. TeleportStyles.Items.Select(i => new RemoteEffect(i.Id, i.Name))],
            _settings.TeleportStyle,
            TeleportStyles.RandomMode,
            CanTeleport(),
            state is TeleportEffect.State.Vanishing or TeleportEffect.State.Appearing,
            state == TeleportEffect.State.Gone));
    }

    private void OnTeleportAvailabilityChanged()
    {
        SendRemoteState();
        TeleportCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(TeleportHint));

        bool canTeleport = CanTeleport();
        _gestures.CanTrigger = canTeleport;
        if (canTeleport)
            _ = _gestures.EnsureLoadedAsync();
        else
            _gestures.ResetTracking();
    }

    private void OnLanguageChanged()
    {
        VirtualCameraStatus = _virtualCameraText();
        OnPropertyChanged(nameof(TeleportHint));
        Room.RefreshLanguage();
        OnPropertyChanged(nameof(GlobalTeleportHotkeyLabel));
        OnPropertyChanged(nameof(GlobalTeleportHelp));
        OnPropertyChanged(nameof(UpdatedText));

        Phone.OnLanguageChanged();
        SendRemoteState();

        if (_source.IsPhone)
            Status = PhoneStatusText();
        else if (_camera is not null)
            Status = Loc.T("Camera.Active", _source.Name);
    }

    private void StartSpout()
    {
        if (!_platform.SupportsSpout || _spout is not null) return;
        try
        {
            _spout = _platform.CreateSpoutSender();
            Status = Loc.T("Spout.Active");
        }
        catch (Exception ex)
        {
            _spout = null;
            Status = Loc.T("Spout.Failed", ex.Message);
        }
    }

    private void StopSpout() => Interlocked.Exchange(ref _spout, null)?.Dispose();

    private void SendSpout(byte[] frame, byte[]? alpha)
    {
        var sender = _spout;
        if (sender is null) return;
        try
        {
            sender.Send(frame, alpha);
        }
        catch (Exception ex)
        {
            if (Interlocked.CompareExchange(ref _spout, null, sender) == sender)
            {
                sender.Dispose();
                _platform.Post(() => Status = Loc.T("Spout.Failed", ex.Message));
            }
        }
    }

    private void StartVirtualCamera()
    {
        try
        {
            _virtualCamera = _platform.CreateVirtualCamera();
            _virtualCameraText = () => Loc.T(IsVirtualCameraInUse ? "VirtualCam.InUse" : "VirtualCam.Active");
            IsVirtualCameraActive = true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _virtualCameraText = () => _platform.DescribeVirtualCameraError(ex);
        }
        VirtualCameraStatus = _virtualCameraText();
    }

    private void SendVirtualCamera(byte[] frame)
    {
        var camera = _virtualCamera;
        if (camera is null) return;

        try
        {
            camera.Send(frame);
        }
        catch (VirtualCameraException ex)
        {
            if (Interlocked.CompareExchange(ref _virtualCamera, null, camera) == camera)
            {
                camera.Dispose();
                _virtualCameraText = () => Loc.T("VirtualCam.Error", ex.Message);
            }

            _platform.Post(() =>
            {
                IsVirtualCameraActive = false;
                IsVirtualCameraInUse = false;
                VirtualCameraStatus = _virtualCameraText();
            });
        }
    }

    private void UpdateVirtualCameraUsage()
    {
        if (_virtualCamera is null)
        {
            if (_platform.RetryVirtualCamera && ++_virtualCameraRetryTicks % VirtualCameraRetryTicks == 0)
                StartVirtualCamera();
            return;
        }

        if (_virtualCamera is not { } camera) return;

        bool inUse = camera.IsInUse;
        if (inUse == IsVirtualCameraInUse) return;

        IsVirtualCameraInUse = inUse;
        VirtualCameraStatus = _virtualCameraText();
    }

    private async Task SwitchSourceAsync(VideoSourceItem item)
    {
        await _switchLock.WaitAsync();
        try
        {
            _source = item;
            await StopCameraAsync();
            NotifySourceState();
            ClearOutput();
            _pipeline.ResetRotation();
            _pipeline.SetMirror(DefaultMirror(item));
            Room.Load(item.Id);

            if (item.IsPhone)
            {
                Status = PhoneStatusText();
                return;
            }

            Status = Loc.T("Camera.Starting", item.Name);
            var camera = _platform.CreateCamera();
            _cameraFormat = camera.PixelFormat;
            camera.FrameArrived += OnCameraFrame;
            camera.Failed += message =>
            {
                _cameraRunning = false;
                NotifySourceState();
                ClearOutput();
                _platform.Post(() => Status = Loc.T("Camera.Stopped", message));
            };

            try
            {
                await camera.StartAsync(item.Id);
                _camera = camera;
                _cameraRunning = true;
                NotifySourceState();
                Status = Loc.T("Camera.Active", item.Name);
            }
            catch (Exception ex)
            {
                camera.FrameArrived -= OnCameraFrame;
                await camera.DisposeAsync();
                Status = Loc.T("Camera.StartFailed", ex.Message);
            }
        }
        finally
        {
            _switchLock.Release();
        }
    }

    private async Task StopCameraAsync()
    {
        if (_camera is null) return;

        _cameraRunning = false;
        _camera.FrameArrived -= OnCameraFrame;
        await _camera.DisposeAsync();
        _camera = null;
    }

    private void OnCameraFrame(byte[] pixels, int width, int height)
    {
        _outputEnabled = true;
        Interlocked.Increment(ref _frameCount);

        if (_cameraFormat == CameraPixelFormat.Bgra32)
            _pipeline.SubmitRaw(pixels, width, height);
        else
            _pipeline.SubmitBgr(pixels, width, height);
    }

    private void OnFrameReceived(byte[] jpeg, int deviceRotation)
    {
        if (!_source.IsPhone) return;

        _outputEnabled = true;
        Interlocked.Increment(ref _frameCount);
        Interlocked.Add(ref _byteCount, jpeg.Length);
        _pipeline.Submit(jpeg, deviceRotation);
    }

    private void OnFrameComposed(byte[] frame)
    {
        if (_phoneConnected && _pipeline.Teleport.Current is var teleportState && teleportState != _remoteTeleportState)
        {
            _remoteTeleportState = teleportState;
            _platform.Post(SendRemoteState);
        }

        if (!_outputEnabled) return;

        SendVirtualCamera(frame);
        var alpha = _pipeline.CurrentAlpha;
        SendSpout(alpha is null ? frame : _pipeline.CurrentAlphaColor ?? frame, alpha);

        if (Interlocked.Exchange(ref _previewPending, 1) == 1) return;

        Buffer.BlockCopy(frame, 0, _previewBuffer, 0, OutputFormat.BufferSize);
        _platform.Post(() =>
        {
            if (_outputEnabled && !_disposed)
                _platform.Preview.Write(_previewBuffer);
            Interlocked.Exchange(ref _previewPending, 0);
        });
    }

    private string PhoneStatusText() => _phoneStatus() is { Length: > 0 } text ? text : Loc.T("Phone.Waiting");

    private void NotifySourceState() => _platform.Post(() =>
    {
        OnPropertyChanged(nameof(IsSourceConnected));
        OnPropertyChanged(nameof(IsPhoneInfoVisible));
    });

    private void ClearOutput()
    {
        _outputEnabled = false;
        SendVirtualCamera(_blankFrame);
        SendSpout(_blankFrame, Backgrounds.IsColorSelected ? _transparentAlpha : null);
        _platform.Post(() =>
        {
            if (!_disposed)
                _platform.Preview.Write(_blankFrame);
        });
    }

    private void OnStatsTick()
    {
        if (_disposed) return;

        UpdateStats();
        UpdateVirtualCameraUsage();
        Phone.Tick();
    }

    private void UpdateStats()
    {
        var frames = Interlocked.Exchange(ref _frameCount, 0);
        var bytes = Interlocked.Exchange(ref _byteCount, 0);
        var bandwidth = _source.IsPhone ? $" · {bytes * 8 / 1_000_000.0:F1} Mb/s" : string.Empty;
        Stats = Loc.T("Stats.Format", frames, bandwidth, _pipeline.ProcessingMs, _pipeline.MattingMs);
    }

    public virtual void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _outputEnabled = false;

        _statsTimer.Dispose();
        Loc.LanguageChanged -= OnLanguageChanged;
        if (_camera is { } camera)
        {
            camera.FrameArrived -= OnCameraFrame;
            Task.Run(() => camera.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2));
        }
        _receiver.Dispose();
        _usb.Dispose();
        _discovery?.Dispose();
        _virtualCamera?.Dispose();
        StopSpout();
        _gestures.Dispose();
        Backgrounds.Dispose();
        _pipeline.Dispose();
        TeleportStyles.Dispose();
        _platform.Preview.Dispose();
        GC.SuppressFinalize(this);
    }
}
