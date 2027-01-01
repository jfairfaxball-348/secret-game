using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class TackleTests
{
    private static readonly Wish Look = new(default, Deeds.Depths, Deeds.Depths), Other = new(default, Deeds.Jump, Deeds.Jump), Change = new(default, Deeds.Strike, Deeds.Strike);
    private static readonly Wish Pours = new(default, Pour: 1f), Draws = new(default, Draw: 1f);

    /// <summary>Somebody stands on the land with the number 9, and has tied three others.</summary>
    private static Playing On(float weight = 0.8f, int tied = 3, ulong seed = 9)
    {
        var p = new Playing(BankHand.Court(2), 0f, -6f, weight: weight, seed: seed);
        var strand = new Strand();
        for (ulong n = 1; n <= (ulong)tied; n++) Assert.True(strand.Tie(Mooring.Of(StrandTests.Hill(), n, 1000 + (long)n) with { Steady = [new Spill(0f, 15f, 900000 * (long)n, 0, false)] }, strand.All.Count - 1));
        p.Fray.Take(strand);
        p.For(0.5f);
        return p;
    }

    private static long All(Playing p) => p.Everything + p.Fray.Strand.All.Sum(m => m.Knot);
    private static byte[] State(Playing p) => [.. Fields.Write(s => p.Fray.Keep(s)), .. p.Fray.Strand.Save()];

    private static bool Rig(Playing p, Rigger hands)
    {
        for (int i = 0; i < 4000 && !hands.Done; i++) p.Let(() => hands.Decide(p.Fray));
        return hands.Done && hands.Failed == 0;
    }

    [Fact]
    public void Hands_can_tie_push_exchange_and_let_go_and_all_of_it_is_still_there()
    {
        Playing p = On();
        long all = All(p), steps = p.Land.Grid.Steps;
        float content = p.Exchange.Content;
        Assert.True(Rig(p, new Rigger().Tie(9).Slide(9, 12f).Move(9, 0).Slide(2, -20f).Lead(3)));
        Strand strand = p.Fray.Strand;
        Assert.Equal([9, 1, 2, 3], strand.All.Select(m => m.Seed));
        Assert.Equal(12f, strand.All[0].Slide, 0.1f);
        Assert.Equal(-20f, strand.All[2].Slide, 0.1f);
        Assert.Equal(3ul, strand.Way);
        Assert.Equal(all, All(p));
        Assert.Equal(content - Tackle.Weighs, p.Exchange.Content, 0.01f);
        // The land stood still all that time, but for the step in which one looked up again.
        Assert.InRange(p.Land.Grid.Steps - steps, 0, 4);
        // At the top nothing comes down. At the bottom of all it does.
        Assert.Empty(p.Land.Falls);
        Assert.True(Rig(p, new Rigger().Move(9, 3).Slide(9, 0f)));
        p.For(0.2f);
        Assert.Equal([1, 2, 3, 9], strand.All.Select(m => m.Seed));
        Assert.NotEmpty(p.Land.Falls);
        Assert.Equal(strand.On(3), p.Land.Falls);
        Assert.True(Rig(p, new Rigger().Loosen(2).Loosen(9)));
        Assert.Equal([1, 3], strand.All.Select(m => m.Seed));
        Assert.Equal(all, All(p));
        p.For(0.2f);
        Assert.Empty(p.Land.Falls);
        Assert.Equal(0, p.Land.Unaccounted);
    }

    [Fact]
    public void What_is_held_on_the_way_in_or_out_does_nothing_there()
    {
        Playing p = On();
        p.Step(Look with { Pour = 1f });
        Assert.True(p.Fray.Tackle.Open);
        p.For(2f, Pours);
        Assert.Equal((0, 0), (p.Fray.Tackle.Holds, p.Fray.Tackle.Tied));
        p.Step(default);
        p.For(0.4f, Pours);
        Assert.InRange(p.Fray.Tackle.Holds, 40, 60);
        // Letting go for a moment is giving it up.
        p.Step(default);
        Assert.Equal(0, p.Fray.Tackle.Holds);
        float weight = p.Exchange.Weight;
        p.Step(Look with { Pour = 1f });
        Assert.False(p.Fray.Within);
        p.For(1f, Pours);
        Assert.Equal(weight, p.Exchange.Weight, 0.001f);
        p.Step(default);
        p.For(1f, Pours);
        Assert.True(p.Exchange.Weight < weight - 0.05f);
    }

    [Fact]
    public void A_knot_needs_its_weight_a_place_and_a_land_at_rest()
    {
        Playing light = On(weight: 0.05f);
        Assert.True(light.Exchange.Content < Tackle.Weighs);
        light.Step(Look);
        light.Step(default);
        light.For(2f, Pours);
        Assert.Equal((0, 3), (light.Fray.Tackle.Tied, light.Fray.Strand.All.Count));
        Playing full = On(tied: Strand.Most, seed: 99);
        full.Step(Look);
        full.Step(default);
        full.For(2f, Pours);
        Assert.Equal((0, Strand.Most), (full.Fray.Tackle.Tied, full.Fray.Strand.All.Count));
        Playing p = On();
        p.Step(Look);
        p.Step(default);
        p.Fray.Still = false;
        p.For(2f, Pours);
        Assert.Equal((0, Tackle.Ties), (p.Fray.Tackle.Tied, p.Fray.Tackle.Holds));
        p.Fray.Still = true;
        p.Step(Pours);
        Assert.Equal((1, 4), (p.Fray.Tackle.Tied, p.Fray.Strand.All.Count));
        // And only one for each time that somebody begins.
        p.For(2f, Draws);
        Assert.Equal(0, p.Fray.Tackle.Loosened);
        p.Step(default);
        p.For(2f, Draws);
        Assert.Equal((1, 3), (p.Fray.Tackle.Loosened, p.Fray.Strand.All.Count));
    }

    [Theory]
    [InlineData(0.3f)]
    [InlineData(0.75f)]
    public void A_quit_in_the_middle_of_a_knot_goes_on_there(float held)
    {
        Playing p = On();
        p.Step(Look);
        p.Step(new Wish(new Vector2(0f, 1f)));
        p.Step(default);
        p.For(0.3f, new Wish(new Vector2(0f, -1f)));
        p.Step(default);
        p.For(held, Pours);
        Assert.True(p.Fray.Tackle.Holds > 20);
        var place = Saved.Take(new Shard(p.Land, 9, Form.Fen, 1), p.Fray, true);
        Journey j = JourneyFile.Read(JourneyFile.Write(new(421, 3, 9, Form.Fen, 1, Passage.Here, p.Seconds, [], [], place, FootingTime.Take(p.Seen, 0.006, false, p.Land.Grid.Steps, new()), null,
            Strand: p.Fray.Strand.Copy()), 3));
        var q = new Playing(j.Here!.Shard.Land, 0, 0, seed: 9);
        j.Feet!.Restore(q.Seen);
        q.Fray.Take(j.Strand!.Copy());
        j.Here.Restore(q.Fray, true);
        Assert.Equal(State(p), State(q));
        Assert.True(q.Fray.Tackle.Open);
        foreach (Playing one in new[] { p, q })
        {
            one.For(0.7f, Pours);
            one.Step(default);
            one.Step(Look);
            one.For(1f);
        }
        Assert.Equal(1, q.Fray.Tackle.Tied);
        Assert.Equal(State(p), State(q));
        Assert.Equal(p.Land.Fingerprint(), q.Land.Fingerprint());
    }

    [Fact]
    public void Both_ways_to_look_lead_to_each_other_and_the_last_one_comes_first()
    {
        Playing p = On();
        // Without anything inside there is only the strand.
        Assert.Equal(0, p.Who.Slope.Total);
        p.Step(Look);
        Assert.True(p.Fray.Tackle.Open);
        p.Step(Other);
        Assert.True(p.Fray.Tackle.Open);
        p.Step(Look);
        Assert.False(p.Fray.Within);
        // Somebody who has poured a little has.
        p.For(4f, Pours);
        Assert.True(p.Who.Slope.Total > 0);
        p.For(1f);
        p.Step(Look);
        Assert.True(p.Fray.Tackle.Open);
        p.Step(Other);
        Assert.True(p.Who.Slope.Inside);
        Assert.False(p.Fray.Tackle.Open);
        p.Step(Look);
        p.For(0.1f);
        Assert.False(p.Fray.Within);
        Assert.True(p.Who.Body.OnGround);
        p.Step(Look);
        Assert.True(p.Who.Slope.Inside);
        p.Step(Other);
        Assert.True(p.Fray.Tackle.Open);
        p.Step(Change);
        Assert.Equal(1, p.Fray.Tackle.Swapped);
    }

    [Fact]
    public void Whoever_comes_back_stands_dry_and_beside_what_falls()
    {
        Shard shard = LandMaker.Make(Voyage.Air(3), Form.Bowl);
        for (int i = 0; i < 160; i++) shard.Land.Step();
        Vector2 was = shard.Start;
        SeenLand seen = SeenLand.Of(shard.Land);
        shard.FindFoot(seen);
        Assert.Equal(was, shard.Start);
        shard.Land.Falls.Add(new Fall(was.X + 1f, was.Y, 2.4f, 1000000));
        shard.FindFoot(seen);
        Assert.NotEqual(was, shard.Start);
        Assert.True(Vector2.Distance(shard.Start, was) < 20f);
        Assert.True(Vector2.Distance(shard.Start, was + Vector2.UnitX) > 4.8f);
        Assert.True(seen.DepthAt(shard.Start.X, shard.Start.Y) < 0.36f);
        Assert.True(seen.Has(shard.Start.X, shard.Start.Y));
    }
}
