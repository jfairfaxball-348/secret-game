using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

/// <summary>Plain pieces of ground for tests, a hundred metres to 256 cells like every real land.</summary>
internal static class Grounds
{
    public const float Cell = 100f / 256f;

    /// <summary>A land of one kind of rock whose height is given in metres from the middle.</summary>
    public static Land Of(int size, Func<float, float, float> height, FlowSettings? settings = null)
    {
        var land = new Land(new FlowGrid(size, size, settings));
        land.Grid.SetGround((x, y) => height((x - size * 0.5f + 0.5f) * Cell, (y - size * 0.5f + 0.5f) * Cell));
        return land;
    }

    public static IEnumerable<int> CellsOf(FlowGrid g)
    {
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++) yield return g.At(x, y);
    }

    public static int CellAt(Land land, float x, float y) => land.Grid.At((int)MathF.Round(land.CellX(x)), (int)MathF.Round(land.CellY(y)));
}

public class LandVerbTests
{
    /// <summary>Everything a player or a creature could do, at random places and strengths, with the books checked all the way.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Whatever_is_done_the_books_balance(ulong seed)
    {
        Land land = TestLand.HillAndHollow(96, seed);
        FlowGrid g = land.Grid;
        var rng = new Rng(seed * 77);
        long solid = g.GroundUnits() + g.SiltUnits();
        // What went into sinkers or into the air, and where all of that has to be: still there, lost over the edge, or poured on the land from there.
        long given = 0, direct = 0;
        long Held() => land.Sinkers.All.Sum(s => s.Held) + land.Flights.Units + land.Sinkers.LostUnits + land.Flights.LostUnits + land.PouredUnits - direct;
        for (int i = 0; i < 1200; i++)
        {
            float x = rng.Range(-54, 54), y = rng.Range(-54, 54), radius = rng.Range(0.3f, 14);
            long before = g.FluidUnits(), units = g.UnitsOf(rng.Range(0.01f, 60));
            switch (rng.Next(20))
            {
                case 5:
                    // Some of it is stirred up, where there is fluid.
                    long ground = g.GroundUnits() + g.SiltUnits(), moved = land.Dent(x, y, MathF.Min(radius, 5f), rng.Range(0.05f, 3f));
                    Assert.True(moved >= 0);
                    Assert.Equal((ground, before), (g.GroundUnits() + g.SiltUnits(), g.FluidUnits()));
                    break;
                case 6:
                    land.Stand(x, y, MathF.Min(radius, 5f), rng.Range(0f, 40f));
                    Assert.Equal(before, g.FluidUnits());
                    break;
                case 7 when land.Sinkers.All.Count < 12:
                    given += land.Sinkers.Add(MathF.Min(x, 17f), y * 0.3f, rng.Range(0.8f, 2.5f), rng.Range(1f, 3f), rng.Range(4f, 60f), rng.Range(0f, 1f)).Held;
                    break;
                case 8 when land.Sinkers.All.Count > 0:
                    given += land.Sinkers.Fill(rng.Next(land.Sinkers.All.Count), units / 4);
                    break;
                case 9 when land.Sinkers.All.Count > 0:
                    given -= land.Sinkers.Empty(rng.Next(land.Sinkers.All.Count), units / 4);
                    break;
                case 10 or 11:
                    given += land.Flights.Throw(new Vector3(x * 0.4f, rng.Range(10f, 50f), y * 0.4f), new Vector3(rng.Range(-9f, 9f), rng.Range(-4f, 6f), rng.Range(-9f, 9f)), 1.4f, units / 8);
                    break;
                case 12 when land.Sinkers.All.Count > 0:
                    int which = rng.Next(land.Sinkers.All.Count);
                    land.Sinkers.Ride(which, units / 3, Vector2.Zero);
                    land.Sinkers.Push(which, new Vector3(rng.Range(-9f, 9f), rng.Range(-9f, 9f), rng.Range(-9f, 9f)));
                    break;
                case 0:
                    long added = land.Pour(x, y, radius, units);
                    direct += added;
                    Assert.True(added == units || added == 0, "a pour is given whole or not at all");
                    Assert.Equal(before + added, g.FluidUnits());
                    break;
                case 1:
                    long silt = g.SiltUnits(), taken = land.Draw(x, y, radius, units);
                    Assert.InRange(taken, 0, units);
                    Assert.Equal(before - taken, g.FluidUnits());
                    Assert.Equal(silt, g.SiltUnits());
                    break;
                case 2:
                    land.Press(x, y, radius, rng.Range(-20, 20));
                    Assert.Equal(before, g.FluidUnits());
                    break;
                case 3 when land.Springs.Count < 4:
                    land.Springs.Add(new Spring(x, y, radius, land.PerStep(rng.Range(0.1f, 12))));
                    break;
                case 4 when land.Drains.Count < 4:
                    land.Drains.Add(new Drain(x, y, radius, land.PerStep(rng.Range(0.1f, 12))));
                    break;
            }
            land.Step();
            Assert.Equal(0, land.Unaccounted);
            Assert.Equal(given, Held());
            foreach (Sinker s in land.Sinkers.All) Assert.True(s.Held >= 0 && s.Held <= s.Most && float.IsFinite(s.At.X + s.At.Y + s.At.Z + s.Speed.Length() + s.Tilt.Length()), $"{s.At}, {s.Speed}, {s.Held} at step {i}");
            if (i % 20 != 0) continue;
            Assert.Equal(solid, g.GroundUnits() + g.SiltUnits() + g.SpilledSiltUnits);
            foreach (int c in Grounds.CellsOf(g))
            {
                Assert.True(g.Depth[c] is >= 0f and < 250f && g.Silt[c] is >= 0f and < 250f, $"depth {g.Depth[c]}, silt {g.Silt[c]} at step {i}");
                Assert.True(g.Ground[c] is >= 0f and < 250f && g.Loose[c] >= 0f && g.Loose[c] <= g.Ground[c], $"ground {g.Ground[c]}, loose {g.Loose[c]} at step {i}");
                Assert.True(float.IsFinite(g.FlowX[c]) && float.IsFinite(g.FlowY[c]));
            }
        }
        Assert.True(land.PouredUnits > 0 && land.DrawnUnits > 0 && land.SprungUnits > 0 && land.DrainedUnits > 0 && g.SpilledUnits > 0, "the test should make all of it happen");
    }

