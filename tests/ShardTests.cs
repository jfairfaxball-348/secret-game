using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Tests;

/// <summary>
/// Lands that are made from numbers. These look at a few of each form. "sg lands --seeds=500 --deep" looks at five hundred, "sg tinker --made" tries out the machines on them, and "sg spar --made"
/// sends somebody to everybody who lies there.
/// </summary>
public class ShardTests
{
    private static Form[] All => LandMaker.Half;
    private static readonly Form[] Every = [.. LandMaker.Half, .. LandMaker.Quarter];

    /// <summary>One of each form, all at once, for they take a while.</summary>
    private static Shard[] OfEach(ulong seed)
    {
        var shards = new Shard[Every.Length];
        Parallel.For(0, shards.Length, k => shards[k] = LandMaker.Make(seed + (ulong)k, Every[k]));
        return shards;
    }

    private static string Name(Shard shard) => $"{shard.Form} {shard.Seed}";

    [Fact]
    public void A_number_always_makes_the_same_land()
    {
        Form[] forms = [Form.Stair, Form.Cracks, Form.Fen, Form.Knolls, Form.Whorl];
        var wrong = new System.Collections.Concurrent.ConcurrentQueue<string>();
        Parallel.For(0, forms.Length, k =>
        {
            Shard one = LandMaker.Make(70 + (ulong)k, forms[k]), two = LandMaker.Make(70 + (ulong)k, forms[k]);
            if (!LandFile.Write(one.Land).AsSpan().SequenceEqual(LandFile.Write(two.Land))) wrong.Enqueue($"{Name(one)}: the land");
            if (one.Start != two.Start || one.Facing != two.Facing || one.Landmark != two.Landmark || one.Tries != two.Tries) wrong.Enqueue($"{Name(one)}: where one begins");
            if (!one.Haunts.SelectMany(h => h.Who).SequenceEqual(two.Haunts.SelectMany(h => h.Who)) || !one.Works.SequenceEqual(two.Works)) wrong.Enqueue($"{Name(one)}: what is on it");
        });
        Assert.True(wrong.IsEmpty, string.Join("\n", wrong));
        // And another one another. Which form it is comes from the number as well.
        Assert.True(Enumerable.Range(1, 60).Select(k => LandMaker.FormOf((ulong)k)).Distinct().Count() > 9);
    }

    [Fact]
    public void Every_form_makes_a_good_land_on_which_everybody_sleeps_until_somebody_comes()
    {
        var wrong = new System.Collections.Concurrent.ConcurrentQueue<string>();
        Parallel.ForEach(OfEach(900), shard =>
        {
            if ((shard.Verdict.Wrong ?? Lairs.Wrong(shard)) is { } what) { wrong.Enqueue($"{Name(shard)}: {what}"); return; }
            // The heaviest one shakes the ground most, and slides furthest.
            var play = new Playing(shard.Land, shard.Start.X, shard.Start.Y, weight: 1f);
            play.Arrive(shard.Start.X, shard.Start.Y, shard.Facing);
            foreach (Haunts.Haunt haunt in shard.Haunts) Haunts.Fill(play.Fray, haunt, shard.Start);
            long all = play.Everything;
            for (int i = 0; i < 25; i++)
            {
                play.For(1f);
                if (play.Everything != all || shard.Land.Unaccounted != 0) { wrong.Enqueue($"{Name(shard)}: something was lost after {i} s"); break; }
            }
            foreach (Foe foe in play.Fray.Foes)
                if (foe.Mood != Mood.Sleeps) wrong.Enqueue($"{Name(shard)}: {foe.Kind} at {foe.At}: {foe.Mood}, {play.Seen.DepthAt(foe.At.X, foe.At.Z):F2} deep");
            if (Vector2.Distance(new Vector2(play.Who.Body.At.X, play.Who.Body.At.Z), shard.Start) > 4f || !play.Who.Body.OnGround) wrong.Enqueue($"{Name(shard)}: nobody can stand at {shard.Start}, but only at {play.Who.Body.At}");
        });
        Assert.True(wrong.IsEmpty, string.Join("\n", wrong));
    }

