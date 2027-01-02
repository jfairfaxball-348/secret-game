using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

/// <summary>Weight leans towards weight in the second depth, and nowhere else.</summary>
public class LeanTests(ITestOutputHelper output)
{
    /// <summary>A land of the first depth after somebody has fought and poured on it for a while, in one number.</summary>
    private static ulong After(Shard shard, ulong seed)
    {
        var p = new Playing(shard.Land, shard.Start.X, shard.Start.Y, weight: 0.6f, seed: seed);
        for (int k = 0; k < 6; k++) p.Fray.Add((Kind)(k % 3), shard.Start.X + (k - 2.5f) * 2f, shard.Start.Y + 4 - k, awake: true);
        var rng = new Rng(seed);
        for (int i = 0; i < 300; i++)
        {
            var pressed = i % 11 == 0 ? (Deeds)(1 << rng.Next(5)) : Deeds.None;
            p.Step(new Wish(new Vector2(rng.Range(-1, 1), rng.Range(-1, 1)), pressed, pressed, Pour: i % 75 < 37 ? 0.85f : 0f, Draw: i % 75 >= 37 ? 1f : 0f));
        }
        ulong h = shard.Land.Fingerprint();
        void Mix(Vector3 v)
        {
            foreach (float f in (ReadOnlySpan<float>)[v.X, v.Y, v.Z]) h = (h ^ BitConverter.SingleToUInt32Bits(f)) * 0x100000001B3UL;
        }
        Mix(p.Who.Body.At);
        Mix(p.Who.Body.Speed);
        foreach (Foe foe in p.Fray.Foes) { Mix(foe.At); Mix(foe.Tip); h = (h ^ (ulong)foe.Exchange.Carried) * 0x100000001B3UL; }
        return h;
    }

    /// <summary>Measured at the end of Session 17, before there was anything further down.</summary>
    [Theory]
    [InlineData(0, Form.Slab, 0xC77F4981FEC6FB88UL)]
    [InlineData(1, Form.Twins, 0xF732C0696AA437ACUL)]
    [InlineData(2, Form.Stair, 0x0BFBD43548897916UL)]
    public void Above_everything_stays_as_it_was_to_the_bit(int departure, Form form, ulong before)
    {
        var (seed, shape) = new Voyage(34)[departure];
        Assert.Equal(form, shape);
        Assert.Equal(before.ToString("X16"), After(LandMaker.Make(seed, shape), seed).ToString("X16"));
    }

    [Fact]
    public void The_first_bowl_and_the_order_of_the_lands_stay_as_they_were()
    {
        Assert.Equal("CDD1D28B6412CF0C", After(Sounding.Make(18), 18).ToString("X16"));
        var voyage = new Voyage(34);
        Assert.Equal("8,7,0,10,2,6,3,1,12,9,11,5,4,6,1,12,2,8,11,5,0,3,4,7,10,9,6,11,1,12,7,0,9,4,2,5,3,8,10,0,1,2,6,3,10,4,9,11,5,8,7,12,0,4,2,9,3,8,10,12",
            string.Join(",", Enumerable.Range(0, 60).Select(k => (int)voyage[k].Form)));
    }

    private static Land Flat(float leans, int size = 96, Rim rim = Rim.Wall)
    {
        var g = new FlowGrid(size, size, new FlowSettings { Rim = rim });
        g.SetGround((_, _) => 10f);
        return new Land(g) { Leans = leans };
    }

    [Fact]
    public void A_wide_sheet_holds_itself_apart()
    {
        float gain = Flat(1f).Grid.Gain;
        output.WriteLine($"gain {gain}");
        Assert.InRange(gain, 0.4f, 0.7f);
    }