    [Fact]
    public void Drawing_calls_fluid_uphill()
    {
        // A pool at the foot of a slope, and someone standing two metres above its surface.
        Land With()
        {
            Land land = Grounds.Of(64, (x, y) => 5f + 0.5f * MathF.Max(0f, x), new FlowSettings { Rim = Rim.Wall });
            land.Pour(-6f, 0f, 5f, land.Grid.UnitsOf(180));
            for (int i = 0; i < 600; i++) land.Grid.Step(wear: false);
            return land;
        }
        Land called = With(), left = With();
        Assert.True(called.Grid.Depth[Grounds.CellAt(called, 5f, 0f)] < 0.01f);
        long drawn = 0, found = 0;
        for (int i = 0; i < 240; i++)
        {
            drawn += called.Draw(5f, 0f, 6f, called.PerStep(6));
            found += left.Grid.Draw(left.CellX(5f), left.CellY(0f), 5f, left.PerStep(6));
            called.Step();
            left.Step();
        }
        Assert.True(found < drawn / 100, "without calling there is only the film a wave left behind");
        Assert.True(called.Grid.CubicMetresOf(drawn) > 15, $"only {called.Grid.CubicMetresOf(drawn):F1} m³ came");
    }

    [Fact]
    public void Drawing_from_a_lake_lowers_it_and_heaps_nothing_up()
    {
        Land land = Grounds.Of(64, (x, y) => 5f, new FlowSettings { Rim = Rim.Wall });
        foreach (int c in Grounds.CellsOf(land.Grid)) land.Grid.Depth[c] = 3f;
        long before = land.Grid.FluidUnits(), drawn = 0;
        for (int i = 0; i < 600; i++)
        {
            drawn += land.Draw(0f, 0f, 6f, land.PerStep(20));
            land.Step();
            foreach (int c in Grounds.CellsOf(land.Grid)) Assert.True(land.Grid.Depth[c] < 3.2f, $"{land.Grid.Depth[c]} m deep after {i} steps");
        }
        Assert.Equal(600 * land.PerStep(20), drawn);
        Assert.Equal(before - drawn, land.Grid.FluidUnits());
    }

