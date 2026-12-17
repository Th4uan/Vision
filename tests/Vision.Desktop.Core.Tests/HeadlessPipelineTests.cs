using OpenCvSharp;

using Vision.Desktop.Core.Diagnostics;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

[Collection(LocalizationCollection.Name)]
public class HeadlessPipelineTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "vision-headless-" + Guid.NewGuid().ToString("N"));

    public HeadlessPipelineTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public async Task HeadlessVerifier_ReceivesDecodesCompositesBackgroundAndRunsTeleport()
    {
        string model = Path.Combine(AppContext.BaseDirectory, "Assets", "Models", "rvm_mobilenetv3_fp32.onnx");
        Assert.True(File.Exists(model), $"Missing test model: {model}");

        using var jpegFrame = new Mat(480, 640, MatType.CV_8UC3, new Scalar(40, 80, 190));
        Cv2.Rectangle(jpegFrame, new Rect(240, 110, 150, 300), new Scalar(30, 40, 215), -1);
        Cv2.Circle(jpegFrame, new Point(315, 90), 45, new Scalar(60, 120, 225), -1);
        Cv2.ImEncode(".jpg", jpegFrame, out var jpeg);

        string backgroundPath = Path.Combine(_root, "background.png");
        using (var background = new Mat(720, 1280, MatType.CV_8UC3, new Scalar(30, 140, 220)))
            Cv2.ImWrite(backgroundPath, background);

        var result = await HeadlessPipelineVerifier.RunAsync(
            jpeg, model, backgroundPath, teleportStyleId: "blink", useGpu: false);

        Assert.Equal(OutputFormat.BufferSize, result.Frame.Length);
        Assert.Equal(OutputFormat.BufferSize, result.HiddenFrame.Length);
        Assert.Contains(result.Frame, b => b != 0);
        Assert.Equal(result.BackgroundFrame, result.HiddenFrame);
        Assert.Equal("blink", result.TeleportStyleId);
        Assert.False(string.IsNullOrWhiteSpace(result.Provider));
        Assert.True(result.FramesSent >= 2);

        string output = Path.Combine(_root, "frame.png");
        HeadlessPipelineVerifier.SavePng(result.Frame, output);
        using var saved = Cv2.ImRead(output, ImreadModes.Color);
        Assert.False(saved.Empty());
        Assert.Equal(OutputFormat.Width, saved.Width);
        Assert.Equal(OutputFormat.Height, saved.Height);
    }

    [Fact]
    public async Task HeadlessVerifier_WithoutBackground_LeavesIdleFramesUntouchedAndTeleportsOverTheRoom()
    {
        string model = Path.Combine(AppContext.BaseDirectory, "Assets", "Models", "rvm_mobilenetv3_fp32.onnx");

        using var jpegFrame = new Mat(480, 640, MatType.CV_8UC3, new Scalar(40, 80, 190));
        Cv2.Rectangle(jpegFrame, new Rect(240, 110, 150, 300), new Scalar(30, 40, 215), -1);
        Cv2.ImEncode(".jpg", jpegFrame, out var jpeg);
        var composed = new byte[OutputFormat.BufferSize];
        using (var composer = new FrameComposer())
            Assert.True(composer.Compose(jpeg, 0, false, composed));

        string roomPath = Path.Combine(_root, "room.png");
        using (var room = new Mat(720, 1280, MatType.CV_8UC3, new Scalar(120, 160, 60)))
            Cv2.ImWrite(roomPath, room);

        var result = await HeadlessPipelineVerifier.RunAsync(
            jpeg, model, backgroundPath: null, teleportStyleId: "blink", useGpu: false, roomPath: roomPath);

        Assert.Equal(composed, result.IdleFrame);
        Assert.False(result.MattedWhileIdle);
        Assert.Equal(result.BackgroundFrame, result.HiddenFrame);
        Assert.Equal(new byte[] { 120, 160, 60 }, result.HiddenFrame[..3]);
    }

    [Theory]
    [InlineData("rinnegan")]
    [InlineData("izanagi")]
    public async Task HeadlessVerifier_RunsTheMadaraStylesToTheHiddenBackground(string styleId)
    {
        string model = Path.Combine(AppContext.BaseDirectory, "Assets", "Models", "rvm_mobilenetv3_fp32.onnx");

        using var jpegFrame = new Mat(480, 640, MatType.CV_8UC3, new Scalar(40, 80, 190));
        Cv2.Rectangle(jpegFrame, new Rect(240, 110, 150, 300), new Scalar(30, 40, 215), -1);
        Cv2.Circle(jpegFrame, new Point(315, 90), 45, new Scalar(60, 120, 225), -1);
        Cv2.ImEncode(".jpg", jpegFrame, out var jpeg);

        string backgroundPath = Path.Combine(_root, "background.png");
        using (var background = new Mat(720, 1280, MatType.CV_8UC3, new Scalar(30, 140, 220)))
            Cv2.ImWrite(backgroundPath, background);

        var result = await HeadlessPipelineVerifier.RunAsync(jpeg, model, backgroundPath, teleportStyleId: styleId, useGpu: false);

        Assert.Equal(styleId, result.TeleportStyleId);
        Assert.Equal(OutputFormat.BufferSize, result.Frame.Length);
        Assert.Equal(result.BackgroundFrame, result.HiddenFrame);
    }

    [Fact]
    public async Task HeadlessVerifier_WithoutBackgroundOrRoom_IsRejected() =>
        await Assert.ThrowsAsync<ArgumentException>(() => HeadlessPipelineVerifier.RunAsync(
            [1], Path.Combine(AppContext.BaseDirectory, "Assets", "Models", "rvm_mobilenetv3_fp32.onnx"), backgroundPath: null));

    [Fact]
    public void Localization_EmbeddedNewLinuxStringsExist()
    {
        string text = Loc.T("VirtualCam.LinuxMissing");
        Assert.NotEqual("VirtualCam.LinuxMissing", text);
        Assert.Contains("v4l2loopback", text, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual("Settings.StartWithSystem", Loc.T("Settings.StartWithSystem"));
    }

    [Fact]
    public void Localization_AllElevenLanguagesContainNewLinuxKeys()
    {
        string? original = Loc.Culture.Name;
        string[] keys =
        [
            "VirtualCam.LinuxMissing",
            "Settings.StartWithSystem",
            "Help.LinuxVirtualCamPick",
            "Help.LinuxLocalCameraPrivacy",
        ];

        try
        {
            Assert.Equal(11, Loc.Languages.Count);
            foreach (var language in Loc.Languages)
            {
                Loc.SetLanguage(language.Code);
                foreach (var key in keys)
                {
                    string text = Loc.T(key);
                    Assert.False(string.IsNullOrWhiteSpace(text), $"{language.Code}: empty {key}");
                    Assert.NotEqual(key, text);
                }
            }
        }
        finally
        {
            Loc.SetLanguage(original is "en" or "de" or "pl" ? original : "en");
        }
    }

    [Fact]
    public void Localization_RefreshNotifiesWpfAndAvaloniaIndexerBindings()
    {
        string? original = Loc.Culture.Name;
        var names = new List<string?>();
        void Handler(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => names.Add(e.PropertyName);
        LocSource.Instance.PropertyChanged += Handler;
        try
        {
            Loc.Initialize("en");
            Loc.SetLanguage("de");
            Assert.Contains("Item[]", names);
            Assert.Contains("Item", names);
        }
        finally
        {
            LocSource.Instance.PropertyChanged -= Handler;
            Loc.SetLanguage(original is "en" or "de" or "pl" ? original : "en");
        }
    }
}
