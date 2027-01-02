using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>A bowl that has been punched twice through the back. The spring
/// comes down between the two holes, past the foot and out over the lip.
/// Make this separately from the thirteen shuffled forms. Their order is saved.</summary>
public static class Sounding
{
    public static Shard Make(ulong seed, Depth depth = Depth.Half) => depth == Depth.Half ? Bowl(seed) : Moons.Make(seed);

    private static Shard Bowl(ulong seed)
    {
        Rng rng = Rng.For(seed, "sounding");
        float bend = rng.Range(-0.84f, 0.84f), twist = rng.Range(0, MathF.Tau);
        float side = rng.Chance(0.5f) ? 1 : -1;
        const int n = Canvas.Size;
        const float cell = Canvas.Cell;
        float Inside(float x, float z)
        {
            float a = MathF.Atan2(x, z), rim = 36 + 3 * MathF.Cos(3 * a) + 1.7f * MathF.Sin(7 * a + twist);
            float eye = Length(MathF.Abs(x) - 13, z - 21) - 6.3f;
            return MathF.Min(rim - Length(x, z), eye);
        }
        var brink = new Brink(n, n, cell, Inside);
        var grid = new FlowGrid(n, n, new FlowSettings { CellSize = cell }, brink);
        float Stream(float z) => side * (5.3f + bend * MathF.Sin(0.22f * z));
        grid.SetGround((i, j) =>
        {
            float x = (i + 0.5f - n / 2) * cell, z = (j + 0.5f - n / 2) * cell;
            float r = Length(x, z), a = MathF.Atan2(x, z);
            float ridge = Ease(13.5f, 20, r) * (0.5f + 0.5f * MathF.Cos(7 * a + twist));
            float rim = 3.2f * Ease(14, 30, r) + 1.2f * ridge + 0.33f * Ease(10, 16, r) * MathF.Sin(1.6f * r + bend);
            float wall = 6f * Ease(12, 15, z) * Ease(20, 9, MathF.Abs(x));
            float bed = Ease(3.8f, 1.45f, MathF.Abs(x - Stream(z)));
            return 16f + 0.041f * z + (rim + wall) * (1 - bed) - 1.35f * bed;
        });
        var land = new Land(grid);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                if (!brink.Is(i, j)) continue;
                float x = (i + 0.5f - n / 2) * cell, z = (j + 0.5f - n / 2) * cell;
                int k = grid.At(i, j);
                float r = Length(x, z);
                grid.Layers.Tough[k] = Layers.Quantise(0.85f + 4f * Ease(12, 18, r));
                grid.Layers.Bend[k] = Layers.Quantise(-0.05f * z + 0.38f * MathF.Sin(0.6f * r));
                if (z < 21.5f && MathF.Abs(x - Stream(z)) < 3f)
                    grid.Depth[k] = FlowGrid.Quantise(MathF.Max(0, 15.24f + z * 0.041f - grid.Ground[k]));
            }
        grid.Settled();
        land.PouredUnits += grid.FluidUnits();
        land.Springs.Add(new(Stream(20), 20, 1.15f, land.PerStep(4.6)));
        for (int i = 0; i < 180; i++) land.Step();
        var shard = new Shard(land, seed, Form.Bowl, 1)
        {
            Start = new(0, -15.5f), Facing = 0,
            Landmark = (Vector2.Zero, 21), MostWet = 0.28f,
            Haunts = [new("under the two holes", [(Kind.Sounder, 0, 0)])],
        };
        shard.Verdict = shard.Look();
        return shard;
    }
}