    /// <summary>What falls off is counted in the stretch of rim that it fell from.</summary>
    [Fact]
    public void Overflow_is_reported_where_it_fell()
    {
        const int size = 96;
        for (int stretch = 0; stretch < 4 * size / FlowGrid.StretchCells; stretch += 5)
        {
            Land land = Grounds.Of(size, (x, y) => 5f);
            FlowGrid g = land.Grid;
            var (x, y, outX, outY) = g.StretchAt(stretch);
            Assert.True(MathF.Abs(outX) + MathF.Abs(outY) == 1);
            g.Pour(x - 3 * outX, y - 3 * outY, 3f, g.UnitsOf(3));
            for (int i = 0; i < 90; i++) g.Step(wear: false);
            Assert.True(g.SpilledUnits > 0);
            Assert.Equal(stretch, Array.IndexOf(g.RimUnits, g.RimUnits.Max()));
            // The fluid spreads both ways alike, so the middle of all that fell is the middle of the stretch.
            Assert.True(g.RimUnits[stretch] > g.SpilledUnits / 2);
        }
    }
}

public class LandShapeTests
{
    [Fact]
    public void Dry_ground_comes_to_rest()
    {
        FlowGrid g = TestLand.Hill(96, 9).Grid;
        for (int i = 0; i < 4000; i++) g.Step();
        float[] ground = (float[])g.Ground.Clone(), loose = (float[])g.Loose.Clone();
        for (int i = 0; i < 400; i++) g.Step();
        foreach (int c in Grounds.CellsOf(g)) Assert.True(ground[c] == g.Ground[c] && loose[c] == g.Loose[c]);
    }

    /// <summary>A heap of loose matter slumps into a round cone, not a pyramid, and nothing is lost.</summary>
    [Fact]
    public void Heaps_are_round()
    {
        Land land = Grounds.Of(64, (x, y) => 5f);
        FlowGrid g = land.Grid;
        foreach (int c in Grounds.CellsOf(g))
        {
            int x = (c % g.Stride) - FlowGrid.Pad, y = c / g.Stride - 2;
            if (Math.Abs(x - 32) > 4 || Math.Abs(y - 32) > 4) continue;
            g.Loose[c] = 8f;
            g.Ground[c] += 8f;
        }
        long solid = g.GroundUnits(), lying = g.LooseUnits();
        for (int i = 0; i < 12000; i++) g.Step();
        Assert.Equal(solid, g.GroundUnits());
        Assert.Equal(lying, g.LooseUnits());
        // How far out the heap reaches at half its height, along the grid and across it.
        float top = g.Loose[g.At(32, 32)];
        float Reach(float dx, float dy)
        {
            float r = 0f;
            while (LandPicture.Smooth(g, g.Loose, 32 + dx * r, 32 + dy * r) > top * 0.5f) r += 0.05f;
            return r;
        }
        float along = Reach(1, 0), across = Reach(MathF.Sqrt(0.5f), MathF.Sqrt(0.5f));
        Assert.InRange(across / along, 0.85f, 1.18f);
        for (int y = 1; y < 63; y++)
            for (int x = 1; x < 63; x++)
            {
                float slope = MathF.Abs(g.Ground[g.At(x, y)] - g.Ground[g.At(x - 1, y)]) / g.Settings.CellSize;
                Assert.True(slope < g.Settings.LooseSlope * 1.05f, $"slope {slope} at {x},{y}");
            }
    }

    /// <summary>The same stream, for the same time, over two kinds of rock.</summary>
    [Fact]
    public void Hard_rock_is_cut_more_slowly()
    {
        double CutBy(float hardness)
        {
            Land land = Grounds.Of(64, (x, y) => 20f - 0.5f * x);
            Array.Fill(land.Grid.Layers.Hardness, hardness);
            land.Grid.SetGround((x, y) => 20f - 0.5f * (x - 32) * Grounds.Cell);
            long solid = land.Grid.GroundUnits();
            land.Springs.Add(new Spring(-9f, 0f, 1.5f, land.PerStep(4)));
            for (int i = 0; i < 1800; i++) land.Step();
            return land.Grid.CubicMetresOf(solid - land.Grid.GroundUnits());
        }
        double soft = CutBy(1f), hard = CutBy(8f);
        Assert.True(soft > 5, $"{soft:F1} m³ cut from soft rock");
        Assert.True(soft > 4 * hard, $"soft {soft:F1} m³, hard {hard:F1} m³");
    }

