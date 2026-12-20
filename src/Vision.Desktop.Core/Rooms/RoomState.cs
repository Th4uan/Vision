namespace Vision.Desktop.Core.Rooms;

/// <summary>Whether the current video source has an empty room to teleport over.</summary>
public enum RoomState
{
    /// <summary>No empty room was captured for the source.</summary>
    Missing,

    /// <summary>The empty room lines up with the frames shown now.</summary>
    Valid,

    /// <summary>The picture was turned, mirrored or changed shape since the empty room was captured.</summary>
    Stale,
}
