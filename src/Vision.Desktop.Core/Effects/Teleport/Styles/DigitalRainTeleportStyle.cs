using System.Diagnostics;
using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class DigitalRainTeleportStyle : ITeleportStyle
{
    private const double Duration = 2.4;
    private const float CoverLength = 0.55f;
    private const float EdgeOutLength = 0.1f;
    private const float DissolveFrom = 0.6f;
    private const float DissolveLength = 0.4f;
    private const float DripFrom = 0.15f;
    private const float RainIn = 0.15f;
    private const float RainOutFrom = 0.75f;
    private const float RevealNoise = 0.45f;
    private const float RevealRows = 0.45f;
    private const float RevealColumns = 0.1f;
    private const float RevealSharpness = 10f;
    private const float RevealOvershoot = 1.12f;
    private const int NoiseColumns = 9;
    private const int NoiseRows = 5;
    private const double RainColumns = 0.75;
    private const float RainBrightness = 0.55f;
    private const float RainHeadBrightness = 0.7f;
    private const float GlyphRefresh = 0.05f;
    private const float CellGain = 1.9f;
    private const float DripDecay = 0.84f;
    private const float HotFrom = 0.75f;
    private const int CellWidth = 8;
    private const int CellHeight = 11;
    private const int MaxDrip = 14;
    private const string Characters = "0123456789ABCDEFGHKLMNPRSTUXZ=+*<>:";

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int Columns = W / CellWidth;
    private const int Rows = (H + CellHeight - 1) / CellHeight;
    private const int Cells = Columns * Rows;

    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly List<Mat> _glyphs = [];
    private readonly Mat _texture = new(Rows * CellHeight, W, MatType.CV_8UC1, Scalar.All(0));
    private readonly Mat _textureF = new();
    private readonly Mat _textureBlur = new();
    private readonly Mat _dilate = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
    private readonly CLAHE _clahe = Cv2.CreateCLAHE(2.5, new Size(8, 8));
    private readonly Mat _gray = new();
    private readonly Mat _grayF = new();
    private readonly Mat _edges = new();
    private readonly Mat _edgesF = new();
    private readonly Mat _inside = new();
    private readonly Mat _intensity = new();
    private readonly Mat _cellsMat = new(Rows, Columns, MatType.CV_32FC1);
    private readonly Mat _hotMat = new(Rows, Columns, MatType.CV_32FC1);
    private readonly Mat _maskMat = new();
    private readonly Mat _coverMat = new(Rows, Columns, MatType.CV_32FC1);
    private readonly Mat _coverUp = new();
    private readonly Mat _keep = new();
    private readonly Mat _cellsUp = new();
    private readonly Mat _hotUp = new();
    private readonly Mat _blue = new();
    private readonly Mat _green = new();
    private readonly Mat _red = new();
    private readonly Mat _merged = new();
    private readonly Mat _code = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private readonly Glow _glow = new();

    private readonly float[] _cells = new float[Cells];
    private readonly float[] _source = new float[Cells];
    private readonly float[] _hot = new float[Cells];
    private readonly float[] _threshold = new float[Cells];
    private readonly float[] _maskCells = new float[Cells];
    private readonly float[] _cover = new float[Cells];
    private readonly float[] _edge = new float[Cells];
    private readonly float[] _noise = new float[Cells];
    private readonly float[] _columnDelay = new float[Columns];
    private readonly float[] _drip = new float[Columns];
    private readonly (float Phase, float Speed)[] _streams = new (float, float)[Columns];
    private readonly (bool Active, float Speed, float Offset, float Length)[] _rain = new (bool, float, float, float)[Columns];

    private bool _ready;
    private volatile bool _needsMeasure = true;
    private volatile bool _appearing;
    private PersonBounds _bounds = PersonBounds.Default;

    public DigitalRainTeleportStyle()
    {
        foreach (char c in Characters)
        {
            using var glyph = new Mat(CellHeight, CellWidth, MatType.CV_8UC1, Scalar.All(0));
            Cv2.PutText(glyph, c.ToString(), new Point(0, CellHeight - 2), HersheyFonts.HersheyPlain, 0.75, Scalar.All(255), 1, LineTypes.AntiAlias);
            var mirrored = new Mat();
            Cv2.Flip(glyph, mirrored, FlipMode.Y);
            _glyphs.Add(mirrored);
        }

        for (int i = 0; i < Cells; i++)
            DrawGlyph(i);
        Seed();
    }

    public string Id => "rain";
    public string Name => Loc.T("Style.Rain");
    public string Glyph => "🔢";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
        _appearing = appearing;
        Seed();
        _clock.Restart();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        float p = frame.Progress;
        float time = (float)_clock.Elapsed.TotalSeconds;

        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _needsMeasure = false;
        }

        RefreshGlyphs();
        MeasureIntensity(person, weights);
        BuildCover(p);
        BuildCells(p, time);
        RenderCode();
        HideCovered(weights);

        _ready = true;
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        Cv2.Add(output, _code, output);
        _glow.AddTo(output, _code, 6);
    }

    private void MeasureIntensity(Mat person, Mat weights)
    {
        Cv2.CvtColor(person, _gray, ColorConversionCodes.BGR2GRAY);
        _clahe.Apply(_gray, _gray);
        Cv2.Canny(_gray, _edges, 50, 130);
        Cv2.Dilate(_edges, _edges, _dilate);
        _gray.ConvertTo(_grayF, MatType.CV_32F, 1.0 / 255);
        _edges.ConvertTo(_edgesF, MatType.CV_32F, 1.0 / 255);

        Cv2.Threshold(weights, _inside, 0.5, 255, ThresholdTypes.Binary);
        _inside.ConvertTo(_inside, MatType.CV_8UC1);
        Cv2.MinMaxLoc(_grayF, out double min, out double max, out _, out _, _inside);
        if (max - min > 0.05)
            _grayF.ConvertTo(_grayF, -1, 0.75 / (max - min), 0.25 - min * 0.75 / (max - min));

        Cv2.Multiply(_grayF, _grayF, _grayF);
        Cv2.AddWeighted(_grayF, 1.0, _edgesF, 0.8, 0, _intensity);
        Cv2.Threshold(_intensity, _intensity, 1, 1, ThresholdTypes.Trunc);
        Cv2.Multiply(_intensity, weights, _intensity);
        Cv2.Resize(_intensity, _cellsMat, new Size(Columns, Rows), 0, 0, InterpolationFlags.Area);
        Marshal.Copy(_cellsMat.Data, _cells, 0, Cells);

        Cv2.Resize(weights, _maskMat, new Size(Columns, Rows), 0, 0, InterpolationFlags.Area);
        Marshal.Copy(_maskMat.Data, _maskCells, 0, Cells);
    }

    private void BuildCover(float p)
    {
        float covered = Math.Clamp(p / CoverLength, 0f, 1f);
        bool appearing = _appearing;
        float sweep = (appearing ? 1f - covered : covered) * RevealOvershoot;
        float edgeStrength = sweep > 0f ? 1f - Smooth((p - CoverLength) / EdgeOutLength) : 0f;
        float top = _bounds.Top;
        float span = Math.Max(_bounds.Height, 1f);

        for (int i = 0; i < Cells; i++)
        {
            float y = (i / Columns) * CellHeight + CellHeight / 2f;
            float row = Math.Clamp((y - top) / span, 0f, 1f);
            float delay = RevealNoise * _noise[i] + RevealRows * row + RevealColumns * _columnDelay[i % Columns];
            float distance = (sweep - delay) * RevealSharpness;
            float reached = Math.Clamp(distance, 0f, 1f);
            _cover[i] = appearing ? 1f - reached : reached;
            float edge = distance - 0.3f;
            _edge[i] = MathF.Exp(-edge * edge * 4f) * _maskCells[i] * edgeStrength;
        }

        Marshal.Copy(_cover, 0, _coverMat.Data, Cells);
    }

    private void HideCovered(Mat weights)
    {
        Cv2.Resize(_coverMat, _coverUp, new Size(Columns * CellWidth, Rows * CellHeight), 0, 0, InterpolationFlags.Linear);
        using var visible = new Mat(_coverUp, new Rect(0, 0, W, H));
        visible.ConvertTo(_keep, MatType.CV_32F, -1.0, 1.0);
        Cv2.Multiply(weights, _keep, weights);
    }

    private void BuildCells(float p, float time)
    {
        float dissolve = Smooth((p - DissolveFrom) / DissolveLength);
        float dripGrowth = Smooth((p - DripFrom) / (CoverLength - DripFrom + 0.15f)) + dissolve;
        float rainStrength = Smooth(p / RainIn) * (1f - Smooth((p - RainOutFrom) / (1f - RainOutFrom)));

        for (int i = 0; i < Cells; i++)
        {
            var (phase, speed) = _streams[i % Columns];
            float flow = phase - (i / Columns) * 0.05f + time * speed;
            flow -= MathF.Floor(flow);
            float fade = Math.Clamp((_threshold[i] - dissolve) * 5f, 0f, 1f);
            float code = Math.Min(_cells[i] * CellGain, 1f) * (0.6f + 0.4f * flow * flow) * _cover[i];
            _source[i] = Math.Max(code, _edge[i] * 0.6f) * fade;
        }

        for (int column = 0; column < Columns; column++)
        {
            int length = (int)(_drip[column] * dripGrowth);
            for (int row = Rows - 1; row >= 0; row--)
            {
                int i = row * Columns + column;
                float value = _source[i];
                float decay = 1f;
                for (int k = 1; k <= length && row - k >= 0; k++)
                {
                    decay *= DripDecay;
                    value = Math.Max(value, _source[i - k * Columns] * decay);
                }
                _cells[i] = value;
                _hot[i] = Math.Max(value > HotFrom ? (value - HotFrom) * 3f : 0f, _edge[i] * 0.45f);
            }

            var rain = _rain[column];
            if (!rain.Active || rainStrength <= 0) continue;

            for (int drop = 0; drop < 2; drop++)
            {
                float head = (rain.Offset + drop * (Rows + 30) / 2f + time * rain.Speed) % (Rows + 30) - 15;
                for (int row = 0; row < Rows; row++)
                {
                    float distance = head - row;
                    if (distance < 0 || distance > rain.Length) continue;

                    int i = row * Columns + column;
                    float value = (1f - distance / rain.Length) * RainBrightness * rainStrength;
                    _cells[i] = Math.Max(_cells[i], value);
                    if (distance < 1)
                        _hot[i] = Math.Max(_hot[i], RainHeadBrightness * rainStrength);
                }
            }
        }

        Marshal.Copy(_cells, 0, _cellsMat.Data, Cells);
        Marshal.Copy(_hot, 0, _hotMat.Data, Cells);
    }

    private void RenderCode()
    {
        var size = new Size(Columns * CellWidth, Rows * CellHeight);
        Cv2.Resize(_cellsMat, _cellsUp, size, 0, 0, InterpolationFlags.Nearest);
        Cv2.Resize(_hotMat, _hotUp, size, 0, 0, InterpolationFlags.Nearest);
        _texture.ConvertTo(_textureF, MatType.CV_32F, 1.0 / 255);
        Cv2.GaussianBlur(_textureF, _textureBlur, new Size(0, 0), 2.0);
        Cv2.AddWeighted(_textureF, 0.8, _textureBlur, 0.9, 0, _textureF);
        Cv2.Threshold(_textureF, _textureF, 1, 1, ThresholdTypes.Trunc);
        Cv2.Multiply(_cellsUp, _textureF, _cellsUp);
        Cv2.Multiply(_hotUp, _textureF, _hotUp);

        Cv2.AddWeighted(_cellsUp, 70, _hotUp, 185, 0, _blue);
        Cv2.AddWeighted(_cellsUp, 255, _hotUp, 220, 0, _green);
        Cv2.AddWeighted(_cellsUp, 90, _hotUp, 165, 0, _red);
        Cv2.Merge([_blue, _green, _red], _merged);

        using var visible = new Mat(_merged, new Rect(0, 0, W, H));
        visible.ConvertTo(_code, MatType.CV_8UC3);
    }

    private void RefreshGlyphs()
    {
        int count = (int)(Cells * GlyphRefresh);
        for (int n = 0; n < count; n++)
            DrawGlyph(_random.Next(Cells));
    }

    private void DrawGlyph(int index)
    {
        int column = index % Columns;
        int row = index / Columns;
        using var cell = new Mat(_texture, new Rect(column * CellWidth, row * CellHeight, CellWidth, CellHeight));
        _glyphs[_random.Next(_glyphs.Count)].CopyTo(cell);
    }

    private void Seed()
    {
        SeedNoise();
        for (int i = 0; i < Cells; i++)
        {
            int row = i / Columns;
            _threshold[i] = 0.75f * (float)_random.NextDouble() + 0.25f * (1f - (float)row / Rows);
        }

        for (int column = 0; column < Columns; column++)
        {
            _drip[column] = _random.NextDouble() < 0.65 ? Next(2f, MaxDrip) : Next(0f, 2f);
            _streams[column] = ((float)_random.NextDouble(), Next(0.6f, 1.6f));
            _columnDelay[column] = (float)_random.NextDouble();
            _rain[column] = (_random.NextDouble() < RainColumns, Next(8f, 22f), Next(0f, Rows + 30f), Next(8f, 24f));
        }
    }

    private void SeedNoise()
    {
        var grid = new float[NoiseRows + 2, NoiseColumns + 2];
        for (int y = 0; y < NoiseRows + 2; y++)
            for (int x = 0; x < NoiseColumns + 2; x++)
                grid[y, x] = (float)_random.NextDouble();

        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < Cells; i++)
        {
            float gx = (float)(i % Columns) / Columns * NoiseColumns;
            float gy = (float)(i / Columns) / Rows * NoiseRows;
            int x0 = (int)gx, y0 = (int)gy;
            float fx = Easing.Smooth(gx - x0), fy = Easing.Smooth(gy - y0);
            float upper = grid[y0, x0] * (1 - fx) + grid[y0, x0 + 1] * fx;
            float lower = grid[y0 + 1, x0] * (1 - fx) + grid[y0 + 1, x0 + 1] * fx;
            _noise[i] = upper * (1 - fy) + lower * fy;
            min = Math.Min(min, _noise[i]);
            max = Math.Max(max, _noise[i]);
        }

        float range = Math.Max(max - min, 1e-3f);
        for (int i = 0; i < Cells; i++)
            _noise[i] = (_noise[i] - min) / range;
    }

    private static float Smooth(float t) => Easing.Smooth(Math.Clamp(t, 0f, 1f));

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Dispose()
    {
        foreach (var glyph in _glyphs)
            glyph.Dispose();
        _clahe.Dispose();
        foreach (var mat in new[] { _texture, _textureF, _textureBlur, _dilate, _gray, _grayF, _edges, _edgesF, _inside, _intensity, _cellsMat, _hotMat, _maskMat, _coverMat, _coverUp, _keep, _cellsUp, _hotUp, _blue, _green, _red, _merged, _code })
            mat.Dispose();
        _glow.Dispose();
    }
}
