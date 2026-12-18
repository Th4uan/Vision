using Android.Runtime;

using AndroidX.Camera.Core;
using AndroidX.Camera.Core.ResolutionSelector;
using AndroidX.Camera.Lifecycle;
using AndroidX.Camera.View;
using AndroidX.Core.Content;
using AndroidX.Lifecycle;

using Java.Util.Concurrent;

using Microsoft.Maui.Handlers;

using Vision.Mobile.Camera;

using Range = Android.Util.Range;

namespace Vision.Mobile.Platforms.Camera;

public class CameraPreviewHandler : ViewHandler<CameraPreview, PreviewView>
{
    private ProcessCameraProvider? _provider;
    private Preview? _preview;
    private ImageAnalysis? _analysis;
    private ICamera? _camera;
    private Range? _frameRate;
    private bool _frameRateChecked;
    private readonly IExecutorService _analysisExecutor = Executors.NewSingleThreadExecutor()!;
    private bool _disconnected;

    public CameraPreviewHandler() : base(ViewHandler.ViewMapper) { }

    protected override PreviewView CreatePlatformView()
        => new PreviewView(MauiContext!.Context!);

    protected override void ConnectHandler(PreviewView platformView)
    {
        base.ConnectHandler(platformView);
        VirtualView.RebindRequested += Rebind;
        VirtualView.ZoomRequested += ApplyZoom;
        VirtualView.RotationRequested += ApplyRotation;
        platformView.SetOnTouchListener(new FocusListener(this, new Android.Views.ScaleGestureDetector(MauiContext!.Context!, new PinchListener(this))));

        var context = MauiContext!.Context!;
        var executor = ContextCompat.GetMainExecutor(context);
        var future = ProcessCameraProvider.GetInstance(context);

        future.AddListener(new Java.Lang.Runnable(() =>
        {
            if (_disconnected) return;

            _provider = future.Get()!.JavaCast<ProcessCameraProvider>()!;
            Bind();
        }), executor);
    }

    private Preview CreatePreview()
    {
        var builder = new Preview.Builder();
        if (_frameRate is not null)
            builder.SetTargetFrameRate(_frameRate);
        var preview = builder.Build()!.JavaCast<Preview>()!;
        preview.SetSurfaceProvider(ContextCompat.GetMainExecutor(MauiContext!.Context!), PlatformView.SurfaceProvider);
        return preview;
    }

    private ImageAnalysis CreateAnalysis()
    {
        var (w, h) = VirtualView.ScanMode ? (1280, 720) : (CameraSettings.Resolution.Width, CameraSettings.Resolution.Height);

        var resolution = new ResolutionSelector.Builder()
            .SetResolutionStrategy(new ResolutionStrategy(
                new Android.Util.Size(w, h),
                ResolutionStrategy.FallbackRuleClosestHigherThenLower))!
            .Build()!;

        var builder = new ImageAnalysis.Builder()
            .SetResolutionSelector(resolution)!
            .SetBackpressureStrategy(ImageAnalysis.StrategyKeepOnlyLatest)!;
        var analysis = builder.Build()!.JavaCast<ImageAnalysis>()!;

        Action<string>? onCode = VirtualView.ScanMode ? code => VirtualView?.RaiseCodeDetected(code) : null;
        analysis.SetAnalyzer(
            _analysisExecutor,
            new FrameAnalyzer((jpeg, rotation) => VirtualView?.RaiseFrameReady(jpeg, rotation), onCode));

        return analysis;
    }

    private void Rebind()
    {
        _frameRate = null;
        _frameRateChecked = false;
        Bind();
    }

    private void Bind()
    {
        if (_disconnected || _provider is null || VirtualView is null) return;

        var selector = VirtualView.UseFrontCamera
            ? CameraSelector.DefaultFrontCamera!
            : CameraSelector.DefaultBackCamera!;

        _preview = CreatePreview();
        _analysis = CreateAnalysis();

        _provider.UnbindAll();
        _camera = _provider.BindToLifecycle(
            (ILifecycleOwner)Platform.CurrentActivity!, selector, _preview, _analysis);
        ApplyZoom();

        if (_frameRateChecked || VirtualView.ScanMode || CameraSettings.FrameRate <= 30) return;

        _frameRateChecked = true;
        _frameRate = PickFrameRate(_camera, CameraSettings.FrameRate);
        if (_frameRate is not null)
            Bind();
    }

