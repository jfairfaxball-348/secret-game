using SecretGame.Core.Util;

namespace SecretGame.Core.Flow;

/// <summary>A stand-in piece of ground for benchmarks and the first pictures. Replaced by real generation in Session 07.</summary>
public static class TestLand
{
    public static FlowGrid Create(int size, ulong seed, FlowSettings? settings = null)
    {
        var grid = new FlowGrid(size, size, (settings ?? new FlowSettings()) with { CellSize = 100f / size });
        uint noise = (uint)Rng.For(seed, "test-land").State;
        grid.SetGround((x, y) =>
        {
            float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
            float r = MathF.Sqrt(u * u + v * v);
            float hill = 21f * MathF.Exp(-r * r * 3.2f);
            float broad = Noise.Fractal(u * 1.7f + 5f, v * 1.7f - 3f, noise, 3) * 7f;
            float fine = Noise.Fractal(u * 7f, v * 7f, noise ^ 0x5BD1E995u, 5) * 1.6f;
            return hill + broad + fine + 12f;
        });
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                grid.Hardness[grid.At(x, y)] = 1.5f + 1.2f * Noise.Fractal(x * 9f / size, y * 9f / size, noise ^ 0x1234567u, 3);
        return grid;
    }
}
