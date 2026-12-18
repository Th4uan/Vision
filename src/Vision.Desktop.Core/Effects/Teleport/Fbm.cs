namespace Vision.Desktop.Core.Effects.Teleport;

public sealed class Fbm
{
    private readonly (float[,] Grid, float X, float Y)[] _layers;

    public Fbm(float frequencyX, float frequencyY, int octaves, int seed)
    {
        _layers = new (float[,], float, float)[octaves];
        for (int octave = 0; octave < octaves; octave++)
        {
            float fx = frequencyX * (1 << octave);
            float fy = frequencyY * (1 << octave);
            var random = new Random(seed + octave);
            var grid = new float[(int)fy + 3, (int)fx + 3];
            for (int y = 0; y < grid.GetLength(0); y++)
                for (int x = 0; x < grid.GetLength(1); x++)
                    grid[y, x] = (float)random.NextDouble();
            _layers[octave] = (grid, fx, fy);
        }
    }

    public float At(float u, float v)
    {
        float result = 0f, amplitude = 1f, total = 0f;
        foreach (var (grid, fx, fy) in _layers)
        {
            result += Sample(grid, u * fx, v * fy) * amplitude;
            total += amplitude;
            amplitude *= 0.5f;
        }
        return result / total;
    }

    private static float Sample(float[,] grid, float gx, float gy)
    {
        int x0 = (int)MathF.Floor(gx);
        int y0 = (int)MathF.Floor(gy);
        float tx = Fade(gx - x0);
        float ty = Fade(gy - y0);
        x0 = Math.Clamp(x0, 0, grid.GetLength(1) - 2);
        y0 = Math.Clamp(y0, 0, grid.GetLength(0) - 2);
        float upper = grid[y0, x0] * (1 - tx) + grid[y0, x0 + 1] * tx;
        float lower = grid[y0 + 1, x0] * (1 - tx) + grid[y0 + 1, x0 + 1] * tx;
        return upper * (1 - ty) + lower * ty;
    }

    private static float Fade(float t) => t * t * (3 - 2 * t);
}