    /// <summary>A hard band across an even slope becomes a step: gentle above, sheer at its edge.</summary>
    [Fact]
    public void A_hard_layer_makes_a_fall()
    {
        Land land = Grounds.Of(96, (x, y) => 30f - 0.4f * x);
        FlowGrid g = land.Grid;
        for (int b = 0; b < Layers.Bands; b++) g.Layers.Hardness[b] = MathF.Abs((b + 0.5f) * Layers.Band - 30f) < 0.4f ? 10f : 1f;
        g.SetGround((x, y) => 30f - 0.4f * (x - 48) * Grounds.Cell);
        land.Springs.Add(new Spring(-15f, 0f, 1.5f, land.PerStep(5)));
        for (int i = 0; i < 5400; i++) land.Step();
        float steepest = 0f;
        for (int x = 12; x < 90; x++)
            steepest = MathF.Max(steepest, (g.Ground[g.At(x - 1, 48)] - g.Ground[g.At(x + 1, 48)]) / (2 * Grounds.Cell));
        Assert.True(steepest > 1.2f, $"the steepest place in the bed slopes by {steepest:F2}, on a hill of 0.4");
    }
}

public class LandFlowTests
{
    /// <summary>An even slope falling towards an angle, with a steady spring high up on it. Run until it has settled.</summary>
    private static Land Stream(float towards, float slope)
    {
        float c = MathF.Cos(towards), s = MathF.Sin(towards);
        Land land = Grounds.Of(128, (x, y) => 40f - slope * (x * c + y * s));
        for (int i = 0; i < 900; i++)
        {
            land.Pour(-14f * c, -14f * s, 2f, land.PerStep(5));
            land.Grid.Step(wear: false);
        }
        return land;
    }

    private static float DepthAt(Land land, float x, float y) => LandPicture.Smooth(land.Grid, land.Grid.Depth, land.CellX(x), land.CellY(y));

    /// <summary>Without <see cref="FlowSettings.Carry"/> it breaks into a ladder of waves with dry ground between them.</summary>
    [Theory]
    [InlineData(0.3f)]
    [InlineData(0.6f)]
    [InlineData(1f)]
    [InlineData(1.6f)]
    public void A_stream_down_a_slope_stays_whole(float slope)
    {
        Land land = Stream(0.4f, slope);
        float least = float.MaxValue, most = 0f;
        for (float r = -10f; r < 20f; r += 0.2f)
        {
            float depth = DepthAt(land, r * MathF.Cos(0.4f), r * MathF.Sin(0.4f));
            least = MathF.Min(least, depth);
            most = MathF.Max(most, depth);
        }
        Assert.True(least > 0.06f && least > 0.3f * most, $"between {least:F3} and {most:F3} m deep along its middle");
    }

    /// <summary>
    /// Fluid let go in bursts runs down as surges that can still be told apart far below, and are still joined to each other.
    /// This is most of what there is to watch, and is easily lost: too much smoothing of any kind makes one even sheet of it.
    /// </summary>
    [Theory]
    [InlineData(0.6f)]
    [InlineData(1f)]
    public void Surges_stay_surges(float slope)
    {
        float c = MathF.Cos(0.4f), s = MathF.Sin(0.4f), least = float.MaxValue, most = 0f;
        Land land = Grounds.Of(128, (x, y) => 40f - slope * (x * c + y * s));
        for (int i = 0; i < 1200; i++)
        {
            // One second in every three.
            if (i % 90 < 30) land.Pour(-14f * c, -14f * s, 2f, land.PerStep(15));
            land.Grid.Step(wear: false);
            if (i < 900) continue;
            float depth = DepthAt(land, 10f * c, 10f * s);
            least = MathF.Min(least, depth);
            most = MathF.Max(most, depth);
        }
        Assert.True(least > 0.06f, $"dry between surges: {least:F3} m");
        Assert.True(most > 1.4f * least, $"between {least:F3} and {most:F3} m deep, 24 m from the source");
    }

