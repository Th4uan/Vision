using System.Net;
using System.Net.Sockets;

using Vision.Protocol;
using Vision.Protocol.Session;

if (args.Length < 2)
{
    Console.WriteLine("Usage: Vision.TestSender <ip-address> <file.jpg> [port] [pin]");
    Console.WriteLine("127.0.0.1 connects like a phone over USB; another address needs the PIN shown by Vision.");
    return;
}

var jpeg = await File.ReadAllBytesAsync(args[1]);
var port = args.Length > 2 && int.TryParse(args[2], out var p) ? p : Ports.Frames;
var pin = args.Length > 3 ? args[3] : null;
var loopback = IPAddress.TryParse(args[0], out var address) && IPAddress.IsLoopback(address);

if (!loopback && pin is null)
{
    Console.WriteLine("Open the Phone panel in Vision, click \"Pair a new phone\" and pass the PIN as the fourth argument.");
    return;
}

var credentials = loopback
    ? new ClientCredentials(HandshakeMode.Usb, "test-sender", "Vision.TestSender", _ => PairingSecrets.ForUsb())
    : new ClientCredentials(HandshakeMode.Pin, "test-sender", "Vision.TestSender", pcId => PairingSecrets.FromPin(pcId, pin!));

using var client = new TcpClient { NoDelay = true };
await client.ConnectAsync(args[0], port);
await using var stream = client.GetStream();
using var session = await Handshake.ConnectAsync(stream, credentials);

Console.WriteLine($"Connected to {session.PcName}. Sending frames (Ctrl+C stops)...");
uint number = 0;
while (true)
{
    await session.Channel.SendAsync(MessageType.Frame, Messages.EncodeFrame(number++, 0, jpeg));
    if (number % 30 == 0)
        await session.Channel.SendAsync(MessageType.PhoneStatus, Messages.EncodeStatus(new PhoneStatus(80, true, 30)));
    await Task.Delay(33);
}
