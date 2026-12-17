using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Rooms;

/// <summary>
/// How the camera picture is turned and framed into the output. A room snapshot only lines up with frames
/// shown in the view it was taken with.
/// </summary>
public readonly record struct RoomView(int Rotation, bool Mirror, bool AutoFrame, int Zoom, int PanX, int PanY)
{
    /// <summary>
    /// The view of frames turned by <paramref name="rotation"/> degrees, mirrored or not and framed by
    /// <paramref name="cropper"/>. Zoom and position don't count while auto framing follows the person.
    /// </summary>
    public static RoomView Of(int rotation, bool mirror, FrameCropper cropper) => cropper.AutoFrame
        ? new(rotation, mirror, true, 100, 0, 0)
        : new(rotation, mirror, false, cropper.Zoom, cropper.PanX, cropper.PanY);
}
