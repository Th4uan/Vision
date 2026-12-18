using System.Collections.ObjectModel;
using System.Net.Sockets;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Mobile.Camera;
using Vision.Mobile.Localization;
using Vision.Mobile.Networking;
using Vision.Mobile.Services;
using Vision.Protocol;
using Vision.Protocol.Session;

namespace Vision.Mobile.ViewModels;

public interface IPageServices
{
    Task<string?> PromptPinAsync(string computerName);

    Task<string?> ScanQrAsync();
}

public sealed record ComputerItem(DiscoveredHost Host, string Detail)
{
    public string Name => Host.Name;

    public string Address => Host.Address;
}

public sealed record PairedComputerItem(string Id, string Name);

public sealed record RemoteEffectItem(string Id, string Name)
{
    public override string ToString() => Name;
}

public sealed record FrameRateOption(int Fps)
{
    public string Label => Fps.ToString();
}

public sealed partial class MainViewModel : ObservableObject
{
    public const string LanguageKey = "language";
    private const string ResolutionKey = "resolution";
    private const string QualityKey = "jpeg_quality";
    private const string FrameRateKey = "frame_rate";
    private const string AutoConnectKey = "auto_connect";
    private const double HotTemperature = 42.0;
    private const int LowBattery = 15;

    private static readonly TimeSpan DiscoveryTime = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan UsbTimeout = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan DirectTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan StatusInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReconnectWindow = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan UsbProbeInterval = TimeSpan.FromSeconds(3);

    private sealed record Target(bool Usb, string PcId);

    private readonly ICameraHost _camera;
    private readonly IPageServices _page;
    private readonly string?[] _languageCodes = [null, .. Loc.Languages.Select(l => l.Code)];
    private Func<string> _status = () => Loc.T("Status_NotConnected");
    private PhoneConnection? _connection;
    private CancellationTokenSource? _operation;
    private Timer? _statusTimer;
    private readonly Timer _usbProbe;
    private bool _probing;
    private bool _usbProbePaused;
    private Target? _target;
    private int _frames;
    private bool _ready;
    private bool _applyingRemote;
    private bool _warningDismissed;
    private bool _pinching;
    private UpdateInfo? _update;
    private string? _downloadedUpdate;
    private CancellationTokenSource? _download;

    public MainViewModel(ICameraHost camera, IPageServices page)
    {
        _camera = camera;
        _page = page;
        Status = _status();
        Stats = string.Empty;

        var height = Preferences.Default.Get(ResolutionKey, 720);
        SelectedResolution = Resolutions.FirstOrDefault(r => r.Height == height) ?? Resolutions[1];
        JpegQuality = Preferences.Default.Get(QualityKey, CameraSettings.JpegQuality);
        var fps = Preferences.Default.Get(FrameRateKey, 30);
        SelectedFrameRate = FrameRates.FirstOrDefault(f => f.Fps == fps) ?? FrameRates[0];
        AutoConnect = Preferences.Default.Get(AutoConnectKey, true);
        SelectedTheme = Themes[Math.Clamp(Preferences.Default.Get(ThemeService.PreferenceKey, 0), 0, Themes.Count - 1)];

        var language = Preferences.Default.Get(LanguageKey, string.Empty);
        SelectedLanguage = Languages[Math.Max(0, Array.IndexOf(_languageCodes, string.IsNullOrEmpty(language) ? null : language))];

        Loc.LanguageChanged += () =>
        {
            Status = _status();
            OnPropertyChanged(nameof(RemoteTeleportText));
            OnPropertyChanged(nameof(UpdateButtonText));
            if (_update is not null && !IsDownloading)
                UpdateText = Loc.T("Update_Available", _update.Version.ToString(3));
            OnPropertyChanged(nameof(ConnectionText));
            OnPropertyChanged(nameof(ConnectButtonText));
            RefreshUsb();
        };

        AutoUpdate = Preferences.Default.Get(UpdateService.AutoCheckKey, true);
        RefreshPaired();
        RefreshUsb();
        _usbProbe = new Timer(_ => MainThread.BeginInvokeOnMainThread(() => _ = ProbeUsbAsync()), null, UsbProbeInterval, UsbProbeInterval);
        _ready = true;

        if (AutoUpdate && UpdateService.IsCheckDue)
            _ = CheckForUpdateAsync(manual: false);
    }

