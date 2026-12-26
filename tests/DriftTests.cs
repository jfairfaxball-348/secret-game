using SecretGame.Core.Flow;

namespace SecretGame.Tests;

/// <summary>What is only there to be seen: patterns that travel, overflow remembered, droplets.</summary>
public class DriftTests
{
    /// <summary>Follows a speck on a stream by hand, and asks the drift where the fluid there has come from.</summary>
    [Theory]
    [InlineData(0f, 0.4f)]
    [InlineData(0.7f, 0.4f)]
    [InlineData(2.4f, 0.8f)]
    public void Patterns_travel_with_the_fluid(float towards, float slope)
    {
        float c = MathF.Cos(towards), s = MathF.Sin(towards);
        Land land = Grounds.Of(128, (x, y) => 40f - slope * (x * c + y * s));
        FlowGrid g = land.Grid;
        var drift = new Drift(g);
        void Step()
        {
            land.Pour(-14f * c, -14f * s, 2f, land.PerStep(6));
            g.Step(wear: false);
            drift.Step();
        }
        while (g.Steps < 6 * Drift.QuickPeriod) Step();
        float startX = -4f * c, startY = -4f * s, atX = startX, atY = startY;
        for (int i = 0; i < Drift.QuickPeriod / 2; i++)
        {
            Step();
            atX += LandPicture.Smooth(g, g.AlongX, land.CellX(atX), land.CellY(atY)) * g.Settings.StepSeconds;
            atY += LandPicture.Smooth(g, g.AlongY, land.CellX(atX), land.CellY(atY)) * g.Settings.StepSeconds;
        }
        float went = MathF.Sqrt((atX - startX) * (atX - startX) + (atY - startY) * (atY - startY));
        Assert.True(went > 2f, $"it only went {went:F1} m");
        var (backX, backY) = drift.Back(0, Grounds.CellAt(land, atX, atY));
        Assert.True(MathF.Abs(atX + backX - startX) < 0.12f * went + 0.3f && MathF.Abs(atY + backY - startY) < 0.12f * went + 0.3f,
            $"it went from ({startX:F2}, {startY:F2}) to ({atX:F2}, {atY:F2}), but is said to come from ({atX + backX:F2}, {atY + backY:F2})");
    }

    [Fact]
    public void One_layer_begins_anew_only_while_the_other_shows()
    {
        Land land = TestLand.HillAndHollow(48, 2);
        var drift = new Drift(land.Grid);
        for (int i = 0; i < 2 * Drift.SlowPeriod; i++)
        {
            land.Step();
            drift.Step();
            for (double blend = 0; blend < 1; blend += 0.25)
            {
                var (qa, qb, sa, sb) = Drift.Shares(land.Grid.Steps - 1 + blend);
                Assert.Equal(1f, qa * qa + qb * qb, 4);
                Assert.Equal(1f, sa * sa + sb * sb, 4);
                // The picture between two steps is a mixture of both, so it must not show a layer that jumps between them.
                if (land.Grid.Steps % Drift.QuickPeriod == 0) Assert.True(qa < 0.04f);
                if ((land.Grid.Steps + Drift.QuickPeriod / 2) % Drift.QuickPeriod == 0) Assert.True(qb < 0.04f);
                if (land.Grid.Steps % Drift.SlowPeriod == 0) Assert.True(sa < 0.04f);
            }
        }
    }

