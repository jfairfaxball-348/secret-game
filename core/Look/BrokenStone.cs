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
    /// <summary>
    /// In x, how much of the height of the ground at that place is to be added to the corner: all of it at the top, none below.
    /// In y, how tall the side is there as long as the ground lies at 0, and 0 on the underside.
    /// </summary>
    public readonly Vector2[] Follows;
    /// <summary>Which way each corner faces as long as the ground lies at 0.</summary>
    public readonly Vector3[] Facing;
    public readonly int[] Triangles;

    /// <param name="wide">Metres from one side of the land to the other.</param>
    /// <param name="along">Pieces of rim to a side. As many as the ground is drawn with, or cracks would show between the two.</param>
    /// <param name="seed">Lands with different seeds are broken differently.</param>
    public BrokenStone(float wide, int along, uint seed)
    {
        // The lower edge of the sides is there twice, once for the side and once for the underside, because it is a sharp one.
        const int rows = SideRows + 1 + UnderRows + 1;
        int columns = 4 * along + 1;
        Corners = new Vector3[columns * rows];
        Rim = new Vector2[Corners.Length];
        Follows = new Vector2[Corners.Length];
        Triangles = new int[4 * along * (SideRows + UnderRows) * 6];
        Vector2[] ends = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        float Deep(Vector2 rim)
        {
            Vector2 at = (rim - new Vector2(0.5f)) * wide * 0.045f;
            return 6f + 15f * Ease(-0.35f, 0.35f, Noise.Gradient(at.X, at.Y, seed));
        }
        // How far a side has drawn back from the rim, "s" metres along it and "y" metres up.
        float Back(int side, float s, float y, float down) =>
            down * down * 2.5f + Pieces(side * 17f + s * 0.09f, y * 0.12f, seed + 1) * 2.4f * Ease(0f, 0.25f, down);
        // Where two sides meet, each has to end where the other has drawn back to. For the corner where a side begins: how far along
        // this side that is, and how far in.
        var meet = new Vector2[4, SideRows + 1];
        for (int side = 0; side < 4; side++)
            for (int r = 0; r <= SideRows; r++)
            {
                float down = r / (float)SideRows, y = -Deep(ends[side]) * down, low = 0f, high = 8f;
                for (int i = 0; i < 24; i++)
                {
                    float mid = (low + high) / 2f;
                    if (mid < Back((side + 3) % 4, wide - Back(side, mid, y, down), y, down)) low = mid;
                    else high = mid;
                }
                meet[side, r] = new Vector2(low, Back(side, low, y, down));
            }
        Parallel.For(0, columns, c =>
        {
            int side = Math.Min(c / along, 3);
            float part = (c - side * along) / (float)along;
            Vector2 from = ends[side], way = ends[(side + 1) % 4] - from, rim = from + way * part;
            Vector2 inwards = new(-way.Y, way.X);
            // Close to a corner the two sides are equally tall, so that they meet at the same height.
            float place = part * wide, off = MathF.Min(place, wide - place);
            float deep = float.Lerp(Deep(ends[part < 0.5f ? side : (side + 1) % 4]), Deep(rim), Ease(6f, 15f, off));
            for (int r = 0; r < rows; r++)
            {
                int v = c * rows + r;
                Rim[v] = rim;
                float down = Math.Min(r / (float)SideRows, 1f), under = Math.Max(r - SideRows - 1, 0) / (float)UnderRows, y = -deep * down;
                int row = Math.Min(r, SideRows);
                float s = Math.Clamp(place, meet[side, row].X, wide - meet[(side + 1) % 4, row].Y);
                Vector2 edge = (from - new Vector2(0.5f)) * wide + way * s + inwards * Back(side, s, y, down);
                if (under == 0f)
                {
                    Corners[v] = new Vector3(edge.X, y, edge.Y);
                    Follows[v] = r <= SideRows ? new Vector2(1f - down, deep) : Vector2.Zero;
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
        Facing = new Vector3[Corners.Length];
        Parallel.For(0, columns, c =>
        {
            Vector3 At(int c, int r) => Corners[(c + 4 * along) % (4 * along) * rows + r];
            for (int r = 0; r < rows; r++)
            {
                var (first, last) = r <= SideRows ? (0, SideRows) : (SideRows + 1, rows - 1);
                // Where two sides meet, and in the middle, many corners share one spot. Look past them.
                Vector3 here = At(c, r), before = here, after = here;
                for (int i = 1; i < along / 2 && Vector3.DistanceSquared(before, here) < 1e-4f; i++) before = At(c - i, r);
                for (int i = 1; i < along / 2 && Vector3.DistanceSquared(after, here) < 1e-4f; i++) after = At(c + i, r);
                Vector3 facing = Vector3.Cross(after - before, At(c, Math.Min(r + 1, last)) - At(c, Math.Max(r - 1, first)));
                Facing[c * rows + r] = r < rows - 1 && facing.LengthSquared() > 1e-8f ? Vector3.Normalize(facing) : -Vector3.UnitY;
            }
        });
        for (int c = 0, t = 0; c < 4 * along; c++)
            for (int r = 0; r < rows - 1; r++)
            {
                if (r == SideRows) continue;
                int a = c * rows + r, b = a + 1, d = a + rows, e = d + 1;
                foreach (int i in (ReadOnlySpan<int>)[a, b, d, d, b, e]) Triangles[t++] = i;
            }
    }

    /// <summary>
    /// Flat facets that tilt every way: the height of the nearest of many scattered planes, about 0 to 1. Where two of them meet
    /// one goes over into the other within a strip. A step would lie between two rows of corners and show as a thin, sharp slit.
    /// </summary>
    private static float Pieces(float x, float y, uint seed)
    {
        const int around = 2, all = (2 * around + 1) * (2 * around + 1);
        const float strip = 0.3f;
        int column = (int)MathF.Floor(x), row = (int)MathF.Floor(y);
        Span<float> far = stackalloc float[all], heights = stackalloc float[all];
        float nearest = 9f;
        for (int n = 0; n < all; n++)
        {
            int i = column + n % (2 * around + 1) - around, j = row + n / (2 * around + 1) - around;
            uint h = Noise.Hash(i, j, seed), more = Noise.Hash(j, i, seed ^ 0x5bd1e995u);
            static float Part(uint h, int at) => ((h >> at) & 1023) / 1023f;
            float dx = i + Part(h, 0) - x, dy = j + Part(h, 10) - y;
            far[n] = MathF.Sqrt(dx * dx + dy * dy);
            heights[n] = 0.2f + 0.6f * Part(h, 20) + 0.9f * (dx * (Part(more, 0) - 0.5f) + dy * (Part(more, 10) - 0.5f));
            nearest = MathF.Min(nearest, far[n]);
        }
        float sum = 0f, weights = 0f;
        for (int n = 0; n < all; n++)
        {
            float weight = MathF.Max(1f - (far[n] - nearest) / strip, 0f);
            weight *= weight;
            sum += heights[n] * weight;
            weights += weight;
        }
        return sum / weights;
    }

    private static float Ease(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
