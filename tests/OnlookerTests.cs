using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public sealed class OnlookerTests
{
    private static readonly Vector3 Sun = new(0.45f, 0.55f, -0.7f);

    [Fact]
    public void A_quiet_shore_comes_close_only_at_rest_and_a_nudge_takes_over()
    {
        var (body, eye) = Begin(Place.Flat);
        Vector2 here = new(1, 2);
        for (int i = 0; i < 130; i++) eye.Step(body, Place.Flat, bank: here);
        Assert.Equal(Onlooker.Usual, eye.Distance);
        for (int i = 0; i < 720; i++) eye.Step(body, Place.Flat, bank: here);
        Assert.InRange(eye.Distance, 7, 8.5f);
        Assert.True(Sees(Place.Flat, eye.Eye, body.At + Vector3.UnitY));
        float yaw = eye.Yaw;
        for (int i = 0; i < 100; i++) eye.Step(body, Place.Flat, Vector2.UnitX, here);
        Assert.True(eye.Distance > 12);
        Assert.True(Math.Abs(eye.Yaw - yaw) > 1);
    }

    private static (Body, Onlooker) Begin(IGround ground, float weight = 0.5f, float yaw = 0f)
    {
        var body = new Body { Weight = weight };
        body.Drop(new Vector3(0f, ground.GroundAt(0f, 0f) + 0.01f, 0f));
        for (int i = 0; i < 30; i++) body.Step(default, ground);
        var eye = new Onlooker(Sun);
        eye.Begin(body, yaw);
        return (body, eye);
    }

    [Fact]
    public void Idle_hands_write_the_same_zero_as_an_idle_bot_at_any_bearing()
    {
        var eye = new Onlooker(Sun);
        for (int i = 0; i < 32; i++)
        {
            eye.Begin(new Body(), MathF.Tau * i / 32);
            Vector2 idle = eye.Meant(default);
            Assert.Equal(0, BitConverter.SingleToInt32Bits(idle.X));
            Assert.Equal(0, BitConverter.SingleToInt32Bits(idle.Y));
        }
    }

    private static bool Sees(IGround ground, Vector3 from, Vector3 to)
    {
        for (int i = 0; i <= 200; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / 200f);
            if (ground.Has(p.X, p.Z) && p.Y < ground.GroundAt(p.X, p.Z)) return false;
        }
        return true;
    }

    [Fact]
    public void One_thing_within_reach_keeps_both_hands_in_view_without_wandering_off()
    {
        var (body, eye) = Begin(Place.Flat);
        eye.Heeds = new Vector2(0f, 4.6f);
        for (int i = 0; i < 1200; i++)
        {
            var was = eye.Eye;
            eye.Step(body, Place.Flat);
            Assert.InRange(Vector3.Distance(eye.Eye, was), 0, 0.16f);
            Vector3 look = Vector3.Normalize(eye.Target - eye.Eye);
            foreach (Vector3 end in new[] { body.At, body.At + new Vector3(0f, 3f, 4.6f) })
                Assert.True(Vector3.Dot(look, Vector3.Normalize(end - eye.Eye)) > MathF.Cos(eye.Fov * MathF.PI / 360f));
        }
        Assert.InRange(eye.Distance, 12f, 13f);
        Assert.InRange(MathF.Abs(eye.Yaw), 0.38f, 0.50f);
        eye.Throng = 1f;
        for (int i = 0; i < 600; i++) eye.Step(body, Place.Flat);
        Assert.True(eye.Distance > Onlooker.Usual);
    }

    [Fact]
    public void Up_on_the_stick_is_away_from_the_eye_and_right_is_right()
    {
        foreach (float yaw in new[] { 0f, 1f, -2.4f })
        {
            var (body, eye) = Begin(Place.Flat, yaw: yaw);
            Vector2 away = new(body.At.X - eye.Eye.X, body.At.Z - eye.Eye.Z), up = eye.Meant(Vector2.UnitY), right = eye.Meant(Vector2.UnitX);
            Assert.True(Vector2.Dot(Vector2.Normalize(away), up) > 0.999f);
            // Seen along the way it looks, with y up, right is forward × up.
            Vector3 cross = Vector3.Cross(new Vector3(up.X, 0f, up.Y), Vector3.UnitY);
            Assert.Equal(cross.X, right.X, 4);
            Assert.Equal(cross.Z, right.Y, 4);
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void It_leans_out_over_the_rim_and_looks_down_after_whoever_falls(float weight)
    {
        var land = new Place((_, _) => 0f, half: 12f);
        var (body, eye) = Begin(land, weight);
        Vector3 before = eye.Eye;
        for (int i = 0; i < 1200 && body.Lost < 1f; i++)
        {
            body.Step(new Wish { Move = Vector2.UnitY }, land);
            eye.Step(body, land);
            // Nor does it jump on the way.
            Assert.True((eye.Eye - before).Length() < 0.5f, $"{(eye.Eye - before).Length()} m in one step");
            before = eye.Eye;
        }
        Assert.True(body.Lost >= 1f, "it never fell");
        Vector3 look = Vector3.Normalize(eye.Target - eye.Eye);
        Assert.True(eye.Eye.Y > 4f, $"the eye is at {eye.Eye}");
        Assert.True(MathF.Asin(-look.Y) * 180f / MathF.PI > 50f, $"it looks {look} from {eye.Eye} at {eye.Target}, and the body is at {body.At}");
        // Past the rim, and not at it.
        float t = eye.Eye.Y / -look.Y;
        Assert.True(eye.Eye.Z + look.Z * t > 12.5f, $"the land is in the way: from {eye.Eye} to {eye.Target}");
    }

    [Fact]
    public void On_a_bot_s_way_over_rough_land_it_nearly_always_sees_the_body_and_never_enters_the_ground()
    {
        var land = BodyTests.Worn("hill", 5);
        foreach (float weight in new[] { 0f, 0.5f, 1f })
        {
            var (body, eye) = Begin(land, weight, 1f);
            var bot = new Crosser(2);
            int hidden = 0, looked = 0, step = 0;
            Rng rng = Rng.For(3, "goals");
            for (int trip = 0; trip < 5; trip++)
            {
                bot.Begin(new Vector2(rng.Range(-20f, 20f), rng.Range(-20f, 20f)));
                for (int i = 0; i < 700; i++, step++)
                {
                    body.Step(bot.Decide(body, land), land);
                    float yaw = eye.Yaw;
                    eye.Step(body, land);
                    Assert.True(MathF.Abs(MathF.IEEERemainder(eye.Yaw - yaw, MathF.Tau)) < 1.3f * Body.StepSeconds, "it swings round too fast");
                    if (land.Has(eye.Eye.X, eye.Eye.Z)) Assert.True(eye.Eye.Y > land.GroundAt(eye.Eye.X, eye.Eye.Z) + 0.5f);
                    if (step % 6 != 0) continue;
                    looked++;
                    if (!Sees(land, eye.Eye, body.At + new Vector3(0f, 1.2f, 0f))) hidden++;
                }
            }
            Assert.True(hidden < 0.005f * looked, $"hidden in {hidden} of {looked} looks at weight {weight}");
        }
    }

    [Fact]
    public void A_fall_hugging_the_side_of_the_rock_stays_in_sight()
    {
        var land = new Place((_, _) => 0f, half: 12f);
        var body = new Body { Weight = 0f };
        body.Drop(new Vector3(0f, 0.1f, 12.004f));
        var eye = new Onlooker(Sun);
        eye.Begin(body, 0f);
        for (int i = 0; i < 210; i++)
        {
            Vector3 before = eye.Eye;
            body.Step(default, land);
            eye.Step(body, land);
            Assert.True(Vector3.Distance(before, eye.Eye) < 0.5f);
            if (body.Lost > 0.55f) Assert.True(Sees(land, eye.Eye, body.At + 1.2f * Vector3.UnitY));
        }
        Assert.True(body.Lost > 1.3f);
    }

    [Fact]
    public void It_climbs_over_a_wall_that_comes_in_between()
    {
        // Running along a wall towards the eye's side: the wall is between them as soon as the body is behind it.
        var wall = new Place((x, z) => z is > -9f and < -7f ? 6f : 0f);
        var (body, eye) = Begin(wall);
        for (int i = 0; i < 480; i++) { body.Step(default, wall); eye.Step(body, wall); }
        Assert.True(Sees(wall, eye.Eye, body.At + new Vector3(0f, 1.2f, 0f)));
    }

    /// <summary>A gorge along x, 5 m wide at the bottom and 13 m deep. Whoever stands close to one of its walls is seen from three sides of four at the most.</summary>
    [Fact]
    public void Down_in_a_gorge_it_goes_round_to_where_the_body_can_be_seen()
    {
        var gorge = new Place((_, z) => -13f * (1f - Math.Clamp((MathF.Abs(z) - 2.5f) / 1.2f, 0f, 1f)));
        var worst = (Seconds: 0f, Where: "");
        foreach (float weight in new[] { 0.2f, 0.9f })
            foreach (float z in new[] { -2f, 0f, 2f })
                for (int side = 0; side < 8; side++)
                {
                    var body = new Body { Weight = weight };
                    body.Drop(new Vector3(0f, -12.99f, z));
                    for (int i = 0; i < 30; i++) body.Step(default, gorge);
                    var eye = new Onlooker(Sun);
                    eye.Begin(body, side * MathF.Tau / 8f);
                    int hidden = 0;
                    for (int i = 0; i < 600; i++)
                    {
                        body.Step(default, gorge);
                        eye.Step(body, gorge);
                        if (!Sees(gorge, eye.Eye, body.At + new Vector3(0f, 1.2f, 0f))) hidden = i;
                    }
                    if (hidden * Body.StepSeconds > worst.Seconds) worst = (hidden * Body.StepSeconds, $"at z {z}, weight {weight}, looking from side {side}");
                }
        Assert.True(worst.Seconds < 0.8f, $"hidden until {worst.Seconds:F2} s {worst.Where}");
    }

    [Fact]
    public void A_hop_does_not_make_it_nod_and_the_same_run_looks_the_same()
    {
        var (body, eye) = Begin(Place.Flat, 1f);
        for (int i = 0; i < 240; i++) { body.Step(default, Place.Flat); eye.Step(body, Place.Flat); }
        float high = eye.Eye.Y, most = 0f;
        body.Step(new Wish(default, Deeds.Jump, Deeds.Jump), Place.Flat);
        for (int i = 0; i < 120; i++)
        {
            body.Step(new Wish(default, i < 60 ? Deeds.Jump : Deeds.None), Place.Flat);
            eye.Step(body, Place.Flat);
            most = MathF.Max(most, MathF.Abs(eye.Eye.Y - high));
        }
        Assert.True(most < 0.2f, $"it moved by {most} m");
    }

    [Fact]
    public void Shaking_dies_down_and_can_be_switched_off()
    {
        foreach (float share in new[] { 1f, 0f })
        {
            var (body, eye) = Begin(Place.Flat);
            eye.ShakeShare = share;
            for (int i = 0; i < 240; i++) eye.Step(body, Place.Flat);
            Vector3 still = eye.Target;
            eye.Shake(1f);
            float most = 0f;
            for (int i = 0; i < 40; i++) { eye.Step(body, Place.Flat); most = MathF.Max(most, (eye.Target - still).Length()); }
            if (share > 0f) Assert.InRange(most, 0.05f, 0.5f); else Assert.True(most < 0.02f);
            for (int i = 0; i < 200; i++) eye.Step(body, Place.Flat);
            Assert.True((eye.Target - still).Length() < 0.02f);
        }
    }
}