    public ObservableCollection<RemoteEffectItem> RemoteEffects { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRemoteVisible))]
    public partial bool HasRemote { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRemoteVisible))]
    [NotifyPropertyChangedFor(nameof(CanRemoteTeleport))]
    public partial bool RemoteReady { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRemoteTeleport))]
    public partial bool RemoteBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RemoteTeleportText))]
    public partial bool RemoteHidden { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPickRemoteEffect))]
    [NotifyPropertyChangedFor(nameof(RandomButtonColor))]
    public partial bool RemoteRandom { get; set; }

    [ObservableProperty]
    public partial RemoteEffectItem? SelectedRemoteEffect { get; set; }

    public bool IsRemoteVisible => HasRemote && RemoteReady && IsConnected;

    public bool CanRemoteTeleport => RemoteReady && !RemoteBusy;

    public bool CanPickRemoteEffect => !RemoteRandom;

    public Color RandomButtonColor => RemoteRandom ? Color.FromArgb("#512BD4") : Color.FromArgb("#33FFFFFF");

    [RelayCommand]
    private void ToggleRemoteRandom() => RemoteRandom = !RemoteRandom;

    public string RemoteTeleportText => Loc.T(RemoteHidden ? "Remote_Appear" : "Remote_Vanish");

    [RelayCommand]
    private void RemoteTeleport()
    {
        if (!CanRemoteTeleport || _connection is null) return;

        Haptics.Play(HapticKind.Heavy);
        _connection.SendCommand(new RemoteCommand(RemoteActions.Teleport, null));
    }

    partial void OnSelectedRemoteEffectChanged(RemoteEffectItem? value)
    {
        if (_applyingRemote || value is null || _connection is null) return;

        Haptics.Play();
        _connection.SendCommand(new RemoteCommand(RemoteActions.Select, value.Id));
    }

    partial void OnRemoteRandomChanged(bool value)
    {
        if (_applyingRemote || _connection is null) return;

        Haptics.Play();
        _connection.SendCommand(new RemoteCommand(value ? RemoteActions.Random : RemoteActions.Fixed, null));
    }

    private void OnRemoteState(RemoteState state) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_connection is null) return;

        _applyingRemote = true;
        try
        {
            if (!RemoteEffects.Select(e => (e.Id, e.Name)).SequenceEqual(state.Effects.Select(e => (e.Id, e.Name))))
            {
                RemoteEffects.Clear();
                foreach (var effect in state.Effects)
                    RemoteEffects.Add(new RemoteEffectItem(effect.Id, effect.Name));
            }

            SelectedRemoteEffect = RemoteEffects.FirstOrDefault(e => e.Id == state.Selected);
            RemoteRandom = state.Random;
            RemoteReady = state.Ready;
            RemoteBusy = state.Busy;
            RemoteHidden = state.Hidden;
            HasRemote = true;
        }
        finally
        {
            _applyingRemote = false;
        }
    });

    private void ResetRemote()
    {
        HasRemote = false;
        RemoteEffects.Clear();
        SelectedRemoteEffect = null;
    }

    [ObservableProperty]
    public partial double Zoom { get; set; }

    partial void OnZoomChanged(double value)
    {
        if (!_pinching)
            _camera.SetZoom(value);
    }

    public void OnPinchZoom(double zoom)
    {
        _pinching = true;
        try
        {
            Zoom = zoom;
        }
        finally
        {
            _pinching = false;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWarningVisible))]
    public partial string WarningText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWarningVisible))]
    public partial bool HasWarning { get; set; }

    public bool IsWarningVisible => HasWarning && !_warningDismissed && IsConnected;

    public bool CanLowerQuality => SelectedResolution is { Height: > 480 } || SelectedFrameRate is { Fps: > 30 };

    [RelayCommand]
    private void LowerQuality()
    {
        Haptics.Play();
        if (SelectedFrameRate.Fps > 30)
            SelectedFrameRate = FrameRates.First(f => f.Fps == 30);
        else if (Resolutions.ToList().IndexOf(SelectedResolution) is var index and > 0)
            SelectedResolution = Resolutions[index - 1];
        OnPropertyChanged(nameof(CanLowerQuality));
    }

    [RelayCommand]
    private void DismissWarning()
    {
        Haptics.Play();
        _warningDismissed = true;
        OnPropertyChanged(nameof(IsWarningVisible));
    }

    private void OnDeviceStatus(PhoneStatus status)
    {
        _connection?.SendStatus(status);

        bool hot = status.Temperature is { } celsius && celsius >= HotTemperature;
        bool low = status.Battery >= 0 && status.Battery <= LowBattery && !status.Charging;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (!hot && !low)
            {
                HasWarning = false;
                _warningDismissed = false;
                return;
            }

            WarningText = hot
                ? Loc.T("Warning_Hot", Math.Round(status.Temperature!.Value))
                : Loc.T("Warning_Battery", status.Battery);
            HasWarning = true;
            OnPropertyChanged(nameof(CanLowerQuality));
        });
    }

    [ObservableProperty]
    public partial bool AutoUpdate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUpdateVisible))]
    public partial bool HasUpdate { get; set; }

    [ObservableProperty]
    public partial string UpdateText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UpdateStatus { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdateButtonText))]
    public partial bool IsDownloading { get; set; }

    public bool IsUpdateVisible => HasUpdate;

    public string UpdateButtonText => Loc.T(IsDownloading ? "Button_Cancel" : _downloadedUpdate is null ? "Update_Download" : "Update_Install");

    partial void OnAutoUpdateChanged(bool value)
    {
        if (_ready) Haptics.Play();
        Preferences.Default.Set(UpdateService.AutoCheckKey, value);
    }

    [RelayCommand]
    private Task CheckUpdatesAsync()
    {
        Haptics.Play();
        return CheckForUpdateAsync(manual: true);
    }

    private async Task CheckForUpdateAsync(bool manual)
    {
        if (manual) UpdateStatus = Loc.T("Update_Checking");
        try
        {
            var update = await UpdateService.CheckAsync(CancellationToken.None);
            if (update is null)
            {
                if (manual) UpdateStatus = Loc.T("Update_UpToDate");
                return;
            }

            if (!manual && Preferences.Default.Get(UpdateService.SkippedKey, string.Empty) == update.Version.ToString())
                return;

            _update = update;
            _downloadedUpdate = null;
            UpdateText = Loc.T("Update_Available", update.Version.ToString(3));
            UpdateStatus = UpdateText;
            HasUpdate = true;
            OnPropertyChanged(nameof(UpdateButtonText));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or IOException or KeyNotFoundException or InvalidOperationException)
        {
            if (manual) UpdateStatus = Loc.T("Update_Failed");
        }
    }

    [RelayCommand]
    private async Task UpdateAsync()
    {
        Haptics.Play();
        if (_update is null) return;

        if (IsDownloading)
        {
            _download?.Cancel();
            return;
        }

        if (_downloadedUpdate is { } file && File.Exists(file))
        {
            Install(file);
            return;
        }

        _download = new CancellationTokenSource();
        IsDownloading = true;
        try
        {
            var progress = new Progress<double>(value => UpdateText = Loc.T("Update_Downloading", (int)(value * 100)));
            _downloadedUpdate = await UpdateService.DownloadAsync(_update, progress, _download.Token);
            UpdateText = Loc.T("Update_Ready", _update.Version.ToString(3));
            Install(_downloadedUpdate);
        }
        catch (OperationCanceledException)
        {
            UpdateText = Loc.T("Update_Available", _update.Version.ToString(3));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            UpdateText = Loc.T("Update_Failed");
        }
        finally
        {
            IsDownloading = false;
            _download.Dispose();
            _download = null;
            OnPropertyChanged(nameof(UpdateButtonText));
        }
    }

    private void Install(string file)
    {
        if (!UpdateService.CanInstall)
        {
            UpdateText = Loc.T("Update_AllowInstall");
            UpdateService.OpenInstallPermission();
            return;
        }

        UpdateService.Install(file);
    }

    [RelayCommand]
    private void SkipUpdate()
    {
        Haptics.Play();
        if (_update is not null)
            Preferences.Default.Set(UpdateService.SkippedKey, _update.Version.ToString());
        _download?.Cancel();
        HasUpdate = false;
    }

    [RelayCommand]
    private void HideUpdate()
    {
        Haptics.Play();
        HasUpdate = false;
    }

    [ObservableProperty]
    public partial string UsbDebugText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UsbSettingsButtonText { get; set; } = string.Empty;

    [RelayCommand]
    private void OpenUsbSettings()
    {
        Haptics.Play();
        DeveloperSettings.Open();
    }

    public void RefreshUsb()
    {
        UsbDebugText = Loc.T(DeveloperSettings.IsUsbDebuggingOn ? "Usb_DebugOn" : "Usb_DebugOff");
        UsbSettingsButtonText = Loc.T(DeveloperSettings.IsDeveloperModeOn ? "Button_OpenDeveloperOptions" : "Button_OpenAboutPhone");
    }

    private async Task ProbeUsbAsync()
    {
        if (_probing || _usbProbePaused || IsConnected || IsBusy || IsPickerOpen || !AutoConnect || !AppState.IsForeground) return;

        _probing = true;
        try
        {
            using var probe = new CancellationTokenSource();
            await TryUsbAsync(probe.Token);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _probing = false;
        }
    }

    partial void OnIsSettingsOpenChanged(bool value)
    {
        if (value) RefreshUsb();
    }

    public IReadOnlyList<ResolutionOption> Resolutions { get; } = [new(640, 480), new(1280, 720), new(1920, 1080)];

    public IReadOnlyList<FrameRateOption> FrameRates { get; } = [new(30), new(60)];

    public IReadOnlyList<LocalizedText> Themes { get; } =
    [
        new(() => Loc.T("Theme_System")),
        new(() => Loc.T("Theme_Light")),
        new(() => Loc.T("Theme_Dark")),
    ];

    [ObservableProperty]
    public partial LocalizedText? SelectedTheme { get; set; }

    partial void OnSelectedThemeChanged(LocalizedText? value)
    {
        if (value is null) return;

        var index = Themes.ToList().IndexOf(value);
        if (index < 0) return;

        if (_ready) Haptics.Play();
        Preferences.Default.Set(ThemeService.PreferenceKey, index);
        ThemeService.Apply(index);
    }

    public IReadOnlyList<LocalizedText> Languages { get; } =
    [
        new(() => Loc.T("Language_Auto")),
        .. Loc.Languages.Select(l => new LocalizedText(() => l.NativeName)),
    ];

    public ObservableCollection<ComputerItem> Computers { get; } = [];

    public ObservableCollection<PairedComputerItem> PairedList { get; } = [];

    public bool HasNoPaired => PairedList.Count == 0;

    public bool HasNoComputers => Computers.Count == 0;

    public string AppVersion { get; } = "Vision " + AppInfo.Current.VersionString;

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string Stats { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionText))]
    [NotifyPropertyChangedFor(nameof(ConnectButtonText))]
    [NotifyPropertyChangedFor(nameof(CanDimScreen))]
    [NotifyPropertyChangedFor(nameof(IsRemoteVisible))]
    [NotifyPropertyChangedFor(nameof(IsWarningVisible))]
    [NotifyPropertyChangedFor(nameof(IsStatusVisible))]
    public partial bool IsConnected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectButtonText))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionText))]
    [NotifyPropertyChangedFor(nameof(CanDimScreen))]
    public partial bool IsReconnecting { get; set; }

    [ObservableProperty]
    public partial bool IsSettingsOpen { get; set; }

    [ObservableProperty]
    public partial bool IsPickerOpen { get; set; }

    [ObservableProperty]
    public partial bool IsBlackScreen { get; set; }

    [ObservableProperty]
    public partial bool AutoConnect { get; set; }

    [ObservableProperty]
    public partial ResolutionOption SelectedResolution { get; set; }

    [ObservableProperty]
    public partial FrameRateOption SelectedFrameRate { get; set; }

    [ObservableProperty]
    public partial double JpegQuality { get; set; }

    [ObservableProperty]
    public partial LocalizedText? SelectedLanguage { get; set; }

    public bool CanDimScreen => IsConnected || IsReconnecting;

    public bool IsStatusVisible => !IsConnected;

    public string ConnectionText =>
        IsConnected && _connection is { } connection ? Loc.T(connection.IsUsb ? "Status_ConnectedUsb" : "Status_Connected", connection.PcName)
        : IsReconnecting ? Loc.T("Pill_Reconnecting")
        : Loc.T("Status_NotConnected");

    public string ConnectButtonText =>
        IsConnected ? Loc.T("Button_Disconnect")
        : IsBusy ? Loc.T("Button_Cancel")
        : Loc.T("Button_Connect");

    [RelayCommand]
    private async Task ToggleConnectionAsync()
    {
        Haptics.Play();

        if (IsConnected || IsBusy)
        {
            Disconnect();
            _usbProbePaused = true;
            return;
        }

        _usbProbePaused = false;
        await ConnectAsync(choose: false);
    }

    [RelayCommand]
    private async Task ChooseComputerAsync()
    {
        Haptics.Play();
        IsSettingsOpen = false;
        if (IsConnected || IsBusy) Disconnect();
        await ConnectAsync(choose: true);
    }

    [RelayCommand]
    private async Task SearchAgainAsync()
    {
        Haptics.Play();
        await ConnectAsync(choose: true);
    }

    [RelayCommand]
    private void ClosePicker()
    {
        if (!IsPickerOpen) return;

        Haptics.Play();
        IsPickerOpen = false;
        SetStatus(() => Loc.T("Status_NotConnected"));
    }

    [RelayCommand]
    private async Task SelectComputerAsync(ComputerItem? item)
    {
        if (item is null) return;
        await PairedComputers.EnsureReadyAsync();

        Haptics.Play();
        IsPickerOpen = false;

        var operation = BeginOperation();
        try
        {
            if (PairedComputers.Find(item.Host.Id) is { } paired
                && await ConnectWithAsync(item.Host, PairedCredentials(paired), ConnectTimeout, quiet: false, operation.Token))
                return;

            if (operation.IsCancellationRequested) return;

            var pin = await _page.PromptPinAsync(item.Name);
            if (string.IsNullOrWhiteSpace(pin))
            {
                SetStatus(() => Loc.T("Status_NotConnected"));
                return;
            }

            var credentials = new ClientCredentials(
                HandshakeMode.Pin, PhoneIdentity.Id, PhoneIdentity.Name,
                pcId => PairingSecrets.FromPin(pcId, pin), item.Host.Id);
            await ConnectWithAsync(item.Host, credentials, ConnectTimeout, quiet: false, operation.Token);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            EndOperation(operation);
        }
    }

    [RelayCommand]
    private async Task ScanQrAsync()
    {
        Haptics.Play();
        IsPickerOpen = false;
        IsSettingsOpen = false;

        var text = await _page.ScanQrAsync();
        if (text is null) return;

        if (PairingInvite.TryParse(text) is not { } invite)
        {
            SetStatus(() => Loc.T("Scan_Invalid"));
            return;
        }

        if (IsConnected || IsBusy) Disconnect();

        var operation = BeginOperation();
        try
        {
            var credentials = new ClientCredentials(
                HandshakeMode.Qr, PhoneIdentity.Id, PhoneIdentity.Name,
                pcId => pcId == invite.PcId ? invite.Secret : null, invite.PcId);

            foreach (var address in invite.Hosts)
            {
                var host = new DiscoveredHost(address, invite.Port, invite.PcId, invite.PcName, true);
                if (await ConnectWithAsync(host, credentials, DirectTimeout, quiet: false, operation.Token))
                    return;
            }

            if (await TryUsbAsync(operation.Token)) return;

            if (invite.Hosts.Count == 0)
                SetStatus(() => Loc.T("Status_NotFound"));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            EndOperation(operation);
        }
    }

    [RelayCommand]
    private void ForgetComputer(PairedComputerItem? item)
    {
        if (item is null) return;

        Haptics.Play(HapticKind.Heavy);
        PairedComputers.Remove(item.Id);
        RefreshPaired();
    }

    [RelayCommand]
    private void ToggleBlackScreen()
    {
        if (!IsBlackScreen && !CanDimScreen) return;

        Haptics.Play();
        IsBlackScreen = !IsBlackScreen;
        ScreenDimmer.Set(IsBlackScreen);
    }

    [RelayCommand]
    private void SwitchCamera()
    {
        Haptics.Play();
        _camera.SwitchCamera();
    }

    [RelayCommand]
    private void ToggleSettings()
    {
        Haptics.Play();
        IsSettingsOpen = !IsSettingsOpen;
    }

    [RelayCommand]
    private void CloseSettings()
    {
        if (!IsSettingsOpen) return;

        Haptics.Play(HapticKind.Heavy);
        IsSettingsOpen = false;
    }

    [RelayCommand]
    private Task OpenRepositoryAsync() => Launcher.Default.OpenAsync("https://github.com/adamosmanski/Vision");

    partial void OnSelectedResolutionChanged(ResolutionOption value)
    {
        if (value is null) return;

        if (_ready) Haptics.Play();
        CameraSettings.Resolution = value;
        Preferences.Default.Set(ResolutionKey, value.Height);
        _camera.ApplyCameraSettings();
        OnPropertyChanged(nameof(CanLowerQuality));
    }

    partial void OnSelectedFrameRateChanged(FrameRateOption value)
    {
        if (value is null) return;

        if (_ready) Haptics.Play();
        CameraSettings.FrameRate = value.Fps;
        Preferences.Default.Set(FrameRateKey, value.Fps);
        _camera.ApplyCameraSettings();
        OnPropertyChanged(nameof(CanLowerQuality));
    }

    partial void OnJpegQualityChanged(double value)
    {
        CameraSettings.JpegQuality = (int)value;
        Preferences.Default.Set(QualityKey, (int)value);
    }

    partial void OnAutoConnectChanged(bool value)
    {
        if (_ready) Haptics.Play();
        Preferences.Default.Set(AutoConnectKey, value);
    }

    partial void OnSelectedLanguageChanged(LocalizedText? value)
    {
        if (value is null) return;

        var index = Languages.ToList().IndexOf(value);
        if (index < 0) return;

        if (_ready) Haptics.Play();
        var code = _languageCodes[index];
        Preferences.Default.Set(LanguageKey, code ?? string.Empty);
        Loc.SetLanguage(code);
    }

    public void OnFrame(byte[] jpeg, int rotation)
    {
        if (_connection is not { } connection) return;

        connection.Send(jpeg, rotation);

        if (++_frames % 30 == 0)
        {
            var text = Loc.T("Stats_Format", _frames, CameraStats.JpegMs, connection.Dropped, jpeg.Length / 1024);
            MainThread.BeginInvokeOnMainThread(() => Stats = text);
        }
    }

    private async Task ConnectAsync(bool choose)
    {
        await PairedComputers.EnsureReadyAsync();
        var operation = BeginOperation();
        try
        {
            SetStatus(() => Loc.T("Status_Searching"));

            if (!choose && await TryUsbAsync(operation.Token)) return;

            var hosts = await DiscoveryClient.FindAllAsync(DiscoveryTime, operation.Token);

            if (!choose && AutoConnect)
            {
                foreach (var paired in PairedComputers.Load().OrderByDescending(c => c.LastUsed))
                {
                    var found = hosts.FirstOrDefault(h => h.Id == paired.Id);
                    var host = found ?? (paired.LastHost is { } last
                        ? new DiscoveredHost(last, paired.LastPort, paired.Id, paired.Name, false)
                        : null);
                    if (host is null) continue;

                    var timeout = found is null ? DirectTimeout : ConnectTimeout;
                    if (await ConnectWithAsync(host, PairedCredentials(paired), timeout, quiet: found is null, operation.Token))
                        return;
                }
            }

            ShowPicker(hosts);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            EndOperation(operation);
        }
    }

    private void ShowPicker(IReadOnlyList<DiscoveredHost> hosts)
    {
        var paired = PairedComputers.Load().Select(c => c.Id).ToHashSet();
        Computers.Clear();
        foreach (var host in hosts)
        {
            var detail = paired.Contains(host.Id) ? Loc.T("Picker_Paired")
                : host.PairingOpen ? Loc.T("Picker_Ready")
                : Loc.T("Picker_NeedsPairing");
            Computers.Add(new ComputerItem(host, $"{detail} · {host.Address}"));
        }
        OnPropertyChanged(nameof(HasNoComputers));

        SetStatus(() => Loc.T(hosts.Count == 0 ? "Status_NotFound" : "Status_ChooseComputer"));
        IsPickerOpen = true;
    }

    private async Task<bool> TryUsbAsync(CancellationToken ct)
    {
        var credentials = new ClientCredentials(HandshakeMode.Usb, PhoneIdentity.Id, PhoneIdentity.Name, _ => PairingSecrets.ForUsb());
        try
        {
            var connection = await PhoneConnection.ConnectAsync("127.0.0.1", Ports.Frames, credentials, UsbTimeout, ct);
            await OnConnectedAsync(connection, null, 0);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException or HandshakeException)
        {
            return false;
        }
    }

    private async Task<bool> ConnectWithAsync(
        DiscoveredHost host, ClientCredentials credentials, TimeSpan timeout, bool quiet, CancellationToken ct)
    {
        if (!quiet)
            SetStatus(() => Loc.T("Status_Connecting", host.Name));

        try
        {
            var connection = await PhoneConnection.ConnectAsync(host.Address, host.Port, credentials, timeout, ct);
            await OnConnectedAsync(connection, host.Address, host.Port);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (HandshakeException ex)
        {
            if (ex.Reason == HandshakeException.UnknownPhone)
            {
                PairedComputers.Remove(host.Id);
                RefreshPaired();
            }
            if (!quiet)
            {
                Haptics.Play(HapticKind.Heavy);
                var reason = DescribeRejection(ex.Reason);
                SetStatus(() => Loc.T("Status_Rejected", reason));
            }
            return false;
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            if (!quiet)
            {
                Haptics.Play(HapticKind.Heavy);
                var message = ex is OperationCanceledException ? Loc.T("Status_Timeout") : ex.Message;
                SetStatus(() => Loc.T("Status_ConnectFailed", message));
            }
            return false;
        }
    }

    private static ClientCredentials PairedCredentials(PairedComputer computer) =>
        new(HandshakeMode.Paired, PhoneIdentity.Id, PhoneIdentity.Name,
            pcId => pcId == computer.Id ? computer.KeyBytes() : null, computer.Id);

    private async Task OnConnectedAsync(PhoneConnection connection, string? host, int port)
    {
        var existing = PairedComputers.Find(connection.PcId);
        var key = connection.PairingKey ?? existing?.KeyBytes();
        if (key is not null)
        {
            PairedComputers.Save(new PairedComputer
            {
                Id = connection.PcId,
                Name = connection.PcName,
                LastHost = host ?? existing?.LastHost,
                LastPort = host is null ? existing?.LastPort ?? 0 : port,
                LastUsed = DateTime.UtcNow,
            }, key);
            RefreshPaired();
        }

        _connection = connection;
        _target = new Target(connection.IsUsb, connection.PcId);
        connection.Disconnected += OnConnectionLost;
        connection.RemoteStateReceived += OnRemoteState;

        _frames = 0;
        IsPickerOpen = false;
        IsReconnecting = false;
        IsConnected = true;
        Haptics.Play(HapticKind.Heavy);

        var name = connection.PcName;
        var usb = connection.IsUsb;
        SetStatus(() => Loc.T(usb ? "Status_ConnectedUsb" : "Status_Connected", name));

        _statusTimer?.Dispose();
        _statusTimer = new Timer(_ => OnDeviceStatus(DeviceStatus.Read()), null, TimeSpan.Zero, StatusInterval);

        if (!await _camera.StartCameraAsync())
            SetStatus(() => Loc.T("Status_NoCamera"));
    }

    private void OnConnectionLost(string message) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_connection is null) return;

        CloseConnection();
        IsConnected = false;
        Stats = string.Empty;
        Haptics.Play(HapticKind.Heavy);
        _ = ReconnectAsync(message);
    });

    private async Task ReconnectAsync(string message)
    {
        await PairedComputers.EnsureReadyAsync();
        if (_target is not { } target)
        {
            StopAll(() => Loc.T("Status_ConnectionLost", message));
            return;
        }

        var operation = BeginOperation();
        IsReconnecting = true;
        SetStatus(() => Loc.T("Status_Reconnecting"));
        var deadline = DateTime.UtcNow + ReconnectWindow;

        try
        {
            while (DateTime.UtcNow < deadline)
            {
                if (await TryUsbAsync(operation.Token)) return;

                if (PairedComputers.Find(target.PcId) is { } paired)
                {
                    var hosts = await DiscoveryClient.FindAllAsync(TimeSpan.FromSeconds(1), operation.Token);
                    var host = hosts.FirstOrDefault(h => h.Id == paired.Id)
                        ?? (paired.LastHost is { } last ? new DiscoveredHost(last, paired.LastPort, paired.Id, paired.Name, false) : null);
                    if (host is not null && await ConnectWithAsync(host, PairedCredentials(paired), DirectTimeout, quiet: true, operation.Token))
                        return;
                }

                await Task.Delay(ReconnectDelay, operation.Token);
            }

            StopAll(() => Loc.T("Status_ConnectionLost", message));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsReconnecting = false;
            EndOperation(operation);
        }
    }

    private void Disconnect()
    {
        _operation?.Cancel();
        _target = null;
        IsReconnecting = false;
        IsPickerOpen = false;
        StopAll(() => Loc.T("Status_Disconnected"));
    }

    private void StopAll(Func<string> status)
    {
        CloseConnection();
        IsConnected = false;
        _camera.StopCamera();
        if (IsBlackScreen)
        {
            IsBlackScreen = false;
            ScreenDimmer.Set(false);
        }
        Stats = string.Empty;
        SetStatus(status);
    }

    private void CloseConnection()
    {
        _statusTimer?.Dispose();
        _statusTimer = null;

        if (_connection is not { } connection) return;

        _connection = null;
        connection.Disconnected -= OnConnectionLost;
        connection.RemoteStateReceived -= OnRemoteState;
        connection.Dispose();
        ResetRemote();
        HasWarning = false;
        _warningDismissed = false;
    }

    private CancellationTokenSource BeginOperation()
    {
        _operation?.Cancel();
        var operation = new CancellationTokenSource();
        _operation = operation;
        IsBusy = true;
        return operation;
    }

    private void EndOperation(CancellationTokenSource operation)
    {
        if (_operation == operation)
        {
            _operation = null;
            IsBusy = false;
        }
        operation.Dispose();
    }

    private void RefreshPaired()
    {
        PairedList.Clear();
        foreach (var computer in PairedComputers.Load().OrderByDescending(c => c.LastUsed))
            PairedList.Add(new PairedComputerItem(computer.Id, computer.Name));
        OnPropertyChanged(nameof(HasNoPaired));
    }

    private static string DescribeRejection(string reason) => reason switch
    {
        HandshakeException.UnknownPhone => Loc.T("Reject_UnknownPhone"),
        HandshakeException.PairingClosed => Loc.T("Reject_PairingClosed"),
        HandshakeException.WrongSecret => Loc.T("Reject_WrongSecret"),
        HandshakeException.Version => Loc.T("Reject_Version"),
        HandshakeException.WrongComputer => Loc.T("Reject_WrongComputer"),
        HandshakeException.UsbDisabled => Loc.T("Reject_UsbDisabled"),
        _ => Loc.T("Reject_Other"),
    };

    private void SetStatus(Func<string> text)
    {
        _status = text;
        Status = text();
    }
}
