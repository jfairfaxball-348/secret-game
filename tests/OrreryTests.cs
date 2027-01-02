using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Look;
using SecretGame.Core.Play;
using Xunit;

namespace SecretGame.Tests;

/// <summary>The great one of Quarter: whoever holds more has what goes round it, and everything else about it follows from that.</summary>
public class OrreryTests
{
    /// <summary>Somebody on its land who has come near enough to wake it, and is so far away from it then, and it with so much in it.</summary>
    private static Playing Before(ulong seed, float weight, float away = 9f, float? full = null)
    {
        Shard shard = Moons.Make(seed);
        var play = new Playing(shard.Land, 0f, -8f, 0.01f, weight, seed: seed);
        Haunts.Fill(play.Fray, shard.Haunts[0], shard.Start);
        if (full is { } f) play.Fray.Great!.Exchange.Carry(f);
        for (int i = 0; i < 90 && play.Fray.Great!.Mood == Mood.Sleeps; i++) play.Step(default);
        Assert.NotEqual(Mood.Sleeps, play.Fray.Great!.Mood);
        play.Who.Begin(new Vector3(0f, play.Seen.GroundAt(0f, -away) + 0.02f, -away));
        return play;
    }

    private static Orrery It(Playing play) => (Orrery)play.Fray.Great!;

    /// <summary>It is made by itself, so nothing that looks at the seven forms of Quarter ever looks at this one.</summary>
    [Fact]
    public void Its_land_is_a_good_one_whatever_its_number_and_it_sleeps_there_among_things_that_it_can_take_up()
    {
        var wrong = new System.Collections.Concurrent.ConcurrentQueue<string>();
        Parallel.For(1, 13, k =>
        {
            void Must(bool so, string what) { if (!so) wrong.Enqueue($"{k}: {what}"); }
            Shard shard = Moons.Make((ulong)k);
            Must(shard.Verdict.Wrong == null, $"{shard.Verdict.Wrong}, {shard.Verdict}");
            Must(shard.Sounding && shard.Depth == Depth.Quarter && shard.Land.Leans == 1f, "not the land of a great one of Quarter");
            if (k < 4) Must(LandFile.Write(shard.Land).AsSpan().SequenceEqual(LandFile.Write(Moons.Make((ulong)k).Land)), "not the same the second time");
            // Narrow enough to go round it, and light enough to come.
            List<Sinker> vessels = shard.Land.Sinkers.All;
            Must(vessels.Count == Moons.Many && vessels.TrueForAll(s => s.Radius <= 1.15f && s.Full < Sinker.Hangs), string.Join(", ", vessels.Select(s => $"{s.Radius:F2} m, {s.Full:F2} full")));
            // The heaviest one draws the most, shakes the ground most, and slides furthest.
            var play = new Playing(shard.Land, shard.Start.X, shard.Start.Y, weight: 1f);
            play.Arrive(shard.Start.X, shard.Start.Y, shard.Facing);
            Haunts.Fill(play.Fray, shard.Haunts[0], shard.Start);
            long all = play.Everything;
            play.For(20f);
            Must(play.Everything == all && shard.Land.Unaccounted == 0, "something was lost");
            Must(play.Fray.Great!.Mood == Mood.Sleeps, $"it is awake while somebody only stands there: {play.Fray.Great.Mood}");
            Must(play.Who.Body.OnGround && Vector2.Distance(new(play.Who.Body.At.X, play.Who.Body.At.Z), shard.Start) < 4f, $"nobody can stand at {shard.Start}, but only at {play.Who.Body.At}");
            Must(shard.Look(later: true).Wrong == null, $"after a while: {shard.Look(later: true).Wrong}");
            if (k > 2) return;
            // Somebody may try for ten minutes, and what wells up there must not get to the floor.
            for (int i = 0; i < 10 * 60 * 30; i++) shard.Land.Step();
            Must(shard.Look(later: true).Wrong == null, $"after ten minutes: {shard.Look(later: true).Wrong}");
            Must(shard.Land.Grid is var g && !Enumerable.Range(0, 360).Any(a => Moons.Floor - 2f is var r && g.Depth[g.At((int)(r * MathF.Sin(a) / g.Settings.CellSize + g.Width / 2), (int)(r * MathF.Cos(a) / g.Settings.CellSize + g.Height / 2))] > 0.05f), "the floor is under fluid");
        });
        Assert.True(wrong.IsEmpty, string.Join("\n", wrong));
    }

