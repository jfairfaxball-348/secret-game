using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

/// <summary>Those who live where weight draws weight, and what each of them teaches.</summary>
public class BelowTests
{
    private static readonly Kind[] Them = [Kind.Swarf, Kind.Gemel, Kind.Ladle, Kind.Quern];

    private static Land Level(int size = 96)
    {
        Land land = Grounds.Of(size, (_, _) => 10f, new FlowSettings { Rim = Rim.Wall });
        land.Leans = 1f;
        return land;
    }

    private static Playing On(float weight, Land? land = null)
    {
        var play = new Playing(land ?? Level(), 0f, 0f, 0.01f, weight);
        play.For(0.3f);
        return play;
    }

    /// <summary>Everything that is told until so many seconds are over, or until somebody has seen enough.</summary>
    private static List<Tale> Tales(Playing play, float seconds, Func<Wish> wish, Func<Tale, bool>? enough = null)
    {
        var all = new List<Tale>();
        for (float t = 0f; t < seconds && !(enough != null && all.Any(enough)); t += 1f / 30f) play.Let(() => { all.AddRange(play.Fray.News); return wish(); });
        return all;
    }

    private static string Told(IEnumerable<Tale> tales) => string.Join(", ", tales.Select(t => $"{t.What} {t.Who} by {t.By} {t.Much:F1}"));

    [Fact]
    public void The_ring_goes_round_whatever_is_heaviest_and_stays_stuck_in_that()
    {
        // With nothing else about it is whoever is there.
        Playing bare = On(0.5f);
        bare.Fray.Add(Kind.Swarf, 0f, 6f, awake: true, facing: MathF.PI);
        List<Tale> tales = Tales(bare, 9f, () => default, t => t.Who == Fray.Player);
        Assert.Contains(tales, t => t.What == What.Struck && t.Who == Fray.Player);

        // Somebody who keeps a little away from a full vessel is no longer in the middle of it.
        Land land = Level();
        Sinker full = land.Sinkers.Add(5.9f, 0f, 1.2f, 1.9f, 46f, 0.95f);
        Playing play = On(0.5f, land);
        var swarf = (Swarf)play.Fray.Add(Kind.Swarf, 0f, 6f, awake: true, facing: MathF.PI);
        bool stuck = false;
        tales = Tales(play, 9f, () => { stuck |= swarf.Sticks; return default; }, t => t.What == What.Cheated);
        play.Let(() => { stuck |= swarf.Sticks; return default; });
        Assert.True(stuck && !tales.Any(t => t.Who == Fray.Player && t.What == What.Struck), Told(tales));
        Assert.True(new Vector2(swarf.Round.X - full.At.X, swarf.Round.Z - full.At.Z).Length() < 0.6f);
        // There everything that is in them can be knocked out of them. In the air a blow finds only a few.
        int i = 0;
        tales = Tales(play, 1.2f, () =>
        {
            var to = new Vector2(swarf.At.X - play.Who.Body.At.X, swarf.At.Z - play.Who.Body.At.Z);
            bool near = to.Length() < 2.8f;
            return new Wish((near ? 0.3f : 1f) * Vector2.Normalize(to), Deeds.Strike, near && i++ % 30 == 0 ? Deeds.Strike : Deeds.None);
        }, t => t.Who == swarf.Which && t.By == Fray.Player);
        Assert.True(tales[^1].What == What.Struck && tales[^1].Much > 1.5f * FightTuning.Default.Parts, Told(tales));
    }

