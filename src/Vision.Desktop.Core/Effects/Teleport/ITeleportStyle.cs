using OpenCvSharp;

namespace Vision.Desktop.Core.Effects.Teleport;

public interface ITeleportStyle : IDisposable
{
    string Id { get; }
    string Name { get; }
    string Glyph { get; }
    double DurationSeconds { get; }

    void Begin(bool appearing);

    void Transform(Mat person, Mat weights, in TeleportFrame frame);

    bool WarpsBackground => false;

    void TransformBackground(Mat background, in TeleportFrame frame)
    {
    }

    void Overlay(Mat output, in TeleportFrame frame);
}
