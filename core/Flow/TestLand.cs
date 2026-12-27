using SecretGame.Core.Util;

namespace SecretGame.Core.Flow;

/// <summary>Stand-in pieces of ground for tests, timing and pictures. Replaced by real generation in Session 07.</summary>
public static class TestLand
{
    public const float Extent = 100f;

    /// <summary>"hill", "hollow", "dam", "ragged" or "toys".</summary>
    public static Land Named(string name, int size, ulong seed, FlowSettings? settings = null) => name switch
    {
        "hill" => Hill(size, seed, settings),
        "hollow" => HillAndHollow(size, seed, settings),
        "dam" => Dam(size, seed, settings),
        "ragged" => Ragged(size, seed, settings),
        "toys" => ToyLand.Make(size, seed, settings),
        _ => throw new ArgumentException($"There is no test land called {name}."),
    };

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

    /// <summary>
    /// A full lake in a high valley, held back by a ridge of loose matter. Below it a gorge goes down to a wide hollow.
    /// Loose matter stands at a slope of 0.65. A gentler ridge holds the lake for good. A steeper one, as if it had only just come
    /// down, sinks under its own weight in the first seconds, and the lake goes over it in one broad sheet.
    /// </summary>
    public static Land Dam(int size, ulong seed, FlowSettings? settings = null, float slope = 1.8f)
    {
        uint noise = (uint)Rng.For(seed, "test-dam").State;
        const float ridge = -0.10f, full = 23.2f;
        // The valley winds a little, and widens above the ridge and at its lower end.
        static float Aside(float u, float v) => u - 0.10f * MathF.Sin(v * 4.2f + 0.6f);
        Land land = Build(size, seed, settings, (u, v) =>
        {
            float aside = MathF.Abs(Aside(u, v)), wide = 0.13f + 0.24f * Smooth(ridge - 0.10f, ridge - 0.42f, v) + 0.42f * Smooth(0.30f, 0.75f, v);
            float floor = 16f - 11f * Smooth(ridge + 0.04f, 0.62f, v) + 2f * Smooth(0.75f, 0.98f, v);
            float walls = 15f * Smooth(wide * 0.45f, wide * 0.45f + 0.34f, aside) + 12f * Smooth(-0.74f, -0.95f, v);
            float broad = Noise.Fractal(u * 1.9f + 3f, v * 1.9f - 7f, noise, 3) * 3.5f * Smooth(0.05f, 0.45f, aside);
            float fine = Noise.Fractal(u * 7f, v * 7f, noise ^ 0x5BD1E995u, 5) * 0.7f;
            return floor + walls + broad + fine;
        });
        FlowGrid g = land.Grid;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f, away = (v - ridge) * Extent / 2, aside = Aside(u, v);
                int i = g.At(x, y);
                // Lowest near its middle, where it will give way.
                float crest = 23.9f + 1.3f * MathF.Min(MathF.Abs(aside + 0.02f) / 0.16f, 1f) + 0.3f * Noise.Fractal(u * 7f, v * 7f, noise ^ 0x77u, 2);
                float top = crest - slope * (MathF.Sqrt(away * away + 1f) - 1f);
                float loose = MathF.Max(FlowGrid.Quantise(top - g.Ground[i]), 0f);
                g.Loose[i] = loose;
                g.Ground[i] += loose;
                if (v < ridge && MathF.Abs(aside) < 0.75f) g.Depth[i] = MathF.Max(FlowGrid.Quantise(full - g.Ground[i]), 0f);
            }
        land.PouredUnits += g.FluidUnits();
        return land;
    }

    /// <summary>A dome that ends well before its grid does, all around and at a hole beside its middle, with fluid that runs over every kind of edge.</summary>
    public static Land Ragged(int size, ulong seed, FlowSettings? settings = null)
    {
        uint noise = (uint)Rng.For(seed, "test-ragged").State;
        var brink = new Brink(size, size, Extent / size, (x, z) =>
        {
            float away = MathF.Sqrt(x * x + z * z), hole = MathF.Sqrt((x - 14f) * (x - 14f) + (z + 9f) * (z + 9f));
            return MathF.Min(38f - away + 9f * Noise.Fractal(x * 0.045f, z * 0.045f, noise, 4), hole - 6f + 2f * Noise.Fractal(x * 0.2f, z * 0.2f, noise, 2));
        });
        Land land = Build(size, seed, settings, (u, v) => 21f - 13f * (u * u + v * v) + Noise.Fractal(u * 2.2f, v * 2.2f, noise, 3) * 5f + Noise.Fractal(u * 7f, v * 7f, noise ^ 0x5BD1E995u, 5) * 1.5f, brink);
        land.Springs.Add(new Spring(2f, 3f, 2.2f, land.PerStep(6)));
        land.Springs.Add(new Spring(-14f, -6f, 2.2f, land.PerStep(6)));
        return land;
    }

    internal static Land Build(int size, ulong seed, FlowSettings? settings, Func<float, float, float> height, Brink? brink = null)
    {
        var grid = new FlowGrid(size, size, (settings ?? new FlowSettings()) with { CellSize = Extent / size }, brink);
        uint noise = (uint)Rng.For(seed, "test-layers").State;
        LayDown(grid.Layers.Hardness, Rng.For(seed, "test-stack"));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                int i = grid.At(x, y);
                grid.Layers.Bend[i] = Layers.Quantise(3f * u - 1.5f * v + 2.5f * Noise.Fractal(u * 1.3f, v * 1.3f, noise, 2));
                // The outer metres are tougher, or every river would saw through the edge and drain its lake.
                float edge = brink != null ? 1f - brink.Inside[y * size + x] * 2f / Extent : MathF.Max(MathF.Abs(u), MathF.Abs(v));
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

    internal static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
