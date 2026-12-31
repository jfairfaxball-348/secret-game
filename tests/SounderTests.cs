using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class SounderTests
{
    [Fact]
    public void Fourth_books_keep_their_own_hill_and_any_flight_already_under_way()
    {
        static byte[] Old(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + "-v4.land"));
        var j = JourneyFile.Read(Old("journey"));
        var v = JourneyFile.ReadPlace(Old("visit"));
        var p = new Playing(v.Shard.Land, 0, 0);
        v.Restore(p.Fray, false);
        Assert.Equal(j.Here!.Shard.Land.Fingerprint(), v.Shard.Land.Fingerprint());
        j.Here.Restore(p.Fray, true);
        Assert.True(p.Who.Slope.Total > 0);
        Assert.Equal(j.Here.People, Fields.Write(s => p.Fray.Keep(s)));
        var voyage = new Voyage(j.Seed);
        Assert.True(voyage.Offers(j.Departures, j.From, j.Opened, j.FirstOffer));
        foreach (string name in new[] { "free", "caught" })
        {
            var air = JourneyFile.Read(Old(name));
            Fields.Read(air.Player, s => p.Fray.Keep(s));
            Assert.Equal(j.Here.People, air.Player);
            var dive = Dive.Load(air.Air!, p.Exchange);
            Assert.Equal(name == "caught", dive.Caught);
            Assert.Equal(air.Air, dive.Save());
            air = JourneyFile.Read(JourneyFile.Write(air, 19));
            Assert.False(voyage.Offers(air.Departures, air.From, air.Opened, air.FirstOffer));
            Assert.True(voyage.Offers(air.Departures + 1, air.From, air.Opened, air.FirstOffer));
        }
    }

    private static Playing On(Shard shard, float z = -6f, float weight = 0.5f)
    {
        var p = new Playing(shard.Land, 0, z, weight: weight, seed: shard.Seed);
        Haunts.Fill(p.Fray, shard.Haunts[0], shard.Start);
        return p;
    }

    [Theory, InlineData(1), InlineData(2), InlineData(5)]
    public void Both_banks_and_the_foot_are_in_reach(int seed)
    {
        Shard s = Sounding.Make((ulong)seed);
        Assert.True(s.Verdict.Wrong == null, s.Verdict.ToString());
        Playing p = On(s);
        float ledge = p.Who.Ground.GroundAt(0, -2.5f) - p.Seen.GroundAt(0, -2.5f);
        Assert.InRange(ledge, 0.35f, Footing.Step);
        Assert.Single(p.Fray.Foes);
        Assert.Equal(default, Find.On(s, 0));
        Assert.True(p.Land.Has(s.Start.X, s.Start.Y));
        Assert.InRange(p.Land.DepthAt(s.Start.X, s.Start.Y), 0, 0.05f);
        Assert.True(p.Land.Has(0, 0));
        Assert.False(p.Land.Has(-13, 21));
        Assert.False(p.Land.Has(13, 21));
    }

    [Fact]
    public void The_point_marks_the_place_before_it_falls_and_empty_clay_stays()
    {
        var p = On(Sounding.Make(18));
        var g = p.Fray.Guardian!;
        long all = p.Everything;
        float ground = p.Land.GroundAt(0, -6);
        int warnings = 0, blows = 0;
        Vector3 mark = default;
        for (int i = 0; i < 390 && !p.Fray.Lost; i++)
        {
            if (g.Mood == Mood.Gathers)
            {
                warnings++;
                mark = g.Aimed;
            }
            p.Let(() =>
            {
                foreach (var t in p.Fray.News)
                    if (t.What == What.Fell)
                    {
                        Assert.Equal(mark, t.At);
                        blows++;
                    }
                return default;
            });
        }
        Assert.True(p.Fray.Lost);
        Assert.True(warnings > 60 && blows >= 1);
        p.For(0.65f);
        Assert.Single(p.Land.Remains);
        Assert.False(g.Engaged);
        Assert.True(p.Land.GroundAt(0, -6) < ground - 0.12f);
        Assert.Equal(all, p.Everything);
    }
}
