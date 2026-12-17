using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Backgrounds;

public sealed class SolidColorBackground : IBackgroundSource
{
    public SolidColorBackground(KeyColor color)
    {
        Color = color;
        var frame = new byte[OutputFormat.BufferSize];
        for (int i = 0; i < frame.Length; i += 3)
        {
            frame[i] = color.Blue;
            frame[i + 1] = color.Green;
            frame[i + 2] = color.Red;
        }
        CurrentFrame = frame;
    }

    public KeyColor Color { get; }

    public byte[]? CurrentFrame { get; }

    public void Dispose() { }
}
