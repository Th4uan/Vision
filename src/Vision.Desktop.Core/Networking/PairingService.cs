using Vision.Desktop.Core.Settings;
using Vision.Protocol.Session;

namespace Vision.Desktop.Core.Networking;

public sealed class PairingService : IServerAuthenticator
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private const int MaxPinAttempts = 5;

    private readonly AppSettings _settings;
    private readonly Lock _lock = new();
    private string? _pin;
    private byte[]? _secret;
    private DateTime _expiresAt;
    private int _failures;

    public PairingService(AppSettings settings)
    {
        _settings = settings;
        if (string.IsNullOrEmpty(settings.DeviceId))
        {
            settings.DeviceId = Guid.NewGuid().ToString("N");
            settings.Save();
        }
        Identity = new ServerIdentity(settings.DeviceId, Environment.MachineName);
    }

    public ServerIdentity Identity { get; }

    public event Action? Changed;

    public bool IsOpen
    {
        get
        {
            lock (_lock) return IsOpenLocked;
        }
    }

    public string? Pin
    {
        get
        {
            lock (_lock) return IsOpenLocked ? _pin : null;
        }
    }

    public DateTime ExpiresAt
    {
        get
        {
            lock (_lock) return _expiresAt;
        }
    }

    public IReadOnlyList<PairedPhone> Phones
    {
        get
        {
            lock (_lock) return [.. _settings.PairedPhones];
        }
    }

    private bool IsOpenLocked => _pin is not null && DateTime.UtcNow < _expiresAt;

    public void Open()
    {
        lock (_lock)
        {
            _pin = PairingSecrets.NewPin();
            _secret = PairingSecrets.NewKey();
            _expiresAt = DateTime.UtcNow + Lifetime;
            _failures = 0;
        }
        Changed?.Invoke();
    }

    public void Close()
    {
        lock (_lock)
        {
            if (_pin is null) return;
            _pin = null;
            _secret = null;
        }
        Changed?.Invoke();
    }

    public PairingInvite? CreateInvite(int port)
    {
        lock (_lock)
        {
            return IsOpenLocked && _secret is { } secret
                ? new PairingInvite(Identity.PcId, Identity.PcName, port, NetworkAddresses.LocalIPv4(), secret)
                : null;
        }
    }

    public AuthLookup Lookup(ClientHello hello, bool isLoopback)
    {
        lock (_lock)
        {
            switch (hello.Mode)
            {
                case HandshakeMode.Usb:
                    if (!_settings.UsbEnabled) return AuthLookup.Reject(HandshakeException.UsbDisabled);
                    return isLoopback ? AuthLookup.Accept(PairingSecrets.ForUsb()) : AuthLookup.Reject(HandshakeException.NotLocal);

                case HandshakeMode.Paired:
                    var phone = _settings.PairedPhones.FirstOrDefault(p => p.Id == hello.PhoneId);
                    return phone is not null && TryDecodeKey(phone.Key) is { } key
                        ? AuthLookup.Accept(key)
                        : AuthLookup.Reject(HandshakeException.UnknownPhone);

                case HandshakeMode.Pin:
                    return IsOpenLocked
                        ? AuthLookup.Accept(PairingSecrets.FromPin(Identity.PcId, _pin!))
                        : AuthLookup.Reject(HandshakeException.PairingClosed);

                case HandshakeMode.Qr:
                    return IsOpenLocked
                        ? AuthLookup.Accept(_secret!)
                        : AuthLookup.Reject(HandshakeException.PairingClosed);

                default:
                    return AuthLookup.Reject(HandshakeException.Malformed);
            }
        }
    }

    public void Completed(ClientHello hello, bool success)
    {
        if (success || hello.Mode != HandshakeMode.Pin) return;

        lock (_lock)
        {
            if (_pin is null || ++_failures < MaxPinAttempts) return;
            _pin = PairingSecrets.NewPin();
            _failures = 0;
        }
        Changed?.Invoke();
    }

    public void Remember(ClientHello hello, byte[] key)
    {
        lock (_lock)
        {
            _settings.PairedPhones.RemoveAll(p => p.Id == hello.PhoneId);
            _settings.PairedPhones.Add(new PairedPhone
            {
                Id = hello.PhoneId,
                Name = string.IsNullOrWhiteSpace(hello.PhoneName) ? hello.PhoneId : hello.PhoneName,
                Key = Convert.ToBase64String(key),
                PairedAt = DateTime.UtcNow,
            });
            _settings.Save();
            _pin = null;
            _secret = null;
        }
        Changed?.Invoke();
    }

    public void Forget(string phoneId)
    {
        lock (_lock)
        {
            if (_settings.PairedPhones.RemoveAll(p => p.Id == phoneId) == 0) return;
            _settings.Save();
        }
        Changed?.Invoke();
    }

    private static byte[]? TryDecodeKey(string text)
    {
        try
        {
            var key = Convert.FromBase64String(text);
            return key.Length == PairingSecrets.KeySize ? key : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