    /// <summary>Straight down the slope, whichever way that is, and as wide and as fast at every angle to the grid.</summary>
    [Fact]
    public void A_stream_does_not_follow_the_grid()
    {
        var widths = new List<float>();
        for (int k = 0; k <= 6; k++)
        {
            float towards = k * MathF.PI / 12f, c = MathF.Cos(towards), s = MathF.Sin(towards);
            Land land = Stream(towards, 0.5f);
            // A cut across the stream, thirty metres from where it starts.
            float sum = 0f, middle = 0f, spread = 0f;
            for (float off = -20f; off <= 20f; off += 0.2f)
            {
                float depth = DepthAt(land, 16f * c - off * s, 16f * s + off * c);
                sum += depth;
                middle += depth * off;
                spread += depth * off * off;
            }
            middle /= sum;
            Assert.True(MathF.Abs(middle) < 1f, $"at {15 * k} degrees it is {middle:F2} m off course");
            widths.Add(MathF.Sqrt(spread / sum - middle * middle));
        }
        Assert.True(widths.Max() < 1.35f * widths.Min(), string.Join(", ", widths.Select(w => w.ToString("F2"))));
    }
}

public class LandPictureTests
{
    private static float[] Drawn(FlowGrid g, int which)
    {
        var all = new float[g.Width * g.Height * 4];
        new LandPicture(g).Write(all);
        var field = new float[g.Depth.Length];
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++) field[g.At(x, y)] = all[(y * g.Width + x) * 4 + which];
        return field;
    }

    /// <summary>A pool in a round bowl has a round shore, at the height of its surface, and not one made of cells.</summary>
    [Fact]
    public void Shores_are_smooth()
    {
        const float level = 1.7f, slope = 0.35f;
        Land land = Grounds.Of(64, (x, y) => 5f + slope * MathF.Sqrt(x * x + y * y));
        FlowGrid g = land.Grid;
        foreach (int c in Grounds.CellsOf(g)) g.Depth[c] = FlowGrid.Quantise(MathF.Max(0f, 5f + level - g.Ground[c]));
        float[] depth = Drawn(g, 1);
        for (int k = 0; k < 90; k++)
        {
            float angle = k * MathF.Tau / 90, r = 0f;
            while (LandPicture.Smooth(g, depth, land.CellX(r * MathF.Cos(angle)), land.CellY(r * MathF.Sin(angle))) > 0f) r += 0.01f;
            Assert.True(MathF.Abs(r - level / slope) < 0.2f, $"the shore is {r:F2} m from the middle at {4 * k} degrees, and should be {level / slope:F2}");
        }
    }

    /// <summary>
    /// Cells are as large as a stride, so a front that hopped from one to the next would be the first thing anyone saw. Followed along the
    /// middle of a stream, its edge moves on in every step, and never by much more than its own pace.
    /// </summary>
    [Theory]
    [InlineData(0.02f, 0f)]
    [InlineData(0.15f, 0.785f)]
    [InlineData(0.4f, 0.4f)]
    [InlineData(0.8f, 0f)]
    public void A_front_glides(float slope, float towards)
    {
        float c = MathF.Cos(towards), s = MathF.Sin(towards);
        Land land = Grounds.Of(128, (x, y) => 40f - slope * (x * c + y * s));
        FlowGrid g = land.Grid;
        var at = new List<float>();
        while (at.Count == 0 || at[^1] < 8f)
        {
            land.Pour(-12f * c, -12f * s, 2f, land.PerStep(6));
            g.Step(wear: false);
            Assert.True(g.Steps < 2000, "it never got there");
            float[] depth = Drawn(g, 1);
            float edge = 16f;
            while (edge > -12f && LandPicture.Smooth(g, depth, land.CellX(edge * c), land.CellY(edge * s)) <= 0f) edge -= 0.005f;
            if (edge > -5f) at.Add(edge);
        }
        const int around = 15;
        for (int i = around; i + around + 1 < at.Count; i++)
        {
            float pace = (at[i + around] - at[i - around]) / (2 * around), step = at[i + 1] - at[i];
            Assert.True(step > 0.3f * pace - 0.006f && step < 1.8f * pace + 0.006f, $"{at[i]:F2} m down, it moved {step:F3} m in a step, and {pace:F3} m in a usual one");
        }
    }

    [Fact]
    public void Dry_ground_shows_no_fluid_and_a_busy_land_only_numbers()
    {
        Land land = TestLand.HillAndHollow(96, 3);
        float[] dry = Drawn(land.Grid, 1);
        foreach (int c in Grounds.CellsOf(land.Grid)) Assert.True(dry[c] < 0f);
        for (int i = 0; i < 1500; i++) land.Step();
        float[] depth = Drawn(land.Grid, 1);
        foreach (int c in Grounds.CellsOf(land.Grid))
        {
            Assert.True(float.IsFinite(depth[c]));
            if (land.Grid.Depth[c] > 0.5f) Assert.InRange(depth[c], land.Grid.Depth[c] - 0.15f, land.Grid.Depth[c]);
        }
    }

    /// <summary>The renderer leaves out tiles that are said to be dry, so nothing that shows may ever lie in one.</summary>
    [Fact]
    public void Nothing_shows_in_a_tile_that_is_said_to_be_dry()
    {
        // Seven does not divide the grid, so the tiles are not all the same size.
        const int across = 7;
        Land land = TestLand.HillAndHollow(96, 5);
        FlowGrid g = land.Grid;
        var picture = new LandPicture(g);
        var all = new float[g.Width * g.Height * 4];
        var wet = new bool[across * across];
        picture.Write(all);
        picture.FindWetTiles(wet, across);
        Assert.DoesNotContain(true, wet);
        for (int round = 0; round < 6; round++)
        {
            for (int i = 0; i < 100; i++) land.Step();
            picture.Write(all);
            picture.FindWetTiles(wet, across);
            float[] depth = Drawn(g, 1);
            int shows = 0;
            for (float y = 0f; y <= g.Height - 1; y += 0.5f)
                for (float x = 0f; x <= g.Width - 1; x += 0.5f)
                {
                    if (LandPicture.Smooth(g, depth, x, y) <= 0f) continue;
                    shows++;
                    int column = Math.Min(across - 1, (int)(x / (g.Width - 1) * across)), row = Math.Min(across - 1, (int)(y / (g.Height - 1) * across));
                    Assert.True(wet[row * across + column], $"fluid shows at ({x}, {y}) after {(round + 1) * 100} steps");
                }
            Assert.True(shows > 100);
            Assert.True(wet.Count(w => !w) > across, "too few tiles are left out for this to be worth doing");
        }
    }
}

