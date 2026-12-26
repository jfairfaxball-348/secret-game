namespace SecretGame.Core.Flow;

/// <summary>
/// How much light the fluid casts on the ground around it, on a coarse map of 4 x 4 cells to a value. Nothing in the simulation
/// depends on it. It follows the fluid slowly, so that light swells and fades where the fluid itself comes and goes at once.
/// </summary>
public sealed class NearLight
{
    public const int Coarse = 4;
    /// <summary>Fluid this deep, in metres, gives all the light it can.</summary>
    private const float Full = 0.5f;

    private readonly FlowGrid _grid;
    private readonly float[] _light, _height, _scratch;
    public int Width { get; }
    public int Height { get; }

    public NearLight(FlowGrid grid)
    {
        _grid = grid;
        (Width, Height) = (grid.Width / Coarse, grid.Height / Coarse);
        _light = new float[Width * Height];
        _height = new float[Width * Height];
        _scratch = new float[Width * Height];
        Follow(1f);
    }

    /// <summary>How much light falls at a place of the coarse map, about 0 to 1, and how high the fluid is that gives it.</summary>
    public (float Light, float Height) this[int x, int y]
    {
        get
        {
            float light = _light[y * Width + x];
            return (light, light > 1e-4f ? _height[y * Width + x] / light : _grid.Ground[_grid.At(x * Coarse, y * Coarse)]);
        }
    }

    /// <summary>Moves towards what the fluid gives now, by a share from 0 to 1.</summary>
    public void Follow(float share)
    {
        Spread(_light, share, tall: false);
        Spread(_height, share, tall: true);
    }

    private void Spread(float[] map, float share, bool tall)
    {
        float[] now = System.Buffers.ArrayPool<float>.Shared.Rent(map.Length);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float sum = 0f;
                for (int j = 0; j < Coarse; j++)
                {
                    int i = _grid.At(x * Coarse, y * Coarse + j);
                    for (int k = 0; k < Coarse; k++, i++)
                    {
                        float depth = _grid.Depth[i];
                        if (depth <= 0.01f) continue;
                        float gives = MathF.Min(depth / Full, 1f);
                        sum += tall ? gives * (_grid.Ground[i] + depth) : gives;
                    }
                }
                now[y * Width + x] = sum / (Coarse * Coarse);
            }
        // Three soft passes of one value each way reach about 5 m.
        for (int pass = 0; pass < 3; pass++)
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    _scratch[i] = 0.25f * (now[x > 0 ? i - 1 : i] + now[x < Width - 1 ? i + 1 : i]) + 0.5f * now[i];
                }
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    now[i] = 0.25f * (_scratch[y > 0 ? i - Width : i] + _scratch[y < Height - 1 ? i + Width : i]) + 0.5f * _scratch[i];
                }
        }
        for (int i = 0; i < map.Length; i++) map[i] += share * (now[i] - map[i]);
        System.Buffers.ArrayPool<float>.Shared.Return(now);
    }
}
