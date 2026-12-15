using System.Net.Sockets;

using Vision.Protocol;
using Vision.Protocol.Frames;

if (args.Length < 2)
{
    Console.WriteLine($"Użycie: Vision.TestSender <adres-ip> <plik.jpg> [port, domyślnie {Ports.Frames}]");
    return;
}

var jpeg = await File.ReadAllBytesAsync(args[1]);
// On macOS the desktop app falls back to another port when Ports.Frames is taken (AirPlay Receiver holds 5000);
// its discovery reply and status bar show the port in use.
int port = args.Length > 2 ? int.Parse(args[2]) : Ports.Frames;

using var client = new TcpClient();
await client.ConnectAsync(args[0], port);
await using var stream = client.GetStream();

Console.WriteLine("Wysyłam klatki (Ctrl+C kończy)...");
uint number = 0;
while (true)
{
    await FrameWriter.WriteFrameAsync(stream, number++, jpeg);
    await Task.Delay(33);
}