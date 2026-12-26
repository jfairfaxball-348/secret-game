using SecretGame.Core.Flow;

namespace SecretGame.Tests;

public class DentTests
{
    [Fact]
    public void It_is_deepest_in_the_middle_and_heaped_up_all_round()
    {
        Land land = Grounds.Of(64, (x, y) => 20f);
        long before = land.Grid.GroundUnits();
        long moved = land.Dent(0f, 0f, 2f, 1f);
        Assert.True(moved > 0);
        Assert.Equal(before, land.Grid.GroundUnits());
        float middle = land.GroundAt(0f, 0f), half = land.GroundAt(1f, 0f), wall = land.GroundAt(2.4f, 0f), far = land.GroundAt(4f, 0f);
        Assert.True(middle < half && half < 20f && wall > 20.05f && far == 20f, $"{middle}, {half}, {wall}, {far}");
        // What was heaped up lies loose, and only that.
        Assert.True(land.Grid.LooseUnits() > 0 && land.Grid.LooseUnits() <= moved);
    }

    [Fact]
    public void Loose_ground_gives_way_more_than_rock()
    {
        float Deep(float loose)
        {
            Land land = Grounds.Of(64, (x, y) => 20f);
            Array.Fill(land.Grid.Layers.Tough, 2f);
            land.Grid.SetGround((x, y) => 20f);
            foreach (int c in Grounds.CellsOf(land.Grid)) land.Grid.Loose[c] = loose;
            land.Dent(0f, 0f, 1.5f, 1f);
            return 20f - land.GroundAt(0f, 0f);
        }
        float rock = Deep(0f), sand = Deep(3f);
        Assert.InRange(sand, 0.85f, 1.01f);
        Assert.True(rock < 0.8f * sand, $"{rock} m in rock, {sand} m in sand");
    }

    [Fact]
    public void The_side_of_the_land_stays_whole()
    {
        Land land = Grounds.Of(64, (x, y) => 20f);
        long before = land.Grid.GroundUnits();
        land.Dent(12.4f, 0f, 2.5f, 3f);
        land.Dent(40f, 0f, 2.5f, 3f);
        Assert.Equal(before, land.Grid.GroundUnits());
        for (int y = 0; y < 64; y++) Assert.Equal(20f, land.Grid.Ground[land.Grid.At(63, y)]);
    }

    [Fact]
    public void What_is_thrown_into_fluid_is_stirred_up_and_settles_again()
    {
        Land land = Grounds.Of(64, (x, y) => 20f, new FlowSettings { Rim = Rim.Wall });
        FlowGrid g = land.Grid;
        foreach (int c in Grounds.CellsOf(g)) g.Depth[c] = 1.5f;
        long before = g.GroundUnits();
        long moved = land.Dent(0f, 0f, 2f, 1f);
        Assert.Equal(before, g.GroundUnits() + g.SiltUnits());
        Assert.True(g.SiltUnits() > 0.8 * moved, $"{g.SiltUnits()} of {moved}");
        Assert.True(land.GroundAt(2.4f, 0f) < 20.02f);
        for (int i = 0; i < 900; i++) land.Step();
        Assert.Equal(before, g.GroundUnits() + g.SiltUnits());
        Assert.True(g.SiltUnits() < 0.1 * moved, $"{g.SiltUnits()} of {moved} after half a minute");
    }

    [Fact]
    public void Fluid_goes_round_whatever_stands_in_it_and_comes_back()
    {
        Land land = Grounds.Of(64, (x, y) => 10f, new FlowSettings { Rim = Rim.Wall });
        land.Pour(0f, 0f, 12f, land.Grid.UnitsOf(600f));
        for (int i = 0; i < 900; i++) land.Step();
        float before = land.DepthAt(0f, 0f);
        for (int i = 0; i < 90; i++) { land.Stand(0f, 0f, 1.5f, 14f); land.Step(); }
        Assert.True(land.DepthAt(0f, 0f) < 0.2f * before, $"{land.DepthAt(0f, 0f)} m of {before}");
        for (int i = 0; i < 300; i++) land.Step();
        Assert.InRange(land.DepthAt(0f, 0f), 0.9f * before, 1.1f * before);
    }
}
