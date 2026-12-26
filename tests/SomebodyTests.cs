using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public class SomebodyTests
{
    private static Land Level(float height = 10f, int size = 96) => Grounds.Of(size, (x, y) => height, new FlowSettings { Rim = Rim.Wall });

    [Fact]
    public void Whatever_somebody_does_nothing_is_lost()
    {
        Land land = TestLand.HillAndHollow(96, 3);
        for (int k = 0; k < 5; k++) land.Sinkers.Add(3f * k - 6f, 4f * (k % 3) - 4f, 1f + 0.2f * k, 1.6f + 0.2f * k, 8f + 6f * k, 0.2f * k);
        var play = new Playing(land, 0f, 0f);
        long all = play.Everything;
        Rng rng = Rng.For(9, "whims");
        Wish wish = default;
        for (int i = 0; i < 2400; i++)
        {
            if (i % 12 == 0)
            {
                float turn = rng.Range(0f, MathF.Tau);
                Deeds deeds = (rng.Chance(0.3f) ? Deeds.Jump : 0) | (rng.Chance(0.2f) ? Deeds.Slip : 0) | (rng.Chance(0.25f) ? Deeds.Heavy : 0);
                wish = new Wish(new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * rng.Range(0f, 1.3f), deeds, deeds, rng.Chance(0.4f) ? rng.NextFloat() : 0f, rng.Chance(0.5f) ? rng.NextFloat() : 0f);
            }
            play.Step(wish);
            wish = wish.Again;
            Assert.Equal(all, play.Everything);
            Assert.Equal(0, land.Unaccounted);
            Assert.True(float.IsFinite(play.Who.Body.At.Length() + play.Who.Body.Speed.Length()));
        }
    }

    /// <summary>How deep a hole a slam from a height of about 6 m leaves.</summary>
    private static float Slams(float weight)
    {
        var play = new Playing(Level(), 0f, 0f, 6f, weight);
        long ground = play.Land.Grid.GroundUnits();
        play.For(0.1f);
        play.Step(new Wish(default, Deeds.Heavy, Deeds.Heavy));
        play.For(1.5f);
        Assert.Equal(ground, play.Land.Grid.GroundUnits());
        Assert.InRange(play.Who.Body.At.Y, play.Land.GroundAt(0f, 0f) - 0.3f, play.Land.GroundAt(0f, 0f) + 0.3f);
        return 10f - play.Land.GroundAt(0f, 0f);
    }

    [Fact]
    public void A_slam_leaves_a_crater_and_the_heavier_the_deeper()
    {
        float light = Slams(0f), middle = Slams(0.5f), heavy = Slams(1f);
        Assert.True(light > 0.03f && middle > 2f * light && heavy > 1.4f * middle, $"{light}, {middle}, {heavy}");
        Assert.InRange(heavy, 1.2f, 2.6f);
    }

    [Fact]
    public void Heavy_steps_stay_in_the_ground_and_light_ones_do_not()
    {
        long Moved(float weight)
        {
            var play = new Playing(Level(), 0f, -12f, 0.01f, weight);
            play.For(3f, new Wish(Vector2.UnitY));
            return play.Land.Grid.LooseUnits();
        }
        Assert.Equal(0, Moved(0.3f));
        Assert.True(Moved(1f) > 0);
    }

    [Fact]
    public void An_empty_sinker_carries_whoever_is_empty_and_sinks_under_whoever_is_not()
    {
        float High(float weight)
        {
            Land land = Level();
            land.Sinkers.Add(0f, 0f, 1.6f, 2.2f, 24f, 0f);
            var play = new Playing(land, 0f, 0f, 0f, weight);
            play.Who.Begin(land.Sinkers.All[0].At + new Vector3(0f, 2.21f, 0f));
            play.For(12f);
            Assert.Equal(0, play.Who.Rides);
            Assert.InRange(play.Who.Body.At.Y - land.Sinkers.All[0].Top, -0.05f, 0.05f);
            return land.Sinkers.All[0].At.Y - 10f;
        }
        float empty = High(0f), some = High(0.07f), half = High(0.5f);
        Assert.True(empty > 0.9f * Sinkers.High && some < 0.7f * Sinkers.High && some > 0.3f * Sinkers.High && half < 0.05f, $"{empty}, {some}, {half}");
    }

    [Fact]
    public void Whoever_stands_on_something_goes_where_it_goes()
    {
        Land land = Level();
        land.Sinkers.Add(-6f, 0f, 1.6f, 2.2f, 24f, 0.05f);
        var play = new Playing(land, 0f, 0f, 0f, 0f);
        play.Who.Begin(land.Sinkers.All[0].At + new Vector3(0.4f, 2.21f, 0.2f));
        for (int i = 0; i < 90; i++) { land.Sinkers.Push(0, new Vector3(0.05f, 0f, 0f)); play.Step(default); }
        Vector3 off = play.Who.Body.At - land.Sinkers.All[0].At;
        Assert.True(land.Sinkers.All[0].At.X > -2f, $"{land.Sinkers.All[0].At}");
        Assert.InRange(off.X, 0.1f, 0.7f);
        Assert.InRange(off.Z, 0f, 0.4f);
        // And it keeps that speed when it jumps off.
        float fast = land.Sinkers.All[0].Speed.X;
        play.Step(new Wish(default, Deeds.Jump, Deeds.Jump));
        play.For(0.2f);
        Assert.False(play.Who.Body.OnGround);
        Assert.InRange(play.Who.Body.Speed.X, 0.7f * fast, 1.2f * fast);
    }

    [Fact]
    public void A_pour_goes_into_the_sinker_in_front_even_if_that_is_not_quite_in_front()
    {
        Land land = Level();
        Sinker s = land.Sinkers.Add(2.2f, 7f, 1.6f, 2.2f, 32f, 0.3f);
        var play = new Playing(land, 0f, 0f, 0.01f, 0.6f);
        play.For(1.5f, new Wish(default, Pour: 1f));
        play.For(1.5f);
        long carried = play.Exchange.Carried;
        Assert.True(s.Full > 0.6f, $"{s.Full}");
        Assert.True(land.PouredUnits < land.Grid.UnitsOf(1.5f), $"{land.Grid.CubicMetresOf(land.PouredUnits)} m³ beside it");
        // And back out of it.
        play.For(1f, new Wish(default, Draw: 1f));
        Assert.True(play.Exchange.Carried > carried + land.Grid.UnitsOf(6f) && s.Full < 0.4f, $"{s.Full}");
    }

    [Fact]
    public void Pouring_uphill_does_not_run_back_if_the_crest_is_near()
    {
        // A ridge across the way, 2.5 m high, and level ground beyond.
        Land land = Grounds.Of(96, (x, y) => 10f + MathF.Max(0f, 2.5f - MathF.Abs(y - 6f)), new FlowSettings { Rim = Rim.Wall });
        var play = new Playing(land, 0f, 0f, 0.01f, 0.5f);
        play.For(1.2f, new Wish(default, Pour: 0.6f));
        play.For(1.5f);
        double before = 0, beyond = 0;
        foreach (int c in Grounds.CellsOf(land.Grid)) if (c / land.Grid.Stride > land.Grid.At(0, (int)land.CellY(6f)) / land.Grid.Stride) beyond += land.Grid.Depth[c]; else before += land.Grid.Depth[c];
        Assert.True(beyond > 10 * before, $"{beyond} beyond, {before} before");
    }

    [Fact]
    public void Whoever_lets_go_of_weight_in_the_air_goes_higher_and_whoever_takes_some_on_comes_down()
    {
        (float High, float Seconds) Jumps(float weight, float pour, float draw)
        {
            Land land = Level();
            foreach (int c in Grounds.CellsOf(land.Grid)) land.Grid.Depth[c] = 0.5f;
            var play = new Playing(land, 0f, 0f, 0.51f, weight);
            play.For(0.6f);
            float from = play.Who.Body.At.Y, high = 0f, seconds = 0f;
            play.Step(new Wish(default, Deeds.Jump, Deeds.Jump));
            for (int i = 0; i < 300 && (i < 6 || !play.Who.Body.OnGround); i++, seconds += 1f / 30f)
            {
                play.Step(new Wish(default, Deeds.Jump, Pour: pour, Draw: draw));
                high = MathF.Max(high, play.Who.Body.At.Y - from);
            }
            return (high, seconds);
        }
        var (high, seconds) = Jumps(0.25f, 0f, 0f);
        var pours = Jumps(0.25f, 1f, 0f);
        var draws = Jumps(0.25f, 0f, 1f);
        Assert.True(pours.High > 1.3f * high && pours.Seconds > 1.5f * seconds, $"{pours} pouring, {(high, seconds)} without");
        Assert.True(draws.Seconds < 0.8f * seconds, $"{draws} drawing, {(high, seconds)} without");
        // Not for ever: both at once is as good as nothing.
        var both = Jumps(0.25f, 1f, 1f);
        Assert.True(both.High < 1.25f * high && both.Seconds < 1.5f * seconds, $"{both} with both, {(high, seconds)} without");
    }

    [Fact]
    public void What_runs_out_of_a_sinker_into_somebody_draws_the_two_together()
    {
        (float Mine, float Its) Draws(bool jumps, float weight, float full)
        {
            Land land = Level();
            Sinker s = land.Sinkers.Add(0f, 6f, 1.6f, 2.2f, 24f, full);
            var play = new Playing(land, 0f, 0f, 0.01f, weight);
            if (jumps) play.Step(new Wish(default, Deeds.Jump, Deeds.Jump));
            play.For(1f, new Wish(default, jumps ? Deeds.Jump : Deeds.None, Draw: 0.5f));
            return (play.Who.Body.At.Z, 6f - s.At.Z);
        }
        var stands = Draws(false, 0.2f, 0.2f);
        Assert.True(stands.Mine < 0.1f && stands.Its > 0.6f, $"on the ground: {stands}");
        var leaps = Draws(true, 0f, 0.9f);
        Assert.True(leaps.Mine > 1f && leaps.Its < 0.1f, $"in the air, to one that stands: {leaps}");
    }

    [Fact]
    public void A_pour_digs_where_it_comes_down_but_hardly_into_rock()
    {
        float Digs(float loose)
        {
            Land land = Level();
            foreach (int c in Grounds.CellsOf(land.Grid)) land.Grid.Loose[c] = loose;
            var play = new Playing(land, 0f, 0f, 0.01f, 1f);
            long ground = land.Grid.GroundUnits() + land.Grid.SiltUnits();
            play.For(2.5f, new Wish(default, Pour: 1f));
            play.For(1f);
            Assert.Equal(ground, land.Grid.GroundUnits() + land.Grid.SiltUnits());
            float deepest = 0f;
            for (float x = -4f; x <= 4f; x += 0.4f) for (float z = 2f; z <= 14f; z += 0.4f) deepest = MathF.Max(deepest, 10f - land.GroundAt(x, z));
            return deepest;
        }
        float sand = Digs(3f), rock = Digs(0f);
        Assert.True(sand > 0.3f && rock < 0.3f * sand, $"{sand} in what is loose, {rock} in rock");
    }

    [Fact]
    public void Fluid_that_runs_takes_the_light_ones_along_first()
    {
        float Went(float weight)
        {
            var place = new Place((x, z) => 10f, (x, z) => 1f) { Flow = new Vector2(0f, 3f) };
            var body = new Body { Weight = weight };
            body.Drop(new Vector3(0f, 11.1f, 0f));
            for (int i = 0; i < 360; i++) body.Step(default, place);
            return body.At.Z;
        }
        float light = Went(0f), middle = Went(0.5f), heavy = Went(1f);
        Assert.InRange(light, 8f, 9.1f);
        Assert.True(middle > 3f && middle <= light + 0.01f && heavy < 0.05f, $"{light}, {middle}, {heavy}");
    }

    [Fact]
    public void Sinkers_are_in_the_way_and_give_way_to_whoever_is_heavy()
    {
        (float Went, float Moved) Runs(float weight, float full)
        {
            Land land = Level();
            Sinker s = land.Sinkers.Add(0f, 0f, 1.5f, 3.4f, 20f, full);
            var play = new Playing(land, 0f, -5f, 0.01f, weight);
            play.For(2.5f, new Wish(Vector2.UnitY));
            return (play.Who.Body.At.Z, s.At.Z);
        }
        var (went, moved) = Runs(0f, 1f);
        Assert.True(went < -1.2f && moved < 0.5f, $"light against full: {went}, {moved}");
        (went, moved) = Runs(1f, 0.3f);
        Assert.True(moved > 1.5f && went < moved, $"heavy against light: {went}, {moved}");
    }
}
