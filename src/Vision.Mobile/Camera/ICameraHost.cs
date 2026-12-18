using System;
using System.Collections.Generic;
using System.Text;

namespace Vision.Mobile.Camera;

public interface ICameraHost
{
    Task<bool> StartCameraAsync();
    void StopCamera();
    void SwitchCamera();
    void ApplyCameraSettings();
    void SetZoom(double zoom);
}
