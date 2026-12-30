using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class PracticeTests
{
    private static Playing Bank(float weight = 0.5f)
    {
        var land = Grounds.Of(64, (_, _) => 10, new FlowSettings { Rim = Rim.Wall });
        var p = new Playing(land, 0, 0, weight: weight);
        p.For(0.3f);
        return p;
    }

    [Fact]
    public void Calling_with_empty_hands_or_no_room_and_swinging_at_air_earn_nothing()
    {
        var p = Bank(1);
        p.For(1, new(default, Draw: 1));
        p.For(1, new(default, Deeds.Strike, Deeds.Strike));
        p.Exchange.Carry(0);
        p.For(1, new(default, Pour: 1));
        p.For(1, new(default, Draw: 1));
        foreach (var way in new[] { Use.Pour, Use.Draw, Use.Strike })
            Assert.Equal(0, p.Who.Practice.Done(way));
    }

    [Fact]
    public void A_corner_runs_out_even_after_death_and_a_visit_then_another_place_has_something_to_give()
    {
        var p = Bank();
        var w = p.Who.Practice;
        p.For(16);
        Assert.Equal(Practice.PerPlace, w.Done(Use.Still));
        p.Who.CastOff();
        p.Who.Begin(new(0, 10.1f, 0));
        p.For(3);
        Assert.Equal(Practice.PerPlace, w.Done(Use.Still));
        var place = Saved.Take(new Shard(p.Land, 1, Form.Bowl, 1), p.Fray, false);
        p.Enter(Bank().Land, 0, 0);
        p.For(4);
        float before = w.Done(Use.Still);
        Assert.True(before > Practice.PerPlace);
        var old = JourneyFile.ReadPlace(JourneyFile.WritePlace(place));
        p.Enter(old.Shard.Land, 0, 0);
        old.Restore(p.Fray, false);
        p.For(4);
        Assert.Equal(before, w.Done(Use.Still));
        p.For(1, new(Vector2.UnitX));
        p.For(3);
        Assert.True(w.Done(Use.Still) > before);
    }

    [Fact]
    public void Growing_the_vessel_changes_fullness_without_creating_a_drop()
    {
        var p = Bank();
        long held = p.Exchange.Carried;
        int count = 0;
        while (p.Exchange.Most == Vessel.Most && count++ < 140)
        {
            p.Enter(Bank().Land, 0, 0);
            p.For(11);
            Assert.Equal(held, p.Exchange.Carried);
        }
        Assert.Equal(44, p.Exchange.Most);
        Assert.True(p.Exchange.Weight < 0.5f);
        var state = Fields.Write(s => p.Fray.Keep(s));
        var copy = Bank();
        Fields.Read(state, s => copy.Fray.Keep(s));
        Assert.Equal(p.Exchange.Capacity, copy.Exchange.Capacity);
        Assert.Equal(held, copy.Exchange.Carried);
        Assert.Equal(p.Who.Practice.Look, copy.Who.Practice.Look);
    }

    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + ".land"));

    [Fact]
    public void The_second_books_on_the_bank_and_in_flight_open_with_the_same_vessel()
    {
        var l = LandFile.Read(Fixture("land-v6"));
        var v = JourneyFile.ReadPlace(Fixture("visit-v2"));
        var j = JourneyFile.Read(Fixture("journey-v2"));
        var a = JourneyFile.Read(Fixture("free-v2"));
        Assert.Equal(l.Fingerprint(), v.Shard.Land.Fingerprint());
        Assert.Equal(l.Fingerprint(), j.Here!.Shard.Land.Fingerprint());
        var p = new Playing(j.Here.Shard.Land, 0, 0);
        v.Restore(p.Fray, false);
        Assert.Single(p.Fray.Foes);
        j.Here.Restore(p.Fray, true);
        j.Feet!.Restore(p.Seen);
        p.Fray.Origin.Restore(j.Origin, p.Who.Bearing);
        Assert.NotEqual(default, p.Fray.Origin.Now);
        Assert.Equal(Vessel.Most, p.Exchange.Most);
        var air = new Playing(l, 0, 0);
        Fields.Read(a.Player, s => air.Fray.Keep(s));
        Assert.Equal(p.Exchange.Carried, air.Exchange.Carried);
        var dive = Dive.Load(a.Air!, air.Exchange);
        Assert.True(dive.Thread > 0);
        Assert.Equal(a.Air, dive.Save());
        p.Step(default);
        Assert.Equal(0, p.Land.Unaccounted);
    }
}
