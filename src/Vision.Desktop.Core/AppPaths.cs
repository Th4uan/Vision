using System.IO;

namespace Vision.Desktop.Core;

public static class AppPaths
{
    // In a macOS app bundle the program is in Contents/MacOS and its data in Contents/Resources.
    private static string Assets { get; } = new[]
    {
        Path.Combine(AppContext.BaseDirectory, "..", "Resources", "Assets"),
        Path.Combine(AppContext.BaseDirectory, "Assets"),
    }.FirstOrDefault(Directory.Exists) ?? Path.Combine(AppContext.BaseDirectory, "Assets");

    public static string MattingModel => Path.Combine(Assets, "Models", "rvm_mobilenetv3_fp32.onnx");

    /// <summary>Fixed-size variant of the matting model for CoreML, see tools/make_coreml_model.py. Shipped only with the macOS app.</summary>
    public static string CoreMlMattingModel => Path.Combine(Assets, "Models", "rvm_mobilenetv3_fp32_coreml.onnx");

    public static string PalmModel => Path.Combine(Assets, "Models", "palm_detection_full_inf_post_192x192.onnx");

    public static string HandLandmarkModel => Path.Combine(Assets, "Models", "hand_landmark_sparse_Nx3x224x224.onnx");

    public static string BuiltInBackgrounds => Path.Combine(Assets, "Backgrounds");

    public static string UserData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vision");

    public static string UserBackgrounds => Path.Combine(UserData, "Backgrounds");

    public static string SettingsFile => Path.Combine(UserData, "settings.json");
}