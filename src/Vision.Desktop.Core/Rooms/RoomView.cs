namespace Vision.Desktop.Core.Rooms;

/// <summary>
/// How the camera picture is placed in the output before framing: turned by <paramref name="Rotation"/> degrees,
/// mirrored or not, and fitted as a <paramref name="PictureWidth"/> x <paramref name="PictureHeight"/> picture.
/// An empty room only lines up with frames placed the same way. Zoom, position and auto framing don't count:
/// the room is framed like each frame when it is shown.
/// </summary>
public readonly record struct RoomView(int Rotation, bool Mirror, int PictureWidth, int PictureHeight);
