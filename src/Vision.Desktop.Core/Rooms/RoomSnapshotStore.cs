using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using OpenCvSharp;

using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Rooms;

/// <summary>
/// Keeps one empty room per video source in <paramref name="directory"/>: a PNG of the room and a JSON file
/// with the view it was taken with. Capturing again overwrites both.
/// </summary>
public sealed class RoomSnapshotStore(string directory)
{
    private const int MaxNameLength = 64;

    public RoomSnapshotStore() : this(AppPaths.Rooms)
    {
    }

    public void Save(string sourceId, RoomSnapshot snapshot)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, FileName(sourceId));

        using var image = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, snapshot.Frame);
        Cv2.ImEncode(".png", image, out var png);
        File.WriteAllBytes(path + ".png", png);
        File.WriteAllText(path + ".json", JsonSerializer.Serialize(snapshot.View));
    }

    /// <summary>The empty room captured for <paramref name="sourceId"/>, or <c>null</c> when there is none or it can't be read.</summary>
    public RoomSnapshot? Load(string sourceId)
    {
        string path = Path.Combine(directory, FileName(sourceId));
        try
        {
            if (!File.Exists(path + ".png") || !File.Exists(path + ".json")) return null;

            var view = JsonSerializer.Deserialize<RoomView>(File.ReadAllText(path + ".json"));
            using var image = Cv2.ImDecode(File.ReadAllBytes(path + ".png"), ImreadModes.Color);
            if (image.Width != OutputFormat.Width || image.Height != OutputFormat.Height) return null;

            var frame = new byte[OutputFormat.BufferSize];
            Marshal.Copy(image.Data, frame, 0, frame.Length);
            return new RoomSnapshot(frame, view);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or OpenCVException)
        {
            return null;
        }
    }

    /// <summary>
    /// A file name (without extension) for <paramref name="sourceId"/>: the id itself when it is short and only
    /// uses letters, digits, '-', '_' and '.', otherwise a cleaned-up, shortened id plus a hash of the original
    /// so different ids never share a file.
    /// </summary>
    internal static string FileName(string sourceId)
    {
        var name = new StringBuilder(sourceId.Length);
        foreach (char c in sourceId)
            name.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_');

        string safe = name.ToString().TrimStart('.');
        if (safe == sourceId && safe.Length is > 0 and <= MaxNameLength) return safe;

        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sourceId)))[..8];
        return $"{safe[..Math.Min(safe.Length, MaxNameLength)]}-{hash}";
    }
}
