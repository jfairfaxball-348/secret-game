using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;

namespace SecretGame.Tests;

/// <summary>Light, shadow and broken edges: what the land looks like, as far as it is worked out here and not in a shader.</summary>
public class LookTests
{
    /// <summary>A wall across the land. The sun stands over the far end of the columns, at a slant.</summary>
    [Theory]
    [InlineData(0f, 0.6f)]
    [InlineData(0.5f, 0.6f)]
    [InlineData(-1.2f, 0.9f)]
    public void A_wall_throws_a_shadow_as_long_as_the_sun_is_low(float aside, float rise)
    {
        const float wall = 6f;
        Land land = Grounds.Of(128, (x, y) => y > 0f && y < 1f ? 10f + wall : 10f);
        FlowGrid g = land.Grid;
        float level = MathF.Sqrt(1f + aside * aside);
        var shade = new Shade(g, aside / level, 1f / level, rise);
        shade.Update();
        // Measured from the last row of the wall, along the way the light goes, which is longer than along the columns.
        for (int rows = 2; rows < 30; rows++)
        {
            int i = g.At(g.Width / 2, g.Height / 2 - rows);
            float away = rows * g.Settings.CellSize * level, top = shade.Height[i], expected = 10f + wall - away * rise;
            Assert.True(MathF.Abs(top - MathF.Max(expected, 10f - g.Settings.CellSize * level * rise)) < 0.01f, $"{away:F1} m behind the wall the shadow stands at {top:F2} instead of {expected:F2}");
            if (expected > 10f) Assert.Equal(away, shade.Far[i], 2);
        }
        // On the side of the sun all is lit.
        for (float before = 2f; before < 20f; before += 1.3f) Assert.True(shade.Height[Grounds.CellAt(land, 0f, before)] < 10f + 1e-3f);
    }

    [Fact]
    public void Shadow_refuses_a_sun_it_cannot_sweep_away_from()
    {
        Land land = Grounds.Of(32, (_, _) => 5f);
        Assert.Throws<ArgumentException>(() => new Shade(land.Grid, 1f, 0.3f, 1f));
    }

    [Fact]
    public void Fluid_lights_what_is_near_it_and_nothing_far_away()
    {
        Land land = Grounds.Of(128, (_, _) => 10f);
        FlowGrid g = land.Grid;
        var around = new Surroundings(g);
        land.Pour(0f, 0f, 3f, land.PerStep(600));
        g.Step(wear: false);
        for (int i = 0; i < 40; i++) around.Follow(0.25f);
        var map = new float[around.Width * around.Height * 4];
        around.Write(map);
        float At(float x, float y, int what) => map[((int)(land.CellY(y) / Surroundings.Coarse) * around.Width + (int)(land.CellX(x) / Surroundings.Coarse)) * 4 + what];
        Assert.True(At(0f, 0f, 0) > At(5f, 0f, 0) && At(5f, 0f, 0) > At(9f, 0f, 0), "light has to fall off");
        Assert.True(At(0f, 0f, 0) > 0.2f);
        Assert.Equal(0f, At(20f, 20f, 0));
        Assert.Equal(10f, At(20f, 20f, 2), 2);
        Assert.Equal(10f, At(20f, 20f, 3), 2);
    }

    [Fact]
    public void A_broken_edge_is_closed_and_joins_the_ground()
    {
        const int along = 48;
        const float wide = 60f;
        var stone = new BrokenStone(wide, along, 3);
        var again = new BrokenStone(wide, along, 3);
        Assert.Equal(again.Corners, stone.Corners);
        int rows = stone.Corners.Length / (4 * along + 1);
        for (int c = 0; c <= 4 * along; c++)
        {
            int top = c * rows, middle = top + rows - 1;
            Assert.Equal(1f, stone.Follows[top].X);
            Assert.Equal(0f, stone.Corners[top].Y);
            Assert.True(MathF.Abs(MathF.Max(MathF.Abs(stone.Corners[top].X), MathF.Abs(stone.Corners[top].Z)) - wide / 2) < 1e-3f, "the top edge has to lie on the rim");
            Assert.True(new Vector2(stone.Corners[middle].X, stone.Corners[middle].Z).Length() < 0.01f, "the underside has to close in the middle");
            for (int r = 1; r < rows; r++) Assert.InRange(stone.Follows[top + r].X, 0f, stone.Follows[top + r - 1].X);
        }
        // All around and back to the beginning without a gap.
        for (int r = 0; r < rows; r++) Assert.True(Vector3.Distance(stone.Corners[r], stone.Corners[4 * along * rows + r]) < 1e-3f);
        foreach (Vector3 v in stone.Corners) Assert.True(float.IsFinite(v.X + v.Y + v.Z) && MathF.Abs(v.Y) < 90f);
        foreach (int i in stone.Triangles) Assert.InRange(i, 0, stone.Corners.Length - 1);
    }

