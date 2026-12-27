using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;
using SecretGame.Core.Util;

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

    /// <summary>The ends of some lands: how far inside the edge a place is, and the edge.</summary>
    private static (Func<float, float, float> Inside, Verge[] Verges) End(string shape, uint seed)
    {
        const float cell = 100f / 256f;
        if (shape == "square")
        {
            Land land = Grounds.Of(256, (_, _) => 10f);
            return (land.Inside, land.Grid.Verges);
        }
        var brink = new Brink(256, 256, cell, (x, z) =>
        {
            float rough = 1.6f * Noise.Fractal(x * 0.1f, z * 0.1f, seed, 3), away = MathF.Sqrt(x * x + z * z);
            return shape switch
            {
                "round" => 38f - away + 3f * rough,
                "ring" => MathF.Min(41f - away, away - 15f) + rough,
                // A back with five long arms.
                _ => MathF.Max(9f - MathF.Abs(z + 30f), MathF.Min(3.4f - MathF.Abs(MathF.IEEERemainder(x, 17f)), 42f - MathF.Abs(z))) - MathF.Max(MathF.Abs(x) - 40f, 0f) * 2f + 0.5f * rough,
            };
        });
        return (brink.Smooth, brink.Verges);
    }

    [Theory]
    [InlineData("square")]
    [InlineData("round")]
    [InlineData("ring")]
    [InlineData("comb")]
    public void A_broken_edge_is_closed_and_joins_the_ground(string shape)
    {
        var (inside, verges) = End(shape, 3);
        var stone = new BrokenStone(inside, verges, 3);
        // Many threads make the same of it as one alone.
        Assert.Equal(new BrokenStone(inside, verges, 3, alone: true).Picture, stone.Picture);
        const int rows = BrokenStone.Rows;
        Vector4 At(int c, int r, int block = 0) => stone.Picture[(block * rows + r) * stone.Columns + c];
        int left = 0;
        for (int c = 0; c < stone.Columns; c++)
        {
            int k = stone.Places[c];
            if (k < 0)
            {
                left++;
                for (int r = 0; r < rows; r++) Assert.True(float.IsNaN(At(c, r).X));
                continue;
            }
            Vector4 hidden = At(c, 0), top = At(c, 1);
            Assert.True(hidden.W == 1f && top.W == 1f && top.Y < 0f && hidden.Y < top.Y - 0.05f, "the top has to go in under the ground, deep enough not to come through where that is uneven");
            Assert.True(Vector2.Distance(new Vector2(top.X, top.Z), verges[k].At) < 1e-3f, "the top edge has to lie on the edge of the land");
            Assert.True(inside(hidden.X, hidden.Z) > 0.1f || shape == "square", "the hidden row has to lie under the land");
            for (int r = 0; r < rows; r++)
            {
                Vector4 here = At(c, r), faces = At(c, r, 1);
                Assert.True(float.IsFinite(here.X + here.Y + here.Z) && here.Y > -90f && here.Y < 0f);
                if (r > 0) Assert.InRange(here.W, 0f, At(c, r - 1).W);
                Assert.InRange(new Vector3(faces.X, faces.Y, faces.Z).Length(), 0.999f, 1.001f);
                // Everything faces outwards or down, or it would be lit from the wrong side.
                float towards = r < BrokenStone.SideRows ? Vector2.Dot(new Vector2(faces.X, faces.Z), verges[k].Out) : 0.11f - faces.Y;
                Assert.True(towards >= -1e-4f, $"place {k}, row {r} faces the wrong way, {faces}");
            }
            // All around and back to the beginning without a gap.
            if (k == verges[k].First + verges[k].Count - 1) Assert.Equal(verges[k].First, stone.Places[c + 1]);
        }
        Assert.True(left >= BrokenStone.MostLines);
        var (corners, triangles) = BrokenStone.Sheet(stone.Columns);
        Assert.Equal(stone.Columns * rows, corners.Length);
        foreach (int i in triangles) Assert.InRange(i, 0, corners.Length - 1);
    }

    /// <summary>Whoever looks up from below must never see through it: over every place under the land there is some of the underside, or of a side that has drawn back.</summary>
    [Theory]
    [InlineData("square")]
    [InlineData("round")]
    [InlineData("ring")]
    [InlineData("comb")]
    public void A_broken_land_has_no_holes_below(string shape)
    {
        var (inside, verges) = End(shape, 8);
        var stone = new BrokenStone(inside, verges, 8);
        var (corners, triangles) = BrokenStone.Sheet(stone.Columns);
        Vector2 Of(int i) => stone.Picture[(int)corners[i].Y * stone.Columns + (int)corners[i].X] is var p ? new Vector2(p.X, p.Z) : default;
        // By squares of two metres, so that not every place has to be held against every triangle.
        const int wide = 60;
        var near = new List<(Vector2 A, Vector2 B, Vector2 C)>[wide * wide];
        for (int i = 0; i < near.Length; i++) near[i] = [];
        static int Cell(float x) => Math.Clamp((int)((x + 60f) / 2f), 0, wide - 1);
        for (int t = 0; t < triangles.Length; t += 3)
        {
            var (a, b, c) = (Of(triangles[t]), Of(triangles[t + 1]), Of(triangles[t + 2]));
            if (float.IsNaN(a.X + b.X + c.X)) continue;
            Vector2 low = Vector2.Min(a, Vector2.Min(b, c)), high = Vector2.Max(a, Vector2.Max(b, c));
            for (int y = Cell(low.Y); y <= Cell(high.Y); y++) for (int x = Cell(low.X); x <= Cell(high.X); x++) near[y * wide + x].Add((a, b, c));
        }
        var rng = new Rng(5);
        int missed = 0, tried = 0;
        while (tried < 6000)
        {
            var at = new Vector2(rng.Range(-50f, 50f), rng.Range(-50f, 50f));
            if (inside(at.X, at.Y) < 0.05f) continue;
            tried++;
            static float Turn(Vector2 a, Vector2 b, Vector2 at) => (b.X - a.X) * (at.Y - a.Y) - (b.Y - a.Y) * (at.X - a.X);
            const float slack = 1e-4f;
            if (!near[Cell(at.Y) * wide + Cell(at.X)].Any(t =>
            {
                float u = Turn(t.A, t.B, at), v = Turn(t.B, t.C, at), w = Turn(t.C, t.A, at);
                return u >= -slack && v >= -slack && w >= -slack || u <= slack && v <= slack && w <= slack;
            })) missed++;
        }
        Assert.True(missed == 0, $"{missed} of {tried} places can be seen through");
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
