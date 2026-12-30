using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Bots;
using SecretGame.Core.Lands;
using SecretGame.Core.Hands;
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
        p.Fray.Origin.Restore(j.Origin, p.Who.Bearing, j.Here.Shard.Land.Remains.Count > 0);
        Assert.Equal(default(Imprint), p.Fray.Origin.FirstLoss);
        Assert.False(p.Fray.Origin.Aloft);
        Assert.Equal(Build.Default, p.Who.Bearing.Build);
        var next = JourneyFile.Read(JourneyFile.Write(j with { Origin = p.Fray.Origin.Save() }, 2));
        Assert.Equal(j.Here.People, next.Here!.People);
        Assert.Equal(default, Assert.Single(next.Here.Shard.Land.Remains).Owner);
        Assert.Equal(0, next.Here.Shard.Land.Unaccounted);
    }

    [Fact]
    public void A_first_loss_before_there_were_fittings_is_not_redressed_by_a_later_one()
    {
        var p = new Playing(Grounds.Of(96, (_, _) => 10f, new FlowSettings { Rim = Rim.Wall }), 0, 0, weight: 0);
        p.Fray.Origin.Restore(null, p.Who.Bearing, hadClay: true);
        p.For(0.4f);
        p.Who.Find = new(Piece.Fork, new(0, 1));
        p.For(0.5f, new(default, Deeds.Gear, Pour: 1));
        Assert.Equal(Piece.Fork, p.Who.Practice.Hand);
        p.Fray.Add(Kind.Ewer, 0f, 3f, 0.9f, awake: true, facing: MathF.PI);
        for (int i = 0; i < 600 && !p.Fray.Lost; i++)
            p.Let(() => p.Fray.Foes[0].Angry <= 0f ? new Wish(Vector2.UnitY, Deeds.Strike, Deeds.Strike) : default);
        Assert.True(p.Fray.Lost);
        p.Step(default);
        Assert.Equal(default(Imprint), p.Fray.Origin.Echo);
        Assert.Equal(default(Patina), p.Who.Practice.FirstLoss);
        Assert.Equal(Piece.Fork, Assert.Single(p.Land.Remains).Marks.Worn(Slot.Hand));
    }

    [Fact]
    public void The_fifth_land_keeps_the_clay_and_the_sixth_the_pending_blow()
    {
        Land land = LandFile.Read(Fixture("land-v5"));
        var owner = Assert.Single(land.Remains).Owner;
        Assert.NotEqual(default, owner);
        var buffered = LandFile.Copy(land);
        land.Press(-1f, -1.5f, 2.4f, -2.6f);
        land.Stand(1.7f, 0f, 0.8f, 12f);
        Assert.NotEqual(buffered.Fingerprint(), land.Fingerprint());
        var loaded = LandFile.Read(LandFile.Write(LandFile.Copy(land, buffered)));
        Assert.Equal(owner, Assert.Single(loaded.Remains).Owner);
        Assert.Equal(land.Fingerprint(), loaded.Fingerprint());
        land.Step();
        loaded.Step();
        Assert.Equal(land.Fingerprint(), loaded.Fingerprint());
        Assert.Equal(land.Fingerprint(), LandFile.Copy(land, buffered).Fingerprint());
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

    [Fact]
    public void Holding_both_through_a_whole_pass_needs_a_release_before_another()
    {
        var land = Grounds.Of(64, (x, y) => 8f, new FlowSettings());
        var p = new Playing(land, 0f, 0f);
        p.For(0.5f);
        var origin = p.Fray.Origin;
        var hands = new Wish(default, Pour: 1, Draw: 1);
        void Hold()
        {
            for (int i = 0; i < 180; i++)
                Assert.Equal(default, origin.Hands(hands, p.Who.Body, p.Fray.Nearest));
        }
        Hold();
        Assert.True(origin.Again);
        while (origin.Aloft) origin.Fall(hands, p.Who.Bearing);
        Hold();
        Assert.False(origin.Aloft);
        origin.Hands(default, p.Who.Body, p.Fray.Nearest);
        Hold();
        Assert.True(origin.Again);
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
        p.Who.Find = new(Piece.Fork, new(0, 1));
        p.For(0.5f, new(default, Deeds.Gear, Pour: 1));
        p.For(0.1f);
        Assert.Equal(Piece.Fork, p.Who.Practice.Hand);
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
        Assert.Equal(Piece.Fork, site.Marks.Worn(Slot.Hand));
        Assert.Equal(site.Marks, p.Who.Practice.FirstLoss);
        p.Who.Begin(new(-16, 10.1f, -16));
        p.For(0.5f);
        var beforeChange = p.Who.Training();
        Change();
        Assert.Equal(beforeChange, p.Who.Training());
        p.Who.Find = new(Piece.Spout, new(-16, -15));
        p.For(0.5f, new(default, Deeds.Gear, Pour: 1));
        Assert.Equal(Piece.Spout, p.Who.Practice.Hand);
        Assert.Equal(Piece.Fork, site.Marks.Worn(Slot.Hand));
        Assert.Equal(site.Marks, p.Who.Practice.FirstLoss);
        Assert.NotEqual(fired, o.Now);
        Assert.Equal(fired, o.Echo);
        Assert.Equal(0, p.Land.Unaccounted);
    }

    private static Playing Resume(Playing p, Shard shard)
    {
        var feet = FootingTime.Take(p.Seen, 0, false, p.Land.Grid.Steps, new MemoryStream());
        var j = new Journey(1, 0, shard.Seed, shard.Form, -1, Passage.Here, p.Seconds, [], [],
            SecretGame.Core.Saving.Place.Take(shard, p.Fray, true), feet, null, p.Fray.Origin.Save());
        var read = JourneyFile.Read(JourneyFile.Write(j, 1));
        var loaded = new Playing(read.Here!.Shard.Land, 0f, 0f);
        read.Feet!.Restore(loaded.Seen);
        read.Here.Restore(loaded.Fray, true);
        loaded.Fray.Origin.Restore(read.Origin, loaded.Who.Bearing);
        return loaded;
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void A_new_body_lands_and_can_try_both_hands_after_quitting_in_the_air_and_at_the_pot(int seed)
    {
        var (number, form) = new Voyage((ulong)seed)[0];
        var shard = LandMaker.Make(number, form);
        var p = new Playing(shard.Land, shard.Start.X, shard.Start.Y, facing: shard.Facing);
        foreach (var h in shard.Haunts) Haunts.Fill(p.Fray, h, shard.Start);
        var first = p.Fray.Origin;
        first.Begin(number);
        first.Bank(p.Land, shard.Start, shard.Facing, shard.Landmark.At, p.Exchange.Weight);
        var bot = new Stranger(seed);
        void Fall(Playing play)
        {
            var o = play.Fray.Origin;
            o.Fall(bot.Steer(new(o.Across, o.Offer(-1), o.Offer(0), o.Offer(1))), play.Who.Bearing);
        }
        while (first.Tick < 1354) Fall(p);
        var copy = Resume(p, shard);
        while (first.Aloft) { Fall(p); Fall(copy); }
        Assert.Equal(first.Save(), copy.Fray.Origin.Save());
        foreach (var play in new[] { p, copy })
        {
            play.Arrive(shard.Start.X, shard.Start.Y, shard.Facing);
            play.For(4);
            var who = play.Who;
            Assert.Equal(Invitation.Fill, who.Aim.Invites(who, play.Fray.Nearest, false, false));
            play.For(1.20f, new(default, Pour: 1));
            play.For(0.6f);
            Assert.Equal(Invitation.Lift, who.Aim.Invites(who, play.Fray.Nearest, true, false));
        }
        Assert.Equal(p.Land.Fingerprint(), copy.Land.Fingerprint());
        // On Slab the other end just struck the ground AFTER the last fluid
        // step. Losing that pressure changed the first step after reload.
        if (seed == 2) Assert.Contains(p.Land.Sinkers.News, k => k.Hard > 5f);
        copy = Resume(p, shard);
        long all = p.Everything;
        foreach (var play in new[] { p, copy })
        {
            play.For(1.3f, new(default, Draw: 1));
            play.For(5);
            Assert.True(play.Fray.Origin.Poured && play.Fray.Origin.Drew);
            Assert.All(play.Fray.Foes, f => Assert.Equal(Mood.Sleeps, f.Mood));
            Assert.Equal(0, play.Land.Unaccounted);
            Assert.Equal(all, play.Everything);
        }
        Assert.Equal(first.Save(), copy.Fray.Origin.Save());
        Assert.Equal(p.Land.Fingerprint(), copy.Land.Fingerprint());
    }

    [Fact]
    public void The_spring_is_finite_and_only_one_rises_even_among_a_group_after_reload()
    {
        var land = Grounds.Of(64, (x, y) => 7f + y * 0.05f, new FlowSettings());
        var p = new Playing(land, 0f, -5f);
        var f = p.Fray;
        f.Add(Kind.Ewer, 2f, 2f);
        f.Add(Kind.Toller, -2f, 2f);
        f.Origin.Bank(land, new(0, -5), 0f, new(3, 2), p.Exchange.Weight);
        var shard = new Shard(land, 1, Form.Stair, 1);
        long all = p.Everything;
        for (int k = 0; k < 24000 && f.Origin.Left > 0.01f; k++) p.Step(default);
        Assert.InRange(f.Origin.Left, 0.00001f, 0.01f);
        Assert.All(f.Foes, one => Assert.False(one.Awake));
        var copy = Resume(p, shard);
        for (int k = 0; k < 600 && f.Origin.Turn == 0; k++)
        {
            p.Step(default);
            copy.Step(default);
        }
        Assert.True(f.Origin.Turn > 0);
        Assert.Equal(Mood.Rises, f.Foes[0].Mood);
        Assert.True(f.Origin.Revealing);
        Assert.False(f.Origin.Rose);
        Assert.True(f.Buried(f.Foes[1]));
        Assert.Equal(f.Origin.Save(), copy.Fray.Origin.Save());
        Assert.Equal(land.Fingerprint(), copy.Land.Fingerprint());
        Assert.Equal(land.Grid.UnitsOf(375), land.SprungUnits);
        Assert.Equal(all, copy.Everything);
        Assert.Equal(0, land.Unaccounted);
        p.For(1f);
        Assert.True(f.Origin.Rose);
        Assert.True(f.Origin.Revealing);
        p.For(0.3f);
        Assert.False(f.Origin.Revealing);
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