    [Fact]
    public void A_broken_side_has_no_slits()
    {
        // As fine as it is drawn. Seen from above, two corners next to each other must never lie more than three times as far apart as
        // on the rim. Their heights may differ more: the lower edge goes up and down steeply.
        const int along = 510;
        const float wide = 100f;
        for (uint seed = 1; seed <= 4; seed++)
        {
            var stone = new BrokenStone(wide, along, seed);
            int rows = stone.Corners.Length / (4 * along + 1);
            var (most, where) = (0f, "");
            for (int c = 0; c < 4 * along; c++)
                for (int r = 0; r <= 10; r++)
                {
                    Vector3 way = stone.Corners[c * rows + r] - stone.Corners[(c + 1) * rows + r];
                    float step = new Vector2(way.X, way.Z).Length();
                    if (step > most) (most, where) = (step, $"{step:F2} m at column {c % along} of side {c / along}, row {r}");
                }
            Assert.True(most < 3f * wide / along, $"a step of {where} with seed {seed}");
            // And everything faces outwards, or it would be lit from the wrong side.
            Vector3[] outwards = [-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitX];
            for (int c = 0; c <= 4 * along; c++)
                for (int r = 0; r < rows; r++)
                {
                    Vector3 facing = stone.Facing[c * rows + r], own = outwards[c / along % 4], both = own;
                    Assert.InRange(facing.Length(), 0.999f, 1.001f);
                    // Around a corner the other side counts as well.
                    if (c % along < along / 10) both += outwards[(c / along + 3) % 4];
                    if (c % along > along - along / 10) both += outwards[(c / along + 1) % 4];
                    // Right below the lower edge the underside may go straight down.
                    float towards = r <= 10 ? MathF.Max(Vector3.Dot(facing, own), Vector3.Dot(facing, both)) : 0.2f - facing.Y;
                    Assert.True(towards > 0f, $"column {c % along} of side {c / along}, row {r} with seed {seed} faces the wrong way, {facing}");
                }
        }
    }

    [Fact]
    public void Only_the_piece_of_rim_that_fluid_went_over_is_drawn_falling_and_not_for_ever()
    {
        Land land = Grounds.Of(128, (x, _) => 20f - 0.2f * x);
        FlowGrid g = land.Grid;
        var overflow = new Overflow(g);
        for (int i = 0; i < 400; i++)
        {
            // Close to the middle of the right side.
            land.Pour(land.Wide / 2 - 3f, 0f, 1.5f, land.PerStep(12));
            g.Step(wear: false);
            overflow.Record();
        }
        int falling = Enumerable.Range(0, overflow.Pieces).Count(overflow.Falling), right = g.Width / Overflow.PieceCells;
        Assert.InRange(falling, 1, 3);
        for (int p = 0; p < overflow.Pieces; p++) if (overflow.Falling(p)) Assert.InRange(p, right, 2 * right - 1);
        // Once the land is dry, the last of it goes down and is gone.
        for (int i = 0; i < 2 * Overflow.Rows; i++)
        {
            for (float y = -20f; y <= 20f; y += 4f) land.Draw(land.Wide / 2 - 3f, y, 5f, land.PerStep(300));
            g.Step(wear: false);
            overflow.Record();
        }
        Assert.False(overflow.Any);
    }
}
