namespace Vision.Desktop.Core.ViewModels;

/// <summary>Whether teleport can run, or what it is waiting for.</summary>
public enum TeleportAvailability
{
    Ready,

    /// <summary>The background removal model is still loading.</summary>
    LoadingModel,

    /// <summary>No background image, video or color is chosen and no empty room was captured for the video source.</summary>
    NeedsRoom,

    /// <summary>No background image, video or color is chosen and the empty room no longer lines up with the picture.</summary>
    RoomChanged,
}
