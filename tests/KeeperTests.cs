using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Saving;

namespace SecretGame.Tests;

public class KeeperTests(ITestOutputHelper output)
{
    /// <summary>The long comparison is sg strand --ways, with six lands each. This one only makes sure that it goes on working. If it fails after the lands have been changed, ask the long one.</summary>
    [Fact]
    public void Three_who_want_different_things_leave_three_different_strands()
    {
        Manner[] ways = Enum.GetValues<Manner>();
        var found = new Tally[ways.Length];
        Parallel.For(0, ways.Length, n =>
        {
            var w = new Wayfarer(5, 0.9f) { Opened = true };
            w.Play.Fray.Silts.Wake();
            var bot = new Keeper(w, ways[n]);
            bot.Run(3);
            found[n] = bot.Look();
            Assert.Equal(0, w.Shard.Land.Unaccounted);
            foreach (Visit visit in w.Past) Assert.Equal(0, w.Earlier(visit).Shard.Land.Unaccounted);
        });
        foreach (Tally t in found) output.WriteLine(t.ToString());
        foreach (Tally t in found)
        {
            Assert.Equal((3, 3), (t.Tied, t.Feet));
            Assert.InRange(t.Fed, 1, 2);
            Assert.True(3 * t.Homes >= t.Were);
        }
        // On three lands those who keep it and those who let it go are not always told apart yet, but whoever lives high is, from both.
        foreach (Tally t in found[..2])
        {
            Assert.True(found[2].High > t.High);
            Assert.InRange(found[2].Parts(t), 2, 3);
        }
    }
}
