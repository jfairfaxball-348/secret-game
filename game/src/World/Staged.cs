using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;

namespace SecretGame.Game.World;

/// <summary>
/// A land with everything that follows it for the eye and does not change with every step. All of it is made without the engine's scene, on whichever thread has time for it, so that a
/// <see cref="LandView"/> only has to take it over.
/// </summary>
public sealed class Staged
{
    public Land Land { get; }
    public SeenLand Seen { get; }
    internal LandPicture Picture { get; }
    internal Drift Drift { get; }
    internal Surroundings Surroundings { get; }
    internal Shade Shade { get; }
    internal Overflow Overflow { get; }
    internal Spray Spray { get; }

    /// <summary>What it is made of, where it ends and how it broke off, as pictures of four numbers a dot, or two for the first.</summary>
    internal Image Layers { get; }
    internal Image Verges { get; }
    internal Image Stone { get; }

    /// <summary>For each tile in which it is drawn, whether there is any land in it.</summary>
    internal bool[] Solid { get; } = new bool[LandView.Tiles * LandView.Tiles];

    /// <summary>So many steps are enough for whatever falls from it to have got to where one sees it no more.</summary>
    public const int Falls = 160;

    /// <summary>
    /// What is there before any land is: a small, round piece of rock with one thing that hangs over it. Nobody ever sees it, for the haze before the eye is closed then. But it has one of everything,
    /// so the graphics driver gets to know all materials in the first picture, and that takes so long that the first land is made meanwhile.
    /// </summary>
    public static Staged Nowhere(Vector3 sun)
    {
        const int cells = 256;
        var settings = new FlowSettings { CellSize = 100f / cells };
        var grid = new FlowGrid(cells, cells, settings, new Brink(cells, cells, settings.CellSize, (x, z) => 8f - MathF.Sqrt(x * x + z * z)));
        grid.SetGround((_, _) => 10f);
        var land = new Land(grid);
        land.Sinkers.Add(3f, 0f, 1.6f, 2.2f, 24f, 0.2f);
        return new Staged(land, sun);
    }

    /// <param name="sun">Towards the sun.</param>
    /// <param name="before">How many steps it takes before anybody sees it, so that whatever falls from it already does.</param>
    /// <param name="alone">Whether it is made while something else is being played. Then all of it is done by this thread, and nobody else is held up.</param>
    public Staged(Land land, Vector3 sun, int before = 0, bool alone = false)
    {
        Land = land;
        FlowGrid g = land.Grid;
        Overflow = new Overflow(g);
        Drift = new Drift(g);
        Spray = new Spray(land);
        for (int i = 0; i < before; i++)
        {
            land.Step();
            Drift.Step();
            Spray.Step();
            Overflow.Record();
        }
        Picture = new LandPicture(g);
        Seen = new SeenLand(g);
        Surroundings = new Surroundings(g);
        float level = new Vector2(sun.X, sun.Z).Length();
        Shade = new Shade(g, sun.X / level, sun.Z / level, sun.Y / level);
        // Both pictures that show, or the land would grow out of the plain at its first step.
        for (int i = 0; i < 2; i++)
        {
            Seen.Take(land, Picture);
            Seen.Turn();
        }
        Layers = LayerPicture(g.Layers);
        var verges = new Vector4[2 * g.Verges.Length];
        for (int k = 0; k < g.Verges.Length; k++)
        {
            Verge v = g.Verges[k];
            verges[k] = new Vector4(v.At.X, v.At.Y, v.Out.X, v.Out.Y);
            verges[g.Verges.Length + k] = new Vector4(v.Metres, v.First, v.Count, v.Apart);
        }
        Verges = Of(g.Verges.Length, 2, MemoryMarshal.AsBytes(verges.AsSpan()));
        var stone = new BrokenStone(g.Brink != null ? g.Brink.Smooth : land.Inside, g.Verges, 1, alone);
        Stone = Of(stone.Columns, BrokenStone.Rows * BrokenStone.Blocks, MemoryMarshal.AsBytes(stone.Picture.AsSpan()));
        int wide = g.Width / LandView.Tiles, high = g.Height / LandView.Tiles;
        for (int t = 0; t < Solid.Length; t++)
        {
            // The squares of a tile reach a little further than its cells.
            int left = t % LandView.Tiles * wide - 2, top = t / LandView.Tiles * high - 2;
            for (int y = top; y < top + high + 4 && !Solid[t]; y++)
                for (int x = left; x < left + wide + 4 && !Solid[t]; x++) Solid[t] = g.Is(x, y);
        }
    }

    private static Image Of(int wide, int high, ReadOnlySpan<byte> bytes) => Image.CreateFromData(wide, high, false, Image.Format.Rgbaf, bytes);

    /// <summary>The rock itself: red is how hard each band is, green a tone of its own.</summary>
    private static Image LayerPicture(Layers layers)
    {
        var image = new float[2 * Core.Flow.Layers.Bands];
        float tone = 0.5f;
        for (int i = 0; i < Core.Flow.Layers.Bands; i++)
        {
            uint h = (uint)i * 2654435761u;
            bool same = i > 0 && MathF.Abs(layers.Hardness[i] - layers.Hardness[i - 1]) < 0.01f;
            if (!same) tone = (h >> 16) / 65535f;
            (image[2 * i], image[2 * i + 1]) = (layers.Hardness[i], tone);
        }
        return Image.CreateFromData(Core.Flow.Layers.Bands, 1, false, Image.Format.Rgf, MemoryMarshal.AsBytes(image.AsSpan()));
    }
}