    /// <summary>One of each kind of machine, wherever there is one first.</summary>
    [Fact]
    public void What_there_is_to_play_with_can_be_played_with()
    {
        Shard[] shards = OfEach(101);
        var tries = new List<(Shard Shard, int Which)>();
        var had = new HashSet<Work>();
        foreach (Shard shard in shards)
            for (int k = 0; k < shard.Works.Count; k++)
                if (had.Add(shard.Works[k].Work)) tries.Add((shard, k));
        Assert.True(had.Count >= 9 && had.Contains(Work.Anchor), string.Join(", ", had));
        var wrong = new System.Collections.Concurrent.ConcurrentQueue<string>();
        Parallel.ForEach(tries, t =>
        {
            Handiwork.Result r = Handiwork.Try(t.Shard.With(LandFile.Read(LandFile.Write(t.Shard.Land))), t.Which);
            if (!r.Done) wrong.Enqueue($"{Name(t.Shard)}, {r.Work}: {r.Before:F1} to {r.After:F1} {r.Of}\n" + string.Join("\n", r.Diary));
        });
        // They are tried out by the hundred elsewhere, and one in thirty may stand badly.
        Assert.True(wrong.Count <= 1, string.Join("\n", wrong));
    }

    [Theory]
    [InlineData(1, Form.Stair)]
    [InlineData(12, Form.Dunes)]
    public void The_climb_works_from_a_bank_below_the_first_step_and_over_a_rounded_lip(int seed, Form form)
    {
        var shard = LandMaker.Make((ulong)seed, form);
        int which = Enumerable.Range(0, shard.Works.Count).First(i => shard.Works[i].Work == Work.Mesa);
        Handiwork.Result result = Handiwork.Try(shard, which, (ulong)seed);
        Assert.True(result.Done, string.Join("\n", result.Diary));
        Assert.Equal(0, shard.Land.Unaccounted);
    }

    [Fact]
    public void Somebody_who_goes_to_everybody_on_a_land_gets_rid_of_them()
    {
        (ulong Seed, Form Form)[] lands = [(3, Form.Spine), (10, Form.Twins)];
        var journeys = new Bout.Journey[lands.Length];
        Parallel.For(0, lands.Length, k => journeys[k] = Bout.Tour(LandMaker.Make(lands[k].Seed, lands[k].Form), Skill.Average, 1));
        Assert.All(journeys, j => Assert.True(j.Beaten == j.Of && j.Of >= 4 && j.First > 1.5f, j.ToString()));
    }

    [Fact]
    public void Lands_come_in_an_order_in_which_none_is_like_the_last_few()
    {
        for (ulong seed = 1; seed <= 60; seed++)
        {
            Voyage voyage = new(seed), again = new(seed);
            (ulong Seed, Form Form)[] lands = [.. Enumerable.Range(0, 4 * All.Length).Select(k => voyage[k])];
            // Whoever asks for a later one first gets the same.
            Assert.Equal(lands[30], again[30]);
            Assert.Equal(lands[2], again[2]);
            Assert.Equal(lands.Length, lands.Select(l => l.Seed).Distinct().Count());
            for (int k = 0; k < lands.Length; k += All.Length) Assert.Equal(All.Length, lands.Skip(k).Take(All.Length).Select(l => l.Form).Distinct().Count());
            for (int k = 0; k < lands.Length; k++) Assert.DoesNotContain(lands[k].Form, lands.Skip(k + 1).Take(4).Select(l => l.Form));
        }
        Assert.True(Enumerable.Range(1, 40).Select(k => new Voyage((ulong)k)[0].Form).Distinct().Count() > 2);
    }

