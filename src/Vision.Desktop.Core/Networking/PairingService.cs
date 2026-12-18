using Vision.Desktop.Core.Settings;
using Vision.Protocol.Session;

namespace Vision.Desktop.Core.Networking;

public sealed class PairingService : IServerAuthenticator
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private const int MaxPinAttempts = 5;

    private readonly AppSettings _settings;
    private readonly ISecretStore _secrets;
    private readonly Dictionary<string, byte[]> _keys = [];
    private readonly Lock _lock = new();
    private string? _pin;
    private byte[]? _secret;
    private DateTime _expiresAt;
    private int _failures;

    public PairingService(AppSettings settings, ISecretStore secrets)
    {
        _settings = settings;
        _secrets = secrets;
        if (string.IsNullOrEmpty(settings.DeviceId))
        {
            settings.DeviceId = Guid.NewGuid().ToString("N");
            settings.Save();
        }
        MoveKeysToSecretStore();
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
                    return phone is not null && KeyFor(phone) is { } key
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
            _keys[hello.PhoneId] = key;
            _settings.PairedPhones.Add(new PairedPhone
            {
                Id = hello.PhoneId,
                Name = string.IsNullOrWhiteSpace(hello.PhoneName) ? hello.PhoneId : hello.PhoneName,
                Key = _secrets.Write(SecretName(hello.PhoneId), key) ? null : Convert.ToBase64String(key),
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
            _keys.Remove(phoneId);
            _secrets.Delete(SecretName(phoneId));
            if (_settings.PairedPhones.RemoveAll(p => p.Id == phoneId) == 0) return;
            _settings.Save();
        }
        Changed?.Invoke();
    }

    private void MoveKeysToSecretStore()
    {
        bool moved = false;
        foreach (var phone in _settings.PairedPhones)
        {
            if (TryDecodeKey(phone.Key) is not { } key) continue;
            if (!_secrets.Write(SecretName(phone.Id), key)) continue;
            _keys[phone.Id] = key;
            phone.Key = null;
            moved = true;
        }
        if (moved)
            _settings.SaveClean();
    }

    private byte[]? KeyFor(PairedPhone phone)
    {
        if (_keys.TryGetValue(phone.Id, out var cached)) return cached;

        var key = TryDecodeKey(phone.Key) ?? _secrets.Read(SecretName(phone.Id));
        if (key is not { Length: PairingSecrets.KeySize }) return null;
        _keys[phone.Id] = key;
        return key;
    }

    private static string SecretName(string phoneId) => "phone-" + phoneId;

    private static byte[]? TryDecodeKey(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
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
