using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class SiltTests
{
    private static byte[] State(Playing p, int layout = Fray.Layout) =>
        Fields.Write(s => p.Fray.Keep(s, layout: layout));

    private static Playing Again(Playing p, bool earlier = false)
    {
        Shard shard = new(p.Land, 22, Form.Fen, 1);
        var feet = FootingTime.Take(p.Seen, 0.021, false, p.Land.Grid.Steps, new());
        var here = Saved.Take(shard, p.Fray, true);
        if (earlier) here = here with { People = State(p, Fray.WithSlope) };
        var j = new Journey(1, 7, 22, Form.Fen, 0, Passage.Here, p.Seconds, [], [], here, feet, null,
            Went: new(1, Peopled: true), Depth: Depth.Quarter);
        var copy = JourneyFile.Read(JourneyFile.Write(j, 18));
        var q = new Playing(copy.Here!.Shard.Land, 0, 0);
        copy.Feet!.Restore(q.Seen);
        copy.Here.Restore(q.Fray, true);
        Assert.Equal(here.People, State(q, earlier ? Fray.WithSlope : Fray.Layout));
        return q;
    }

    [Fact]
    public void Fifth_books_keep_the_bowl_the_hill_and_their_original_threads()
    {
        static byte[] Old(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + "-v5.land"));
        var j = JourneyFile.Read(Old("journey"));
        var v = JourneyFile.ReadPlace(Old("visit"));
        Assert.Equal((1, true, Depth.Quarter), (j.Went.Broken, j.Went.Peopled, j.Depth));
        var p = new Playing(v.Shard.Land, 0, 0);
        p.Fray.Silts.Wake();
        v.Restore(p.Fray, false);
        Assert.False(p.Fray.Silts.Awake);
        Assert.Equal(v.People, Fields.Write(s => p.Fray.Keep(s, false, Fray.WithSlope)));
        j.Here!.Restore(p.Fray, true);
        Assert.Equal(j.Here.People, State(p, Fray.WithSlope));
        Assert.NotNull(p.Fray.Guardian);
        Assert.True(p.Who.Slope.Total > 0);
        var q = Again(p);
        foreach (var key in new[] { "free", "caught" })
        {
            var air = JourneyFile.Read(Old(key));
            Fields.Read(air.Player, s => p.Fray.Keep(s));
            Assert.Equal(air.Player, State(p, Fray.WithSlope));
            Assert.Equal(State(q), State(p));
            var dive = Dive.Load(air.Air!, p.Exchange);
            Assert.Equal(key == "caught", dive.Caught);
            Assert.Equal(air.Air, dive.Save());
        }
    }

    [Fact]
    public void Nothing_from_dry_ground_a_passing_wave_or_an_empty_hand()
    {
        var p = new Playing(BankHand.Court(1), 0, BankHand.Start, weight: 0);
        p.Fray.Silts.Wake();
        var bot = new Tinker(p);
        bot.Draw(Vector2.Zero, patience: 9);
        Assert.Empty(p.Fray.Silts.Banks);
        p.Land.Pour(0, 0, 2, p.Land.Grid.UnitsOf(8));
        bot.Wait(3);
        bot.Draw(Vector2.Zero, patience: 5);
        bot.Wait(7);
        Assert.Empty(p.Fray.Silts.Banks);
        Assert.Equal(0, p.Land.Unaccounted);
    }

    [Theory]
    [InlineData(HabitAtWater.Fill, Life.Wells)]
    [InlineData(HabitAtWater.Skim, Life.Reeds)]
    [InlineData(HabitAtWater.Stir, Life.Mills)]
    [InlineData(HabitAtWater.Empty, Life.Watch)]
    public void Same_bank_different_hands_through_quits(HabitAtWater how, Life life)
    {
        var p = new Playing(BankHand.Court(1), 0, BankHand.Start, weight: 1);
        long all = p.Everything;
        p.Fray.Silts.Wake();
        var a = new BankHand(how);
        var b = new BankHand(how);
        Playing q = Again(p);
        for (int i = 0; i < 45 * 30; i++)
        {
            p.Let(a.Decide);
            q.Let(b.Decide);
            if (i is 164 or 389 or 621 or 955) q = Again(q);
        }
        Assert.Equal(all, p.Everything);
        Assert.Equal(State(p), State(q));
        Assert.Equal(p.Land.Fingerprint(), q.Land.Fingerprint());
        var h = Assert.Single(p.Fray.Silts.Banks);
        Assert.Equal(life, h.Life);
        Assert.True(h.Loads >= 27);
        Assert.Equal(House.Courses, h.Built);
        Assert.True(h.Repeats > 2);
        Assert.Contains(h.Lesson, new[] { Gesture.Pour, Gesture.Draw });
        Assert.Contains(h.People.ToArray(), w => w.Carrying && w.At != w.Was);
        var shard = new Shard(p.Land, 22, Form.Fen, 1);
        var visit = JourneyFile.ReadPlace(JourneyFile.WritePlace(Saved.Take(shard, p.Fray, false)));
        p.Enter(BankHand.Court(2), 0, 0);
        Assert.Empty(p.Fray.Silts.Banks);
        p.Enter(visit.Shard.Land, 0, 0);
        visit.Restore(p.Fray, false);
        Assert.Equal(visit.People, Fields.Write(s => p.Fray.Keep(s, false)));
        Assert.Equal(h.Count, p.Fray.Silts.Count);
    }

    [Fact]
    public void A_pause_on_the_last_step_of_a_draw_does_not_multiply_it_again()
    {
        var p = new Playing(BankHand.Court(1), 0, BankHand.Start, weight: 1);
        p.Fray.Silts.Wake();
        var hand = new BankHand(HabitAtWater.Fill);
        for (int i = 0; i < 41 * 30; i++) p.Let(hand.Decide);
        p.For(0.2f, new(default, Draw: 1));
        float draw = p.Exchange.Requested.Draw;
        Assert.True(draw > 1);
        p.Who.Halt(Body.StepSeconds);
        p.Fray.Step(default);
        Assert.Equal(draw, p.Exchange.Requested.Draw);
    }

    [Fact]
    public void A_local_memory_can_be_older_than_its_witnesses()
    {
        var p = new Playing(BankHand.Court(2), 0, BankHand.Start, weight: 1);
        Tinker bot = new(p);
        bot.Pour(Vector2.Zero, 3.2f, 0.5f);
        bot.Wait(10);
        Assert.Empty(p.Fray.Silts.Banks);
        p = Again(p);
        p.Fray.Silts.Wake();
        p.For(10);
        var h = Assert.Single(p.Fray.Silts.Banks);
        Assert.Equal(Gesture.Pour, h.Lesson);
        Assert.True(h.Repeats > 0);
        new Tinker(p).Slam();
        Assert.True(h.Scattered > 0);
        Assert.Equal(Gesture.Stamp, h.Lesson);
        for (int i = 0; i < 240 && h.Copying != Gesture.Stamp; i++) p.Step(default);
        Assert.Equal(Gesture.Stamp, h.Copying);
        p = Again(p);
        Assert.Equal(Gesture.Stamp, p.Fray.Silts.Banks[0].Copying);
    }

    [Theory, InlineData(HabitAtWater.Fill), InlineData(HabitAtWater.Skim), InlineData(HabitAtWater.Empty), InlineData(HabitAtWater.Stir)]
    public void A_completed_work_changes_the_ordinary_act_and_keeps_every_unit(HabitAtWater how)
    {
        var p = new Playing(BankHand.Court(1), 0, BankHand.Start, weight: 1);
        p.Fray.Silts.Wake();
        long total = p.Everything;
        var hand = new BankHand(how);
        for (int i = 0; i < 41 * 30; i++) p.Let(hand.Decide);
        var h = Assert.Single(p.Fray.Silts.Banks);
        Assert.Equal(House.Courses, h.Built);
        if (how == HabitAtWater.Stir) p.For(0.7f, new(default, Draw: 1));
        p.For(0.3f);
        p = Again(p);
        var before = Again(p, earlier: true);
        foreach (var game in new[] { p, before })
        {
            switch (how)
            {
                case HabitAtWater.Fill: game.For(0.5f, new(default, Draw: 1)); break;
                case HabitAtWater.Skim: new Tinker(game).Slam(); break;
                case HabitAtWater.Empty: game.For(0.18f, new(default, Deeds.Jump, Deeds.Jump)); break;
                case HabitAtWater.Stir: game.For(0.5f, new(default, Pour: 0.5f)); break;
            }
            Assert.Equal(total, game.Everything);
        }
        switch (how)
        {
            case HabitAtWater.Fill: Assert.True(p.Exchange.Carried > before.Exchange.Carried); break;
            case HabitAtWater.Skim: Assert.NotEqual(p.Land.Fingerprint(), before.Land.Fingerprint()); break;
            case HabitAtWater.Empty: Assert.True(p.Who.Body.Speed.Y > before.Who.Body.Speed.Y + 4); break;
            case HabitAtWater.Stir: Assert.True(p.Exchange.Carried < before.Exchange.Carried); break;
        }
    }
}
