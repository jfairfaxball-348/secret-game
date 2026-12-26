using System.Numerics;
using SecretGame.Core.Util;

namespace SecretGame.Core.Flow;

/// <summary>
/// A land with a dozen things to do and nothing that has to be done. Each is a small machine of ground, fluid and <see cref="Sinker"/>s, and most of them run into the next:
/// what is let loose in one place is felt in another. Replaced by real generation in Session 07, but what works here should come back there.
/// </summary>
public static class ToyLand
{
    /// <summary>All places in metres from the middle, along x and z.</summary>
    public static readonly Vector2 Lake = new(-29f, -34f), Gate = new(-19.6f, -23.8f), Sand = new(4f, -31f), Needle = new(17f, -15f), Pond = new(9f, 12f),
        Gorge = new(-35f, 5f), Spiral = new(-33f, 33f), Mesa = new(-6f, 35f), Bluff = new(41f, 9f), Scales = new(31f, 11f), Notch = new(49.5f, 36f), Start = new(-3f, -16f);
    /// <summary>One above the other, each running over into the next, and the last into the pond.</summary>
    public static readonly Vector3[] Stairs = [new(32f, 16.2f, -37f), new(35f, 13.9f, -21.5f), new(28f, 11.9f, -7f)];

    private const float LakeLevel = 18.85f, PondLevel = 9.4f, MesaTop = 18.3f, BluffTop = 16.6f;

    private readonly record struct Bend(float X, float Z, float Floor);
    private static readonly Bend[] Chute = [new(-29f, -34f, 16.1f), new(-19.6f, -23.8f, 16.0f), new(-13f, -15f, 14.6f), new(-6.5f, -6f, 12.7f), new(-1.5f, 1.5f, 11.7f)];
    private static readonly Bend[] Outflow = [new(17f, 18f, 9.3f), new(27f, 25f, 8.9f), new(38f, 31f, 8.0f), new(52f, 37f, 6.6f)];
    private static readonly Bend[] Cut = [new(-43f, -13f, 9.6f), new(-38f, -4f, 9.2f), new(-34.5f, 7f, 8.6f), new(-29f, 15f, 8.2f), new(-22.5f, 24f, 7.7f), new(-21.3f, 31f, 7.45f), new(-21.6f, 34.5f, 7.35f)];
    private static readonly Bend[] ToPond = [new(28f, -7f, 11.75f), new(22f, 1f, 10.9f), new(17f, 7f, 9.0f)];

