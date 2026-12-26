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
}