    /// <summary>Goes on until that is so. How long it took, or a number that is too large.</summary>
    private static float Until(Playing play, Func<bool> so, float longest, Func<Wish>? wish = null, List<Tale>? tales = null)
    {
        float began = play.Seconds;
        while (play.Seconds - began < longest)
        {
            if (so()) return play.Seconds - began;
            play.Let(() => { tales?.AddRange(play.Fray.News); return wish?.Invoke() ?? default; });
        }
        return so() ? longest : 99f;
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void Whoever_holds_more_has_what_goes_round(int seed)
    {
        Playing play = Before((ulong)seed, 0.3f, 13f);
        Orrery it = It(play);
        Assert.True(Until(play, () => it.Count(Bound.Its) >= 5, 9f) < 9f);
        Assert.Equal(0, it.Count(Bound.Yours));
        // Little in it, and more in somebody else.
        play.Exchange.Carry(0.85f);
        it.Exchange.Carry(0.16f);
        var tales = new List<Tale>();
        int most = 0;
        Until(play, () => { most = Math.Max(most, it.Count(Bound.Yours)); return most >= 4; }, 12f, tales: tales);
        Assert.True(most >= 4 && it.Gives, $"{most} of {it.Moons.Length} at most, it has {it.Exchange.Content:F0} and somebody {play.Exchange.Content:F0}");
        Assert.Contains(tales, t => t.What == What.Turned && t.Who == Fray.Player);
        // What goes round somebody does nothing to them.
        Assert.DoesNotContain(tales, t => t.Who == Fray.Player && t.By == Fray.Nobody);
        play.Exchange.Carry(0.1f);
        it.Exchange.Carry(0.5f);
        Assert.True(Until(play, () => it.Count(Bound.Its) >= 4 && it.Count(Bound.Yours) == 0, 14f) < 14f, $"{it.Count(Bound.Its)} and {it.Count(Bound.Yours)}");
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void What_it_is_about_to_throw_falls_if_it_is_filled_and_then_it_stands_still(int seed)
    {
        Playing play = Before((ulong)seed, 0.5f, 12f);
        Orrery it = It(play);
        // It is the one thing that it does to somebody who stays far away.
        Vector2 Off() => new(play.Who.Body.At.X - it.At.X, play.Who.Body.At.Z - it.At.Z);
        Wish Keeps() => Off() is var off && off.Length() < 13f ? new Wish(off / MathF.Max(off.Length(), 0.1f)) : default;
        Assert.True(Until(play, () => it.Mood == Mood.Gathers && it.Round == Round.Slings && it.Slings >= 0 && it.Since > 0.35f, 40f, Keeps) < 40f);
        int which = it.Moons[it.Slings].Which;
        Sinker moon = play.Land.Sinkers.All[which];
        float high = moon.At.Y;
        play.Land.Sinkers.Fill(which, moon.Most / 4);
        Assert.True(Until(play, () => it.Mood == Mood.Open, 0.3f) < 0.3f, $"{it.Mood} {it.Round}, {moon.Full:F2} full");
        play.For(0.7f);
        Assert.True(moon.At.Y < high - 0.8f && it.Mood == Mood.Open, $"from {high:F1} to {moon.At.Y:F1}, {it.Mood}");
    }

    /// <summary>For that somebody has to sweep at the right moment, but there has to be one, and not too short a one.</summary>
    [Fact]
    public void What_it_has_thrown_can_be_struck_back_into_it()
    {
        int back = 0, still = 0, tried = 0;
        object both = new();
        Parallel.For(0, 24, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            Playing play = Before((ulong)(1 + i / 8), 0.5f, 12f);
            Orrery it = It(play);
            float at = 2.4f + 0.45f * (i % 8);
            bool pressed = false, batted = false, stood = false;
            Vector2 Off() => new(play.Who.Body.At.X - it.At.X, play.Who.Body.At.Z - it.At.Z);
            while (play.Seconds < 45f && !stood && !(pressed && it.Mood is Mood.Seeks && it.Since > 1f))
                play.Let(() =>
                {
                    batted |= play.Fray.News.Any(t => t.What == What.Batted);
                    stood |= batted && it.Mood == Mood.Open && it.Count(Bound.Its) == 0;
                    Vector2 off = Off();
                    if (it.Mood == Mood.Strikes && it.Round == Round.Slings && it.Slings >= 0 && !pressed)
                    {
                        Vector3 to = play.Land.Sinkers.All[it.Moons[it.Slings].Which].At - play.Who.Body.At;
                        Vector2 level = new(to.X, to.Z);
                        if (level.Length() > at) return new Wish(level / level.Length() * 0.05f);
                        pressed = true;
                        return new Wish(level / level.Length() * 0.05f, Deeds.Strike, Deeds.Strike);
                    }
                    return off.Length() < 10f ? new Wish(off / MathF.Max(off.Length(), 0.1f)) : new Wish(-off / off.Length() * 0.02f);
                });
            lock (both) { tried += pressed ? 1 : 0; back += batted ? 1 : 0; still += stood ? 1 : 0; }
        });
        Assert.True(tried >= 18 && back >= tried / 4 && still >= back / 2 && still >= 4, $"{tried} tried it, {back} met it, and {still} of those went home");
    }

    /// <summary>Right beside it nobody is safe from it, and it does not strike itself: for a long time what it threw came down on its own head there.</summary>
    [Fact]
    public void What_it_throws_at_somebody_right_beside_it_finds_them_and_never_itself()
    {
        int thrown = 0, found = 0, itself = 0;
        object both = new();
        Parallel.For(0, 9, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            Playing play = Before((ulong)(1 + i % 3), 0.5f, 3f);
            Orrery it = It(play);
            bool strikes = false, near = false, hit = false;
            int mine = 0, met = 0, own = 0;
            while (play.Seconds < 50f && !play.Fray.Lost)
            {
                if (play.Exchange.Weight < 0.2f) play.Exchange.Carry(0.5f);
                play.Let(() =>
                {
                    Vector2 to = new(it.At.X - play.Who.Body.At.X, it.At.Z - play.Who.Body.At.Z);
                    foreach (Tale t in play.Fray.News)
                    {
                        if (t.Who == Fray.Player && t.By == it.Which) hit = true;
                        if (t.Who == it.Which && t.By == Fray.Nobody) own++;
                    }
                    bool now = it.Mood == Mood.Strikes && it.Round == Round.Slings;
                    if (now && !strikes) (near, hit) = (to.Length() < 3.5f, false);
                    if (!now && strikes && near) (mine, met) = (mine + 1, met + (hit ? 1 : 0));
                    strikes = now;
                    return to.Length() > 1.4f + 0.3f * (i / 3) ? new Wish(to / to.Length()) : default;
                });
            }
            lock (both) (thrown, found, itself) = (thrown + mine, found + met, itself + own);
        });
        Assert.True(thrown >= 15 && found >= thrown / 3 && itself == 0, $"{thrown} thrown from close by, {found} found somebody, and {itself} things came down on itself");
    }