    [Theory, InlineData(1.5f), InlineData(3.5f), InlineData(9f)]
    public void A_lake_calms_down_and_keeps_every_unit(float depth)
    {
        Land land = Flat(1f, 64);
        FlowGrid g = land.Grid;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) g.Depth[g.At(x, y)] = FlowGrid.Quantise(depth);
        g.Pour(20, 32, 6, g.UnitsOf(60));
        long all = g.FluidUnits();
        float Fastest() { float most = 0f; for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) most = MathF.Max(most, g.Speed[g.At(x, y)]); return most; }
        var fast = new List<float>();
        for (int i = 0; i < 3600; i++)
        {
            land.Weigh(new Vector3(5f, 10f, -4f), 40f);
            g.Step(wear: false);
            land.Laden.Clear();
            if (i % 600 == 599) fast.Add(Fastest());
        }
        output.WriteLine($"{depth} m: {string.Join(" ", fast.Select(f => f.ToString("F3")))} m/s, {g.Depth[g.At(32, 32)]:F2} m in the middle, {g.Depth[g.At(2, 2)]:F2} m in a corner, {g.Depth[g.At(45, 21)]:F2} m at whoever is heavy");
        Assert.Equal(all, g.FluidUnits());
        // It dies away as slowly as it does above (measured: 0.02 m/s there after two minutes), and never grows.
        Assert.True(fast[^1] < 0.1f && fast[^1] < 0.5f * fast[0], $"still {fast[^1]} m/s");
        Assert.True(g.Depth[g.At(32, 32)] > g.Depth[g.At(2, 2)] + 0.5f);
        for (int y = 1; y < 63; y++)
            for (int x = 1; x < 63; x++)
            {
                float At(int a, int b) => g.Depth[g.At(a, b)];
                Assert.True(MathF.Abs(At(x, y) - 0.25f * (At(x - 1, y) + At(x + 1, y) + At(x, y - 1) + At(x, y + 1))) < 0.03f, $"out of line at {x},{y}");
            }
    }

    [Fact]
    public void What_sleeps_would_not_have_moved()
    {
        Land one = TestLand.HillAndHollow(96, 3), two = TestLand.HillAndHollow(96, 3);
        one.Leans = two.Leans = 1f;
        two.Grid.NothingSleeps = true;
        foreach (Land land in (Land[])[one, two])
            for (int i = 0; i < 500; i++)
            {
                if (i < 60) land.Pour(-10f, 5f, 3f, land.PerStep(30));
                land.Weigh(new Vector3(12f - 0.02f * i, 0f, 3f), 30f);
                land.Step();
            }
        Assert.Equal(one.Fingerprint(), two.Fingerprint());
    }

    [Theory, InlineData(0f), InlineData(1f)]
    public void A_puddle_comes_to_a_lake_and_to_whoever_is_full(float leans)
    {
        foreach (bool lake in (bool[])[true, false])
        {
            Land land = Flat(leans);
            FlowGrid g = land.Grid;
            // A lake in a hollow of its own, or somebody who stands there with all they can carry.
            if (lake)
            {
                g.SetGround((x, y) => Vector2.Distance(new(x, y), new(64, 48)) is var r && r < 18 ? 7f + 3f * MathF.Pow(r / 18f, 6f) : 10f);
                for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++) g.Depth[g.At(x, y)] = MathF.Max(9.6f - g.Ground[g.At(x, y)], 0f);
            }
            for (int i = 0; i < 200; i++) land.Step();
            g.Pour(32, 48, 4, g.UnitsOf(3.5));
            float Middle()
            {
                double sum = 0, at = 0;
                for (int y = 0; y < 96; y++) for (int x = 0; x < 45; x++) { float d = g.Depth[g.At(x, y)]; sum += d; at += d * x; }
                return (float)(at / sum);
            }
            float began = Middle();
            for (int i = 0; i < 300; i++)
            {
                if (!lake) land.Weigh(new Vector3((44 - 47.5f) * g.Settings.CellSize, 10f, 0f), 42f);
                land.Step();
            }
            float went = (Middle() - began) * g.Settings.CellSize;
            output.WriteLine($"leans {leans}, {(lake ? "lake" : "somebody")}: {went:F2} m in 10 s");
            if (leans > 0f) Assert.True(went > 0.4f); else Assert.InRange(went, -0.05f, 0.05f);
        }
    }

    [Fact]
    public void It_goes_on_after_a_quit_as_if_there_had_been_none()
    {
        Land land = TestLand.HillAndHollow(96, 5);
        land.Leans = 1f;
        land.Sinkers.Add(4f, 3f, 1.5f, 2.4f, 40f, 0.9f);
        land.Sinkers.Add(9f, 3f, 1.2f, 2f, 20f, 0.05f);
        for (int i = 0; i < 200; i++)
        {
            if (i % 9 == 0) land.Flights.Throw(new Vector3(-6f, 30f, 2f), new Vector3(3f, 4f, 0f), 1f, 40000, bent: new Vector2(-2f, 5f));
            land.Weigh(new Vector3(-3f, 0f, 1f), 30f);
            land.Step();
        }
        Land copy = LandFile.Read(LandFile.Write(land)), other = LandFile.Copy(land);
        Assert.Equal(1f, copy.Leans);
        foreach (Land l in (Land[])[land, copy, other])
            for (int i = 0; i < 200; i++) { l.Weigh(new Vector3(-3f, 0f, 1f), 30f); l.Step(); }
        Assert.Equal(land.Fingerprint(), copy.Fingerprint());
        Assert.Equal(land.Fingerprint(), other.Fingerprint());
        Assert.Equal(0, land.Unaccounted);
    }

    [Fact]
    public void An_empty_one_comes_and_a_full_one_stays()
    {
        float Went(float leans, float full)
        {
            Land land = Flat(leans);
            Sinker light = land.Sinkers.Add(0f, 0f, 1.2f, 2f, 20f, full);
            land.Sinkers.Add(7f, 0f, 1.6f, 2.6f, 60f, 1f);
            for (int i = 0; i < 90; i++) land.Step();
            return light.At.X;
        }
        output.WriteLine($"empty {Went(1f, 0f):F2} m, full {Went(1f, 1f):F2} m, above {Went(0f, 0f):F2} m");
        Assert.Equal(0f, Went(0f, 0f));
        Assert.Equal(0f, Went(1f, 1f), 0.02f);
        Assert.InRange(Went(1f, 0f), 1f, 6f);
    }

    private static byte[] Data(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + "-v8.land"));

    [Fact]
    public void Eighth_books_open_where_nothing_leans_and_keep_all_they_had()
    {
        Journey j = JourneyFile.Read(Data("journey"));
        Assert.Equal((41.5, 1, true, Depth.Quarter), (j.Hour, j.Went.Broken, j.Went.Peopled, j.Depth));
        Assert.Equal(0f, j.Here!.Shard.Land.Leans);
        Assert.Single(j.Here.Shard.Land.Falls);
        var p = new Playing(j.Here.Shard.Land, 0f, 0f);
        j.Feet!.Restore(p.Seen);
        j.Here.Restore(p.Fray, true);
        Assert.Equal(4, p.Fray.Foes.Count);
        Assert.Equal(j.Here.People, Fields.Write(s => p.Fray.Keep(s, layout: Fray.WithHours)));
        var v = JourneyFile.ReadPlace(Data("visit"));
        v.Restore(p.Fray, false);
        Assert.NotEmpty(p.Fray.Silts.Banks);
        foreach (string name in new[] { "free", "caught" })
        {
            Journey air = JourneyFile.Read(Data(name));
            Fields.Read(air.Player, s => p.Fray.Keep(s));
            Assert.Equal(air.Air, Dive.Load(air.Air!, p.Exchange).Save());
            Journey now = JourneyFile.Read(JourneyFile.Write(air with { Player = Fields.Write(s => p.Fray.Keep(s)) }, 9));
            Assert.Equal(air.Past, now.Past);
        }
    }

    /// <summary>A level field with something that is full on it, and somebody so many metres beside it.</summary>
    private static Playing Beside(float leans, float weight, float away = 6f, float above = 0.01f)
    {
        Land land = Flat(leans);
        land.Sinkers.Add(0f, 0f, 1.7f, 2.6f, 70f, 1f);
        return new Playing(land, away, 0f, above, weight);
    }

    [Fact]
    public void Whoever_is_light_flies_to_what_is_heavy_and_whoever_is_full_hardly_does()
    {
        float Went(float leans, float weight)
        {
            Playing p = Beside(leans, weight, above: 3f);
            for (int i = 0; i < 8; i++) p.Step(new Wish(default, default, Deeds.Jump));
            return -p.Who.Body.Speed.X;
        }
        float light = Went(1f, 0f), half = Went(1f, 0.5f), full = Went(1f, 1f);
        output.WriteLine($"light {light:F2}, half {half:F2}, full {full:F2} m/s after a quarter of a second");
        Assert.Equal(0f, Went(0f, 0f));
        Assert.InRange(light, 1f, 3f);
        Assert.True(light > 1.3f * half && half > 1.15f * full);
    }

    [Fact]
    public void Feet_slide_a_little_towards_it_and_never_over_an_edge()
    {
        float Slid(float weight) { Playing p = Beside(1f, weight, 4f); p.For(1.5f); return 4f - p.Who.Body.At.X; }
        float light = Slid(0f), full = Slid(1f);
        output.WriteLine($"light {light:F2} m, full {full:F2} m");
        Assert.InRange(light, 0.4f, 2.1f);
        Assert.InRange(full, -0.01f, 0.05f);
        // A gap as wide as a gate between the two, and nothing in it.
        var g = new FlowGrid(96, 96);
        g.SetGround((x, _) => x is > 52 and < 58 ? 2f : 10f);
        // Hard, or the edge itself would give way.
        Array.Fill(g.Layers.Hardness, 40f);
        var land = new Land(g) { Leans = 1f };
        land.Sinkers.Add(0f, 0f, 1.7f, 2.6f, 70f, 1f);
        var q = new Playing(land, 6.5f, 0f, weight: 0f);
        q.For(4f);
        Assert.InRange(q.Who.Body.At.Y, 9.5f, 11f);
    }

    [Theory, InlineData(-1f), InlineData(1f)]
    public void A_pour_bends_round_to_a_vessel_with_something_in_it(float side)
    {
        Land land = Flat(1f);
        // Nearly as far to the side as ahead.
        land.Sinkers.Add(side * 4.6f, 5f, 1.5f, 2.2f, 60f, 0.5f);
        var p = new Playing(land, 0f, 0f, weight: 1f);
        long began = land.Sinkers.All[0].Held, all = p.Everything;
        float most = 0f;
        for (int i = 0; i < 75; i++)
        {
            p.Step(new Wish(default, Pour: 1f));
            most = MathF.Max(most, p.Who.Aim.Bent.Length());
        }
        float got = (float)land.Grid.CubicMetresOf(land.Sinkers.All[0].Held - began);
        output.WriteLine($"{got:F1} m³ went in, drawn aside by {most:F1} m/s², facing {p.Who.Body.Facing:F2}");
        Assert.Equal(0, p.Who.Aim.Into);
        Assert.InRange(got, 12f, 40f);
        Assert.Equal(all, p.Everything);
    }
}
