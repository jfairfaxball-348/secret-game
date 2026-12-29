using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class ReturnTests
{
    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void On_three_lands_an_empty_fighter_can_get_back_and_draw_from_the_site(int seed)
    {
        var voyage = new Voyage((ulong)seed);
        var (number, form) = voyage[0];
        Shard shard = LandMaker.Make(number, form);
        Vector2 start = shard.Start;
        Playing play = new(shard.Land, start.X, start.Y, weight: 0f);
        play.For(0.3f);
        play.Fray.Add(Kind.Toller, start.X, start.Y + 2.6f, 0.8f, true, MathF.PI);
        long before = play.Everything;
        for (int i = 0; i < 300 && !play.Fray.Lost; i++)
        {
            Deeds strike = i % 22 == 0 ? Deeds.Strike : Deeds.None;
            play.Step(new Wish(default, strike, strike));
        }
        Assert.True(play.Fray.Lost);
        play.For(2.6f);
        Assert.Equal(before, play.Everything);
        Assert.Equal(0, play.Exchange.Carried);
        Remnant site = Assert.Single(shard.Land.Remains);
        Assert.True(play.Who.Ground.GroundAt(site.At.X, site.At.Z) > play.Seen.GroundAt(site.At.X, site.At.Z) + 1);
        var place = Saved.Take(shard, play.Fray, false);
        byte[] data = JourneyFile.WritePlace(place);
        long steps = shard.Land.Grid.Steps;
        ulong fingerprint = shard.Land.Fingerprint();
        play.For(1.2f);
        Assert.Equal(data, JourneyFile.WritePlace(place)); // the writer owns an independent snapshot
        var visit = new Visit(Guid.NewGuid(), number, form, 0, 1);
        Assert.Null(Journey.Return([visit], number, 0));
        var (other, kind) = voyage.Below(10, 2);
        Journey j = new((ulong)seed, 11, other, kind, 0, Passage.Free, 321, [visit], [], null, null, []);
        Dive dive = new(Voyage.Air(other), 1200f, play.Exchange);
        while (!dive.Caught) dive.Step(Diver.Decide(dive, 0));
        var loaded = JourneyFile.Read(JourneyFile.Write(j with { Air = dive.Save() }, 51));
        Assert.Equal(visit, Journey.Return(loaded.Past, loaded.From, loaded.Departures));
        dive = Dive.Load(loaded.Air!, play.Exchange);
        while (!dive.Done) dive.Step(Diver.Decide(dive, 0));
        Assert.Equal(0, dive.Near);
        var back = JourneyFile.ReadPlace(data);
        Shard old = back.Shard;
        Assert.Equal(shard.Works, old.Works);
        Assert.Equal(fingerprint, old.Land.Fingerprint());
        for (int i = 0; i < 160; i++) old.Land.Step();
        Assert.Equal(steps + 160, old.Land.Grid.Steps);
        Assert.True(old.Land.SprungUnits > place.Shard.Land.SprungUnits);
        Assert.Equal(site.Shape.Joints, Assert.Single(old.Land.Remains).Shape.Joints);
        old.FaceLastSite(SeenLand.Of(old.Land));
        play.Enter(old.Land, old.Start.X, old.Start.Y, facing: old.Facing);
        back.Restore(play.Fray, false);
        Assert.Equal(Kind.Toller, Assert.Single(play.Fray.Foes).Kind);
        dive.Arrive(play.Exchange, old.Land, play.Who.Body.At, default);
        play.Arrive(old.Start.X, old.Start.Y, old.Facing);
        for (int i = 0; i < 300 && !play.Who.Body.OnGround; i++) play.Step(default);
        Assert.True(play.Who.Body.OnGround);
        for (int i = 0; i < 180 && play.Exchange.Carried == 0; i++)
        {
            Vector3 at = play.Who.Body.At;
            Vector2 to = new(site.At.X - at.X, site.At.Z - at.Z);
            play.Step(new Wish(to / MathF.Max(1f, to.Length()), Draw: 1f));
        }
        Assert.True(play.Exchange.Carried > 0);
        Assert.Equal(0, old.Land.Unaccounted);
    }

    [Fact]
    public void Several_old_sites_take_turns_and_never_replace_the_other_two_choices()
    {
        Visit[] visits = [new(Guid.NewGuid(), 1, Form.Dunes, 0, 1), new(Guid.NewGuid(), 2, Form.Slab, 1, 0),
            new(Guid.NewGuid(), 3, Form.Bowl, 2, 3), new(Guid.NewGuid(), 4, Form.Twins, 4, 1)];
        Assert.Equal([1UL, 3UL, 1UL, 3UL], Enumerable.Range(8, 4).Select(i => Journey.Return(visits, 4, i)!.Seed));
    }
}
