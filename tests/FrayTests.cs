using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public class FrayTests
{
    private static readonly FightTuning T = FightTuning.Default;

    private static Land Level(int size = 96) => Grounds.Of(size, (x, y) => 10f, new FlowSettings { Rim = Rim.Wall });

    /// <summary>Somebody in the middle of a level land, turned towards +z.</summary>
    private static Playing On(float weight, Land? land = null)
    {
        var play = new Playing(land ?? Level(), 0f, 0f, 0.01f, weight);
        play.For(0.3f);
        return play;
    }

    private static Wish Press(Deeds deeds, Vector2 move = default) => new(move, deeds, deeds);

    /// <summary>Everything that is told until so many seconds are over.</summary>
    private static List<Tale> Tales(Playing play, float seconds, Func<Wish> wish)
    {
        var all = new List<Tale>();
        for (float t = 0f; t < seconds; t += 1f / 30f) play.Let(() => { all.AddRange(play.Fray.News); return wish(); });
        all.AddRange(play.Fray.News);
        return all;
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void Whatever_they_do_to_each_other_nothing_is_lost(int seed)
    {
        Land land = TestLand.HillAndHollow(96, 3);
        for (int k = 0; k < 4; k++) land.Sinkers.Add(4f * k - 6f, 5f * (k % 2) - 4f, 1.2f, 2f, 20f, 0.25f * k);
        var play = new Playing(land, 0f, 0f, weight: 0.8f, seed: (ulong)seed);
        for (int k = 0; k < 6; k++) play.Fray.Add((Kind)(k % 3), 5f * MathF.Sin(k), 5f * MathF.Cos(k), awake: k < 3);
        long all = play.Everything;
        Rng rng = Rng.For((ulong)seed, "brawl");
        Wish wish = default;
        for (int i = 0; i < 1500; i++)
        {
            if (i % 9 == 0)
            {
                float turn = rng.Range(0f, MathF.Tau);
                Deeds deeds = (rng.Chance(0.15f) ? Deeds.Jump : 0) | (rng.Chance(0.15f) ? Deeds.Slip : 0) | (rng.Chance(0.15f) ? Deeds.Heavy : 0) | (rng.Chance(0.5f) ? Deeds.Strike : 0) | (rng.Chance(0.1f) ? Deeds.Focus : 0);
                wish = new Wish(new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * rng.Range(0f, 1.2f), deeds, deeds, rng.Chance(0.3f) ? rng.NextFloat() : 0f, rng.Chance(0.5f) ? rng.NextFloat() : 0f);
            }
            play.Step(wish);
            wish = wish.Again;
            Assert.Equal(all, play.Everything);
            Assert.Equal(0, land.Unaccounted);
            Assert.True(float.IsFinite(play.Who.Body.At.Length() + play.Who.Bearing.Pose[Joint.Crown].Length()));
            foreach (Foe foe in play.Fray.Foes) Assert.True(float.IsFinite(foe.At.Length() + foe.Tip.Length() + foe.Weight), $"{foe.Kind} {foe.Mood}");
            if (play.Fray.Lost) play.Who.Begin(new Vector3(0f, land.GroundAt(0f, 0f) + 3f, 0f));
        }
    }

    [Theory]
    [InlineData(0.33f, 1f, 0.60f, 1.15f, true)]
    [InlineData(0.33f, 0.4f, 0.60f, 1.15f, false)]
    [InlineData(0.33f, 1f, 0f, 0.45f, false)]
    [InlineData(0.33f, 1f, 1.2f, 1.5f, false)]
    [InlineData(0.92f, 1f, 0.60f, 1.15f, false)]
    public void Pulling_down_the_raised_bell_takes_room_and_a_firm_draw(float weight, float pull, float from, float to, bool works)
    {
        Playing play = On(weight);
        Foe foe = play.Fray.Add(Kind.Toller, 0f, 3.55f, awake: true, facing: MathF.PI);
        long all = play.Everything;
        for (int i = 0; i < 40 && foe.Mood == Mood.Seeks; i++) play.Step(default);
        Assert.Equal(Mood.Gathers, foe.Mood);
        Assert.False(foe.Other);
        float began = play.Seconds;
        var tales = Tales(play, 1.6f, () => new Wish(default, Draw: play.Seconds - began >= from && play.Seconds - began < to ? pull : 0f));
        Assert.Equal(all, play.Everything);
        Assert.Equal(works, foe.Mood == Mood.Open);
        Assert.Equal(works ? 1 : 0, tales.Count(t => t.What == What.Robbed && t.Who == foe.Which && t.By == Fray.Player));
        Assert.Equal(!works, tales.Any(t => t.What == What.Fell));
        if (works) Assert.True(play.Exchange.Content > weight * play.Exchange.Most + T.BellRush);
    }

    [Fact]
    public void The_low_sweep_cannot_be_pulled_out_of_the_air()
    {
        Playing play = On(0.33f);
        Foe foe = play.Fray.Add(Kind.Toller, 0f, 2.5f, awake: true);
        for (int i = 0; i < 50 && foe.Mood == Mood.Seeks; i++) play.Step(default);
        Assert.True(foe.Other);
        var tales = Tales(play, 1.8f, () => new Wish(default, Draw: 1f));
        Assert.DoesNotContain(tales, t => t.What == What.Robbed);
        Assert.Contains(tales, t => t.What == What.Struck && t.Who == Fray.Player);
    }

    [Fact]
    public void The_same_fight_goes_the_same_way_twice()
    {
        (Vector3, long, ulong) Fight()
        {
            Playing play = On(0.6f);
            for (int k = 0; k < 3; k++) play.Fray.Add((Kind)k, 3f * k - 3f, 6f, awake: true);
            for (int i = 0; i < 300; i++) play.Step(i % 14 == 0 ? Press(Deeds.Strike, new Vector2(0f, 0.6f)) : new Wish(new Vector2(0f, 0.6f)));
            return (play.Who.Body.At, play.Exchange.Carried, play.Land.Fingerprint());
        }
        Assert.Equal(Fight(), Fight());
    }

    [Fact]
    public void A_strike_finds_whoever_is_in_front_and_what_it_knocks_out_lies_there_for_anybody()
    {
        Playing play = On(0.5f);
        Foe foe = play.Fray.Add(Kind.Ewer, 0f, 3.4f, 0.6f, awake: true, facing: MathF.PI);
        long had = foe.Exchange.Carried;
        play.Step(Press(Deeds.Strike));
        List<Tale> tales = Tales(play, 0.3f, () => default);
        Tale struck = Assert.Single(tales, t => t.What == What.Struck);
        Assert.Equal(foe.Which, struck.Who);
        long lost = had - foe.Exchange.Carried;
        Assert.InRange(play.Land.Grid.CubicMetresOf(lost), 2, 6);
        play.For(0.6f);
        Assert.True(play.Land.Grid.FluidUnits() > 0.6 * lost, $"{play.Land.Grid.CubicMetresOf(play.Land.Grid.FluidUnits())} lie there, {play.Land.Grid.CubicMetresOf(play.Land.Flights.Units)} fly, of {play.Land.Grid.CubicMetresOf(lost)}, foe has {play.Land.Grid.CubicMetresOf(foe.Exchange.Carried - had)} {foe.Mood}");
    }

    [Fact]
    public void Nobody_has_to_aim_but_nobody_strikes_behind_themselves_either()
    {
        bool Finds(float x, float z)
        {
            Playing play = On(0.5f);
            play.Fray.Add(Kind.Ewer, x, z, 0.6f, awake: true);
            play.Step(Press(Deeds.Strike));
            return Tales(play, 0.35f, () => default).Any(t => t.What is What.Struck or What.Rang);
        }
        Assert.True(Finds(0f, 3f) && Finds(2.4f, 2f) && Finds(-2.4f, 2f), "in front and beside");
        Assert.True(Finds(0f, 4.6f), "a step too far away");
        Assert.False(Finds(0f, -3.4f), "behind");
        Assert.False(Finds(0f, 9f), "far away");
    }

    [Fact]
    public void Three_strikes_follow_on_and_the_last_goes_all_the_way_round()
    {
        Playing play = On(0.3f);
        var seen = new List<Sweep>();
        for (int i = 0; i < 45; i++)
        {
            play.Step(i % 6 == 0 ? Press(Deeds.Strike) : default);
            if (play.Who.Swing.Busy && (seen.Count == 0 || seen[^1] != play.Who.Swing.Now)) seen.Add(play.Who.Swing.Now);
        }
        Assert.Equal([Sweep.Across, Sweep.Back, Sweep.Round, Sweep.Across], seen.Take(4));
        // Out of a slip it goes straight on, and in the air upright.
        play.For(1f);
        play.Step(Press(Deeds.Slip, Vector2.UnitY));
        play.Step(Press(Deeds.Strike, Vector2.UnitY));
        Assert.Equal(Sweep.Out, play.Who.Swing.Now);
        play.For(1f);
        play.Step(Press(Deeds.Jump));
        play.For(0.15f, new Wish(default, Deeds.Jump));
        play.Step(Press(Deeds.Strike));
        Assert.Equal(Sweep.Wheel, play.Who.Swing.Now);
    }

    [Fact]
    public void Light_ones_strike_soon_and_weakly_and_heavy_ones_late_and_hard()
    {
        (float Seconds, float Much, float Moved) Strikes(float weight)
        {
            Playing play = On(weight);
            Foe foe = play.Fray.Add(Kind.Ewer, 0f, 3.1f, 0.8f, awake: true);
            Vector3 from = foe.At;
            bool pressed = false;
            float seconds = 0f, much = 0f;
            for (int i = 0; i < 30; i++)
                play.Let(() =>
                {
                    foreach (Tale t in play.Fray.News) if (t.Who == foe.Which && t.By == Fray.Player) much += t.Much;
                    if (much == 0f) seconds += Body.StepSeconds;
                    if (pressed) return default;
                    pressed = true;
                    return Press(Deeds.Strike);
                });
            return (seconds, much, (foe.At - from).Length());
        }
        var light = Strikes(0.02f);
        var heavy = Strikes(0.95f);
        Assert.InRange(light.Seconds, 0.05f, 0.2f);
        Assert.InRange(heavy.Seconds, 0.2f, 0.45f);
        Assert.True(light.Much > 0.2f && heavy.Much > 5f * light.Much && heavy.Moved > light.Moved, $"{light}, {heavy}");
    }

    [Fact]
    public void What_is_pressed_while_everything_stands_still_is_done_afterwards()
    {
        foreach (Deeds deed in (Deeds[])[Deeds.Jump, Deeds.Slip])
        {
            Playing play = On(0.9f);
            play.Fray.Add(Kind.Ewer, 0f, 3.1f, 0.8f, awake: true);
            play.Step(Press(Deeds.Strike));
            for (int i = 0; i < 20 && play.Who.Halts <= 0f; i++) play.Let(() => default);
            Assert.True(play.Who.Halts > 0f);
            Vector3 at = play.Who.Body.At;
            play.Fray.Step(Press(deed));
            Assert.Equal(at, play.Who.Body.At);
            bool done = false;
            for (int i = 0; i < 12; i++) play.Let(() => { done |= (play.Who.Body.Tidings & (Tidings.Jumped | Tidings.Slipped)) != 0; return default; });
            Assert.True(done, $"{deed}");
        }
    }

    /// <summary>Lets one of them strike somebody who only stands there. Returns what happened.</summary>
    private static (List<Tale> Tales, float Flew, float Least) Struck(Kind kind, float weight, float seconds = 6f)
    {
        Playing play = On(weight);
        play.Fray.Add(kind, 0f, 3f, awake: true, facing: MathF.PI);
        float flew = 0f, tells = 99f, tell = 0f;
        var tales = new List<Tale>();
        Vector3 from = default;
        bool found = false;
        for (float t = 0f; t < seconds && !(found && play.Who.Body.OnGround && play.Who.Reels <= 0f && play.Who.Body.Speed.Length() < 0.1f); t += 1f / 30f)
            play.Let(() =>
            {
                foreach (Foe foe in play.Fray.Foes)
                    if (foe.Mood == Mood.Gathers) tell += Body.StepSeconds; else if (foe.Mood == Mood.Strikes) { if (tell > 0f) tells = MathF.Min(tells, tell); tell = 0f; }
                foreach (Tale tale in play.Fray.News) { tales.Add(tale); if (tale.Who == Fray.Player && !found) (found, from) = (true, play.Who.Body.At); }
                if (found) flew = MathF.Max(flew, (play.Who.Body.At - from).Length());
                return default;
            });
        return (tales, flew, tells);
    }

    [Theory, InlineData(Kind.Ewer), InlineData(Kind.Toller), InlineData(Kind.Moult), InlineData(Kind.Sounder), InlineData(Kind.Swarf), InlineData(Kind.Gemel), InlineData(Kind.Ladle), InlineData(Kind.Quern), InlineData(Kind.Orrery)]
    public void Everybody_can_see_a_blow_coming_for_half_a_second_and_it_finds_whoever_does_nothing(Kind kind)
    {
        var (tales, _, least) = Struck(kind, 0.5f);
        Assert.Contains(tales, t => t.Who == Fray.Player && t.What is What.Struck or What.Robbed or What.Given);
        Assert.InRange(least, 0.45f, 1.5f);
    }

    [Fact]
    public void The_light_ones_are_thrown_far_and_the_heavy_ones_hardly_notice()
    {
        var light = Struck(Kind.Ewer, 0.08f);
        var heavy = Struck(Kind.Ewer, 0.98f);
        Assert.True(light.Flew > 2.5f && heavy.Flew < 0.5f, $"{light.Flew} m and {heavy.Flew} m");
        Assert.True(heavy.Tales.First(t => t.Who == Fray.Player).Much < 3f);
    }

    [Fact]
    public void Whoever_has_nothing_left_is_cast_off_by_the_next_blow_and_not_before()
    {
        Playing play = On(0.09f);
        Foe foe = play.Fray.Add(Kind.Ewer, 0f, 3f, 0.9f, awake: true, facing: MathF.PI);
        var tales = new List<Tale>();
        for (int i = 0; i < 600 && !play.Fray.Lost; i++)
            play.Let(() =>
            {
                tales.AddRange(play.Fray.News.Where(t => t.Who == Fray.Player));
                // Somebody without anything is let be, unless they strike.
                return play.Fray.Foes[0].Angry <= 0f && play.Exchange.Weight <= 0f ? Press(Deeds.Strike, Vector2.UnitY) : default;
            });
        Assert.True(play.Fray.Lost);
        Assert.Equal(What.Struck, tales[0].What);
        play.For(1.5f);
        Assert.True(play.Who.Body.At.Y > 20f, $"{play.Who.Body.At}");
        Assert.True(foe.There);
    }

    [Fact]
    public void Nobody_hunts_whoever_carries_nothing()
    {
        Playing play = On(0f);
        for (int k = 0; k < 3; k++) play.Fray.Add((Kind)k, 4f * k - 4f, 5f, awake: true);
        List<Tale> tales = Tales(play, 8f, () => default);
        Assert.DoesNotContain(tales, t => t.Who == Fray.Player);
    }

    [Fact]
    public void They_lie_in_the_ground_until_weight_comes_near_or_fluid_runs_over_them()
    {
        Playing play = On(0f);
        Foe foe = play.Fray.Add(Kind.Ewer, 0f, 6f), other = play.Fray.Add(Kind.Ewer, 0f, -16f);
        play.For(2f);
        Assert.Equal(Mood.Sleeps, foe.Mood);
        play.Exchange.Carry(0.5f);
        play.For(0.4f);
        Assert.Equal(Mood.Rises, foe.Mood);
        Assert.Equal(Mood.Sleeps, other.Mood);
        play.Land.Pour(0f, -16f, 2f, play.Land.Grid.UnitsOf(9));
        play.For(1f);
        Assert.NotEqual(Mood.Sleeps, other.Mood);
    }

    // ---- what each of them teaches ---------------------------------------------------------------------

    [Fact]
    public void The_one_that_drinks_goes_for_what_lies_there_and_brimful_it_breaks()
    {
        // With a hollow, as lands have them. On level ground it would run apart before anybody could drink it.
        Playing play = On(0.5f, Grounds.Of(96, (x, y) => 10f - 1.4f * MathF.Exp(-((x - 56f) * (x - 56f) + (y - 81f) * (y - 81f)) / 30f), new FlowSettings { Rim = Rim.Wall }));
        Foe foe = play.Fray.Add(Kind.Ewer, 0f, 16f, awake: true);
        play.Land.Pour(3f, 13f, 1.6f, play.Land.Grid.UnitsOf(22));
        for (int i = 0; i < 450 && foe.Exchange.Weight <= T.Brimful; i++) play.Step(default);
        Assert.True(foe.Exchange.Weight > T.Brimful, $"{foe.Exchange.Weight} after {play.Seconds} s");
        // A usual strike does not break it. Something heavy does.
        Vector2 To() => new(foe.At.X - play.Who.Body.At.X, foe.At.Z - play.Who.Body.At.Z);
        for (int i = 0; i < 300 && To().Length() > 2.6f; i++) play.Step(new Wish(Vector2.Normalize(To())));
        if (foe.Exchange.Weight <= T.Brimful) return;
        play.Step(Press(Deeds.Heavy, Vector2.Normalize(To())));
        List<Tale> tales = Tales(play, 1f, () => default);
        Assert.Contains(tales, t => t.What == What.Broke && t.Who == foe.Which);
        Assert.False(foe.There);
    }

    [Fact]
    public void Nobody_is_too_heavy_to_be_broken_by_whoever_comes_down_from_high_above()
    {
        // It takes all that they can carry and a long way down. Out of a jump, or with half of it, it is not enough.
        foreach (var (weight, high, breaks) in new[] { (1f, 8f, true), (0.5f, 8f, false), (1f, 1f, false) })
        {
            var play = new Playing(Level(), 0f, 0f, high, weight);
            Foe foe = play.Fray.Add(Kind.Toller, 0f, 1.8f, 0.97f, awake: true);
            foe.Halt(3f);
            play.Step(Press(Deeds.Heavy));
            List<Tale> tales = Tales(play, 1.5f, () => { foe.Halt(0.1f); return default; });
            Assert.True(breaks == tales.Any(t => t.What == What.Broke && t.Who == foe.Which), $"{weight} from {high} m: {string.Join(", ", tales)}");
        }
    }

    [Fact]
    public void Blows_ring_off_the_heavy_one_but_drained_it_comes_loose_and_can_be_struck()
    {
        Playing play = On(0.4f);
        Foe foe = play.Fray.Add(Kind.Toller, 0f, 3.2f, facing: 0f, awake: true);
        play.Step(Press(Deeds.Strike));
        List<Tale> tales = Tales(play, 0.4f, () => default);
        Assert.Contains(tales, t => t.What == What.Rang && t.Much < 1f);
        Assert.NotEqual(Mood.Reels, foe.Mood);
        // Drawing out of it, and pouring away on the other side what does not fit.
        long all = play.Everything;
        for (int i = 0; i < 600 && foe.Mood != Mood.Adrift; i++)
        {
            foe.Halt(0.1f);
            if (play.Exchange.Weight > 0.8f) play.Exchange.Lose(play.Exchange.Content - 4f, new Vector3(0f, 11f, -9f), new Vector3(0f, 0f, -4f));
            play.Step(new Wish(default, Draw: 1f));
        }
        play.For(1.2f);
        Assert.Equal(Mood.Adrift, foe.Mood);
        Assert.InRange(foe.At.Y - 10f, 0.6f, 2f);
        Assert.Equal(all, play.Everything);
        for (int i = 0; i < 240 && foe.There; i++)
        {
            Vector2 to = Vector2.Normalize(new Vector2(foe.At.X - play.Who.Body.At.X, foe.At.Z - play.Who.Body.At.Z));
            play.Step(i % 12 == 0 ? Press(Deeds.Strike, to) : new Wish(to));
        }
        Assert.False(foe.There);
    }

    [Fact]
    public void Blows_only_waft_the_one_that_is_almost_not_there_until_somebody_pours_on_it()
    {
        Playing play = On(0.6f);
        Foe foe = play.Fray.Add(Kind.Moult, 0f, 3f, awake: true);
        foe.Halt(0.2f);
        play.Step(Press(Deeds.Strike));
        List<Tale> tales = Tales(play, 0.6f, () => default);
        Assert.Contains(tales, t => t.What == What.Wafted);
        Assert.True((foe.At - play.Who.Body.At).Length() > 3.5f && foe.There);
        for (int i = 0; i < 150 && foe.Exchange.Content < 4f; i++)
        {
            Vector2 to = new(foe.At.X - play.Who.Body.At.X, foe.At.Z - play.Who.Body.At.Z);
            play.Step(new Wish(Vector2.Normalize(to) * 0.12f, Pour: 0.7f));
        }
        Assert.True(foe.Exchange.Content >= 4f, $"{foe.Exchange.Content}");
        play.For(0.8f);
        Assert.InRange(foe.At.Y - play.Land.GroundAt(foe.At.X, foe.At.Z), -0.1f, 1f);
        for (int i = 0; i < 240 && foe.There; i++)
        {
            Vector2 to = Vector2.Normalize(new Vector2(foe.At.X - play.Who.Body.At.X, foe.At.Z - play.Who.Body.At.Z));
            play.Step(i % 12 == 0 ? Press(Deeds.Strike, to) : new Wish(to));
        }
        Assert.False(foe.There);
    }

    [Fact]
    public void Whoever_slips_in_time_lets_the_blow_go_into_what_they_leave()
    {
        foreach (Kind kind in Enum.GetValues<Kind>().Where(k => k != Kind.Orrery))
        {
            Playing play = On(0.5f);
            Foe foe = play.Fray.Add(kind, 0f, 3f, awake: true, facing: MathF.PI);
            var tales = new List<Tale>();
            bool slipped = false;
            for (int i = 0; i < 200 && tales.Count == 0; i++)
                play.Let(() =>
                {
                    tales.AddRange(play.Fray.News.Where(t => t.What != What.Fell));
                    if (slipped || foe.Mood != Mood.Strikes || foe.Since < (foe is Ladle slings ? 0.75f * slings.Flight : foe is Quern ? 0.05f : 0.4f * foe.Tuning.Flies)) return default;
                    slipped = true;
                    return Press(Deeds.Slip, Vector2.UnitX);
                });
            if (kind == Kind.Quern)
            {
                // Whoever slips out from under it is gone, but it grinds what they left there as well.
                Assert.True(slipped && tales.Count == 0, $"{string.Join(", ", tales)}");
                Assert.NotEqual(Mood.Open, foe.Mood);
                continue;
            }
            Assert.True(tales[0].What == What.Cheated, $"{kind}: {string.Join(", ", tales)}");
            play.For(0.2f);
            Assert.Equal(Mood.Open, foe.Mood);
            Assert.True(play.Exchange.Weight > 0.45f);
        }
    }

    [Fact]
    public void What_comes_down_on_somebody_is_the_hardest_blow_there_is()
    {
        Land land = Level();
        Sinker s = land.Sinkers.Add(0f, 8f, 1.6f, 2.2f, 28f, 0f);
        var play = new Playing(land, 0f, 0f, 0.01f, 0.5f);
        Foe foe = play.Fray.Add(Kind.Toller, 0f, 8f, 0.6f, awake: true);
        for (int i = 0; i < 20; i++) { foe.Halt(1f); play.Step(default); }
        land.Sinkers.Fill(0, s.Most);
        var tales = Tales(play, 2f, () => { foe.Halt(0.1f); return default; });
        Tale crushed = tales.First(t => t.Who == foe.Which);
        Assert.True(crushed.By == Fray.Nobody && crushed.Much > 10f, $"{crushed}");
        // And so it is for whoever is played.
        land = Level();
        s = land.Sinkers.Add(0f, 0.3f, 1.6f, 2.2f, 28f, 0f);
        play = new Playing(land, 0f, 0f, 0.01f, 0.5f);
        play.Fray.Add(Kind.Ewer, 20f, 20f);
        land.Sinkers.Fill(0, s.Most);
        tales = Tales(play, 2f, () => default);
        Assert.Contains(tales, t => t.Who == Fray.Player && t.By == Fray.Nobody && t.Much > 10f);
    }

    [Fact]
    public void Alone_on_a_land_nothing_is_different()
    {
        // Whoever steps through a fray with nobody in it goes the same way as before there was any.
        Playing a = On(0.5f), b = On(0.5f);
        b.Fray.Add(Kind.Ewer, 17f, 17f);
        for (int i = 0; i < 200; i++)
        {
            Wish wish = i % 40 == 0 ? Press(Deeds.Jump, Vector2.UnitX) : new Wish(new Vector2(MathF.Sin(i * 0.05f), MathF.Cos(i * 0.03f)));
            a.Step(wish);
            b.Step(wish);
        }
        Assert.Equal(a.Who.Body.At, b.Who.Body.At);
    }
}
