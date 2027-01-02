using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>
/// The land of the great one of Quarter: a round floor with the ways of its moons worn into it, a ditch about that, and a broken wall. Its moons are things that hold weight, like any others.
/// Made by itself and not one of the seven forms, so that no journey changes its order because of it.
/// </summary>
public static class Moons
{
    /// <summary>How many there are, how far out they go round at first, and how wide the floor is.</summary>
    public const int Many = 6;
    public const float Out = 11.5f, Floor = 25f;
    /// <summary>How deep the way out is where a slab is missing, and by how much it falls for every metre. And what wells up in each of two places in the ditch, in m³ a second.</summary>
    private const float Cut = 1.3f, Falls = 0.12f, Flow = 1.7f;

    public static Shard Make(ulong seed)
    {
        Rng rng = Rng.For(seed, "moons");
        float twist = rng.Range(0f, MathF.Tau), notch = rng.Range(-0.6f, 0.6f) + 0.5f * MathF.PI * (rng.Chance(0.5f) ? 1f : -1f);
        uint noise = (uint)rng.NextULong();
        const int n = Canvas.Size;
        const float cell = Canvas.Cell, low = 14f;
        var brink = new Brink(n, n, cell, (x, z) => 40.5f + 1.6f * MathF.Cos(5f * MathF.Atan2(x, z) + twist) + 2.2f * Rough(x, z, 9f, noise, 3) - Length(x, z));
        var grid = new FlowGrid(n, n, new FlowSettings { CellSize = cell }, brink);
        float Off(float x, float z) => MathF.Abs(Turned(MathF.Atan2(x, z) - notch)) * Length(x, z);
        grid.SetGround((i, j) =>
        {
            float x = (i + 0.5f - n / 2) * cell, z = (j + 0.5f - n / 2) * cell, r = Length(x, z), a = MathF.Atan2(x, z);
            // A little higher in the middle. And three furrows, in which something has gone round for a long time.
            float h = low + 0.7f * (1f - Ease(0f, Floor, r)) + 0.1f * Rough(x, z, 5f, noise + 1, 2);
            foreach (float at in (ReadOnlySpan<float>)[7.4f, 11.5f, 16.5f]) h -= 0.30f * Bump(r - at, 0.95f);
            h -= 1.9f * Ease(Floor - 0.5f, Floor + 2.4f, r) * (1f - Ease(Floor + 5f, Floor + 8.5f, r));
            // The wall is broken into slabs that lean outwards, and one of them is missing.
            float slab = 0.5f + 0.5f * MathF.Cos(9f * a + twist), wall = Ease(Floor + 5.5f, Floor + 9f, r) * (1f - 0.35f * Ease(Floor + 11f, Floor + 15f, r));
            h += (2.2f + 4.4f * Ease(0.12f, 0.42f, slab) + 1.1f * Rough(x, z, 6f, noise + 2, 2)) * wall * Ease(2.2f, 5.5f, Off(x, z));
            // What wells up in the ditch runs out there. Otherwise it would stand on the floor after ten minutes, and where one comes down first of all.
            return r < Floor + 2f ? h : MathF.Min(h, low - Cut - Falls * MathF.Max(0f, r - Floor - 5f) + 5f * Ease(3f, 7f, Off(x, z)) + 0.1f * Rough(x, z, 3f, noise + 4, 2));
        });
        var land = new Land(grid) { Leans = 1f };
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                if (!brink.Is(i, j)) continue;
                float x = (i + 0.5f - n / 2) * cell, z = (j + 0.5f - n / 2) * cell, r = Length(x, z);
                int k = grid.At(i, j);
                grid.Layers.Tough[k] = Layers.Quantise(2.4f + 5f * Ease(Floor, Floor + 4f, r));
                grid.Layers.Bend[k] = Layers.Quantise(20f + 2.2f * MathF.Sin(0.7f * r) + 0.8f * Rough(x, z, 20f, noise + 3, 2));
                if (r > Floor - 1f && r < Floor + 8.5f) grid.Depth[k] = FlowGrid.Quantise(MathF.Max(0f, low - 0.55f - grid.Ground[k]));
            }
        grid.Settled();
        land.PouredUnits += grid.FluidUnits();
        foreach (float a in (ReadOnlySpan<float>)[notch + 2.1f, notch - 2.1f])
            land.Springs.Add(new((Floor + 3.6f) * MathF.Sin(a), (Floor + 3.6f) * MathF.Cos(a), 1.2f, land.PerStep(Flow)));
        // They lie about where they were put down, all of them in one furrow. Whoever owns them takes them up.
        for (int k = 0; k < Many; k++)
        {
            float a = twist + k * MathF.Tau / Many;
            land.Sinkers.Add(Out * MathF.Sin(a), Out * MathF.Cos(a), 0.95f, 1.3f, 16f, 0.16f, a);
        }
        for (int i = 0; i < 180; i++) land.Step();
        float face = notch + MathF.PI;
        var shard = new Shard(land, seed, Form.Orbit, 1)
        {
            Start = (Floor - 3.2f) * new Vector2(MathF.Sin(notch), MathF.Cos(notch)), Facing = face,
            Landmark = (Vector2.Zero, Floor + 12f), MostWet = 0.3f,
            Haunts = [new("in the middle of them", [(Kind.Orrery, 0, 0)])],
        };
        shard.Verdict = shard.Look();
        return shard;
    }
}