    /// <summary>To draw from it is half of what it takes. The other half is to let go in time.</summary>
    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void Whoever_still_draws_from_it_when_it_strikes_gives_back_what_they_had(int seed)
    {
        Playing play = Before((ulong)seed, 0.5f, 4f, 0.5f);
        Orrery it = It(play);
        int robbed = 0, struck = 0;
        float took = 0f, back = 0f;
        while (play.Seconds < 60f && robbed < 3 && !play.Fray.Lost)
        {
            if (play.Exchange.Weight is < 0.3f or > 0.7f) play.Exchange.Carry(0.5f);
            if (it.Exchange.Weight < 0.4f) it.Exchange.Carry(0.5f);
            float had = it.Exchange.Content, now = 0f;
            play.Let(() =>
            {
                foreach (Tale t in play.Fray.News)
                    if (t.Who == Fray.Player && t.By == it.Which && t.Much > 4f)
                    {
                        if (t.What == What.Robbed) (robbed, now) = (robbed + 1, now + t.Much);
                        else if (t.What == What.Struck) struck++;
                    }
                Vector2 to = new(it.At.X - play.Who.Body.At.X, it.At.Z - play.Who.Body.At.Z);
                return to.Length() > 2.6f ? new Wish(to / to.Length()) : new Wish(to / MathF.Max(to.Length(), 0.1f) * 0.13f, Draw: 1f);
            });
            if (now == 0f) continue;
            for (int i = 0; i < 4; i++) play.Step(default);
            (took, back) = (took + now, back + it.Exchange.Content - had);
        }
        Assert.True(robbed == 3 && back > 0.7f * took, $"{robbed} times, {took:F0} m³ taken and {back:F0} of them in it at once, {struck} other blows");
    }

