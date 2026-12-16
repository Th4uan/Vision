using System;
using System.Collections.Generic;
using System.Text;

namespace Vision.Mobile.Camera;

public static class CameraSettings
{
    public static ResolutionOption Resolution { get; set; } = new(1280, 720);
    public static int JpegQuality { get; set; } = 70;
    public static int FrameRate { get; set; } = 30;
}
