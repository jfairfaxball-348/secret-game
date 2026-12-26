using SecretGame.Core.Util;

namespace SecretGame.Core.Flow;

/// <summary>Stand-in pieces of ground for tests, timing and pictures. Replaced by real generation in Session 07.</summary>
public static class TestLand
{
    public const float Extent = 100f;

    /// <summary>A lone hill on rough ground, higher than its rim.</summary>
    public static Land Hill(int size, ulong seed, FlowSettings? settings = null)
    {
        uint noise = (uint)Rng.For(seed, "test-land").State;
        return Build(size, seed, settings, (u, v) =>
        {
            float hill = 21f * MathF.Exp(-(u * u + v * v) * 3.2f);
            float broad = Noise.Fractal(u * 1.7f + 5f, v * 1.7f - 3f, noise, 3) * 7f;
            float fine = Noise.Fractal(u * 7f, v * 7f, noise ^ 0x5BD1E995u, 5) * 1.6f;
            return hill + broad + fine + 12f;
        });
    }

    /// <summary>A hill in one corner, falling to a wide hollow with a raised rim, where a lake can stand and a delta can grow.</summary>
    public static Land HillAndHollow(int size, ulong seed, FlowSettings? settings = null)
    {
        uint noise = (uint)Rng.For(seed, "test-hollow").State;
        Land land = Build(size, seed, settings, (u, v) =>
        {
            float hx = u + 0.34f, hy = v + 0.36f, bx = u - 0.36f, by = v - 0.34f;
            float hill = 25f * MathF.Exp(-(hx * hx + hy * hy) * 3.4f);
            float hollow = 9f * MathF.Exp(-(bx * bx + by * by) * 3.6f);
            float edge = MathF.Max(MathF.Abs(u), MathF.Abs(v));
            float rim = 4.5f * Smooth(0.72f, 0.97f, edge);
            float broad = Noise.Fractal(u * 1.6f + 5f, v * 1.6f - 3f, noise, 3) * 5f;
            float fine = Noise.Fractal(u * 6f, v * 6f, noise ^ 0x5BD1E995u, 5) * 1.5f;
            return 15f + hill - hollow + rim + broad * (1f - 0.6f * Smooth(0.7f, 0.95f, edge)) + fine;
        });
        land.Springs.Add(new Spring(-17f, -18f, 2.2f, land.PerStep(5)));
        return land;
    }

    private static Land Build(int size, ulong seed, FlowSettings? settings, Func<float, float, float> height)
    {
        var grid = new FlowGrid(size, size, (settings ?? new FlowSettings()) with { CellSize = Extent / size });
        uint noise = (uint)Rng.For(seed, "test-layers").State;
        LayDown(grid.Layers.Hardness, Rng.For(seed, "test-stack"));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                int i = grid.At(x, y);
                grid.Layers.Bend[i] = Layers.Quantise(3f * u - 1.5f * v + 2.5f * Noise.Fractal(u * 1.3f, v * 1.3f, noise, 2));
                float edge = MathF.Max(MathF.Abs(u), MathF.Abs(v));
                float knots = MathF.Exp(0.55f * Noise.Fractal(u * 4.5f, v * 4.5f, noise ^ 0x1234567u, 3));
                grid.Layers.Tough[i] = Layers.Quantise(knots * (1f + 5f * Smooth(0.9f, 0.98f, edge)));
            }
        grid.SetGround((x, y) => height((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
        return new Land(grid);
    }

    /// <summary>Thick soft beds with thin hard ones between them.</summary>
    private static void LayDown(float[] hardness, Rng rng)
    {
        for (int band = 0; band < hardness.Length;)
        {
            for (int n = rng.Next(14) + 12; n > 0 && band < hardness.Length; n--) hardness[band++] = rng.Range(0.8f, 1.1f);
            float hard = rng.Range(5f, 12f);
            for (int n = rng.Next(6) + 5; n > 0 && band < hardness.Length; n--) hardness[band++] = hard;
        }
    }

    private static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