public class DamTests
{
    /// <summary>The level of the lake above the ridge, in metres.</summary>
    private static float Lake(Land land)
    {
        int i = Grounds.CellAt(land, 0f, -28f);
        return land.Grid.Ground[i] + land.Grid.Depth[i];
    }

    /// <summary>All the fluid that has come through and stands below the ridge or went over the far rim, in cubic metres.</summary>
    private static double Below(Land land)
    {
        FlowGrid g = land.Grid;
        double sum = 0;
        for (int y = (int)land.CellY(8f); y < g.Height; y++)
            for (int x = 0; x < g.Width; x++) sum += g.Depth[g.At(x, y)];
        return sum * g.Settings.CellSize * g.Settings.CellSize + g.SpilledUnits / (double)g.UnitsOf(1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_gentle_dam_holds_and_a_steep_one_sinks_and_lets_the_lake_go(ulong seed)
    {
        Land gentle = TestLand.Dam(256, seed, slope: 0.56f), steep = TestLand.Dam(256, seed);
        float full = Lake(gentle);
        double most = 0, before = 0;
        for (int i = 0; i < 1800; i++)
        {
            gentle.Step();
            if (i < 900) steep.Pour(0f, -28f, 3f, steep.PerStep(30));
            steep.Step();
            if (i % 30 != 29) continue;
            double now = Below(steep);
            most = Math.Max(most, now - before);
            before = now;
        }
        // It may rise a little, as matter slides into it from the banks.
        Assert.True(Lake(gentle) > full - 0.02f && Lake(gentle) < full + 0.2f && Below(gentle) < 1.0, $"left alone, the lake went from {full:F2} m to {Lake(gentle):F2} m, and {Below(gentle):F0} m\u00b3 came through");
        Assert.True(Lake(steep) < full - 1f, $"the lake still stands at {Lake(steep):F2} m of {full:F2} m");
        // Far more comes through in the worst second than was ever poured in one.
        Assert.True(most > 60.0, $"at worst {most:F0} m\u00b3 came through in a second");
        Assert.Equal(0, steep.Unaccounted);
    }
}
