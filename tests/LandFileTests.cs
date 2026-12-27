using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public class LandFileTests
{
    /// <summary>A land in the middle of everything at once: springs, a drain, pours, draws, wear and overflow.</summary>
    private static Land Busy(ulong seed, int steps, int size = 64)
    {
        Land land = TestLand.HillAndHollow(size, seed);
        land.Drains.Add(new Drain(12f, 10f, 3f, land.PerStep(0.5)));
        land.Springs.Add(new Spring(30f, -30f, 3f, land.PerStep(8)));
        Continue(land, steps);
        return land;
    }

    private static void Continue(Land land, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            long now = land.Grid.Steps;
            if (now % 7 == 0) land.Pour(now % 60 - 30, now % 44 - 22, 4f, land.Grid.UnitsOf(6));
            if (now % 50 < 20) land.Draw(5f, 8f, 9f, land.PerStep(12));
            land.Step();
        }
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 333)]
    [InlineData(4, 1207)]
    public void A_loaded_land_goes_on_exactly_like_one_that_was_never_saved(ulong seed, int steps)
    {
        Land land = Busy(seed, steps);
        Land again = LandFile.Read(LandFile.Write(land));
        Assert.Equal(land.Fingerprint(), again.Fingerprint());
        Continue(land, 240);
        Continue(again, 240);
        Assert.Equal(land.Fingerprint(), again.Fingerprint());
        Assert.Equal(0, again.Unaccounted);
    }

    [Fact]
    public void Saving_changes_nothing_and_gives_the_same_bytes_every_time()
    {
        Land land = Busy(5, 400);
        ulong before = land.Fingerprint();
        byte[] first = LandFile.Write(land);
        Assert.Equal(first, LandFile.Write(land));
        Assert.Equal(before, land.Fingerprint());
        Assert.Equal(first, LandFile.Write(LandFile.Read(first)));
    }

    [Fact]
    public void Any_damage_is_noticed()
    {
        byte[] good = LandFile.Write(Busy(6, 200));
        var rng = new Rng(6);
        for (int i = 0; i < 300; i++)
        {
            byte[] bad = (byte[])good.Clone();
            // Bytes 6 and 7 are spare and mean nothing.
            int at = i < HeadBytes.Length ? HeadBytes[i] : 8 + rng.Next(good.Length - 8);
            bad[at] ^= (byte)(1 << rng.Next(8));
            Assert.Throws<InvalidDataException>(() => LandFile.Read(bad));
        }
        for (int length = 0; length < good.Length; length += 1 + good.Length / 40)
            Assert.Throws<InvalidDataException>(() => LandFile.Read(good.AsSpan(0, length)));
    }

    private static readonly int[] HeadBytes = [0, 1, 2, 3, 5];

    [Fact]
    public void A_number_that_cannot_be_kept_exactly_is_refused()
    {
        Land land = Busy(7, 10);
        land.Grid.Depth[land.Grid.At(20, 20)] = 0.1f;
        Assert.Throws<InvalidDataException>(() => LandFile.Write(land));
    }

    /// <summary>
    /// Files written by every version so far must open for ever. This one was written in Session 02. The numbers describe what
    /// was in it, not how it is tuned, so only a mistake in reading can change them. Never write the file anew: when the
    /// format changes, add another beside it.
    /// </summary>
    [Fact]
    public void Version_1_still_opens()
    {
        Land land = LandFile.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "land-v1.land")));
        FlowGrid g = land.Grid;
        Assert.Equal((48, 48, 100f / 48, Rim.Spill, 1503L), (g.Width, g.Height, g.Settings.CellSize, g.Settings.Rim, g.Steps));
        Assert.Equal((2, 1), (land.Springs.Count, land.Drains.Count));
        Assert.Equal(new Spring(30f, -30f, 3f, land.PerStep(8)), land.Springs[1]);
        Assert.Equal(new Drain(12f, 10f, 3f, land.PerStep(0.5)), land.Drains[0]);
        Assert.Equal((2983553349L, 1911676L, 43685544L, 2484444L), (g.GroundUnits(), g.LooseUnits(), g.FluidUnits(), g.SiltUnits()));
        Assert.Equal((46717853L, 1983523L, 9835632L, 338580L), (land.PouredUnits, land.DrawnUnits, land.SprungUnits, land.DrainedUnits));
        Assert.Equal((10545838L, 939776L), (g.SpilledUnits, g.SpilledSiltUnits));
        Assert.Equal(0x727AD85B9E893129UL, land.Fingerprint());
        Assert.Equal(0, land.Unaccounted);
        for (int i = 0; i < 100; i++) land.Step();
        Assert.Equal(0, land.Unaccounted);
    }

    /// <summary>Written in Session 05, with one of each kind that stands, hangs, floats, is stacked, hangs from a line with another or fell off, and some fluid in the air.</summary>
    [Fact]
    public void Version_2_still_opens()
    {
        Land land = LandFile.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "land-v2.land")));
        FlowGrid g = land.Grid;
        Assert.Equal((48, 48, 700L), (g.Width, g.Height, g.Steps));
        Assert.Equal((2978819593L, 341983L, 10941305L, 645902L), (g.GroundUnits(), g.LooseUnits(), g.FluidUnits(), g.SiltUnits()));
        Assert.Equal((9983820L, 663397L, 1761900L, 141018L), (land.PouredUnits, land.DrawnUnits, land.SprungUnits, land.DrainedUnits));
        Assert.Equal((105696L, 0L, 58890L, 13), (land.Sinkers.LostUnits, land.Flights.LostUnits, land.Flights.Units, land.Flights.All.Count));
        List<Sinker> all = land.Sinkers.All;
        Assert.Equal([308029L, 298970L, 21743L, 815372L, 90597L, 72477L, 108716L, 0L], all.Select(s => s.Held));
        Assert.Equal([-1, -1, -1, -1, -1, 6, 5, -1], all.Select(s => s.Partner));
        Assert.Equal([true, true, false, true, true, false, true, false], all.Select(s => s.Rests));
        Assert.Equal((3, true, 1.6f, 2.2f, 0.4f), (all[4].On, all[7].Gone, all[0].Radius, all[0].Tall, all[0].Turn));
        Assert.Equal(0x188749B9FF295194UL, land.Fingerprint());
        Assert.Equal(0, land.Unaccounted);
        for (int i = 0; i < 100; i++) land.Step();
        Assert.Equal(0, land.Unaccounted);
    }

    /// <summary>Written in Session 07: a land that ends before its grid does, with a hole in it.</summary>
    [Fact]
    public void Version_3_still_opens()
    {
        Land land = LandFile.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "land-v3.land")));
        FlowGrid g = land.Grid;
        Assert.Equal((64, 64, 1100L), (g.Width, g.Height, g.Steps));
        Brink brink = g.Brink!;
        Assert.Equal((1885, 2), (brink.Inside.Count(far => far > 0f), brink.Lines));
        Assert.True(brink.Is(20, 32) && !brink.Is(40, 26) && !brink.Is(3, 3));
        Assert.Equal((2130534133L, 553243L, 18100006L, 553201L), (g.GroundUnits(), g.LooseUnits(), g.FluidUnits(), g.SiltUnits()));
        Assert.Equal((13207002L, 0L, 11811800L, 346107L), (land.PouredUnits, land.DrawnUnits, land.SprungUnits, land.DrainedUnits));
        Assert.Equal((6572689L, 366486L), (g.SpilledUnits, g.SpilledSiltUnits));
        Assert.Equal(0x0C17DD80A73CDDB8UL, land.Fingerprint());
        Assert.Equal(0, land.Unaccounted);
        for (int i = 0; i < 100; i++) land.Step();
        Assert.Equal(0, land.Unaccounted);
    }
}
