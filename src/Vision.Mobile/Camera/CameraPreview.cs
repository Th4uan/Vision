namespace Vision.Mobile.Camera;

public sealed class CameraPreview : View
{
    public event Action<byte[], int>? FrameReady;

    public event Action<string>? CodeDetected;

    public event Action<double, double>? Focused;

    public event Action<double>? ZoomChanged;

    internal event Action? ZoomRequested;

    internal event Action? RotationRequested;

    internal event Action? RebindRequested;

    public CameraPreview(bool useFrontCamera = false, bool scanMode = false)
    {
        UseFrontCamera = useFrontCamera;
        ScanMode = scanMode;
    }

    public bool UseFrontCamera { get; private set; }

    public bool ScanMode { get; }

    public double Zoom { get; private set; }

    public void SetZoom(double zoom)
    {
        Zoom = Math.Clamp(zoom, 0, 1);
        ZoomRequested?.Invoke();
    }

    internal void RaiseZoomChanged(double zoom)
    {
        Zoom = Math.Clamp(zoom, 0, 1);
        ZoomChanged?.Invoke(Zoom);
    }

    public void SwitchCamera()
    {
        UseFrontCamera = !UseFrontCamera;
        RebindRequested?.Invoke();
    }

    public void ApplySettings() => RebindRequested?.Invoke();

    public void UpdateRotation() => RotationRequested?.Invoke();

    internal void RaiseFrameReady(byte[] jpeg, int rotation) => FrameReady?.Invoke(jpeg, rotation);

    internal void RaiseCodeDetected(string text) => CodeDetected?.Invoke(text);

    internal void RaiseFocused(double x, double y) => Focused?.Invoke(x, y);
}
