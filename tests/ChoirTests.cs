using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class ChoirTests(ITestOutputHelper output)
{
    private static byte[] State(Playing p) => Fields.Write(s => p.Fray.Keep(s));

    private static Playing Again(Playing p)
    {
        var feet = FootingTime.Take(p.Seen, 0.007, false, p.Land.Grid.Steps, new());
        var place = JourneyFile.ReadPlace(JourneyFile.WritePlace(Saved.Take(new Shard(p.Land, 22, Form.Fen, 1), p.Fray, true)));
        var q = new Playing(place.Shard.Land, 0, 0);
        feet.Restore(q.Seen);
        place.Restore(q.Fray, true);
        Assert.Equal(State(p), State(q));
        return q;
    }

    private string Say(Playing p) => $"{p.Seconds,6:F1} s, {p.Exchange.Content:F1} m3, {(p.Who.Sings ? "one" : "apart")}, {p.Fray.Silts.Choir.Does} {p.Fray.Silts.Choir.Answers}: " + string.Join(" | ", p.Fray.Silts.Banks.Select(b =>
        $"{b.Pool.X:F0} {b.Life}{(b.Sings ? $" sings {b.Sung / 120}" : "")} home {p.Seen.DepthAt(b.Home.X, b.Home.Y):F2} pool {p.Seen.DepthAt(b.Pool.X, b.Pool.Y):F2}"));

    /// <summary>Somebody on the western side, with the first two banks there already.</summary>
    private Playing Settled(float ridge = 1.1f)
    {
        var p = new Playing(BankHand.Trough(ridge), -5f, -5.4f, weight: 1f);
        p.Fray.Silts.Wake();
        p.For(24f);
        output.WriteLine(Say(p));
        Assert.Equal(2, p.Fray.Silts.Banks.Count);
        Assert.Equal(0, p.Fray.Silts.Choir.Houses);
        return p;
    }

    private static House West(Playing p) => p.Fray.Silts.Banks.MinBy(b => b.Pool.X)!;
    private static House East(Playing p) => p.Fray.Silts.Banks.MaxBy(b => b.Pool.X)!;

    private void Until(Playing p, Func<bool> when, float patience, Wish wish = default)
    {
        for (float t = 0f; t < patience && !when(); t += 1f) p.For(1f, wish);
        output.WriteLine(Say(p));
        Assert.True(when());
    }

    [Fact]
    public void A_bank_under_deep_fluid_is_one_of_many_and_gets_its_own_life_back_when_it_is_dry()
    {
        Playing p = Settled(2.2f);
        long all = p.Everything;
        Life life = West(p).Life;
        var bot = new Tinker(p);
        bot.Pour(new(-5f, 0f), 9f, 0.5f);
        Until(p, () => West(p).Sings, 25f);
        Assert.Equal(life, West(p).Life);
        p = Again(p);
        p.For(20f);
        // They build as one, and much faster than they ever did.
        Assert.Equal(House.Courses, West(p).Built);
        Assert.False(East(p).Sings);
        Assert.True(p.Fray.Silts.Choir.At(West(p).Pool) > 200f);
        int loads = West(p).Loads;
        Assert.Equal(1, p.Fray.Silts.Choir.Won);
        bot = new Tinker(p);
        bot.Draw(new(-5f, 0f));
        Until(p, () => !West(p).Sings, 90f, new(default, Draw: 1f));
        Assert.Equal((1, life), (p.Fray.Silts.Choir.Lost, West(p).Life));
        Assert.True(West(p).Loads >= loads);
        p = Again(p);
        p.For(60f);
        Assert.False(p.Fray.Silts.Choir.Any);
        Assert.Equal(all, p.Everything);
        Assert.Equal(0, p.Land.Unaccounted);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Where_no_fluid_leads_on_it_digs_unless_somebody_stamps(bool stamps)
    {
        Playing p = Settled();
        long all = p.Everything;
        float Ridge() => Enumerable.Range(-3, 7).Min(k => p.Land.GroundAt(0f, k * 0.5f));
        float before = Ridge();
        new Tinker(p).Pour(new(-5f, 0f), 5f, 0.38f);
        Until(p, () => West(p).Sings, 25f);
        Assert.False(East(p).Sings);
        for (int i = 0; i < 50; i++)
        {
            if (stamps) new Tinker(p).Slam();
            p.For(2f);
            if (i == 20) p = Again(p);
        }
        output.WriteLine(Say(p) + $", ridge {before:F2} to {Ridge():F2}");
        Assert.Equal(!stamps, East(p).Sings);
        if (stamps) Assert.Equal(before, Ridge(), 0.05f);
        else Assert.True(Ridge() < before - 0.4f);
        Assert.Equal(all, p.Everything);
    }

    [Fact]
    public void Three_answers_make_one_of_them_until_the_last_of_the_weight_has_gone()
    {
        Playing p = Settled(2.2f);
        new Tinker(p).Pour(new(-5f, 0f), 6f, 0.4f);
        long all = p.Everything;
        Until(p, () => West(p).Sings, 25f);
        // Wrong ones do not add up to anything.
        var bad = new Cantor(wrong: true);
        for (int i = 0; i < 30 * 30; i++) p.Let(() => bad.Decide(p.Fray));
        output.WriteLine($"{Say(p)}, {bad.Tries} tries");
        Assert.True(bad.Tries >= 3);
        Assert.False(p.Who.Sings);
        Assert.Equal((0, 0), (p.Fray.Silts.Choir.Answers, p.Fray.Silts.Choir.Nods));
        var good = new Cantor();
        for (int i = 0; i < 60 * 30 && !p.Who.Sings; i++)
        {
            var (nods, shakes, does) = (p.Fray.Silts.Choir.Nods, p.Fray.Silts.Choir.Shakes, p.Fray.Silts.Choir.Does);
            p.Let(() => good.Decide(p.Fray));
            if (p.Fray.Silts.Choir.Nods > nods) output.WriteLine($"{i / 30f:F1} {does} right");
            if (p.Fray.Silts.Choir.Shakes > shakes) output.WriteLine($"{i / 30f:F1} {does} wrong");
            if (i % 211 == 210) p = Again(p);
        }
        output.WriteLine($"{Say(p)}, {good.Tries} tries");
        Assert.True(p.Who.Sings);
        Assert.InRange(good.Tries, Choir.Asks, Choir.Asks + 1);
        Assert.Equal(all, p.Everything);
        // All hands move with these, here and wherever they go, and the flow is as strong as all of them.
        p = Again(p);
        p.For(0.5f, new(default, Draw: 1f));
        Assert.Equal(Gesture.Draw, p.Fray.Silts.Choir.Does);
        Assert.True(p.Exchange.Requested.Draw > 1.3f);
        p.For(1f);
        long held = p.Exchange.Carried;
        p.Enter(BankHand.Trough(), 3f, -5.4f);
        p.Fray.Silts.Wake();
        p.For(20f);
        Assert.True(p.Who.Sings);
        Assert.Equal(held, p.Exchange.Carried);
        Assert.Equal(0, p.Fray.Silts.Choir.Houses);
        // What they pour takes it along.
        new Tinker(p).Pour(new(5f, 0f), 0.6f, 0.5f);
        Until(p, () => East(p).Sings, 30f);
        new Tinker(p).Pour(new(5f, 0f), 12f);
        p.For(1f);
        Assert.Equal(0, p.Exchange.Carried);
        Assert.False(p.Who.Sings);
    }

    [Fact]
    public void It_comes_down_with_what_falls_and_leaves_over_a_rim()
    {
        // A fall with somebody in it, into the eastern half.
        Land land = BankHand.Trough(2.2f);
        FlowGrid g = land.Grid;
        land.Falls.Add(new Fall(5f, 0f, 1.5f, g.UnitsOf(2f), Sings: true));
        var p = new Playing(land, -5f, -5.4f, weight: 0.5f);
        p.Fray.Silts.Wake();
        p.For(40f);
        output.WriteLine(Say(p));
        Assert.True(East(p).Sings);
        Assert.False(West(p).Sings);
        Assert.True(p.Fray.Silts.Sings(new(6f, 1f)));
        Assert.False(p.Fray.Silts.Sings(new(-6f, 1f)));
        Assert.False(p.Fray.Silts.Sings(new(18f, 0f)));
    }
}
