using System.Numerics;
using SecretGame.Core.Flow;

namespace SecretGame.Tests;

public class SinkerTests
{
    private static void Wait(Land land, float seconds)
    {
        for (int i = 0; i < seconds * 30f; i++) land.Step();
    }

    /// <summary>Level ground, 10 m high, with rims high enough that nothing runs off.</summary>
    private static Land Level(float height = 10f, int size = 64) => Grounds.Of(size, (x, y) => height, new FlowSettings { Rim = Rim.Wall });

    [Fact]
    public void The_less_is_in_it_the_higher_it_hangs()
    {
        float last = float.MaxValue;
        foreach (float full in (float[])[0f, 0.06f, 0.12f, 0.2f, 0.3f, 0.6f, 1f])
        {
            Land land = Level();
            Sinker s = land.Sinkers.Add(0f, 0f, 1.5f, 2f, 20f, 0.1f);
            s.Held = (long)(s.Most * (double)full);
            Wait(land, 20f);
            float high = s.At.Y - 10f;
            Assert.True(high < last + 0.05f, $"{high} m with {full}, {last} m with less");
            if (full == 0f) Assert.InRange(high, Sinkers.High - 0.3f, Sinkers.High + 0.3f);
            if (full > 0.25f) Assert.True(s.Rests && high < 0.1f, $"{high} m with {full}");
            last = high;
        }
    }

    [Fact]
    public void Whoever_stands_on_it_counts_as_if_they_were_in_it()
    {
        Land land = Level();
        Sinker s = land.Sinkers.Add(0f, 0f, 1.5f, 2f, 20f, 0f);
        Wait(land, 5f);
        Assert.False(s.Rests);
        for (int i = 0; i < 300; i++) { land.Sinkers.Ride(0, s.Most / 2, Vector2.Zero); land.Step(); }
        Assert.True(s.Rests);
        Wait(land, 20f);
        Assert.InRange(s.At.Y, 10f + Sinkers.High - 0.6f, 10f + Sinkers.High + 0.3f);
    }

    [Fact]
    public void With_some_in_it_it_floats_and_with_more_it_goes_under()
    {
        (float Foot, float Top) After(float full)
        {
            Land land = Level();
            land.Pour(0f, 0f, 12f, land.Grid.UnitsOf(2400f));
            Sinker s = land.Sinkers.Add(1f, 0f, 1.5f, 2f, 20f, full);
            Wait(land, 20f);
            float surface = land.GroundAt(s.At.X + 3f, s.At.Z) + land.DepthAt(s.At.X + 3f, s.At.Z);
            return (s.At.Y - surface, s.Top - surface);
        }
        var (foot, top) = After(0.38f);
        Assert.True(foot < -0.3f && top > 0.3f, $"foot {foot}, top {top}");
        (foot, top) = After(0.95f);
        Assert.True(top < -0.5f, $"foot {foot}, top {top}");
    }

    [Fact]
    public void The_heavier_it_falls_the_deeper_the_hole()
    {
        float last = 0f;
        foreach (float full in (float[])[0.3f, 0.6f, 1f])
        {
            Land land = Level();
            long ground = land.Grid.GroundUnits() + land.Grid.SiltUnits();
            Sinker s = land.Sinkers.Add(0f, 0f, 1.5f, 2f, 20f, full);
            s.At.Y += 25f;
            Wait(land, 6f);
            float hole = 10f - land.GroundAt(0f, 0f);
            Assert.True(s.Rests && hole > last + 0.05f, $"{hole} m with {full}, {last} m with less");
            Assert.Equal(ground, land.Grid.GroundUnits() + land.Grid.SiltUnits());
            last = hole;
        }
        Assert.InRange(last, 0.5f, 3f);
    }

    [Fact]
    public void A_river_takes_the_light_ones_along_and_not_the_heavy_ones()
    {
        float Went(float full)
        {
            Land land = Grounds.Of(96, (x, y) => 20f - 0.12f * y + 0.25f * MathF.Abs(x));
            Sinker s = land.Sinkers.Add(0f, -8f, 1.2f, 1.8f, 12f, full);
            for (int i = 0; i < 600; i++) { land.Pour(0f, -15f, 2f, land.PerStep(16f)); land.Step(); }
            return s.At.Z + 8f;
        }
        float light = Went(0.32f), heavy = Went(1f);
        Assert.True(light > 4f && MathF.Abs(heavy) < 1.5f, $"light {light} m, heavy {heavy} m");
    }

