using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public class BrinkTests
{
    private const float Cell = 100f / 256f;

    /// <summary>A ragged piece of land with a round hole beside its middle.</summary>
    private static float Ragged(float x, float z, float size, uint noise)
    {
        float away = MathF.Sqrt(x * x + z * z), hole = MathF.Sqrt((x - 0.3f * size) * (x - 0.3f * size) + z * z);
        return MathF.Min(size - away + 2.5f * Noise.Fractal(x * 0.12f, z * 0.12f, noise, 3), hole - 0.2f * size);
    }

    private static Land Made(ulong seed, int size = 96)
    {
        float half = 0.5f * size * Cell;
        uint noise = (uint)seed * 7919u;
        var grid = new FlowGrid(size, size, new FlowSettings(), new Brink(size, size, Cell, (x, z) => Ragged(x, z, 0.8f * half, noise)));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) grid.Layers.Tough[grid.At(x, y)] = 1f;
        grid.SetGround((x, y) =>
        {
            float u = (x - 0.5f * size) * Cell, v = (y - 0.5f * size) * Cell;
            return 12f - 0.004f * (u * u + v * v) + 2.2f * Noise.Fractal(u * 0.1f, v * 0.1f, noise ^ 5u, 4);
        });
        return new Land(grid);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Everything_that_falls_over_the_edge_is_on_the_books(ulong seed)
    {
        Land land = Made(seed);
        FlowGrid g = land.Grid;
        long solid = g.GroundUnits();
        var rng = new Rng(seed);
        for (int i = 0; i < 1200; i++)
        {
            if (i % 6 == 0) land.Pour(rng.Range(-17f, 17f), rng.Range(-17f, 17f), rng.Range(1f, 4f), g.UnitsOf(rng.Range(0.2f, 6f)));
            if (i % 90 == 30) land.Dent(rng.Range(-17f, 17f), rng.Range(-17f, 17f), rng.Range(1f, 3f), rng.Range(0.2f, 1.5f));
            land.Step();
            if (i % 50 != 0) continue;
            for (int y = 0; y < g.Height; y++)
                for (int x = 0; x < g.Width; x++)
                    if (!g.Is(x, y)) Assert.True(g.Depth[g.At(x, y)] == 0f && g.Silt[g.At(x, y)] == 0f && g.Loose[g.At(x, y)] == 0f, $"something lies beyond the edge at {x}, {y}");
        }
        Assert.True(g.SpilledUnits > g.UnitsOf(20), "the test should make some fluid leave");
        Assert.True(g.SpilledSiltUnits > 0);
        Assert.Equal(0, land.Unaccounted);
        Assert.Equal(solid, g.GroundUnits() + g.SiltUnits() + g.SpilledSiltUnits);
    }

    [Fact]
    public void A_blow_breaks_the_edge_off_and_what_breaks_falls()
    {
        const int size = 96;
        float half = 0.5f * size * Cell;
        Land land = new(new FlowGrid(size, size, new FlowSettings(), new Brink(size, size, Cell, (x, z) => 0.8f * half - MathF.Sqrt(x * x + z * z))));
        FlowGrid g = land.Grid;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) g.Layers.Tough[g.At(x, y)] = 3f;
        g.SetGround((x, y) => 12f);
        long solid = g.GroundUnits();
        land.Dent(0f, 0f, 1.9f, 1f);
        Assert.Equal(solid, g.GroundUnits());
        Assert.Equal(0, g.SpilledSiltUnits);
        float inland = 12f - land.GroundAt(0f, 0f), edge = 0.8f * half - 0.5f;
        land.Dent(edge, 0f, 1.9f, 1f);
        Assert.True(12f - land.GroundAt(edge, 0f) > 2f * inland, $"{inland} m inland, {12f - land.GroundAt(edge, 0f)} m at the edge");
        Assert.True(g.SpilledSiltUnits > 0);
        Assert.Equal(solid, g.GroundUnits() + g.SpilledSiltUnits);
        // It is counted where it fell, for that is where it comes down further below.
        int at = Array.FindIndex(g.RimSiltUnits, u => u > 0);
        Assert.True(Vector2.Distance(Outfall.Middle(g, at), new(edge, 0f)) < 3f, $"{Outfall.Middle(g, at)}");
    }

    [Fact]
    public void What_sleeps_would_not_have_moved_there_either()
    {
        ulong[] marks = new ulong[2];
        for (int k = 0; k < 2; k++)
        {
            Land land = Made(4);
            land.Grid.NothingSleeps = k == 1;
            for (int i = 0; i < 400; i++)
            {
                if (i < 200) land.Pour(-6f, 5f, 2f, land.PerStep(6));
                land.Step();
            }
            marks[k] = land.Fingerprint();
        }
        Assert.Equal(marks[0], marks[1]);
    }

    [Fact]
    public void Such_a_land_can_be_saved_and_goes_on_the_same()
    {
        Land land = Made(5);
        land.Springs.Add(new Spring(-5f, 4f, 1.5f, land.PerStep(4)));
        for (int i = 0; i < 500; i++) land.Step();
        byte[] file = LandFile.Write(land);
        Land again = LandFile.Read(file);
        Assert.Equal(file, LandFile.Write(again));
        Assert.Equal(land.Grid.Verges, again.Grid.Verges);
        for (int i = 0; i < 300; i++) { land.Step(); again.Step(); }
        Assert.Equal(land.Fingerprint(), again.Fingerprint());
        Assert.Equal(land.Grid.RimUnits, again.Grid.RimUnits);
    }

    [Fact]
    public void The_edge_lies_where_it_was_asked_for()
    {
        const float radius = 31f, hole = 9f;
        var brink = new Brink(256, 256, Cell, (x, z) => MathF.Min(radius - MathF.Sqrt(x * x + z * z), MathF.Sqrt((x - 8f) * (x - 8f) + z * z) - hole));
        Assert.Equal(2, brink.Lines);
        Assert.Equal(MathF.PI * (radius * radius - hole * hole), brink.Area, 25f);
        Assert.Equal(MathF.Tau * (radius + hole), brink.Around, 3f);
        Assert.Equal(1024, brink.Verges.Length);
        for (int k = 0; k < brink.Verges.Length; k++)
        {
            Verge v = brink.Verges[k];
            Assert.Equal(1f, v.Out.Length(), 1e-4f);
            Assert.True(MathF.Abs(brink.At(v.At.X, v.At.Y)) < 0.02f, $"place {k} is {brink.At(v.At.X, v.At.Y)} m off");
            Assert.True(brink.Is(v.X, v.Y));
            int next = v.Along(k, 1);
            Assert.Equal(k, brink.Verges[next].Along(next, -1));
            Assert.True(Vector2.Distance(v.At, brink.Verges[next].At) < 1.05f * v.Apart);
            bool inner = Vector2.Distance(v.At, new Vector2(8f, 0f)) < hole + 1f;
            Vector2 away = inner ? Vector2.Normalize(new Vector2(8f, 0f) - v.At) : Vector2.Normalize(v.At);
            Assert.True(Vector2.Dot(away, v.Out) > 0.97f, $"place {k} looks the wrong way");
        }
        // Distances and ways inwards, inside and out.
        for (float r = 26f; r < 36f; r += 0.7f)
            for (float turn = 0f; turn < 6.2f; turn += 0.37f)
            {
                var (sin, cos) = MathF.SinCos(turn);
                float x = -r * cos, z = r * sin;
                if (x > -5f) continue;
                Assert.Equal(radius - r, brink.At(x, z), 0.25f);
                Assert.True(Vector2.Dot(brink.Inwards(x, z), Vector2.Normalize(new Vector2(-x, -z))) > 0.97f);
                Vector2 onto = brink.Onto(x, z);
                Assert.True(brink.At(onto.X, onto.Y) >= -0.02f && Vector2.Distance(onto, new Vector2(x, z)) < MathF.Max(r - radius, 0f) + 0.3f);
            }
    }

    /// <summary>However far out somebody is, beside the grid as well, the way back leads back. The land here is not in the middle, and ends a good way before its grid does.</summary>
    [Fact]
    public void Whoever_is_beyond_the_edge_finds_back()
    {
        var brink = new Brink(256, 256, Cell, (x, z) => MathF.Min(24f - MathF.Sqrt((x - 14f) * (x - 14f) + (z + 9f) * (z + 9f)), MathF.Sqrt((x - 30f) * (x - 30f) + (z + 9f) * (z + 9f)) - 12f));
        for (float z = -62f; z <= 62f; z += 3.1f)
            for (float x = -62f; x <= 62f; x += 3.1f)
            {
                var at = new Vector2(x, z);
                float off = -brink.At(x, z), gone = 0f;
                if (off <= 0f) continue;
                Assert.True(off > MathF.Max(MathF.Abs(x), MathF.Abs(z)) - 50f, $"{at} is only {off} m off");
                for (; gone < 1.5f * off + 4f && brink.At(at.X, at.Y) < 0f; gone += 0.25f) at += 0.25f * brink.Inwards(at.X, at.Y);
                Assert.True(brink.At(at.X, at.Y) >= 0f, $"from {x}, {z}, {off} m off, one gets to {at} in {gone} m");
            }
    }

    /// <summary>Crumbs that nobody could stand on are left out, and so are holes that nobody could fall through.</summary>
    [Fact]
    public void Crumbs_are_left_out()
    {
        var brink = new Brink(256, 256, Cell, (x, z) =>
        {
            float one = 20f - MathF.Sqrt(x * x + z * z), crumb = 1.6f - MathF.Sqrt((x - 27f) * (x - 27f) + z * z), hole = MathF.Sqrt((x + 5f) * (x + 5f) + z * z) - 1f;
            return MathF.Min(MathF.Max(one, crumb), hole);
        });
        Assert.Equal(1, brink.Lines);
        Assert.False(brink.At(27f, 0f) > 0f);
        Assert.True(brink.At(-5f, 0f) > 1f);
    }

    /// <summary>An edge that runs at a slant lets go of as much as one along the grid, and just as evenly.</summary>
    [Fact]
    public void Fluid_falls_evenly_whichever_way_the_edge_runs()
    {
        const int size = 128;
        var grid = new FlowGrid(size, size, new FlowSettings(), new Brink(size, size, Cell, (x, z) => 19f - MathF.Sqrt(x * x + z * z)));
        grid.SetGround((x, y) => 10f - 0.012f * ((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f)) * Cell * Cell);
        var land = new Land(grid);
        var overflow = new Overflow(grid);
        for (int i = 0; i < 700; i++)
        {
            land.Pour(0f, 0f, 6f, land.PerStep(30));
            land.Grid.Step(wear: false);
            overflow.Record();
        }
        Assert.Equal(0, land.Unaccounted);
        ReadOnlySpan<float> row = overflow.Row(grid.Steps);
        float least = float.MaxValue, most = 0f, sum = 0f;
        for (int k = 0; k < overflow.Around; k++)
        {
            float flow = row[4 * k];
            (least, most) = (MathF.Min(least, flow), MathF.Max(most, flow));
            sum += flow * grid.Verges[k].Apart;
        }
        Assert.Equal(30f, sum, 2.5f);
        float even = 30f / grid.Brink!.Around;
        Assert.True(least > 0.35f * even && most < 2.2f * even, $"between {least / even:F2} and {most / even:F2} of what it should be");
    }
}