    [Fact]
    public void An_empty_hoop_that_falls_round_a_full_vessel_is_caught_there()
    {
        Land land = Level();
        land.Sinkers.Add(0f, -1.9f, 1.1f, 1.7f, 40f, 0.95f);
        Playing play = On(0.3f, land);
        var gemel = (Gemel)play.Fray.Add(Kind.Gemel, 0f, 3.2f, awake: true, facing: MathF.PI);
        List<Tale> tales = Tales(play, 9f, () => default, t => t.What == What.Cheated && t.Who == gemel.Which || t.Who == Fray.Player);
        Assert.True(tales[^1].What == What.Cheated && gemel.Caught && gemel.Mood == Mood.Open, Told(tales));
        // And without one it comes down on whoever stands there.
        play = On(0.3f);
        play.Fray.Add(Kind.Gemel, 0f, 3.2f, awake: true, facing: MathF.PI);
        tales = Tales(play, 9f, () => default, t => t.Who == Fray.Player);
        Assert.True(tales.Any(t => t.Who == Fray.Player && t.What == What.Struck), Told(tales));
    }

    [Fact]
    public void While_it_runs_across_it_can_be_struck_out_of_the_line_and_standing_it_cannot()
    {
        int found = 0, rang = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var play = new Playing(Level(), 0f, 0f, 0.01f, 0.5f, seed: seed);
            play.For(0.3f);
            var gemel = (Gemel)play.Fray.Add(Kind.Gemel, 0f, 4.4f, awake: true, facing: MathF.PI);
            bool bare = seed % 2 == 0, done = false;
            List<Tale> tales = Tales(play, 6f, () =>
            {
                var to = new Vector2(gemel.At.X - play.Who.Body.At.X, gemel.At.Z - play.Who.Body.At.Z);
                Vector2 way = Vector2.Normalize(to);
                if (done) return default;
                // A strike needs a tenth of a second until it flies.
                if (to.Length() > 2.9f || (bare ? gemel.Runs is < 0.12f or > 0.5f : gemel.Runs >= 0f || gemel.Mood == Mood.Strikes)) return new Wish(to.Length() > 2.6f ? way : default);
                done = true;
                return new Wish(0.3f * way, Deeds.Strike, Deeds.Strike);
            }, t => t.Who == gemel.Which && t.By == Fray.Player);
            if (tales.Count == 0 || tales[^1].By != Fray.Player) continue;
            play.For(0.1f);
            if (bare) found += gemel.Mood == Mood.Open ? 1 : 0;
            else rang += gemel.Mood != Mood.Open && gemel.Mood != Mood.Reels ? 1 : 0;
        }
        Assert.True(found >= 2 && rang >= 1, $"{found} struck out of it, {rang} times it stood");
    }

    [Fact]
    public void What_is_slung_gives_and_can_be_taken_out_of_the_air()
    {
        (float Had, float Has, List<Tale> Tales) Waits(float weight, float draw)
        {
            Playing play = On(weight);
            var ladle = (Ladle)play.Fray.Add(Kind.Ladle, 0f, 10f, awake: true, facing: MathF.PI);
            float had = play.Exchange.Content;
            List<Tale> tales = Tales(play, 8f, () => new Wish(default, Draw: ladle.Slung ? draw : 0f), t => t.Who == Fray.Player);
            play.For(0.1f);
            return (had, play.Exchange.Content, tales);
        }
        var given = Waits(0.4f, 0f);
        Assert.Contains(given.Tales, t => t.What == What.Given);
        Assert.True(given.Has > given.Had + 4f, $"{given.Had} to {given.Has}");
        var caught = Waits(0.4f, 1f);
        Assert.Contains(caught.Tales, t => t.What == What.Caught);
        Assert.True(caught.Has > caught.Had + 4f, $"{caught.Had} to {caught.Has}");
        // Whoever is brimful gets it like everybody else, and that is once too often.
        var broken = Waits(0.97f, 0f);
        Assert.True(broken.Has < 0.7f * broken.Had, $"{broken.Had} to {broken.Has}, {Told(broken.Tales)}");
    }

    [Fact]
    public void With_too_much_in_the_bowl_it_tips_over()
    {
        Playing play = On(1f);
        var ladle = (Ladle)play.Fray.Add(Kind.Ladle, 0f, 4f, 0.85f, awake: true, facing: MathF.PI);
        bool tipped = false;
        Tales(play, 5f, () =>
        {
            tipped |= ladle.Mood == Mood.Open;
            var to = new Vector2(ladle.At.X - play.Who.Body.At.X, ladle.At.Z - play.Who.Body.At.Z);
            return tipped ? default : new Wish(to.Length() > 2.6f ? to / to.Length() : 0.2f * to / to.Length(), Deeds.Focus, default, Pour: 1f);
        });
        Assert.True(tipped, $"{ladle.Mood}, {ladle.Weight:F2} full");
    }

    [Fact]
    public void A_mill_stands_still_with_something_between_its_stones()
    {
        Land land = Level();
        // Nearly empty it hangs in the air. It comes down all the same.
        land.Sinkers.Add(0f, 4.6f, 0.8f, 1.1f, 9f, 0.1f);
        Playing play = On(0.4f, land);
        var quern = (Quern)play.Fray.Add(Kind.Quern, 0f, 7.5f, awake: true, facing: MathF.PI);
        float had = quern.Exchange.Content;
        bool jammed = false;
        List<Tale> tales = Tales(play, 9f, () => { jammed |= quern.Jammed; return default; }, t => t.What == What.Cheated);
        play.Let(() => { jammed |= quern.Jammed; return default; });
        Assert.True(jammed && quern.Exchange.Content < had - 0.8f * FightTuning.Default.Jam, Told(tales));
    }

    /// <summary>Two of each and some vessels on uneven ground, and somebody among them who does anything that can be done.</summary>
    internal static Playing Brawl(ulong seed)
    {
        Land land = TestLand.HillAndHollow(96, 3);
        land.Leans = 1f;
        for (int k = 0; k < 4; k++) land.Sinkers.Add(4f * k - 6f, 5f * (k % 2) - 4f, 1.2f, 2f, 20f, 0.3f * k);
        var play = new Playing(land, 0f, 0f, weight: 0.8f, seed: seed);
        for (int k = 0; k < 8; k++) play.Fray.Add(Them[k % 4], 6f * MathF.Sin(k), 6f * MathF.Cos(k), awake: k < 5);
        return play;
    }

    internal static Wish Anything(Rng rng)
    {
        float turn = rng.Range(0f, MathF.Tau);
        Deeds deeds = (rng.Chance(0.15f) ? Deeds.Jump : 0) | (rng.Chance(0.15f) ? Deeds.Slip : 0) | (rng.Chance(0.15f) ? Deeds.Heavy : 0) | (rng.Chance(0.5f) ? Deeds.Strike : 0) | (rng.Chance(0.1f) ? Deeds.Focus : 0);
        return new Wish(new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * rng.Range(0f, 1.2f), deeds, deeds, rng.Chance(0.3f) ? rng.NextFloat() : 0f, rng.Chance(0.5f) ? rng.NextFloat() : 0f);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void Whatever_they_do_to_each_other_nothing_is_lost_where_it_leans(int seed)
    {
        Playing play = Brawl((ulong)seed);
        long all = play.Everything;
        Rng rng = Rng.For((ulong)seed, "brawl");
        Wish wish = default;
        var seen = new HashSet<(Kind, Mood)>();
        for (int i = 0; i < 1500; i++)
        {
            if (i % 9 == 0) wish = Anything(rng);
            play.Step(wish);
            wish = wish.Again;
            Assert.Equal(all, play.Everything);
            Assert.Equal(0, play.Land.Unaccounted);
            foreach (Foe foe in play.Fray.Foes)
            {
                seen.Add((foe.Kind, foe.Mood));
                Assert.True(float.IsFinite(foe.At.Length() + foe.Tip.Length() + foe.Weight) && foe.At.Length() < 200f, $"{foe.Kind} {foe.Mood} at {foe.At}");
            }
            if (play.Fray.Lost) play.Who.Begin(new Vector3(0f, play.Land.GroundAt(0f, 0f) + 3f, 0f));
        }
        Assert.True(Them.Count(k => seen.Contains((k, Mood.Strikes))) >= 2, string.Join(", ", seen));
    }
}