    [Fact]
    public void What_the_picture_is_told_about_the_flow_is_what_the_flow_does()
    {
        Land land = TestLand.HillAndHollow(64, 3);
        FlowGrid g = land.Grid;
        var drift = new Drift(g);
        for (int i = 0; i < 300; i++)
        {
            land.Pour(-17f, -18f, 3f, land.PerStep(40));
            land.Step();
            drift.Step();
        }
        var told = new ulong[g.Width * g.Height];
        drift.WriteChurn(told);
        float fastest = 0f;
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                int i = g.At(x, y);
                ulong t = told[y * g.Width + x];
                float Told(int what) => (ushort)(t >> (16 * what)) / 65535f;
                Assert.Equal(drift.Churn[i], Told(0), 0.001f);
                Assert.Equal(Math.Clamp(g.AlongX[i], -Drift.Quickest, Drift.Quickest), (Told(2) * 2f - 1f) * Drift.Quickest, 0.001f);
                Assert.Equal(Math.Clamp(g.AlongY[i], -Drift.Quickest, Drift.Quickest), (Told(3) * 2f - 1f) * Drift.Quickest, 0.001f);
                fastest = MathF.Max(fastest, MathF.Abs(g.AlongX[i]));
            }
        Assert.True(fastest > 2f);
    }

    /// <summary>Everything made for the eye may watch the land, and never touch it.</summary>
    [Fact]
    public void Watching_changes_nothing_and_gives_only_sound_numbers()
    {
        Land watched = TestLand.HillAndHollow(96, 4), alone = TestLand.HillAndHollow(96, 4);
        FlowGrid g = watched.Grid;
        var drift = new Drift(g);
        var overflow = new Overflow(g);
        var spray = new Spray(watched);
        var shade = new Shade(g, 0.6f, 0.8f, 0.65f);
        var around = new Surroundings(g);
        var near = new float[around.Width * around.Height * 4];
        for (int i = 0; i < 1500; i++)
        {
            if (i < 600)
            {
                watched.Pour(-17f, -18f, 3f, watched.PerStep(40));
                alone.Pour(-17f, -18f, 3f, alone.PerStep(40));
            }
            watched.Step();
            alone.Step();
            drift.Step();
            overflow.Record();
            spray.Step();
            shade.Update();
            around.Follow(0.25f);
            if (i % 50 != 0) continue;
            around.Write(near);
            foreach (float v in near) Assert.True(float.IsFinite(v));
            foreach (int c in Grounds.CellsOf(g))
            {
                Assert.InRange(drift.Churn[c], 0f, 1f);
                Assert.True(float.IsFinite(shade.Height[c]) && float.IsFinite(shade.Far[c]));
                Assert.InRange(drift.Damp[c], g.Depth[c] > 0.02f && i % 6 == 5 ? 1f : 0f, 1f);
                for (int layer = 0; layer < 4; layer++) Assert.True(float.IsFinite(drift.Back(layer, c).X) && float.IsFinite(drift.Back(layer, c).Y));
            }
            foreach (float v in overflow.Trail) Assert.True(float.IsFinite(v));
            foreach (float v in spray.Droplets) Assert.True(float.IsFinite(v));
        }
        Assert.Equal(alone.Fingerprint(), watched.Fingerprint());
        Assert.True(spray.Thrown > 10, $"only {spray.Thrown} droplets were thrown");
        Assert.True(overflow.Any && g.SpilledUnits > 0);
    }

    [Fact]
    public void What_fell_in_the_last_step_adds_up_to_all_that_fell()
    {
        Land land = TestLand.Hill(64, 6);
        FlowGrid g = land.Grid;
        long before = 0;
        for (int i = 0; i < 900; i++)
        {
            if (i % 3 == 0) land.Pour(39f, 10f, 6f, land.PerStep(90));
            land.Step();
            double now = 0;
            foreach (float metres in g.RimNow) now += metres * (double)FlowGrid.PerUnit;
            Assert.Equal(g.SpilledUnits - before, (long)now);
            before = g.SpilledUnits;
        }
        Assert.True(before > 0);
    }

    [Fact]
    public void Droplets_land_on_what_is_below_them()
    {
        Land land = Grounds.Of(64, (x, y) => x < 0f ? 14f : 6f);
        // Hard enough to stand as a wall.
        Array.Fill(land.Grid.Layers.Hardness, 40f);
        land.Grid.SetGround((x, y) => x < 32 ? 14f : 6f);
        var spray = new Spray(land);
        for (int i = 0; i < 400; i++)
        {
            land.Pour(-6f, 0f, 2f, land.PerStep(8));
            land.Step();
            spray.Step();
        }
        Assert.True(spray.Thrown > 100, $"only {spray.Thrown} droplets were thrown");
        int landed = 0;
        for (int k = 0; k < Math.Min(spray.Thrown, Spray.Most); k++)
        {
            ReadOnlySpan<float> d = spray.Droplets.AsSpan(k * Spray.Stride, Spray.Stride);
            float t = d[8], x = d[0] + d[4] * t, z = d[2] + d[6] * t, y = d[1] + d[5] * t - 0.5f * land.Grid.Settings.Gravity * t * t;
            Assert.InRange(d[7], 0.01f, 0.1f);
            if (t >= 3f) continue;
            landed++;
            // Between the lowest and the highest place near where it came down.
            FlowGrid g = land.Grid;
            int at = Grounds.CellAt(land, x, z);
            float lowest = float.MaxValue, highest = 0f;
            foreach (int near in (int[])[at, at - 1, at + 1, at - g.Stride, at + g.Stride])
            {
                lowest = MathF.Min(lowest, g.Ground[near]);
                highest = MathF.Max(highest, g.Ground[near] + g.Depth[near]);
            }
            Assert.True(y > lowest - 1f && y < highest + 1f, $"one landed at {x:F1}, {y:F1}, {z:F1}, where the ground lies between {lowest:F1} and {highest:F1}");
        }
        Assert.True(landed > spray.Thrown / 2);
    }
}
