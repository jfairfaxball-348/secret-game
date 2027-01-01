using SecretGame.Core.Util;

namespace SecretGame.Core.Flow;

/// <summary>
/// Droplets thrown up where fluid lands hard. Each one is thrown once and from then on only falls, so where, when and how it was
/// thrown is all there is to know about it, and a shader can work out the rest at any moment, or slowed down, or backwards.
/// Like <see cref="Drift"/> they are only there to be seen: no fluid is taken for them, and they are not saved.
/// </summary>
public sealed class Spray
{
    /// <summary>The most droplets at one time. The oldest make room for new ones.</summary>
    public const int Most = 4096;

    /// <summary>Numbers for each droplet: position when thrown (3), time of it, velocity (3), radius, then seconds until it lands, a number of its own from 0 to 1, and two spare.</summary>
    public const int Stride = 12;

    /// <summary>Droplets for each m³ a second that lands, a second, at full strength.</summary>
    private const float PerFlow = 34f;
    private const float LongestLife = 3f;

    private readonly Land _land;
    private readonly FlowGrid _grid;
    private Rng _rng;
    private int _next;

    public readonly float[] Droplets = new float[Most * Stride];

    /// <summary>How many were ever thrown. If it has not changed, nor has <see cref="Droplets"/>.</summary>
    public long Thrown { get; private set; }

    public Spray(Land land, ulong seed = 1)
    {
        _land = land;
        _grid = land.Grid;
        _rng = Rng.For(seed, "spray");
        for (int k = 0; k < Most; k++) Droplets[k * Stride + 3] = -1e6f;
    }

    /// <summary>Call after every step of the land.</summary>
    public void Step()
    {
        FlowGrid g = _grid;
        float cell = g.Settings.CellSize, seconds = g.Settings.StepSeconds, now = g.Watched * seconds;
        for (int y = 1; y < g.Height - 1; y++)
        {
            int row = g.At(0, y);
            ReadOnlySpan<float> falls = g.Falls.AsSpan(row, g.Width), depths = g.Depth.AsSpan(row, g.Width);
            for (int x = 1; x < g.Width - 1; x++)
            {
                float fall = falls[x];
                if (fall < 2.5f || depths[x] < 0.02f) continue;
                int i = row + x;
                float arriving = MathF.Max(g.FlowX[i], 0f) + MathF.Max(-g.FlowX[i + 1], 0f) + MathF.Max(g.FlowY[i], 0f) + MathF.Max(-g.FlowY[i + g.Stride], 0f);
                float strength = MathF.Min(1f, fall / 12f);
                float expected = PerFlow * arriving * cell * strength * seconds;
                while (expected > 0f && _rng.NextFloat() < expected)
                {
                    Throw(x + _rng.NextFloat() - 0.5f, y + _rng.NextFloat() - 0.5f, MathF.Sqrt(fall), strength, now);
                    expected -= 1f;
                }
            }
        }
    }

    /// <summary>Something has hit the fluid there.</summary>
    /// <param name="x">Metres from the middle of the land, as "z" and "radius" are.</param>
    /// <param name="hard">How fast droplets leave, in m/s.</param>
    public void Splash(float x, float z, float radius, float hard, int many)
    {
        FlowGrid g = _grid;
        float now = g.Watched * g.Settings.StepSeconds, per = 1f / g.Settings.CellSize;
        for (int i = 0; i < many; i++)
        {
            float turn = _rng.NextFloat() * MathF.Tau, off = radius * MathF.Sqrt(_rng.NextFloat());
            float cx = _land.CellX(x + MathF.Cos(turn) * off), cy = _land.CellY(z + MathF.Sin(turn) * off);
            if (cx < 1f || cy < 1f || cx > g.Width - 2 || cy > g.Height - 2 || g.Depth[g.At((int)cx, (int)cy)] < 0.02f) continue;
            Throw(cx, cy, hard * _rng.Range(0.6f, 1f), MathF.Min(1f, hard / 8f), now);
        }
    }

    private void Throw(float x, float y, float hard, float strength, float now)
    {
        FlowGrid g = _grid;
        float ground = LandPicture.Smooth(g, g.Ground, x, y) + LandPicture.Smooth(g, g.Depth, x, y);
        // Mostly up, and back and to the sides rather than on into the wall that it came down.
        float around = _rng.NextFloat() * MathF.Tau, up = hard * _rng.Range(0.35f, 1.05f), out_ = hard * 0.42f * MathF.Sqrt(_rng.NextFloat());
        int i = g.At(Math.Clamp((int)MathF.Round(x), 1, g.Width - 2), Math.Clamp((int)MathF.Round(y), 1, g.Height - 2));
        float downX = g.Ground[i - 1] - g.Ground[i + 1], downY = g.Ground[i - g.Stride] - g.Ground[i + g.Stride];
        float per = 0.35f * hard / MathF.Max(1e-3f, MathF.Sqrt(downX * downX + downY * downY));
        float vx = MathF.Cos(around) * out_ + downX * per, vz = MathF.Sin(around) * out_ + downY * per;
        // Small ones are many, big ones few.
        float size = _rng.NextFloat();
        size = 0.018f + 0.055f * size * size * size * strength + 0.012f * strength;
        float life = Flight(x, y, ground, vx, up, vz);
        Span<float> to = Droplets.AsSpan(_next * Stride, Stride);
        to[0] = (x - g.Width * 0.5f + 0.5f) * g.Settings.CellSize;
        to[1] = ground;
        to[2] = (y - g.Height * 0.5f + 0.5f) * g.Settings.CellSize;
        to[3] = now;
        to[4] = vx;
        to[5] = up;
        to[6] = vz;
        to[7] = size;
        to[8] = life;
        to[9] = _rng.NextFloat();
        _next = (_next + 1) % Most;
        Thrown++;
    }

    /// <summary>Seconds until a thrown droplet meets the ground, or what lies on it.</summary>
    private float Flight(float x, float y, float height, float vx, float up, float vz)
    {
        FlowGrid g = _grid;
        float per = 1f / g.Settings.CellSize, fall = 0.5f * g.Settings.Gravity;
        for (float t = 0.06f; t < LongestLife; t += 0.06f)
        {
            int cx = (int)MathF.Round(x + vx * t * per), cy = (int)MathF.Round(y + vz * t * per);
            // Past the rim there is nothing to meet.
            if (cx < 0 || cy < 0 || cx >= g.Width || cy >= g.Height) return LongestLife;
            if (!g.Is(cx, cy)) continue;
            int i = g.At(cx, cy);
            if (height + up * t - fall * t * t < g.Ground[i] + g.Depth[i]) return t;
        }
        return LongestLife;
    }
}