    private Range? PickFrameRate(ICamera? camera, int fps)
    {
        if (camera is null) return null;

        try
        {
            if (camera.CameraInfo.SupportedFrameRateRanges is not System.Collections.IEnumerable supported) return null;

            var ranges = new List<Range>();
            foreach (var item in supported)
                if ((item as Range ?? (item as Java.Lang.Object)?.JavaCast<Range>()) is { } range)
                    ranges.Add(range);

            return ranges
                .Where(r => Upper(r) == fps)
                .OrderByDescending(Lower)
                .FirstOrDefault();
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    private static int Lower(Range range) => ((Java.Lang.Integer)range.Lower!).IntValue();

    private static int Upper(Range range) => ((Java.Lang.Integer)range.Upper!).IntValue();

    private void ApplyRotation()
    {
        if (PlatformView?.Display is not { } display) return;

        try
        {
            var rotation = (int)display.Rotation;
            if (_analysis is not null) _analysis.TargetRotation = rotation;
            if (_preview is not null) _preview.TargetRotation = rotation;
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    private void ApplyZoom()
    {
        if (_camera is null || VirtualView is null || VirtualView.ScanMode) return;

        try
        {
            _camera.CameraControl.SetLinearZoom((float)VirtualView.Zoom);
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    internal void Pinch(float factor)
    {
        if (VirtualView is null || VirtualView.ScanMode) return;

        VirtualView.RaiseZoomChanged(VirtualView.Zoom + (factor - 1f) * 0.6);
        ApplyZoom();
    }

    internal void Focus(PreviewView view, float x, float y)
    {
        if (_camera is null || VirtualView?.ScanMode != false) return;

        try
        {
            var point = view.MeteringPointFactory.CreatePoint(x, y);
            var action = new FocusMeteringAction.Builder(point)
                .SetAutoCancelDuration(3, TimeUnit.Seconds!)!
                .Build()!;
            _camera.CameraControl.StartFocusAndMetering(action);
            VirtualView.RaiseFocused(x / Math.Max(1, view.Width), y / Math.Max(1, view.Height));
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    protected override void DisconnectHandler(PreviewView platformView)
    {
        _disconnected = true;
        VirtualView.RebindRequested -= Rebind;
        VirtualView.ZoomRequested -= ApplyZoom;
        VirtualView.RotationRequested -= ApplyRotation;
        platformView.SetOnTouchListener(null);
        _provider?.UnbindAll();
        _analysis?.ClearAnalyzer();
        _analysisExecutor.Shutdown();
        base.DisconnectHandler(platformView);
    }

    private sealed class FocusListener(CameraPreviewHandler handler, Android.Views.ScaleGestureDetector pinch)
        : Java.Lang.Object, Android.Views.View.IOnTouchListener
    {
        private bool _pinched;

        public bool OnTouch(Android.Views.View? view, Android.Views.MotionEvent? e)
        {
            if (e is null) return true;

            pinch.OnTouchEvent(e);
            if (e.PointerCount > 1 || pinch.IsInProgress)
                _pinched = true;

            if (e.ActionMasked == Android.Views.MotionEventActions.Up)
            {
                if (!_pinched && view is PreviewView preview)
                    handler.Focus(preview, e.GetX(), e.GetY());
                _pinched = false;
            }
            return true;
        }
    }

    private sealed class PinchListener(CameraPreviewHandler handler) : Android.Views.ScaleGestureDetector.SimpleOnScaleGestureListener
    {
        public override bool OnScale(Android.Views.ScaleGestureDetector detector)
        {
            handler.Pinch(detector.ScaleFactor);
            return true;
        }
    }
}