    /// <summary>A whole fight, and a look at how it carries itself after each step.</summary>
    [Theory, InlineData(3, 0.62f), InlineData(4, 0.3f), InlineData(6, 0.2f)]
    public void It_breaks_lies_there_and_nothing_is_lost(int seed, float full)
    {
        Playing play = Before((ulong)seed, 0.5f, 9f, full);
        Orrery it = It(play);
        var bot = new Fighter(Skill.Skilled, Habit.None, (ulong)seed);
        Guise guise = Guise.Of(it);
        long all = play.Everything;
        var rounds = new HashSet<Round>();
        var before = new Vector3[guise.Pose.Joints.Length];
        float furthest = 0f, after = 0f;
        int steps = 0;
        string where = "";
        while (play.Seconds < 100f && after < 3f && !play.Fray.Lost)
        {
            play.Let(() =>
            {
                Wish wish = bot.Decide(play.Fray);
                guise.Step();
                if (it.Mood == Mood.Strikes) rounds.Add(it.Round);
                Assert.Equal(it.Mood != Mood.Gone || it.Lies, guise.Shows);
                if (!guise.Shows) return wish;
                foreach (Vector3 j in guise.Pose.Joints)
                {
                    Assert.True(float.IsFinite(j.X + j.Y + j.Z));
                    Vector3 off = j - it.At;
                    Assert.True(new Vector2(off.X, off.Z).Length() < guise.Mould.Around.X && off.Y > -guise.Mould.Around.Y && off.Y < guise.Mould.Around.Z, $"{off} away in {it.Mood} {it.Round}");
                }
                foreach (Vector3 f in guise.Pose.Fronts) Assert.InRange(f.Length(), 0.99f, 1.01f);
                foreach (Gleam g in guise.Gleams) Assert.True(g.Wide is >= 0f and < 1.5f && float.IsFinite(g.At.X + g.At.Y + g.At.Z + g.Way.X + g.Way.Y + g.Way.Z) && (g.Wide == 0f || g.Way.Length() > 0.005f));
                if (steps++ > 8)
                    for (int i = 0; i < before.Length; i++)
                        if ((guise.Pose.Joints[i] - before[i]).Length() is var far && far > furthest) (furthest, where) = (far, $"joint {i}, {it.Mood} {it.Round} for {it.Since:0.000} s");
                guise.Pose.Joints.CopyTo(before, 0);
                return wish;
            });
            if (it.Done) after += 1f / 30f;
        }
        Assert.True(it.Done && it.Lies || it.Mood == Mood.Cast || it.Mood == Mood.Gone, $"{it.Mood} with {it.Exchange.Content:F1} after {play.Seconds:F0} s");
        Assert.Equal(all, play.Everything);
        Assert.Equal(0, it.Count(Bound.Its) + it.Count(Bound.Yours) + it.Count(Bound.Slung));
        Assert.True(furthest is > 0.02f and < 0.6f, $"{furthest} m: {where}");
        if (!it.Lies) return;
        // What is left of it lies where it broke, and on the land.
        Vector3 there = it.At;
        play.For(1f);
        Assert.True(Vector3.Distance(there, it.At) < 0.1f);
        Assert.InRange(there.Y - play.Seen.GroundAt(there.X, there.Z), -0.1f, 0.1f);
    }

    [Fact]
    public void It_lets_be_whoever_carries_nothing_and_lies_down_when_they_are_gone()
    {
        Playing play = Before(2, 0.5f, 9f);
        Orrery it = It(play);
        Assert.True(Until(play, () => it.Engaged, 6f) < 6f);
        // Far away, and it has nobody to do with.
        play.Who.Begin(new Vector3(0f, 90f, -60f));
        Assert.True(Until(play, () => it.Mood == Mood.Sleeps, 30f, () => default) < 30f, $"{it.Mood}, engaged: {it.Engaged}");
        Assert.Equal(0, it.Count(Bound.Its));
        Assert.True(new Vector2(it.At.X - it.Home.X, it.At.Z - it.Home.Z).Length() < 1f);
    }
}
