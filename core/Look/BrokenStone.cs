using System.Numerics;
using SecretGame.Core.Util;

namespace SecretGame.Core.Look;

/// <summary>
/// The shape of a land where it broke off: sides that go down from its rim, and an underside of hanging pieces, closed in the
/// middle. Only the top edge follows the ground, which changes, so everything else is worked out once.
/// </summary>
public sealed class BrokenStone
{
    private const int SideRows = 10, UnderRows = 18;

    public readonly Vector3[] Corners;
    /// <summary>For each corner, the place on the rim it belongs to, from 0 to 1 across the land.</summary>
    public readonly Vector2[] Rim;
    /// <summary>In x, how much of the height of the ground at that place is to be added to the corner: all of it at the top, none below.</summary>
    public readonly Vector2[] Follows;
    public readonly int[] Triangles;

    /// <param name="wide">Metres from one side of the land to the other.</param>
    /// <param name="along">Pieces of rim to a side. As many as the ground is drawn with, or cracks would show between the two.</param>
    /// <param name="seed">Lands with different seeds are broken differently.</param>
    public BrokenStone(float wide, int along, uint seed)
    {
        const int rows = SideRows + UnderRows;
        int columns = 4 * along + 1;
        Corners = new Vector3[columns * (rows + 1)];
        Rim = new Vector2[Corners.Length];
        Follows = new Vector2[Corners.Length];
        Triangles = new int[4 * along * rows * 6];
        Vector2[] ends = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        Parallel.For(0, columns, c =>
        {
            int side = Math.Min(c / along, 3);
            float part = (c - side * along) / (float)along;
            Vector2 from = ends[side], way = ends[(side + 1) % 4] - from, rim = from + way * part;
            Vector2 at = (rim - new Vector2(0.5f)) * wide, inwards = new(-way.Y, way.X);
            float deep = 6f + 15f * Ease(-0.35f, 0.35f, Noise.Gradient(at.X * 0.045f, at.Y * 0.045f, seed));
            for (int r = 0; r <= rows; r++)
            {
                int v = c * (rows + 1) + r;
                Rim[v] = rim;
                float down = Math.Min(r / (float)SideRows, 1f), under = Math.Max(r - SideRows, 0) / (float)UnderRows, y = -deep * down;
                float Back(int side, float part) => down * down * 2.5f + Pieces(side * 17f + part * wide * 0.09f, y * 0.12f, seed + 1) * 2.4f * Ease(0f, 0.25f, down);
                // Where two sides meet, each ends where the other has drawn back to.
                float before = Back((side + 3) % 4, 1f), after = Back((side + 1) % 4, 0f), s = Math.Clamp(part * wide, before, wide - after);
                Vector2 edge = (from - new Vector2(0.5f)) * wide + way * s + inwards * Back(side, part);
                if (under == 0f)
                {
                    Corners[v] = new Vector3(edge.X, y, edge.Y);
                    Follows[v] = new Vector2(1f - down, 0f);
                }
                else
                {
                    Vector2 here = edge * (1f - under * under * (3f - 2f * under));
                    float lower = 30f * (1f - MathF.Pow(here.Length() / (0.7f * wide), 1.5f)) * Ease(0f, 0.35f, under);
                    float broken = Pieces(here.X * 0.05f, here.Y * 0.05f, seed + 2) * 11f + Pieces(here.X * 0.14f, here.Y * 0.14f, seed + 3) * 3.5f - 6f;
                    Corners[v] = new Vector3(here.X, -deep - lower - broken * Ease(0f, 0.12f, under + 0.05f), here.Y);
                }
            }
        });
        for (int c = 0, t = 0; c < 4 * along; c++)
            for (int r = 0; r < rows; r++)
            {
                int a = c * (rows + 1) + r, b = a + 1, d = a + rows + 1, e = d + 1;
                foreach (int i in (ReadOnlySpan<int>)[a, b, d, d, b, e]) Triangles[t++] = i;
            }
    }

    /// <summary>Flat facets that tilt every way: the height of the nearest of many scattered planes. About 0 to 1.</summary>
    private static float Pieces(float x, float y, uint seed)
    {
        int column = (int)MathF.Floor(x), row = (int)MathF.Floor(y);
        float nearest = 9f, height = 0f;
        for (int j = row - 1; j <= row + 1; j++)
            for (int i = column - 1; i <= column + 1; i++)
            {
                uint h = Noise.Hash(i, j, seed);
                static float Part(uint h, int at) => ((h >> at) & 1023) / 1023f;
                float dx = i + Part(h, 0) - x, dy = j + Part(h, 10) - y, d = dx * dx + dy * dy;
                if (d >= nearest) continue;
                nearest = d;
                uint more = Noise.Hash(j, i, seed ^ 0x5bd1e995u);
                height = 0.2f + 0.6f * Part(h, 20) + 0.9f * (dx * (Part(more, 0) - 0.5f) + dy * (Part(more, 10) - 0.5f));
            }
        return height;
    }

    private static float Ease(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
