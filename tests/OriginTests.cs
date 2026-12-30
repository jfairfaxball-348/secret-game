using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Tests;

public class OriginTests
{
    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + ".land"));

    [Fact]
    public void The_old_books_and_clay_have_their_original_measures_and_never_repeat_the_start()
    {
        Land land = LandFile.Read(Fixture("land-v4"));
        Assert.Equal(default, Assert.Single(land.Remains).Owner);
        var visit = JourneyFile.ReadPlace(Fixture("visit-v1"));
        var p = new Playing(visit.Shard.Land, 0f, 0f);
        visit.Restore(p.Fray, false);
        Assert.Single(p.Fray.Foes);
        Assert.Equal(land.Fingerprint(), p.Land.Fingerprint());
        var j = JourneyFile.Read(Fixture("journey-v1"));
        Assert.Equal(0, j.Departures);
        Assert.Null(j.Origin);
        j.Here!.Restore(p.Fray, true);
        j.Feet!.Restore(p.Seen);
        p.Fray.Origin.Restore(j.Origin, p.Who.Bearing);
        Assert.False(p.Fray.Origin.Aloft);
        Assert.Equal(Build.Default, p.Who.Bearing.Build);
        var next = JourneyFile.Read(JourneyFile.Write(j with { Origin = p.Fray.Origin.Save() }, 2));
        Assert.Equal(j.Here.People, next.Here!.People);
        Assert.Equal(default, Assert.Single(next.Here.Shard.Land.Remains).Owner);
        Assert.Equal(0, next.Here.Shard.Land.Unaccounted);
    }

    [Theory, InlineData("free-v1", false), InlineData("caught-v1", true)]
    public void Version_one_midflight_keeps_the_thread(string name, bool caught)
    {
        var j = JourneyFile.Read(Fixture(name));
        var vessel = new Exchange(LandFile.Read(Fixture("land-v4")));
        Dive flight = Dive.Load(j.Air!, vessel);
        Assert.Equal(caught, flight.Caught);
        Assert.True(flight.Thread > 0);
        var read = JourneyFile.Read(JourneyFile.Write(j, 3));
        Assert.Equal(j.Air, Dive.Load(read.Air!, vessel).Save());
        Assert.Null(read.Origin);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void The_clay_keeps_its_owner_even_if_they_change_later(int seed)
    {
        var land = Grounds.Of(96, (x, y) => 10f + 0.01f * x * seed, new FlowSettings { Rim = Rim.Wall });
        var p = new Playing(land, 0f, 0f, weight: 0.09f);
        var o = p.Fray.Origin;
        var b = p.Who.Bearing;
        o.Begin((ulong)seed);
        while (o.Aloft) o.Fall(default, b);
        p.For(0.4f);
        void Change()
        {
            var hands = new Wish(default, Pour: 1, Draw: 1);
            for (int i = 0; i < 180; i++) o.Hands(hands, p.Who.Body, p.Fray.Nearest);
            Assert.True(o.Again);
            int side = o.Offer(-1) == o.Now ? 1 : -1;
            while (o.Tick <= Origin.Catch) o.Fall(hands with { Move = new Vector2(side, 0) }, b);
            o.Fall(default, b);
            Assert.False(o.Aloft);
        }
        Change();
        Imprint fired = o.Now;
        Assert.NotEqual(o.Original, fired);
        p.Fray.Add(Kind.Ewer, 0f, 3f, 0.9f, awake: true, facing: MathF.PI);
        for (int i = 0; i < 600 && !p.Fray.Lost; i++)
            p.Let(() => p.Fray.Foes[0].Angry <= 0f && p.Exchange.Weight <= 0f
                ? new Wish(Vector2.UnitY, Deeds.Strike, Deeds.Strike) : default);
        Assert.True(p.Fray.Lost);
        var old = o.Save();
        var state = Fields.Write(s => p.Fray.Keep(s));
        p = new Playing(LandFile.Read(LandFile.Write(land)), 0f, 0f);
        Fields.Read(state, s => p.Fray.Keep(s));
        o = p.Fray.Origin;
        b = p.Who.Bearing;
        o.Restore(old, b);
        p.Step(default);
        var site = Assert.Single(LandFile.Read(LandFile.Write(p.Land)).Remains);
        Assert.Equal(fired, site.Owner);
        p.Who.Begin(new(-16, 10.1f, -16));
        p.For(0.5f);
        Change();
        Assert.NotEqual(fired, o.Now);
        Assert.Equal(fired, o.Echo);
        Assert.Equal(0, p.Land.Unaccounted);
    }

    [Fact]
    public void Steering_into_every_combination_even_after_reopening_between_rows()
    {
        HashSet<int> seen = [];
        for (int n = 0; n < 243; n++)
        {
            var o = new Origin();
            Bearing b = new();
            o.Begin(1);
            for (int i = 0, pattern = n; i < Imprint.Parts; i++, pattern /= 3)
            {
                int side = pattern % 3 - 1;
                Imprint target = o.Offer(side);
                for (int j = 0; j < Origin.Row; j++)
                {
                    if (j == 345 || j == Origin.Catch + 1)
                    {
                        var data = o.Save();
                        o = new Origin();
                        o.Restore(data, b);
                        Assert.Equal(data, o.Save());
                    }
                    o.Fall(new Wish(new Vector2(side - o.Across, 0)), b);
                }
                Assert.Equal(target, o.Now);
                Assert.Equal(o.Now.Measures, b.Build);
            }
            while (o.Aloft) o.Fall(default, b);
            Assert.Equal(o.Now, o.Echo);
            Assert.True(seen.Add(o.Now.Code));
        }
    }
}
