using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Tests;

public class DiveTests
{
    private static Exchange VesselAt(float weight)
    {
        var who = new Exchange(new Land(new FlowGrid(32, 32)));
        who.Carry(weight);
        return who;
    }

    [Fact]
    public void No_land_offered_is_the_one_left_and_all_three_differ()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var voyage = new Voyage(seed);
            HashSet<Form> last = [voyage[0].Form];
            for (int i = 0; i < 40; i++)
            {
                var next = Enumerable.Range(0, 3).Select(k => voyage.Below(i, k).Form).ToHashSet();
                Assert.Equal(3, next.Count);
                Assert.False(last.Overlaps(next));
                last = next;
            }
        }
    }

    [Fact]
    public void A_bot_can_choose_each_one_with_the_same_hands_at_every_weight()
    {
        int struck = 0;
        for (ulong seed = 1; seed <= 20; seed++)
            foreach (float weight in new[] { 0f, 0.5f, 1f })
                for (int side = 0; side < 3; side++)
                {
                    var who = VesselAt(weight);
                    Dive dive = new(seed, 1200f, who);
                    while (!dive.Done && dive.Time < 125f) dive.Step(Diver.Decide(dive, side));
                    Assert.True(dive.Done);
                    Assert.Equal(0, dive.StepsHeld);
                    Assert.Equal(side, dive.Near);
                    Assert.Equal(dive.Below(side), dive.At);
                    Assert.Equal(who.Carried, dive.Carried + dive.Lost);
                    Assert.InRange(dive.Time, weight == 1f ? 20f : weight == 0.5f ? 40f : 100f, weight == 1f ? 30f : weight == 0.5f ? 52f : 104f);
                    struck += dive.Blows;
                }
        Assert.InRange(struck, 0, 15);
    }

    [Fact]
    public void A_stone_can_throw_one_off_course_and_knock_out_real_weight()
    {
        var who = VesselAt(0.75f);
        int blows = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            Dive dive = new(seed, 1200f, who);
            while (!dive.Done)
            {
                dive.Step(default);
                if (dive.Since != 0f) continue;
                Assert.True(dive.Lost > 0 && dive.Broken >= 0);
                Assert.Equal(who.Carried, dive.Carried + dive.Lost);
                Assert.True(dive.Speed < 40f);
                blows++;
            }
        }
        Assert.InRange(blows, 1, 30);
    }

    [Fact]
    public void Without_a_hand_it_comes_down_even_after_a_long_wait()
    {
        Dive dive = new(2, 1200f, VesselAt(1));
        for (int i = 0; i < 7200; i++) dive.Step(default, false, false);
        Assert.False(dive.Caught);
        int held = dive.StepsHeld;
        Assert.True(held > 0);
        for (int i = 0; i < 7200; i++) dive.Step(default, true, false);
        Assert.True(dive.Caught);
        Assert.True(dive.StepsHeld > held);
        Assert.False(dive.Done);
        for (int i = 0; i < 6000; i++) dive.Step(default);
        Assert.True(dive.Done);
    }

    [Fact]
    public void Below_the_catch_one_can_swing_but_the_land_is_chosen()
    {
        Dive left = new(5, 1200f, VesselAt(1)), right = new(5, 1200f, VesselAt(1));
        while (!left.Caught)
        {
            Wish wish = Diver.Decide(left, 1);
            left.Step(wish);
            right.Step(wish);
        }
        Assert.Equal(1, left.Near);
        float apart = 0f;
        while (!left.Done)
        {
            left.Step(new(-Vector2.UnitX));
            right.Step(new(Vector2.UnitX));
            apart = Math.Max(apart, right.At.X - left.At.X);
            Assert.Equal(1, left.Near);
            Assert.Equal(1, right.Near);
        }
        Assert.True(apart > 25f);
        Assert.Equal(left.Below(1), right.At);
        Assert.Equal(right.At, left.At);
    }

    [Fact]
    public void The_arms_open_when_light_and_keep_their_length_through_a_blow()
    {
        DivePose pose = new();
        float Span(float weight, float time, float struck)
        {
            pose.Place(Vector3.Zero, Vector3.UnitZ, time, weight, new(0.7f, 0.5f), new(-8f, 3f), 0f, 0f, 0f, Vector2.UnitX, struck);
            var p = pose.Pose;
            Assert.Equal(Build.Default.Arm, Vector3.Distance(p[Joint.ShoulderR], p[Joint.ElbowR]), 5);
            Assert.Equal(Build.Default.Forearm, Vector3.Distance(p[Joint.WristL], p[Joint.ElbowL]), 5);
            Assert.True(float.IsFinite(pose.Bob.LengthSquared()));
            Assert.All(pose.Cord.At, point => Assert.True(float.IsFinite(point.LengthSquared())));
            return Vector3.Distance(p[Joint.FingersL], p[Joint.FingersR]);
        }
        for (int i = 0; i < 24; i++)
        {
            float struck = i / 23f;
            Assert.True(Span(0f, i, struck) > Span(1f, i, struck) + 0.4f);
        }
    }

    [Fact]
    public void Hang_can_make_four_minutes_of_the_same_air_as_a_twenty_second_fall()
    {
        Dive light = new(1, 1200f, VesselAt(0)), heavy = new(1, 1200f, VesselAt(1));
        while (!light.Done && light.Time < 255f) light.Step(Diver.Decide(light, 1) with { Held = Deeds.Jump });
        while (!heavy.Done && heavy.Time < 25f) heavy.Step(Diver.Decide(heavy, 1));
        Assert.True(light.Done && heavy.Done);
        Assert.InRange(light.Time, 239f, 241f);
        Assert.InRange(heavy.Time, 20f, 20.1f);
    }

    [Fact]
    public void One_can_pay_out_the_line_and_take_it_back_before_drawing_from_the_air()
    {
        var who = VesselAt(0.5f);
        Dive dive = new(7, 1200f, who);
        for (int i = 0; i < 120; i++) dive.Step(new(default, Pour: 1f));
        Assert.InRange(dive.Speed, 5f, 17f);
        Assert.Equal(who.Carried, dive.Carried + dive.Thread);
        for (int i = 0; i < 60; i++) dive.Step(new(default, Draw: 1f));
        Assert.Equal(who.Capacity, dive.Rain);
        Assert.Equal(who.Carried, dive.Carried + dive.Thread);
        for (int i = 0; i < 1400; i++) dive.Step(new(default, Draw: 1f));
        Assert.InRange(dive.Weight, 0.95f, 1f);
        Assert.Equal(0L, dive.Thread);
        Assert.Equal(who.Carried + who.Capacity, dive.Rain + dive.Carried + dive.Lost);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void The_thread_follows_into_a_real_land_and_survives_saving(int side)
    {
        var voyage = new Voyage(7);
        var (seed, form) = voyage.Below(0, side);
        Shard shard = LandMaker.Make(seed, form);
        byte[] before = LandFile.Write(shard.Land);
        ulong Run(Land land)
        {
            var who = new Exchange(land);
            who.Carry(0.65f);
            Dive dive = new(Voyage.Air(voyage[0].Seed), voyage.Distance(0), who);
            while (!dive.Done)
            {
                var wish = Diver.Decide(dive, side);
                dive.Step(dive.Time < 1.5f ? wish with { Pour = 1f } : dive.Time < 2f ? wish with { Draw = 1f } : wish);
            }
            Assert.Equal(side, dive.Near);
            Vector2 at = shard.Start;
            long sent = dive.Thread, total = who.Carried;
            long flew = land.Flights.Units;
            dive.Arrive(who, land, new(at.X, land.GroundAt(at.X, at.Y) + Voyage.High, at.Y), new(MathF.Sin(shard.Facing), MathF.Cos(shard.Facing)));
            Assert.True(sent > 0);
            Assert.Equal(total, who.Carried + sent + dive.Lost);
            Assert.Equal(flew + sent, land.Flights.Units);
            var loaded = LandFile.Read(LandFile.Write(land));
            Assert.Equal(land.Fingerprint(), loaded.Fingerprint());
            for (int n = 0; n < 120; n++) loaded.Step();
            Assert.Equal(0L, loaded.Unaccounted);
            return loaded.Fingerprint();
        }
        Assert.Equal(Run(shard.Land), Run(LandFile.Read(before)));
    }
}