    /// <summary>Over the edge of each land and down onto the next, with nothing lost on the way and nobody there who belongs to the last one.</summary>
    [Fact]
    public void Somebody_goes_from_land_to_land_with_all_that_they_carry()
    {
        var voyage = new Voyage(3);
        (ulong Seed, Form Form)[] which = [voyage[0], voyage[1], voyage[2], voyage[3]];
        var shards = new Shard[which.Length];
        Parallel.For(0, shards.Length, k => shards[k] = LandMaker.Make(which[k].Seed, which[k].Form));
        var play = new Playing(shards[0].Land, shards[0].Start.X, shards[0].Start.Y, weight: 0.6f);
        for (int k = 0; k < shards.Length; k++)
        {
            Shard here = shards[k];
            if (k > 0)
            {
                long carried = play.Exchange.Carried;
                play.Enter(here.Land, here.Start.X, here.Start.Y, seed: here.Seed);
                Assert.Equal(carried, play.Exchange.Carried);
                Assert.Empty(play.Fray.Foes);
            }
            play.Arrive(here.Start.X, here.Start.Y, here.Facing);
            foreach (Haunts.Haunt haunt in here.Haunts) Haunts.Fill(play.Fray, haunt, here.Start);
            long all = play.Everything;
            play.For(4f);
            Vector3 at = play.Who.Body.At;
            Assert.True(play.Who.Body.OnGround && Vector2.Distance(new Vector2(at.X, at.Z), here.Start) < 3f, $"{Name(here)}: at {at} instead of {here.Start}");
            var bot = new Fighter(Skill.Average, Habit.None, 1) { Scout = new Scout(here.Land), Leaves = true };
            float t = 0f;
            for (; t < 60f && play.Who.Body.Lost < 1f; t += here.Land.Grid.Settings.StepSeconds) play.Let(() => bot.Decide(play.Fray));
            Assert.True(t < 60f, $"{Name(here)}: never got over the edge, and is at {play.Who.Body.At}, {bot.Now}");
            Assert.Equal(all, play.Everything);
        }
    }

    /// <summary>What it says can be reached, legs reach: up a step of every height, over a gap of every width, and up slopes, for the light and the heavy.</summary>
    [Fact]
    public void What_is_said_to_be_within_reach_is_reached()
    {
        // From one side to the other there is something in between, all the way along.
        (string Name, float Size, Func<float, float, float> High)[] ways =
        [
            .. from size in new[] { 1f, 2f, 3f, 4f, 5f } select ($"a step of {size} m", size, (Func<float, float, float>)((x, z) => x > 0f ? 10f + size : 10f)),
            .. from size in new[] { 2f, 4f, 6f, 9f } select ($"a gap of {size} m", size, (Func<float, float, float>)((x, z) => MathF.Abs(x) < 0.5f * size ? 2f : 10f)),
            .. from size in new[] { 0.8f, 1.4f, 2f, 3f } select ($"a slope of {size}", size, (Func<float, float, float>)((x, z) => 10f + size * Math.Clamp(x + 3f, 0f, 6f))),
        ];
        var wrong = new System.Collections.Concurrent.ConcurrentQueue<string>();
        int could = 0;
        Parallel.ForEach(from way in ways from weight in new[] { 0f, 0.5f, 1f } select (way, weight), one =>
        {
            Land land = Grounds.Of(96, one.way.High, new FlowSettings { Rim = Rim.Wall });
            Vector2 from = new(-9f, 0f), to = new(9f, 0f);
            var reach = new Reach(land.Grid, one.weight);
            if (reach.From(reach.Near(from))[reach.Near(to)] < 0) return;
            Interlocked.Increment(ref could);
            var legs = new Crosser(1);
            legs.Begin(to, new Guide(reach, to));
            SeenLand seen = SeenLand.Of(land);
            var body = new Body { Weight = one.weight };
            body.Drop(new Vector3(from.X, seen.GroundAt(from.X, from.Y) + 0.1f, from.Y));
            float t = 0f;
            for (; t < 30f && MathF.Abs(body.At.X - to.X) > 1.5f; t += Body.StepSeconds) body.Step(legs.Decide(body, seen) with { Pour = 0f }, seen);
            if (t >= 30f) wrong.Enqueue($"{one.way.Name} at weight {one.weight}: stands at {body.At}");
        });
        Assert.True(wrong.IsEmpty, string.Join("\n", wrong));
        // And it is not so careful that it says no to everything. The wide gaps and the high steps are out of reach for nearly everybody.
        Assert.InRange(could, 16, 30);
    }
}
