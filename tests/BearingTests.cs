using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public sealed class BearingTests
{
    internal static readonly Place Rough = new((x, z) => 0.8f * MathF.Sin(x * 0.45f) * MathF.Cos(z * 0.38f) + 0.25f * MathF.Sin(x * 1.3f + z * 1.1f));

    /// <summary>Lets somebody do all sorts of things for a while, the same ones every time.</summary>
    internal static void Romp(float weight, IGround ground, float seconds, Action<Body, Bearing, Cord, Plumb> look, bool wild = true)
    {
        var body = new Body { Weight = weight };
        var bearing = new Bearing();
        var cord = new Cord();
        var plumb = new Plumb();
        body.Drop(new Vector3(0f, ground.GroundAt(0f, 0f) + 0.01f, 0f), facing: 0.7f);
        for (int i = 0; i < 20; i++) body.Step(default, ground);
        bearing.Begin(body, ground);
        cord.Begin(body, bearing.Pose);
        plumb.Begin(body, bearing.Pose);
        var rng = Rng.For(7, $"romp {weight}");
        Wish wish = default;
        for (int i = 0; i < seconds * 120f; i++)
        {
            if (i % 42 == 0)
            {
                float turn = rng.Range(0f, MathF.Tau), much = rng.Range(0f, 1f) < 0.2f ? 0f : 1f;
                Deeds deeds = !wild ? Deeds.None : rng.Range(0, 6) switch { 0 or 1 => Deeds.Jump, 2 => Deeds.Slip, 3 => Deeds.Heavy, _ => Deeds.None };
                wish = new Wish(new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * much, deeds, deeds);
            }
            body.Step(wish, ground);
            wish = wish.Again;
            bearing.Step(body, ground);
            cord.Step(body, bearing.Pose, ground);
            plumb.Step(body, bearing.Pose, ground);
            look(body, bearing, cord, plumb);
        }
    }

    [Theory, MemberData(nameof(BodyTests.Weights), MemberType = typeof(BodyTests))]
    public void A_foot_that_stands_stays_where_it_is(float weight)
    {
        var before = new Vector3[2];
        var stood = new bool[2];
        int steps = 0, slid = 0, off = 0;
        float furthest = 0f;
        Romp(weight, Rough, 20f, (body, bearing, _, _) =>
        {
            for (int foot = 0; foot < 2; foot++)
            {
                Vector3 tip = bearing.Tip(foot);
                bool stands = bearing.Stands(foot) && body.Stance == Stance.Stand && !body.Losing;
                if (stands && stood[foot])
                {
                    steps++;
                    float moved = new Vector2(tip.X - before[foot].X, tip.Z - before[foot].Z).Length();
                    if (moved > 0.004f) slid++;
                    furthest = MathF.Max(furthest, moved);
                    if (MathF.Abs(tip.Y - body.Carries(Rough, tip.X, tip.Z)) > 0.05f) off++;
                }
                (before[foot], stood[foot]) = (tip, stands);
            }
        }, wild: false);
        Assert.True(steps > 400, $"only {steps} steps stood");
        Assert.True(slid < steps * 0.12f, $"{slid} of {steps} slid, by up to {furthest} m in one step");
        Assert.True(off < steps * 0.12f, $"{off} of {steps} were not on the ground");
    }

    [Theory, MemberData(nameof(BodyTests.Weights), MemberType = typeof(BodyTests))]
    public void Whatever_it_does_nothing_jumps_and_no_bone_breaks(float weight)
    {
        Pose rest = Build.Default.Rest(), last = new();
        bool first = true;
        Vector3 was = default;
        var worst = (Far: 0f, What: "");
        int steps = 0, quick = 0;
        Romp(weight, Rough, 40f, (body, bearing, cord, plumb) =>
        {
            Pose now = bearing.Pose;
            for (int j = 0; j < Build.Joints; j++)
            {
                Assert.True(float.IsFinite(now.Joints[j].LengthSquared()), $"{(Joint)j} is nowhere");
                // Apart from the way the whole body goes.
                float far = ((now.Joints[j] - last.Joints[j]) - (body.At - was)).Length();
                if (!first && far > worst.Far) worst = (far, $"{(Joint)j} moved {far} m in one step at {body.Stance} after {body.Since} s, {body.Tidings}, Down {body.Down}, Losing {body.Losing}, OnGround {body.OnGround}, speed {body.Speed}, was {body.At - was}");
            }
            steps++;
            if (now.Joints.Where((at, j) => !first && ((at - last.Joints[j]) - (body.At - was)).Length() > 0.17f).Any()) quick++;
            for (int b = 0; b < Build.Bones; b++)
            {
                var (from, to) = Build.Between[b];
                float long_ = (now[to] - now[from]).Length(), usual = (rest[to] - rest[from]).Length();
                Assert.InRange(long_ / usual, 0.80f, 1.25f);
            }
            now.CopyTo(last);
            (first, was) = (false, body.At);
        });
        // 0.17 m in a 120th of a second is 20 m/s, seen from the body. A leg that is turned about in full run may be quicker than that for a moment.
        Assert.True(quick < steps * 0.015f, $"{quick} of {steps} steps are jolts, and the worst: {worst.What}");
        Assert.True(worst.Far < 0.45f, worst.What);
    }

    [Fact]
    public void Nothing_is_thrown_away_while_it_moves()
    {
        long before = 0;
        int n = 0;
        // The first second compiles.
        Romp(0.5f, Rough, 6f, (_, _, _, _) => { if (++n == 240) before = GC.GetAllocatedBytesForCurrentThread(); });
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 2000);
    }

    [Theory, InlineData(0f), InlineData(0.5f), InlineData(1f)]
    public void The_cord_holds_together_and_stays_above_the_ground(float weight)
    {
        Romp(weight, Rough, 20f, (body, _, cord, _) =>
        {
            for (int i = Cord.Wound; i < Cord.Points; i++)
            {
                Assert.True(float.IsFinite(cord.At[i].LengthSquared()));
                if (i > Cord.Wound) Assert.InRange((cord.At[i] - cord.At[i - 1]).Length(), Cord.Apart * 0.1f, Cord.Apart * 2.8f);
                Assert.True(cord.At[i].Y > body.Carries(Rough, cord.At[i].X, cord.At[i].Z) - 0.10f, $"point {i} is under the ground");
            }
        });
    }

    [Fact]
    public void The_cord_rises_from_a_light_one_and_hangs_down_a_heavy_one()
    {
        foreach (float weight in new[] { 0f, 1f })
        {
            var body = new Body { Weight = weight };
            var bearing = new Bearing();
            var cord = new Cord();
            body.Drop(new Vector3(0f, 0.01f, 0f));
            for (int i = 0; i < 480; i++)
            {
                body.Step(default, Place.Flat);
                if (i == 0) { bearing.Begin(body, Place.Flat); cord.Begin(body, bearing.Pose); }
                bearing.Step(body, Place.Flat);
                cord.Step(body, bearing.Pose, Place.Flat);
            }
            float crown = bearing.Pose[Joint.Crown].Y, end = cord.At[Cord.Points - 1].Y;
            if (weight == 0f) Assert.True(end > crown + 1.2f, $"it ends at {end}, the ring at {crown}");
            else Assert.True(end < crown - 1.0f, $"it ends at {end}, the ring at {crown}");
        }
    }

    [Fact]
    public void The_bob_shows_where_the_ground_is_and_comes_back()
    {
        var body = new Body { Weight = 0f };
        var bearing = new Bearing();
        var plumb = new Plumb();
        body.Drop(new Vector3(0f, 30f, 0f));
        bearing.Begin(body, Place.Flat);
        plumb.Begin(body, bearing.Pose);
        for (int i = 0; i < 180; i++) { body.Step(default, Place.Flat); bearing.Step(body, Place.Flat); plumb.Step(body, bearing.Pose, Place.Flat); }
        Assert.False(body.OnGround);
        Assert.True(plumb.Touches);
        Assert.InRange(plumb.At.Y, 0f, 0.1f);
        for (int i = 0; i < 600; i++) { body.Step(default, Place.Flat); bearing.Step(body, Place.Flat); plumb.Step(body, bearing.Pose, Place.Flat); }
        Assert.True(body.OnGround);
        Assert.InRange((plumb.At - plumb.From).Length(), 0.15f, 0.35f);
    }

    [Fact]
    public void It_carries_itself_lower_the_heavier_it_is()
    {
        float last = 9f;
        for (int w = 0; w <= 4; w++)
        {
            var body = new Body { Weight = w / 4f };
            var bearing = new Bearing();
            body.Drop(new Vector3(0f, 0.01f, 0f));
            for (int i = 0; i < 360; i++)
            {
                body.Step(default, Place.Flat);
                if (i == 0) bearing.Begin(body, Place.Flat);
                bearing.Step(body, Place.Flat);
            }
            float crown = bearing.Pose[Joint.Crown].Y;
            // It breathes, by a few millimetres.
            Assert.True(crown < last - 0.003f, $"{crown} m at weight {w / 4f}, and {last} before");
            Assert.InRange(crown, 1.6f, 2.1f);
            last = crown;
        }
    }
}
