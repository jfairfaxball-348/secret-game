namespace SecretGame.Core.Flow;

/// <summary>
/// What is around a place, on a coarse map of 4 x 4 cells to a value: how much light the fluid near by casts on it, and how high
/// the land around it stands, near and further off, which tells a hollow from a ridge. Nothing in the simulation depends on it.
/// It follows slowly, so that light swells and fades where the fluid itself comes and goes at once.
/// </summary>
public sealed class Surroundings
{
    public const int Coarse = 4;
    /// <summary>Fluid this deep, in metres, gives all the light it can.</summary>
    private const float Full = 0.5f;

    private readonly FlowGrid _grid;
    private readonly float[] _light, _lightHeight, _near, _wide, _now, _nowHeight, _scratch;
    /// <summary>For a land that ends before its grid does: how much land there is in each place, and how much counts there after everything was made soft, near and further around.</summary>
    private readonly float[]? _solid, _solidNear, _solidWide;
    public int Width { get; }
    public int Height { get; }

    public Surroundings(FlowGrid grid)
    {
        _grid = grid;
        (Width, Height) = (grid.Width / Coarse, grid.Height / Coarse);
        float[] Map() => new float[Width * Height];
        (_light, _lightHeight, _near, _wide, _now, _nowHeight, _scratch) = (Map(), Map(), Map(), Map(), Map(), Map(), Map());
        if (grid.Brink != null)
        {
            _solid = Map();
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    if (grid.Is(x, y)) _solid[y / Coarse * Width + x / Coarse] += 1f / (Coarse * Coarse);
            _solidNear = (float[])_solid.Clone();
            Soften(_solidNear, 1);
            _solidWide = (float[])_solidNear.Clone();
            for (int pass = 0; pass < 3; pass++) Soften(_solidWide, 3);
        }
        Follow(1f);
    }

    /// <summary>Moves the light towards what the fluid gives now, by a share from 0 to 1, and looks at the land again.</summary>
    public void Follow(float share)
    {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float light = 0f, tall = 0f, surface = 0f;
                for (int j = 0; j < Coarse; j++)
                {
                    int i = _grid.At(x * Coarse, y * Coarse + j);
                    for (int k = 0; k < Coarse; k++, i++)
                    {
                        float depth = _grid.Depth[i], top = _grid.Ground[i] + depth;
                        if (_solid != null && !_grid.Is(x * Coarse + k, y * Coarse + j)) continue;
                        surface += top;
                        if (depth <= 0.01f) continue;
                        float gives = MathF.Min(depth / Full, 1f);
                        light += gives;
                        tall += gives * top;
                    }
                }
                const float each = 1f / (Coarse * Coarse);
                int p = y * Width + x;
                (_now[p], _nowHeight[p], _near[p]) = (light * each, tall * each, surface * each);
            }
        // Three soft passes reach about 5 m.
        for (int pass = 0; pass < 3; pass++)
        {
            Soften(_now, 1);
            Soften(_nowHeight, 1);
        }
        for (int i = 0; i < _light.Length; i++)
        {
            _light[i] += share * (_now[i] - _light[i]);
            _lightHeight[i] += share * (_nowHeight[i] - _lightHeight[i]);
        }
        Soften(_near, 1);
        Array.Copy(_near, _wide, _near.Length);
        for (int pass = 0; pass < 3; pass++) Soften(_wide, 3);
        if (_solid == null) return;
        // Only land counts. Out over the void it is as if the nearest went on, and far out there is nothing.
        for (int i = 0; i < _near.Length; i++)
        {
            _wide[i] = _solidWide![i] > 0.004f ? _wide[i] / _solidWide[i] : 0f;
            _near[i] = _solidNear![i] > 0.01f ? _near[i] / _solidNear[i] : _wide[i];
        }
    }

    /// <summary>Four numbers for each place of the coarse map: light, the height of the fluid that gives it, height of the land near by, and of that further around.</summary>
    public void Write(Span<float> into)
    {
        for (int i = 0, p = 0; i < _light.Length; i++, p += 4)
        {
            into[p] = _light[i];
            into[p + 1] = _light[i] > 1e-4f ? _lightHeight[i] / _light[i] : _near[i];
            into[p + 2] = _near[i];
            into[p + 3] = _wide[i];
        }
    }

    private void Soften(float[] map, int reach)
    {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                _scratch[i] = 0.25f * (map[i - Math.Min(x, reach)] + map[i + Math.Min(Width - 1 - x, reach)]) + 0.5f * map[i];
            }
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                map[i] = 0.25f * (_scratch[i - Math.Min(y, reach) * Width] + _scratch[i + Math.Min(Height - 1 - y, reach) * Width]) + 0.5f * _scratch[i];
            }
    }
}