    /// <summary>How far it is to a line of bends, and how high the line's floor is there.</summary>
    private static (float Away, float Floor) From(Bend[] line, float x, float z)
    {
        var best = (Away: float.MaxValue, Floor: 0f);
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Bend a = line[i], b = line[i + 1];
            float dx = b.X - a.X, dz = b.Z - a.Z, t = Math.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / (dx * dx + dz * dz), 0f, 1f);
            float ox = x - a.X - dx * t, oz = z - a.Z - dz * t, away = MathF.Sqrt(ox * ox + oz * oz);
            if (away < best.Away) best = (away, a.Floor + (b.Floor - a.Floor) * t);
        }
        return best;
    }

    /// <summary>The gate of the lake: how high its floor is, and how wide the gap is on either side of the middle.</summary>
    private const float GateFloor = 16f, Gap = 1.3f;
    /// <summary>The way through it, out of the lake.</summary>
    public static readonly Vector2 Outwards = Vector2.Normalize(new Vector2(-13f + 29f, -15f + 34f));

    /// <summary>How far a place is beyond the gate, or before it if that is negative, and how far aside.</summary>
    private static (float Beyond, float Aside) AtGate(float x, float z) =>
        ((x - Gate.X) * Outwards.X + (z - Gate.Y) * Outwards.Y, MathF.Abs((x - Gate.X) * -Outwards.Y + (z - Gate.Y) * Outwards.X));

    private static float Away(Vector2 from, float x, float z) => MathF.Sqrt((x - from.X) * (x - from.X) + (z - from.Y) * (z - from.Y));
    /// <summary>1 inside a circle, 0 outside.</summary>
    private static float Within(float away, float radius, float soft) => 1f - TestLand.Smooth(radius - soft, radius + soft, away);
    private static float Lower(float a, float b, float soft)
    {
        float h = MathF.Max(soft - MathF.Abs(a - b), 0f);
        return MathF.Min(a, b) - h * h / (4f * soft);
    }

    /// <summary>How much lower the spiral is after every turn.</summary>
    private const float Deeper = 1.9f;

    /// <summary>How far from the middle of its channel, and how high that is, for a channel that winds twice round a place and down into it. Outwards is positive.</summary>
    private static (float Off, float Floor) Winding(float x, float z)
    {
        float dx = x - Spiral.X, dz = z - Spiral.Y, r = MathF.Sqrt(dx * dx + dz * dz), turn = MathF.Atan2(dz, dx) / MathF.Tau;
        // From the east it goes round by the south, five metres further in with every turn.
        const float outer = 11.7f, apart = 5f;
        if (turn < 0f) turn += 1f;
        float k = MathF.Round((outer - r) / apart - turn), whole = Math.Clamp(k, 0f, 1f) + turn, middle = outer - apart * whole;
        if (r < 2.2f) return (0f, 7.4f - 2f * Deeper);
        return (r - middle, 7.4f - Deeper * whole);
    }

    private static float Height(float x, float z, uint noise)
    {
        float h = 12.8f - 0.10f * z - 0.012f * x + 1.5f * Noise.Fractal(x * 0.035f + 5f, z * 0.035f - 3f, noise, 3) + 0.45f * Noise.Fractal(x * 0.16f, z * 0.16f, noise ^ 0x5BD1E995u, 3);
        h += 2.0f * TestLand.Smooth(42f, 48.5f, MathF.Max(MathF.Abs(x), MathF.Abs(z)));
        // Nothing is as round as if it had been turned.
        float bent = 1f + 0.16f * Noise.Fractal(x * 0.13f + 9f, z * 0.13f, noise ^ 0x2F0B4C47u, 2);
        void To(Vector2 at, float radius, float soft, float height) => h += (height - h) * Within(Away(at, x, z) * bent, radius, soft);

        To(Lake, 17.5f, 5f, 20.4f + 0.5f * Noise.Fractal(x * 0.1f, z * 0.1f, noise, 2));
        To(Lake, 10.5f, 3.5f, 16.1f);
        var (away, floor) = From(Chute, x, z);
        h = Lower(h, floor + 0.17f * away * away, 0.6f);
        // A wall of rock across the way out, with a gap in it that is just wide enough for what stands there.
        var (beyond, aside) = AtGate(x, z);
        if (aside < 9f && MathF.Abs(beyond) < 6f)
        {
            float rough = Noise.Fractal(x * 0.45f, z * 0.45f, noise ^ 0x11u, 2);
            if (aside < Gap + 0.2f && MathF.Abs(beyond) < 2.2f) h = MathF.Min(h, GateFloor);
            h = MathF.Max(h, MathF.Min(20.3f + 0.35f * rough - 2.6f * MathF.Max(MathF.Abs(beyond + 0.5f * rough) - 1.4f, 0f), GateFloor + 5f * (aside - Gap)));
        }

        foreach (Vector3 step in Stairs)
        {
            var at = new Vector2(step.X, step.Z);
            To(at, 9.5f, 2.2f, step.Y + 0.55f);
            To(at, 6.2f, 1.8f, step.Y - 1.5f);
        }
        for (int i = 0; i + 1 < Stairs.Length; i++)
        {
            Vector3 a = Stairs[i], b = Stairs[i + 1];
            (away, floor) = From([new Bend(a.X, a.Z, a.Y - 0.1f), new Bend((a.X * 0.45f + b.X * 0.55f), (a.Z * 0.45f + b.Z * 0.55f), a.Y - 0.35f), new Bend(b.X, b.Z, b.Y - 0.2f)], x, z);
            h = Lower(h, floor + 0.28f * away * away, 0.4f);
        }

        To(Pond, 15f, 4f, 10.9f + 0.4f * Noise.Fractal(x * 0.1f, z * 0.1f, noise, 2));
        To(Pond, 10.5f, 3f, 6.7f);
        (away, floor) = From(ToPond, x, z);
        h = Lower(h, floor + 0.25f * away * away, 0.4f);
        (away, floor) = From(Outflow, x, z);
        h = Lower(h, floor + 0.12f * away * away, 0.6f);

        // A block of hard rock with a narrow cut through it, and on into the spiral.
        To(Gorge, 12.5f, 3f, 14.8f);
        To(Spiral, 14.5f, 2.5f, 8.9f);
        (away, floor) = From(Cut, x, z);
        float steep = 1.5f + 0.5f * Noise.Fractal(x * 0.2f, z * 0.2f, noise, 2);
        h = Lower(h, floor + (away > steep ? 3.4f * (away - steep) : 0f), 0.3f);
        if (Away(Spiral, x, z) < 14.6f)
        {
            // The wall between two turns is as high above the outer one all along, and wide enough on top that the cells do not make teeth of it.
            (away, floor) = Winding(x, z);
            h = Lower(h, Lower(floor + 0.16f * away * away + 5f * MathF.Max(MathF.Abs(away) - 1.55f, 0f), floor + 2.1f + (away > 0f ? Deeper : 0f), 0.5f), 0.2f);
        }

        To(Mesa, 7f, 1.3f, MesaTop + 0.3f * Noise.Fractal(x * 0.3f, z * 0.3f, noise, 2));
        To(Bluff, 7.5f, 1.4f, BluffTop + 0.3f * Noise.Fractal(x * 0.3f, z * 0.3f, noise, 2));
        To(Needle, 1.75f, 0.95f, 18.6f);
        return h;
    }

    public static Land Make(int size, ulong seed, FlowSettings? settings = null)
    {
        uint noise = (uint)Rng.For(seed, "toys").State;
        Land land = TestLand.Build(size, seed, settings, (u, v) => Height(u * 50f, v * 50f, noise));
        FlowGrid g = land.Grid;
        for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
            {
                float x = (column + 0.5f) / size * 100f - 50f, z = (row + 0.5f) / size * 100f - 50f;
                int i = g.At(column, row);
                // What has to keep its shape for a while is of harder stuff.
                float hard = MathF.Max(MathF.Max(Within(Away(Gorge, x, z), 14f, 3f), Within(Away(Spiral, x, z), 14f, 2f)), MathF.Max(Within(Away(Mesa, x, z), 9f, 1f), Within(Away(Bluff, x, z), 9.5f, 1f)));
                hard = MathF.Max(hard, MathF.Max(1.5f * Within(Away(Needle, x, z), 3.5f, 0.5f), 0.5f * Within(From(Chute, x, z).Away, 3.5f, 1f)));
                var (beyond, aside) = AtGate(x, z);
                hard = MathF.Max(hard, 0.9f * Within(MathF.Max(MathF.Abs(beyond) * 1.6f, aside), 8f, 1f));
                g.Layers.Tough[i] = Layers.Quantise(g.Layers.Tough[i] * (1f + 6f * hard));

                float loose = 0f;
                // Sand, three metres of it.
                float deep = 3.4f * Within(Away(Sand, x, z), 9.5f, 3f);
                if (deep > 0f) loose = MathF.Min(deep, g.Ground[i] - 1f);
                g.Loose[i] = FlowGrid.Quantise(loose);
                float level = float.MinValue;
                if (Away(Lake, x, z) < 15f && AtGate(x, z).Beyond < 0f) level = LakeLevel;
                else if (Away(Pond, x, z) < 14.5f) level = PondLevel;
                foreach (Vector3 step in Stairs) if (Away(new Vector2(step.X, step.Z), x, z) < 8f) level = step.Y - 0.05f;
                // The one in the gorge has been running for a while.
                var (off, bed) = From(Cut, x, z);
                if (off < 2.2f) level = MathF.Max(level, bed + 1.5f);
                (off, bed) = Winding(x, z);
                if (off < 2.2f && Away(Spiral, x, z) < 14f) level = MathF.Max(level, bed + 0.9f);
                g.Depth[i] = MathF.Max(FlowGrid.Quantise(level - g.Ground[i]), 0f);
            }

        land.Springs.Add(new Spring(Stairs[0].X, Stairs[0].Z, 1.5f, land.PerStep(1.8)));
        land.Springs.Add(new Spring(-42f, -11f, 1.5f, land.PerStep(4.5)));
        land.Springs.Add(new Spring(Mesa.X, Mesa.Y, 1f, land.PerStep(0.5)));
        land.Drains.Add(new Drain(Pond.X, Pond.Y, 1.3f, land.PerStep(11)));
        land.Drains.Add(new Drain(Spiral.X, Spiral.Y, 1.3f, land.PerStep(9)));

        Sinkers s = land.Sinkers;
        // The first stands on the drain of the pond. Two more float there.
        s.Add(Pond.X, Pond.Y, 1.6f, 2.9f, 28f, 0.85f, 0.4f);
        s.Add(Pond.X - 5f, Pond.Y - 3.5f, 1.6f, 2.2f, 24f, 0.33f, 1.9f);
        s.Add(Pond.X + 3f, Pond.Y + 6.5f, 2.4f, 3.2f, 60f, 0.30f, 5.1f);
        // Up to the mesa, one above the other, and what waits there.
        s.Add(6.5f, 28f, 1.6f, 2.2f, 24f, 0.14f, 2.6f);
        s.Add(5.5f, 35f, 1.6f, 2.2f, 24f, 0.05f, 0.9f);
        s.Add(-9f, 31.5f, 2.4f, 3.2f, 60f, 0.92f, 3.6f);
        // Two on one line, beside the bluff.
        s.Add(Scales.X, Scales.Y - 3.4f, 1.6f, 2.2f, 24f, 0.20f, 1.2f);
        s.Add(Scales.X, Scales.Y + 3.4f, 1.6f, 2.2f, 24f, 0.26f, 4.4f);
        s.Pair(6, 7, land.GroundAt(Scales.X, Scales.Y) + 3.9f, 6f);
        // On the edge of the gorge, wide enough to stop it.
        s.Add(-40.6f, 4.4f, 1.6f, 2.2f, 24f, 0.75f, 0.2f);
        // On the needle.
        s.Add(Needle.X, Needle.Y, 1.1f, 1.5f, 10f, 0.62f, 2.2f);
        // One that goes round in the spiral, and three that stand about where the sand begins.
        s.Add(-21.5f, 34f, 1.1f, 1.5f, 10f, 0.31f, 0.7f);
        s.Add(-7f, -38f, 1.1f, 1.5f, 10f, 0.30f, 0.1f);
        s.Add(-9.5f, -35f, 1.1f, 1.5f, 10f, 0.45f, 1.7f);
        s.Add(-5.8f, -34f, 1.1f, 1.5f, 10f, 0.02f, 3.0f);
        // The gate of the lake. Whoever empties it lets it rise.
        s.Add(Gate.X, Gate.Y, 1.6f, 3.9f, 28f, 0.78f, 0.86f);
        // Where one stands there is no fluid. Otherwise it would run off over the top of it in the first second.
        for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
            {
                float x = (column + 0.5f) / size * 100f - 50f, z = (row + 0.5f) / size * 100f - 50f;
                foreach (Sinker one in s.All)
                    if (one.Full >= Sinker.Floats && Away(new Vector2(one.At.X, one.At.Z), x, z) < one.Radius + 0.2f) g.Depth[g.At(column, row)] = 0f;
            }
        land.PouredUnits += g.FluidUnits();
        return land;
    }
}
