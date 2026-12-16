using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using QRCoder;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Networking;
using Vision.Desktop.Core.Settings;
using Vision.Protocol.Session;

namespace Vision.Desktop.Core.ViewModels;

public sealed record PairedPhoneItem(string Id, string Name, string PairedAt);

public sealed partial class PhoneViewModel : ObservableObject
{
    private const double HotTemperature = 42;
    private const int LowBattery = 15;

    private readonly PairingService _pairing;
    private readonly Func<int> _port;
    private readonly AppSettings _settings;
    private readonly AdbBridge _usb;
    private PhoneStatus? _status;

    public PhoneViewModel(PairingService pairing, Func<int> port, AppSettings settings, AdbBridge usb)
    {
        _pairing = pairing;
        _port = port;
        _settings = settings;
        _usb = usb;
        Refresh();
        RefreshUsb();
    }

    public bool UsbEnabled
    {
        get => _settings.UsbEnabled;
        set
        {
            if (_settings.UsbEnabled == value) return;
            _settings.UsbEnabled = value;
            _settings.Save();
            _usb.SetEnabled(value);
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    public partial string UsbStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsUsbReady { get; set; }

    public void RefreshUsb()
    {
        IsUsbReady = _usb.State == UsbState.Ready;
        UsbStatus = _usb.State switch
        {
            UsbState.NoAdb => Loc.T("Usb.NoAdb"),
            UsbState.NoDevice => Loc.T("Usb.NoDevice"),
            UsbState.Unauthorized => Loc.T("Usb.Unauthorized"),
            UsbState.Ready => Loc.T("Usb.Ready", _usb.DeviceName ?? string.Empty),
            _ => Loc.T("Usb.Off"),
        };
    }

    public ObservableCollection<PairedPhoneItem> PairedPhones { get; } = [];

    public bool HasPairedPhones => PairedPhones.Count > 0;

    [ObservableProperty]
    public partial bool IsPairing { get; set; }

    [ObservableProperty]
    public partial string Pin { get; set; } = string.Empty;

    [ObservableProperty]
    public partial byte[]? QrCode { get; set; }

    [ObservableProperty]
    public partial string PairingTimeLeft { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasInfo { get; set; }

    [ObservableProperty]
    public partial string Info { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsWarning { get; set; }

    [RelayCommand]
    private void StartPairing() => _pairing.Open();

    [RelayCommand]
    private void CancelPairing() => _pairing.Close();

    [RelayCommand]
    private void Forget(PairedPhoneItem? item)
    {
        if (item is not null)
            _pairing.Forget(item.Id);
    }

    public void Refresh()
    {
        var pin = _pairing.Pin;
        IsPairing = pin is not null;
        Pin = pin is null ? string.Empty : $"{pin[..3]} {pin[3..]}";
        QrCode = pin is not null && _pairing.CreateInvite(_port()) is { } invite ? RenderQr(invite.ToUri()) : null;
        UpdateTimeLeft();

        PairedPhones.Clear();
        foreach (var phone in _pairing.Phones.OrderByDescending(p => p.PairedAt))
            PairedPhones.Add(new PairedPhoneItem(
                phone.Id, phone.Name, Loc.T("Phone.PairedAt", phone.PairedAt.ToLocalTime().ToString("d", Loc.Culture))));
        OnPropertyChanged(nameof(HasPairedPhones));
    }

    public void Tick()
    {
        if (!IsPairing) return;

        if (_pairing.IsOpen)
            UpdateTimeLeft();
        else
            _pairing.Close();
    }

    public void UpdateStatus(PhoneStatus? status)
    {
        _status = status;
        RefreshInfo();
    }

    public void OnLanguageChanged()
    {
        Refresh();
        RefreshInfo();
        RefreshUsb();
    }

    private void RefreshInfo()
    {
        if (_status is not { } status)
        {
            HasInfo = false;
            Info = string.Empty;
            IsWarning = false;
            return;
        }

        var parts = new List<string>();
        if (status.Battery >= 0)
            parts.Add(Loc.T(status.Charging ? "Phone.BatteryCharging" : "Phone.Battery", status.Battery));
        if (status.Temperature is { } temperature)
            parts.Add(Loc.T("Phone.Temperature", Math.Round(temperature)));

        bool hot = status.Temperature >= HotTemperature;
        bool low = status.Battery is >= 0 and <= LowBattery && !status.Charging;
        if (hot) parts.Add(Loc.T("Phone.Hot"));
        if (low) parts.Add(Loc.T("Phone.LowBattery"));

        Info = string.Join(" · ", parts);
        HasInfo = parts.Count > 0;
        IsWarning = hot || low;
    }

    private void UpdateTimeLeft()
    {
        if (!IsPairing)
        {
            PairingTimeLeft = string.Empty;
            return;
        }

        var left = _pairing.ExpiresAt - DateTime.UtcNow;
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        PairingTimeLeft = Loc.T("Phone.PairingExpires", $"{(int)left.TotalMinutes}:{left.Seconds:00}");
    }

    private static byte[] RenderQr(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }
}
