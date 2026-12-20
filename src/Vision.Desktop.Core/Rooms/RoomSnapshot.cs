using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Rooms;

/// <summary>
/// The empty room as the camera picture reaches the output, before framing and image adjustments, and the view
/// it was taken with.
/// </summary>
public sealed class RoomSnapshot
{
    public RoomSnapshot(byte[] frame, RoomView view)
    {
        if (frame.Length != OutputFormat.BufferSize)
            throw new ArgumentException($"Expected a {OutputFormat.Width}x{OutputFormat.Height} BGR frame.", nameof(frame));

        Frame = frame;
        View = view;
    }

    /// <summary>The room as a 1280x720 BGR frame.</summary>
    public byte[] Frame { get; }

    public RoomView View { get; }
}
