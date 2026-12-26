using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Tests;

public class TinkerTests
{
    /// <summary>Two of the changes only, for speed. "sg tinker" makes them all, one after the other on the same land.</summary>
    [Fact]
    public void A_bot_changes_a_land_on_purpose_and_that_is_still_so_after_loading()
    {
        Tinker.Change[] changes = [.. Tinker.Changes.Where(c => c.Name is "lets the lake out" or "lifts one of two")];
        Assert.Equal(2, changes.Length);
        Land land = ToyLand.Make(256, 1), alone = ToyLand.Make(256, 1);
        var play = new Playing(land, ToyLand.Start.X, ToyLand.Start.Y);
        long all = play.Everything;
        var bot = new Tinker(play);
        foreach (Tinker.Change change in changes) change.Do(bot);
        bot.Wait(6f);
        while (alone.Grid.Steps < land.Grid.Steps) alone.Step();
        Land loaded = LandFile.Read(LandFile.Write(land));
        Assert.Equal(land.Fingerprint(), loaded.Fingerprint());
        foreach (Tinker.Change change in changes)
        {
            double without = change.Measure(alone), with = change.Measure(land);
            Assert.True(Math.Abs(with - without) > change.Least, $"{change.Name}: {without} without it, {with} with it. {string.Join(' ', bot.Diary)}");
            Assert.Equal(with, change.Measure(loaded));
        }
        Assert.Equal(all, play.Everything);
        Assert.Equal(0, land.Unaccounted);
    }

    /// <summary>What a land is made of may take a while to come to rest, but nothing in it may give way by itself.</summary>
    [Fact]
    public void Nothing_in_the_toy_land_happens_by_itself()
    {
        Land land = ToyLand.Make(256, 1);
        var before = land.Sinkers.All.Select(s => (s.At, s.Rests)).ToArray();
        double lake = Tinker.Fluid(land, ToyLand.Lake, 13f);
        // One floats down the spiral, round and round.
        double Angle() => Math.Atan2(land.Sinkers.All[10].At.Z - ToyLand.Spiral.Y, land.Sinkers.All[10].At.X - ToyLand.Spiral.X);
        double last = Angle(), turns = 0;
        for (int i = 0; i < 1800; i++)
        {
            land.Step();
            double now = Angle();
            turns += Math.IEEERemainder(now - last, Math.Tau) / Math.Tau;
            last = now;
        }
        Assert.True(turns > 0.3, $"{turns} turns, now at {land.Sinkers.All[10].At}");
        Assert.InRange(Tinker.Fluid(land, ToyLand.Lake, 13f), 0.97 * lake, 1.03 * lake);
        for (int k = 0; k < before.Length; k++)
        {
            Sinker s = land.Sinkers.All[k];
            Assert.False(s.Gone, $"number {k} is gone");
            if (before[k].Rests || s.Full >= Sinker.Floats) Assert.True((s.At - before[k].At).Length() < 0.6f, $"number {k} went from {before[k].At} to {s.At}");
        }
    }
}
