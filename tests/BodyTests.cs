using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public sealed class BodyTests
{
    private static readonly Vector2 On = Vector2.UnitX;

    public static TheoryData<float> Weights => [0f, 0.25f, 0.5f, 0.75f, 1f];

    /// <summary>Somebody who has been standing there for half a second, turned towards x.</summary>
    private static Body Standing(float weight, IGround ground, float x = 0f, float z = 0f)
    {
        var body = new Body { Weight = weight };
        body.Drop(new Vector3(x, ground.GroundAt(x, z) + ground.DepthAt(x, z) + 0.01f, z), facing: MathF.PI / 2f);
        for (int i = 0; i < 60; i++) body.Step(default, ground);
        return body;
    }

    private static void Go(Body body, IGround ground, float seconds, Wish wish)
    {
        for (int i = 0; i < seconds * 120f; i++) { body.Step(wish, ground); wish = wish.Again; }
    }

    [Fact]
    public void A_number_by_weight_passes_through_its_three_values_and_never_turns_back()
    {
        ByWeight[] all = [new(10f, 7.6f, 4.9f), new(0f, 0f, 0.055f), new(1.05f, 1.6f, 3.2f), new(30f, 50f, 62f), new(1f, 2f, 1f), new(3f, 3f, 3f)];
        foreach (ByWeight n in all)
        {
            Assert.Equal(n.Light, n.At(0f), 4);
            Assert.Equal(n.Middle, n.At(0.5f), 4);
            Assert.Equal(n.Heavy, n.At(1f), 4);
            Assert.Equal(n.Heavy, n.At(1.5f), 4);
            float most = MathF.Abs(n.Middle - n.Light) + MathF.Abs(n.Heavy - n.Middle) + 1e-6f;
            for (int i = 0; i < 1000; i++)
            {
                float a = n.At(i / 1000f), b = n.At((i + 1) / 1000f);
                // A thousandth of the weight changes it by a few thousandths at most, and always the same way in each half.
                Assert.InRange(MathF.Abs(b - a), 0f, 0.004f * most + 1e-5f);
                float half = i < 500 ? n.Middle - n.Light : n.Heavy - n.Middle;
                Assert.True((b - a) * half >= -1e-6f, $"{n} turns back at {i / 1000f}");
            }
        }
    }

    [Theory, MemberData(nameof(Weights))]
    public void It_runs_as_fast_as_it_should_and_soon(float weight)
    {
        Body body = Standing(weight, Place.Flat);
        float run = body.Tuning.Run.At(weight);
        Go(body, Place.Flat, 0.2f, new Wish(On));
        Assert.True(body.Speed.X > 0.9f * run, $"{body.Speed.X} m/s of {run} after 0.2 s");
        Go(body, Place.Flat, 1f, new Wish(On));
        Assert.Equal(run, body.Speed.X, 2);
        // Half a push is half the speed.
        Go(body, Place.Flat, 1.5f, new Wish(On * 0.5f));
        Assert.Equal(0.5f * run, body.Speed.X, 1);
        Go(body, Place.Flat, 1f, default);
        Assert.Equal(0f, body.Speed.Length(), 3);
        Assert.Equal(Stance.Stand, body.Stance);
    }

    [Theory, MemberData(nameof(Weights))]
    public void Letting_go_on_a_bank_stops_even_an_empty_runner_in_a_metre(float weight)
    {
        Body body = Standing(weight, Place.Flat);
        Go(body, Place.Flat, 0.5f, new Wish(On));
        float bank = body.At.X;
        Go(body, Place.Flat, 0.22f, default);
        Assert.InRange(body.At.X - bank, 0.1f, 1f);
        Assert.Equal(0f, body.Speed.X, 3);
    }

    [Fact]
    public void It_answers_in_the_very_step_in_which_it_is_asked()
    {
        Body body = Standing(0.5f, Place.Flat);
        body.Step(new Wish(On), Place.Flat);
        Assert.True(body.At.X > 0f);
        body = Standing(0.5f, Place.Flat);
        body.Step(new Wish(default, Deeds.Jump, Deeds.Jump), Place.Flat);
        Assert.True(body.At.Y > 0f);
        body = Standing(0.5f, Place.Flat);
        body.Step(new Wish(On, Deeds.None, Deeds.Slip), Place.Flat);
        Assert.True(body.Speed.X > 15f);
        // Only with much weight does it bend its knees first, and even then the jump is there within 60 ms.
        body = Standing(1f, Place.Flat);
        int steps = 0;
        body.Step(new Wish(default, Deeds.Jump, Deeds.Jump), Place.Flat);
        while (body.At.Y <= 0f && steps < 100) { body.Step(new Wish(default, Deeds.Jump), Place.Flat); steps++; }
        Assert.InRange(steps * Body.StepSeconds, 0f, 0.06f);
    }

    private static float Top(Body body, IGround ground, int hold)
    {
        float top = 0f, from = body.At.Y;
        body.Step(new Wish(default, Deeds.Jump, Deeds.Jump), ground);
        for (int i = 1; i < 1200; i++)
        {
            body.Step(new Wish(default, i < hold ? Deeds.Jump : Deeds.None), ground);
            top = MathF.Max(top, body.At.Y - from);
        }
        return top;
    }

    [Theory, MemberData(nameof(Weights))]
    public void A_long_press_jumps_as_high_as_it_should_and_a_short_one_less(float weight)
    {
        float jump = BodyTuning.Default.Jump.At(weight), high = Top(Standing(weight, Place.Flat), Place.Flat, (int)((MathF.Sqrt(2f * jump / BodyTuning.Default.Rising.At(weight)) + BodyTuning.Default.Crouch.At(weight)) * 120f) + 2), low = Top(Standing(weight, Place.Flat), Place.Flat, 2);
        // Near the top it already begins to hang, which takes it a little higher.
        Assert.InRange(high, 0.95f * jump, 1.3f * jump);
        Assert.InRange(low, 0.2f * jump, 0.65f * jump);
    }

    [Fact]
    public void Held_on_it_hangs_and_the_lighter_the_longer()
    {
        float before = float.MaxValue;
        foreach (float weight in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
        {
            Body held = Standing(weight, Place.Flat);
            int steps = 1;
            held.Step(new Wish(default, Deeds.Jump, Deeds.Jump), Place.Flat);
            while (steps < 5000 && (steps < 10 || held.Stance == Stance.Air)) { held.Step(new Wish(default, Deeds.Jump), Place.Flat); steps++; }
            Assert.True(steps < before, $"{steps} steps at {weight}, {before} at a little less");
            before = steps;
        }
        Assert.InRange(before * Body.StepSeconds, 0.5f, 0.9f);
    }

    [Fact]
    public void A_jump_counts_a_moment_after_the_edge_and_a_moment_before_the_ground()
    {
        // A table that ends at x = 2, with nothing below.
        var table = new Place((x, _) => x < 2f ? 0f : -30f);
        foreach (var (late, jumps) in new[] { (0.06f, true), (0.4f, false) })
        {
            Body body = Standing(0.5f, table);
            int guard = 0;
            while (body.OnGround && guard++ < 600) body.Step(new Wish(On), table);
            Go(body, table, late, new Wish(On));
            body.Step(new Wish(On, Deeds.Jump, Deeds.Jump), table);
            Assert.Equal(jumps, body.Tidings.HasFlag(Tidings.Jumped));
        }
        Body falling = Standing(0.5f, Place.Flat);
        falling.Step(new Wish(default, Deeds.Jump, Deeds.Jump), Place.Flat);
        while (falling.Speed.Y > 0f || falling.At.Y > 0.5f) falling.Step(default, Place.Flat);
        falling.Step(new Wish(default, Deeds.Jump, Deeds.Jump), Place.Flat);
        Assert.Equal(Stance.Air, falling.Stance);
        bool jumped = false;
        for (int i = 0; i < 20; i++) { falling.Step(new Wish(default, Deeds.Jump), Place.Flat); jumped |= falling.Tidings.HasFlag(Tidings.Jumped); }
        Assert.True(jumped);
        // Pressed once it jumps once.
        for (int i = 0; i < 600; i++) { falling.Step(new Wish(default, Deeds.Jump), Place.Flat); Assert.False(falling.Tidings.HasFlag(Tidings.Jumped)); }
    }

    [Theory, MemberData(nameof(Weights))]
    public void A_slip_goes_its_way_and_can_be_done_once_in_the_air(float weight)
    {
        Body body = Standing(weight, Place.Flat);
        float x = body.At.X;
        body.Step(new Wish(On, Deeds.None, Deeds.Slip), Place.Flat);
        Assert.Equal(Stance.Slip, body.Stance);
        while (body.Stance == Stance.Slip) body.Step(default, Place.Flat);
        Assert.InRange(body.At.X - x, 0.95f * body.Tuning.SlipFar.At(weight), 1.1f * body.Tuning.SlipFar.At(weight));

        body = new Body { Weight = weight };
        body.Drop(new Vector3(0f, 60f, 0f));
        int slips = 0;
        for (int i = 0; i < 180; i++)
        {
            body.Step(new Wish(On, Deeds.None, i % 20 == 0 ? Deeds.Slip : Deeds.None), Place.Flat);
            if (body.Tidings.HasFlag(Tidings.Slipped)) slips++;
        }
        Assert.Equal(1, slips);
    }

    [Fact]
    public void Gliding_gains_downhill_with_weight_and_uphill_without_and_nothing_from_nothing()
    {
        float Fast(float weight, float rise, float seconds)
        {
            IGround hill = Place.Slope(rise);
            Body body = Standing(weight, hill);
            body.Step(new Wish(On, Deeds.Slip, Deeds.Slip), hill);
            Go(body, hill, seconds, new Wish(On, Deeds.Slip));
            return body.Speed.Length();
        }
        Assert.True(Fast(1f, -0.4f, 4f) > Fast(0.5f, -0.4f, 4f) + 2f);
        Assert.True(Fast(0.5f, -0.4f, 4f) > Fast(0f, -0.4f, 4f) + 2f);
        // Over the same hollow and hill again and again it slows down, whatever its weight, unless its weight changes on the way.
        var waves = new Place((x, _) => 1.5f * MathF.Cos(x * 0.25f));
        float After(Func<Body, float> weighs)
        {
            Body body = Standing(0.5f, waves);
            body.Step(new Wish(On, Deeds.Slip, Deeds.Slip), waves);
            for (int i = 0; i < 1440; i++)
            {
                body.Weight += Math.Clamp(weighs(body) - body.Weight, -0.02f, 0.02f);
                body.Step(new Wish(On, Deeds.Slip), waves);
            }
            return body.At.X;
        }
        float same = MathF.Max(After(_ => 0f), MathF.Max(After(_ => 0.5f), After(_ => 1f))), changing = After(b => b.Slope.X < 0f ? 1f : 0f);
        Assert.True(changing > same * 1.15f, $"{changing} m with weight on the way down only, {same} m at best without");
        // On level ground it comes to rest.
        Body level = Standing(0.5f, Place.Flat);
        level.Step(new Wish(On, Deeds.Slip, Deeds.Slip), Place.Flat);
        Go(level, Place.Flat, 8f, new Wish(default, Deeds.Slip));
        Assert.True(level.Speed.Length() < 0.1f && level.At.X < 60f, $"{level.Speed.Length()} m/s, {level.At.X} m on");
    }

    [Theory, MemberData(nameof(Weights))]
    public void A_slam_goes_straight_down_and_hits_harder_with_weight(float weight)
    {
        Body body = new() { Weight = weight };
        body.Drop(new Vector3(0f, 6f, 0f), new Vector3(8f, 0f, 0f));
        body.Step(new Wish(On, Deeds.Heavy, Deeds.Heavy), Place.Flat);
        Assert.Equal(Stance.Slam, body.Stance);
        int steps = 0;
        while (body.Stance == Stance.Slam && steps < 600) { body.Step(new Wish(On), Place.Flat); steps++; }
        Assert.True(body.Tidings.HasFlag(Tidings.Slammed) && body.Tidings.HasFlag(Tidings.Landed));
        Assert.InRange(steps * Body.StepSeconds, 0.2f, 0.5f);
        Assert.True(body.At.X < 1.6f);
        Assert.InRange(body.Impact, 0.8f * body.Tuning.SlamSpeed.At(weight), 1.01f * body.Tuning.SlamSpeed.At(weight));
        // It stays down for a moment, and can cut that short.
        Assert.True(body.Down > 0.9f);
        Body patient = body;
        int down = 0;
        while (patient.Down > 0f && down < 600) { patient.Step(new Wish(On), Place.Flat); down++; }
        Assert.Equal(body.Tuning.SlamRest.At(weight), down * Body.StepSeconds, 1);
    }

    [Fact]
    public void On_the_ground_the_same_button_is_a_stamp()
    {
        Body body = Standing(0.5f, Place.Flat);
        body.Step(new Wish(default, Deeds.Heavy, Deeds.Heavy), Place.Flat);
        Assert.True(body.Tidings.HasFlag(Tidings.Stamped));
        Assert.Equal(Stance.Stand, body.Stance);
    }

    [Theory, MemberData(nameof(Weights))]
    public void It_stands_on_what_its_grip_holds_and_slides_down_what_it_does_not(float weight)
    {
        float grip = BodyTuning.Default.Grip.At(weight);
        IGround fair = Place.Slope(0.9f * grip), steep = Place.Slope(1.6f * grip + 0.4f);
        Body body = Standing(weight, fair);
        Vector3 at = body.At;
        Go(body, fair, 2f, default);
        Assert.True((body.At - at).Length() < 0.02f, $"slid {(body.At - at).Length()} m");
        body = Standing(weight, steep);
        at = body.At;
        Go(body, steep, 1f, default);
        Assert.True(body.At.X < at.X - 0.3f && body.Losing, $"went {body.At.X - at.X} m");
        // Nobody walks up a face like that for longer than their breath lasts.
        body = Standing(weight, steep);
        Go(body, steep, 6f, new Wish(On));
        Assert.True(body.At.X < 1.5f, $"{body.At.X} m on");
    }

    [Theory, MemberData(nameof(Weights))]
    public void Ledges_of_a_metre_and_a_half_are_run_up_and_of_two_and_a_half_jumped(float weight)
    {
        Place Ledge(float high) => new((x, _) => high * Math.Clamp((x - 9f) / (high / 5f), 0f, 1f));
        Body body = Standing(weight, Ledge(1.5f));
        Go(body, Ledge(1.5f), 3.4f, new Wish(On));
        Assert.True(body.At.Y > 1.49f, $"at {body.At.X}, {body.At.Y}");
        Place high = Ledge(2.5f);
        body = Standing(weight, high);
        for (int i = 0; i < 480 && body.At.Y < 2.49f; i++)
        {
            bool now = body.At.X > 7.4f && body.OnGround && i % 50 == 0;
            body.Step(new Wish(On, Deeds.Jump, now ? Deeds.Jump : Deeds.None), high);
        }
        Assert.True(body.At.Y > 2.49f, $"at {body.At.X}, {body.At.Y}");
    }

    [Fact]
    public void Light_ones_are_carried_by_the_fluid_and_heavy_ones_walk_on_the_bed()
    {
        var lake = new Place((_, _) => -3f, (_, _) => 3f);
        float before = -1f;
        foreach (float weight in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
        {
            Body body = Standing(weight, lake);
            Assert.True(-body.At.Y > before, $"{-body.At.Y} m deep at {weight}");
            before = -body.At.Y;
            Assert.Equal(weight < 0.9f, body.Afloat);
            Assert.True(body.OnGround);
            // And everybody gets on in it.
            Go(body, lake, 2f, new Wish(On));
            Assert.True(body.At.X > 4f, $"{body.At.X} m on at {weight}");
        }
        Assert.Equal(3f, before, 2);
    }

    [Fact]
    public void Beyond_the_rim_it_falls_and_the_broken_side_stops_it()
    {
        var island = new Place((_, _) => 0f, half: 5f);
        Body body = Standing(0.5f, island);
        Go(body, island, 3f, new Wish(On));
        Assert.True(body.At.Y < -5f && body.Stance == Stance.Air);
        float x = body.At.X;
        Go(body, island, 1f, new Wish(-On));
        Assert.True(body.At.X >= 5f && body.At.X <= x && body.At.Y < -10f, $"at {body.At}");
    }

    [Fact]
    public void Whatever_it_is_asked_it_stays_on_or_above_what_carries_it()
    {
        Place rough = new((x, z) => 2.2f * MathF.Sin(x * 0.9f) * MathF.Cos(z * 0.7f) + 3f * Noise.Fractal(x * 0.11f, z * 0.11f, 3u, 4),
            (x, z) => MathF.Max(0f, 2f * Noise.Gradient(x * 0.05f, z * 0.05f, 9u)));
        Rng rng = Rng.For(5, "fuzz");
        var body = new Body();
        body.Drop(new Vector3(0f, 20f, 0f));
        Wish wish = default;
        for (int i = 0; i < 60000; i++)
        {
            if (i % 9 == 0)
            {
                body.Weight = Math.Clamp(body.Weight + rng.Range(-0.1f, 0.1f), 0f, 1f);
                float angle = rng.Range(0f, 6.28f), push = rng.Chance(0.2f) ? 0f : rng.NextFloat();
                var held = (Deeds)rng.Next(16);
                wish = new Wish(new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * push, held, held & (Deeds)rng.Next(16));
            }
            body.Step(wish, rough);
            wish = wish.Again;
            Assert.True(float.IsFinite(body.At.X + body.At.Y + body.At.Z + body.Speed.Length() + body.Facing), $"step {i}");
            float carries = rough.GroundAt(body.At.X, body.At.Z);
            Assert.True(body.At.Y >= carries - 0.02f, $"step {i}: {carries - body.At.Y} m under the ground, {body.Stance}");
            Assert.True(body.Speed.Length() < 80f, $"step {i}: {body.Speed.Length()} m/s, {body.Stance}");
        }
    }

    [Fact]
    public void The_same_wishes_lead_to_the_same_place()
    {
        Vector3 Trip()
        {
            Place hills = new((x, z) => 3f * Noise.Fractal(x * 0.08f, z * 0.08f, 3u, 4));
            var body = new Body { Weight = 0.3f };
            body.Drop(new Vector3(0f, 5f, 0f));
            var bot = new Crosser(4);
            bot.Begin(new Vector2(40f, -25f));
            for (int i = 0; i < 1500; i++) body.Step(bot.Decide(body, hills), hills);
            return body.At;
        }
        Assert.Equal(Trip(), Trip());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Whoever_is_too_heavy_for_a_pit_gets_out_of_it_by_letting_go_of_weight(bool pours)
    {
        // Seven metres deep, with walls that are nearly upright.
        Place pit = new((x, z) => Math.Clamp((MathF.Sqrt(x * x + z * z) - 4f) * 6f, 0f, 7f));
        var body = new Body { Weight = 1f };
        body.Drop(new Vector3(0f, 0.1f, 0f));
        var bot = new Crosser(2);
        bot.Begin(new Vector2(30f, 0f));
        int steps = 0;
        while ((bot.Goal - new Vector2(body.At.X, body.At.Z)).Length() > 1.5f && steps++ < 80 * 120)
        {
            Wish wish = bot.Decide(body, pit);
            if (pours) body.Weight = MathF.Max(0f, body.Weight - wish.Pour * Vessel.PourRate / Vessel.Most * Body.StepSeconds);
            body.Step(wish, pit);
        }
        Assert.Equal(pours, steps < 80 * 120);
    }

    /// <summary>What fluid has made of a small land after a minute.</summary>
    internal static SeenLand Worn(string kind, ulong seed, int size = 128)
    {
        Land land = TestLand.Named(kind, size, seed);
        for (int i = 0; i < 1800; i++)
        {
            land.Pour(-10f, -12f, 2.5f, land.PerStep(6f));
            land.Step();
        }
        return SeenLand.Of(land);
    }

    [Theory]
    [InlineData("hollow", 4)]
    [InlineData("hill", 5)]
    [InlineData("dam", 6)]
    public void A_bot_gets_across_whatever_its_weight(string kind, int seed)
    {
        SeenLand land = Worn(kind, (ulong)seed);
        for (int trip = 0; trip < 12; trip++)
        {
            Rng rng = Rng.For((ulong)trip, "trips");
            Vector2 from = new(rng.Range(-22f, 22f), -21f), to = new(rng.Range(-22f, 22f), 21f);
            var body = new Body { Weight = trip % 5 / 4f };
            body.Drop(new Vector3(from.X, land.GroundAt(from.X, from.Y) + 1f, from.Y));
            var bot = new Crosser((ulong)trip);
            bot.Begin(to);
            int steps = 0;
            while ((to - new Vector2(body.At.X, body.At.Z)).Length() > 1.5f && steps++ < 60 * 120) body.Step(bot.Decide(body, land), land);
            Assert.True(steps < 60 * 120, $"trip {trip} at weight {body.Weight} is still at {body.At} after a minute");
        }
    }
}
