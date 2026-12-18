using System.IO;

using OpenCvSharp;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Backgrounds;

public static class BackgroundLibrary
{
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".bmp"];
    private static readonly string[] VideoExtensions = [".mp4", ".mov", ".avi", ".mkv", ".webm"];
    private const int ThumbnailWidth = 192;

    public static IReadOnlyList<string> SupportedExtensions => ImageExtensions.Concat(VideoExtensions).ToList();

    public static IReadOnlyList<string> FilePatterns => SupportedExtensions.Select(e => "*" + e).ToList();

    public static string DialogFilter =>
        Loc.T("Backgrounds.Filter") + "|" + string.Join(";", FilePatterns);

    public static List<BackgroundItem> Load()
    {
        var items = new List<BackgroundItem> { BackgroundItem.None, BackgroundItem.Blur, BackgroundItem.Color };
        items.AddRange(FromFolder(AppPaths.BuiltInBackgrounds, userAdded: false));
        items.AddRange(FromFolder(AppPaths.UserBackgrounds, userAdded: true));
        return items;
    }

    public static BackgroundItem Import(string sourcePath)
    {
        Directory.CreateDirectory(AppPaths.UserBackgrounds);

        var name = Path.GetFileNameWithoutExtension(sourcePath);
        var extension = Path.GetExtension(sourcePath);
        var target = Path.Combine(AppPaths.UserBackgrounds, name + extension);
        for (int n = 1; File.Exists(target); n++)
            target = Path.Combine(AppPaths.UserBackgrounds, $"{name} ({n}){extension}");

        File.Copy(sourcePath, target);
        return Create(target, userAdded: true);
    }

    private static IEnumerable<BackgroundItem> FromFolder(string folder, bool userAdded)
    {
        if (!Directory.Exists(folder)) yield break;

        foreach (var file in Directory.EnumerateFiles(folder).Where(IsSupported).Order())
        {
            BackgroundItem? item;
            try
            {
                item = Create(file, userAdded);
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or OpenCVException)
            {
                continue;
            }
            yield return item;
        }
    }

    private static bool IsSupported(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return ImageExtensions.Contains(extension) || VideoExtensions.Contains(extension);
    }

    private static bool IsVideo(string path) =>
        VideoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    private static BackgroundItem Create(string file, bool userAdded)
    {
        bool isVideo = IsVideo(file);
        return new BackgroundItem
        {
            Name = Path.GetFileNameWithoutExtension(file),
            FilePath = file,
            IsVideo = isVideo,
            IsUserAdded = userAdded,
            Thumbnail = isVideo ? VideoThumbnail(file) : ImageThumbnail(file),
        };
    }

    private static byte[] ImageThumbnail(string file)
    {
        using var image = Cv2.ImDecode(File.ReadAllBytes(file), ImreadModes.Color);
        if (image.Empty())
            throw new InvalidDataException(Loc.T("Backgrounds.ImageReadFailed", Path.GetFileName(file)));

        return EncodeThumbnail(image);
    }

    private static byte[]? VideoThumbnail(string file)
    {
        using var capture = new VideoCapture(file);
        using var frame = new Mat();
        if (!capture.IsOpened() || !capture.Read(frame) || frame.Empty())
            return null;

        return EncodeThumbnail(frame);
    }

    private static byte[] EncodeThumbnail(Mat frame)
    {
        using var small = new Mat();
        int height = Math.Max(1, (int)(ThumbnailWidth * (double)frame.Height / frame.Width));
        Cv2.Resize(frame, small, new OpenCvSharp.Size(ThumbnailWidth, height));
        Cv2.ImEncode(".png", small, out var png);
        return png;
    }
}