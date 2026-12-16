using System.Security.Cryptography;
using System.Text;

namespace Vision.Protocol.Session;

public static class PairingSecrets
{
    public const int PinLength = 6;
    public const int KeySize = 32;

    public static string NewPin() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    public static byte[] NewKey() => RandomNumberGenerator.GetBytes(KeySize);

    public static byte[] FromPin(string pcId, string pin) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"vision/pin|{pcId}|{pin.Trim()}"));

    public static byte[] ForUsb() => SHA256.HashData("vision/usb"u8);
}