    [Fact]
    public void Fluid_goes_round_one_that_stands_in_it_and_cannot_get_out_under_it()
    {
        Land With(bool stopper)
        {
            Land land = Level();
            land.Pour(0f, 0f, 8f, land.Grid.UnitsOf(300f));
            land.Drains.Add(new Drain(0f, 0f, 0.8f, land.PerStep(6f)));
            if (stopper) land.Sinkers.Add(0f, 0f, 1.5f, 2f, 20f, 0.9f);
            Wait(land, 15f);
            return land;
        }
        Assert.True(With(false).DrainedUnits > 0);
        Land stopped = With(true);
        Assert.True(stopped.DrainedUnits < stopped.PerStep(6f) * 40, "it should have closed the drain almost at once");
        // It is not under water itself, for it takes up that room.
        Assert.True(stopped.DepthAt(0f, 0f) < 0.4f * stopped.DepthAt(8f, 0f), $"{stopped.DepthAt(0f, 0f)} m inside, {stopped.DepthAt(8f, 0f)} m outside");
    }

    [Fact]
    public void Of_two_on_one_line_the_heavier_goes_down()
    {
        Land land = Level();
        Sinker a = land.Sinkers.Add(-4f, 0f, 1.5f, 2f, 20f, 0.3f), b = land.Sinkers.Add(4f, 0f, 1.5f, 2f, 20f, 0.3f);
        land.Sinkers.Pair(0, 1, 16f, 0f);
        Wait(land, 3f);
        Assert.InRange(a.At.Y - b.At.Y, -0.1f, 0.1f);
        land.Sinkers.Fill(1, b.Most / 8);
        Wait(land, 8f);
        Assert.True(a.At.Y > b.At.Y + 4f, $"{a.At.Y} and {b.At.Y}");
        Assert.Equal(32f, a.At.Y + b.At.Y, 2);
        land.Sinkers.Fill(0, a.Most / 4);
        Wait(land, 8f);
        Assert.True(a.At.Y < b.At.Y - 4f, $"{a.At.Y} and {b.At.Y}");
    }

    [Fact]
    public void Whatever_is_thrown_comes_down_when_and_where_it_should()
    {
        Land land = Level();
        float g = Flights.Pull, up = 3f, level = 6f, high = 1.5f;
        long units = land.Grid.UnitsOf(2f);
        land.Flights.Throw(new Vector3(-6f, 10f + high, 0f), new Vector3(level, up, 0f), 1.2f, units);
        float takes = (up + MathF.Sqrt(up * up + 2f * g * high)) / g;
        int steps = 0;
        while (land.PouredUnits == 0 && steps < 300) { Assert.Equal(units, land.Flights.Units); land.Step(); steps++; }
        Assert.InRange(steps / 30f, takes - 0.05f, takes + 0.08f);
        Landing down = Assert.Single(land.Flights.News);
        Assert.InRange(down.At.X, -6f + level * takes - 0.4f, -6f + level * takes + 0.4f);
        Assert.Equal((units, 0L, 0L), (land.PouredUnits, land.Flights.Units, land.Unaccounted));
    }

    [Fact]
    public void A_sinker_catches_what_falls_into_it_and_the_rest_runs_over()
    {
        Land land = Level();
        Sinker s = land.Sinkers.Add(0f, 0f, 1.5f, 2f, 20f, 0f);
        long units = land.Grid.UnitsOf(1f), all = 0;
        for (int i = 0; i < 240; i++) { all += land.Flights.Throw(s.At + new Vector3(0f, s.Tall + 4f, 0f), Vector3.Zero, 1.2f, i < 60 ? units / 2 : 0); land.Step(); }
        Assert.Equal(s.Most, s.Held);
        Assert.Equal(all - s.Most, land.PouredUnits);
        Assert.Equal(0, land.Flights.Units);
    }

    [Fact]
    public void Pushed_over_the_rim_it_is_gone_with_all_that_is_in_it()
    {
        Land land = Level();
        Sinker s = land.Sinkers.Add(9f, 0f, 1.5f, 2f, 20f, 0.6f);
        long held = s.Held;
        for (int i = 0; i < 600; i++) { if (i < 200) land.Sinkers.Push(0, new Vector3(2f, 0f, 0f)); land.Step(); }
        Assert.True(s.Gone);
        Assert.Equal((0L, held), (s.Held, land.Sinkers.LostUnits));
    }

    [Fact]
    public void Two_never_stand_in_the_same_place()
    {
        Land land = Level();
        for (int k = 0; k < 6; k++) land.Sinkers.Add(0.3f * k, 0.1f * k * k, 1.4f, 2f, 20f, 0.3f + 0.1f * k);
        Wait(land, 20f);
        foreach (Sinker a in land.Sinkers.All)
            foreach (Sinker b in land.Sinkers.All)
            {
                float far = new Vector2(a.At.X - b.At.X, a.At.Z - b.At.Z).Length();
                Assert.True(a == b || far > 0.75f * (a.Radius + b.Radius) || MathF.Abs(a.At.Y - b.At.Y) > 1.4f, $"{a.At} and {b.At}");
            }
    }
}
