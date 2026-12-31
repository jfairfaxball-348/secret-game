using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Look;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class SlopeTests
{
    private static readonly Wish Look = new(default, Deeds.Depths, Deeds.Depths);
    private static readonly Wish Dam = new(default, Deeds.Strike, Deeds.Strike);
    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + ".land"));
    private static byte[] State(Playing p) => Fields.Write(s => p.Fray.Keep(s));
    private static Land Floor() => Grounds.Of(48, (_, _) => 10, new FlowSettings { Rim = Rim.Wall });

    private static Playing Again(Playing p)
    {
        var place = Saved.Take(new Shard(p.Land, 37, Form.Fen, 1), p.Fray, true);
        var feet = FootingTime.Take(p.Seen, 0.006, false, p.Land.Grid.Steps, new());
        Journey j = new(421, 3, 37, Form.Fen, 1, Passage.Here, p.Seconds, [], [], place, feet, null);
        var saved = JourneyFile.Read(JourneyFile.Write(j, 3));
        var q = new Playing(saved.Here!.Shard.Land, 0, 0);
        saved.Feet!.Restore(q.Seen);
        saved.Here.Restore(q.Fray, true);
        Assert.Equal(State(p), State(q));
        return q;
    }

    [Fact]
    public void Third_books_and_visits_keep_the_fork_but_start_with_no_spent_water()
    {
        var v = JourneyFile.ReadPlace(Fixture("visit-v3"));
        var j = JourneyFile.Read(Fixture("journey-v3"));
        Assert.Equal(LandFile.Read(Fixture("land-v7")).Fingerprint(), v.Shard.Land.Fingerprint());
        Assert.Equal(v.Shard.Land.Fingerprint(), j.Here!.Shard.Land.Fingerprint());
        var p = new Playing(j.Here.Shard.Land, 0, 0);
        v.Restore(p.Fray, false);
        j.Here.Restore(p.Fray, true);
        j.Feet!.Restore(p.Seen);
        Assert.Equal(Piece.Fork, p.Who.Practice.Hand);
        Assert.True(p.Who.Practice.Done(Piece.Fork) > 8);
        Assert.Equal(0, p.Who.Slope.Total);
        foreach (bool caught in new[] { false, true })
        {
            var air = JourneyFile.Read(Fixture(caught ? "caught-v3" : "free-v3"));
            var q = new Playing(Floor(), 0, 0);
            Fields.Read(air.Player, s => q.Fray.Keep(s));
            Assert.Equal(air.Player, Fields.Write(s => q.Fray.Keep(s, layout: -4)));
            Assert.Equal(State(p), State(q));
            var d = Dive.Load(air.Air!, q.Exchange);
            Assert.Equal(caught, d.Caught);
            Assert.True(d.Thread > 0);
            Assert.Equal(air.Air, d.Save());
        }
        p.Step(default);
        Assert.True(p.Who.Slope.Total > 0); // pending real pour in the last old order
        Again(p);
    }

    [Fact]
    public void Four_land_steps_with_one_order_earn_all_four_payments_once_even_through_a_fork()
    {
        var p = new Playing(Floor(), 0, 0);
        p.Who.Practice.TryOn([Piece.Fork], 1);
        long before = p.Exchange.Carried;
        p.Exchange.Want(new Order { Hand = Piece.Fork, Pour = 1, From = new(0, 11, 0), Speed = Vector3.UnitZ, Of = -1, Rides = -1 });
        p.Fray.HandOver();
        for (int n = 0; n < 4; n++) p.Fray.Act();
        Assert.Equal(8, p.Land.Flights.All.Count);
        double sent = p.Land.Grid.CubicMetresOf(before - p.Exchange.Carried);
        Assert.Equal(0, p.Who.Slope.Earned);
        var q = Again(p);
        foreach (var play in new[] { p, q })
        {
            play.Fray.HandOver();
            play.Fray.HandOver();
            Assert.Equal(sent * 0.22, play.Who.Slope.Earned, 5);
            Assert.Equal(8 + sent * 0.25, play.Who.Practice.Done(Piece.Fork), 5);
        }
    }

    private static Playing Filled(int seed, int banks = 14)
    {
        var p = new Playing(Floor(), 0, 0, seed: (ulong)seed);
        for (int i = 0; i < banks; i++)
        {
            if (i != 0) p.Enter(Floor(), 0, 0);
            p.Exchange.Carry(1);
            p.For(1.7f, new(default, Pour: 1));
            p.For(0.2f);
        }
        p.Step(Look);
        Assert.True(p.Who.Slope.Inside);
        return p;
    }

    [Fact]
    public void Each_cup_has_its_own_short_drawable_name()
    {
        var names = Enum.GetValues<Gift>().Select(Slope.Label).ToArray();
        Assert.Equal(24, names.Distinct().Count());
        foreach (string label in names)
        {
            Assert.InRange(label.Split(' ').Length, 1, 5);
            Assert.True(Letters.Has(label), label);
        }
    }

    [Fact]
    public void Three_channels_together_send_a_slip_jump_faster_and_higher_than_the_same_hands_after_rain()
    {
        var p = Filled(5, 26);
        var t = new Tinker(p);
        t.Feed(Gift.Vault, 3.7f);
        t.Feed(Gift.Leap, 1);
        t.Feed(Gift.Slip, 1);
        t.Wait(6);
        foreach (var gift in new[] { Gift.Vault, Gift.Leap, Gift.Slip }) Assert.True(p.Who.Slope.Has(gift), gift.ToString());
        var q = Again(p);
        new Tinker(q).Rain();
        Assert.Equal(0, q.Who.Slope.Awake);
        foreach (var play in new[] { p, q })
        {
            play.Step(Look);
            play.For(0.1f, new(Vector2.UnitY, Deeds.Slip, Deeds.Slip));
            Assert.Equal(Stance.Slip, play.Who.Body.Stance);
            play.Step(new(Vector2.UnitY, Deeds.Jump, Deeds.Jump));
            Assert.Equal(Stance.Air, play.Who.Body.Stance);
        }
        Assert.True(p.Who.Body.Level.Length() > 1.1f * q.Who.Body.Level.Length());
        Assert.True(p.Who.Body.Speed.Y > q.Who.Body.Speed.Y + 3);
        Assert.Equal(q.Everything, p.Everything);
    }

    [Fact]
    public void The_hands_that_closed_it_must_let_go_even_across_a_quit()
    {
        var p = Filled(2);
        p.Exchange.Carry(0.7f);
        long held = p.Exchange.Carried;
        var tick = p.Land.Grid.Steps;
        var at = p.Who.Body.At;
        p.Step(new(Vector2.UnitX, Deeds.Depths | Deeds.Strike, Deeds.Depths | Deeds.Strike, Pour: 1));
        Assert.False(p.Who.Slope.Inside);
        Assert.True(p.Who.Slope.Returning);
        Assert.Equal(tick, p.Land.Grid.Steps);
        Assert.Equal(at, p.Who.Body.At);
        var copy = Again(p);
        foreach (var play in new[] { p, copy })
        {
            play.For(0.8f, new(default, Deeds.Strike, Pour: 1));
            Assert.False(play.Who.Swing.Busy);
            Assert.Equal(held, play.Exchange.Carried);
            play.For(0.1f);
            Assert.False(play.Who.Slope.Returning);
            play.For(0.35f, new(default, Pour: 1));
            Assert.True(play.Exchange.Carried < held);
        }
        Assert.Equal(State(p), State(copy));
    }

    [Theory, InlineData(1), InlineData(2), InlineData(5)]
    public void Raise_a_step_spend_on_a_bank_then_take_the_flow_through_a_visit_and_both_parts_of_a_dive(int seed)
    {
        var (key, form) = new Voyage((ulong)seed)[0];
        var shard = LandMaker.Make(key, form);
        var p = new Playing(shard.Land, shard.Start.X, shard.Start.Y, facing: shard.Facing, seed: (ulong)seed);
        p.For(1.6f);
        long all = p.Everything;
        p.For(1.14f, new(default, Pour: 1));
        int pot = p.Who.Aim.Into;
        Assert.True(pot >= 0, "Lost the pot");
        p.For(1.8f);
        var jar = p.Land.Sinkers.All[pot];
        var hands = new Tinker(p);
        hands.Go(new(jar.At.X, jar.At.Z), 4f, 2);
        hands.Wait(0.4f);
        hands.Face(new(jar.At.X, jar.At.Z));
        float low = jar.At.Y;
        long held = jar.Held;
        double before = p.Who.Slope.Earned;
        p.For(1.1f, new(default, Draw: 1));
        p.For(1.2f);
        Assert.True(jar.Held < held && jar.At.Y > low + 0.05f, $"held {held} to {jar.Held}, height {low} to {jar.At.Y}");
        Assert.True(p.Who.Slope.Earned > before, "No gain");
        Assert.Equal(all, p.Everything);
        Tinker t = new(p);
        t.Feed(Gift.Leap, 0.26f);
        var q = Again(p);
        foreach (Playing trial in new[] { p, q })
        {
            var bot = new Tinker(trial);
            bot.Feed(Gift.Leap, 1);
            bot.Wait(2.5f);
            Assert.True(trial.Who.Slope.Has(Gift.Leap), $"Water {trial.Who.Slope.Spent}, filled {trial.Who.Slope.Fill(Gift.Leap)}");
            bot.CallBack(0.6f);
            Assert.Equal(0, trial.Who.Slope.Awake);
            bot.Rain();
            bot.Feed(Gift.Hoist, 0.6f);
            bot.LookWithin();
        }
        Assert.Equal(State(p), State(q));
        p.Fray.Depart();
        var old = JourneyFile.ReadPlace(JourneyFile.WritePlace(Saved.Take(shard, p.Fray, false)));
        var fly = new Dive(key, 1200, p.Exchange);
        for (int i = 0; i < 100; i++) fly.Step(new(default, Pour: 1));
        foreach (bool caught in new[] { false, true })
        {
            if (caught) while (!fly.Caught) fly.Step(default);
            var j = JourneyFile.Read(JourneyFile.Write(new((ulong)seed, 0, key, form, 0,
                caught ? Passage.Approaching : Passage.Free, 10, [], State(p), null, null, fly.Save()), 1));
            var resumed = new Playing(Floor(), 0, 0);
            Fields.Read(j.Player, s => resumed.Fray.Keep(s));
            Assert.Equal(fly.Save(), Dive.Load(j.Air!, resumed.Exchange).Save());
            Assert.Equal(State(p), State(resumed));
            resumed.Enter(old.Shard.Land, shard.Start.X, shard.Start.Y);
            old.Restore(resumed.Fray, false);
            Assert.Equal(p.Who.Slope.Spent, resumed.Who.Slope.Spent);
            Assert.Equal(p.Who.Slope.Hill!.Grid.Fingerprint(), resumed.Who.Slope.Hill!.Grid.Fingerprint());
            Assert.Equal(p.Who.Practice.Done(Use.Draw), resumed.Who.Practice.Done(Use.Draw));
        }
    }

    [Theory, InlineData(Piece.Wick), InlineData(Piece.Yoke)]
    public void A_draw_earns_only_what_arrived_through_each_fitting(Piece piece)
    {
        var land = Floor();
        if (piece == Piece.Wick) land.Pour(0, -5, 1.6f, land.Grid.UnitsOf(21));
        var p = new Playing(land, 0, 0, weight: 0.2f);
        p.Who.Practice.TryOn([piece], 1);
        p.For(0.3f);
        if (piece == Piece.Yoke) p.Fray.Add(Kind.Toller, 0, 4.6f, 0.75f, true, MathF.PI);
        long all = p.Everything, held = p.Exchange.Carried;
        Wish draw = new(default, piece == Piece.Wick ? Deeds.Gear : Deeds.None, Draw: 1);
        p.For(0.24f, draw);
        var other = Again(p);
        foreach (var trial in new[] { p, other })
        {
            trial.For(0.16f, draw);
            trial.Fray.Depart();
            Assert.True(trial.Exchange.Carried > held);
            Assert.True(trial.Who.Practice.Done(piece) > 8);
            double taken = trial.Land.Grid.CubicMetresOf(trial.Exchange.Carried - held);
            Assert.Equal(taken * (piece == Piece.Wick ? 0.22 : 0.45 * 1.5), trial.Who.Slope.Earned, 4);
            Assert.Equal(all, trial.Everything);
        }
        Assert.Equal(State(p), State(other));
    }

    [Theory, InlineData(1), InlineData(5), InlineData(77), InlineData(2), InlineData(7), InlineData(11)]
    public void The_cut_and_running_streams_remember_two_dams_a_draw_and_a_quit_in_the_rain(int seed)
    {
        var p = Filled(seed, 26);
        Slope s = p.Who.Slope;
        var before = s.Hill!.Grid.Fingerprint();
        long total = s.Total;
        var live = new Wish(Vector2.UnitY, Pour: 1);
        p.For(2.1f, live);
        var copy = Again(p);
        void Both(float seconds, Wish wish = default)
        {
            p.For(seconds, wish);
            copy.For(seconds, wish);
            Assert.Equal(State(p), State(copy));
            Assert.Equal(s.Spent, s.Hill!.Grid.FluidUnits());
            Assert.Equal(total, s.Total);
        }
        Both(1.8f, live);
        Both(4);
        Both(0.1f, Dam);
        Both(3.5f, live);
        Both(6);
        Assert.True(3 == BitOperations.PopCount((uint)s.Awake),
            string.Join(" ", Enum.GetValues<Gift>().Where(g => s.Fill(g) > 0).Select(g => $"{g} {s.Fill(g)}")));
        Assert.True(Enumerable.Range(0, s.Hill.Grid.Depth.Length).Max(s.Hill.Wear) > 0.1f);
        copy = Again(p);
        Both(0.1f, Dam);
        Both(0.2f, Look);
        Assert.False(s.Inside);
        Both(0.6f);
        Both(0.1f, Look);
        Both(4, new(default, Draw: 1));
        Assert.Equal(0, s.Awake);
        Assert.Equal(0, s.Spent);
        Both(1, live);
        Both(0.9f, new(default, Deeds.Heavy));
        Assert.True(s.Spent > 0);
        copy = Again(p);
        Both(0.5f, new(default, Deeds.Heavy));
        Assert.Equal(before, s.Hill.Grid.Fingerprint());
        Assert.Equal(total, s.Ready);
        Assert.Equal(0, s.Awake);
    }

    [Theory, InlineData(1), InlineData(5), InlineData(77)]
    public void Both_outlets_of_every_fork_fill_from_the_top_and_only_the_open_one_runs(int seed)
    {
        var p = Filled(seed);
        Slope s = p.Who.Slope;
        var seen = new HashSet<Gift>();
        long still = p.Land.Grid.Steps;
        for (int k = 0; k < 8; k++)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var hill = s.Hill!;
                var river = hill.Rivers[k];
                var dir = river.Axis with { Y = -river.Axis.Y };
                p.Step(new(dir));
                Assert.Equal(k, s.Way);
                if (s.Blocked(k) == side) p.Step(Dam);
                p.For(3.7f, new(dir, Pour: 1));
                p.For(7);
                Assert.Equal(s.Spent, hill.Grid.FluidUnits());
                Assert.True(s.Has(river.First) && s.Has(river.Gives(side)) && BitOperations.PopCount((uint)s.Awake) == 2,
                    $"seed {seed} way {k} side {side} fill {s.Fill(river.First)} {s.Fill(river.Gives(side))} {s.Fill(river.Gives(-side))}");
                seen.Add(river.First);
                seen.Add(river.Gives(side));
                p.For(1.4f, new(default, Deeds.Heavy));
                Assert.Equal(0, s.Spent);
                Assert.Equal(0, s.Awake);
                Assert.Equal(0, s.Hill!.Grid.FluidUnits());
            }
        }
        Assert.Equal(24, seen.Count);
        Assert.Equal(still, p.Land.Grid.Steps);
    }
}
