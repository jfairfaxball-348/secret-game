using System.Runtime.InteropServices;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Tests;

public sealed class SeenLandTests
{
    private const int Size = 64;

    private static void Show(LandPicture picture, SeenLand seen)
    {
        picture.Write(MemoryMarshal.Cast<byte, float>(seen.Next.AsSpan()));
        seen.Turn();
    }

    private static Land Wet()
    {
        Land land = TestLand.HillAndHollow(Size, 1);
        for (int i = 0; i < 300; i++)
        {
            land.Pour(18f, 17f, 8f, land.PerStep(60));
            land.Step();
        }
        return land;
    }

    [Fact]
    public void The_ground_underfoot_is_the_ground_that_is_drawn()
    {
        Land land = Wet();
        var picture = new LandPicture(land.Grid);
        var seen = new SeenLand(land.Grid);
        Show(picture, seen);
        Show(picture, seen);
        Rng rng = Rng.For(1, "places");
        for (int k = 0; k < 500; k++)
        {
            float x = rng.Range(-0.49f, 0.49f) * land.Wide, z = rng.Range(-0.49f, 0.49f) * land.Deep;
            seen.Blend = rng.NextFloat();
            Assert.Equal(LandPicture.Smooth(land.Grid, land.Grid.Ground, land.CellX(x), land.CellY(z)), seen.GroundAt(x, z), 3);
        }
    }

    [Fact]
    public void Between_two_pictures_it_is_in_between()
    {
        Land land = Wet();
        var picture = new LandPicture(land.Grid);
        var seen = new SeenLand(land.Grid);
        Show(picture, seen);
        float x = 3.3f, z = -7.1f;
        for (int i = 0; i < land.Grid.Ground.Length; i++) land.Grid.Ground[i] += 2f;
        Show(picture, seen);
        seen.Blend = 0f;
        float before = seen.GroundAt(x, z);
        seen.Blend = 1f;
        Assert.Equal(before + 2f, seen.GroundAt(x, z), 3);
        seen.Blend = 0.25f;
        Assert.Equal(before + 0.5f, seen.GroundAt(x, z), 3);
    }

    [Fact]
    public void Depth_is_never_below_zero_and_is_there_where_fluid_stands()
    {
        Land land = Wet();
        var picture = new LandPicture(land.Grid);
        var seen = new SeenLand(land.Grid);
        Show(picture, seen);
        Show(picture, seen);
        int wet = 0;
        for (int y = 1; y < Size - 1; y++)
            for (int x = 1; x < Size - 1; x++)
            {
                float cell = land.Grid.Settings.CellSize, across = (x - Size * 0.5f + 0.5f) * cell, down = (y - Size * 0.5f + 0.5f) * cell;
                float depth = seen.DepthAt(across, down);
                Assert.True(depth >= 0f);
                if (land.Grid.Depth[land.Grid.At(x, y)] < 0.5f) continue;
                wet++;
                Assert.True(depth > 0.1f, $"{depth} m at {x}, {y}, where {land.Grid.Depth[land.Grid.At(x, y)]} m stand");
            }
        Assert.True(wet > 20);
    }

    [Fact]
    public void A_slope_rises_the_way_it_says()
    {
        var land = new Land(new FlowGrid(32, 32));
        float cell = land.Grid.Settings.CellSize;
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) land.Grid.Ground[land.Grid.At(x, y)] = (0.5f * x - 0.25f * y) * cell + 20f;
        var picture = new LandPicture(land.Grid);
        var seen = new SeenLand(land.Grid);
        Show(picture, seen);
        Show(picture, seen);
        var (alongX, alongZ) = seen.SlopeAt(0.13f, -0.2f);
        Assert.Equal(0.5f, alongX, 3);
        Assert.Equal(-0.25f, alongZ, 3);
        // There is land as far as the middle of the outermost cells, and none beyond.
        float half = 0.5f * (land.Wide - cell);
        Assert.True(seen.Has(half - 0.01f, 0f) && seen.Has(0f, 0.01f - half));
        Assert.False(seen.Has(half + 0.02f, 0f) || seen.Has(0f, -half - 0.02f));
        // Beyond the rim the ground goes on as high as the rim itself.
        Assert.Equal(seen.GroundAt(0.5f * land.Wide, 0f), seen.GroundAt(land.Wide, 0f), 3);
    }
}
