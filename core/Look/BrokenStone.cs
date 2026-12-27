using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Core.Look;

/// <summary>
/// The shape of a land where it broke off: sides that go down from its edge, however that runs, and an underside of hanging pieces. Only the top follows the ground, which changes, so
/// everything else is worked out once.
///
/// It is a sheet of columns and rows, a column for each place on the edge (see <see cref="Verge"/>). A column goes down the side and then on along the underside, always the way that leads
/// straight away from the edge, until it meets what comes from the other side. How deep the underside hangs there depends only on the place, so the two meet at the same height, and go on
/// past each other for a bit. All lands have as many columns, so one mesh serves for all of them and finds its corners in a picture.
/// </summary>
public sealed class BrokenStone
{
    /// <summary>Rows of corners. The first two are the top of the side: one that hides under the ground and one right at the edge. The lower edge is there twice, because it is a sharp one.</summary>
    public const int SideRows = 13, UnderRows = 17, Rows = SideRows + UnderRows;
    /// <summary>Of how many closed lines the edge may be made. Each takes two columns more than it has places: one to close it, and one that is left out.</summary>
    public const int MostLines = 24;
    /// <summary>Four numbers for each corner in each of three blocks of rows. See <see cref="Picture"/>.</summary>
    public const int Blocks = 3;

    /// <summary>How far under the ground its top begins, in metres, and how far inside the edge.</summary>
    private const float Hidden = 0.09f, Tucked = 0.25f, Below = 0.025f;
    /// <summary>How far a side draws back at the most.</summary>
    private const float Backwards = 4.9f;

    public readonly int Columns;

    /// <summary>
    /// A picture with <see cref="Columns"/> times three blocks of <see cref="Rows"/>. The first: where a corner is as long as the ground lies at 0, and how much of the height of the ground is
    /// to be added. The second: which way it faces then, and how tall the side is there, or 0 on the underside. The third: the place, along x and z, whose ground that is, and the way out over the
    /// edge. Columns that are left out are no numbers at all, and nothing that touches them is drawn.
    /// </summary>
    public readonly Vector4[] Picture;

    /// <summary>For each column the place on the edge that it belongs to, and -1 for one that is left out.</summary>
    public readonly int[] Places;

    /// <param name="inside">How far inside the edge a place is, in metres, as a smooth surface.</param>
    /// <param name="verges">The edge.</param>
    /// <param name="seed">Lands with different seeds are broken differently.</param>
    /// <param name="alone">On this thread only, for when something else is going on that must not be held up. Otherwise on as many as there are.</param>
    public BrokenStone(Func<float, float, float> inside, Verge[] verges, uint seed, bool alone = false)
    {
        void Each(int many, Action<int> what)
        {
            if (!alone) { Parallel.For(0, many, what); return; }
            for (int i = 0; i < many; i++) what(i);
        }

        Columns = verges.Length + 2 * MostLines;
        Picture = new Vector4[Columns * Rows * Blocks];
        Places = new int[Columns];
        Array.Fill(Places, -1);
        int lines = 0;
        for (int k = 0, c = 0; k < verges.Length; k++)
        {
            if (k == verges[k].First && ++lines > MostLines) throw new ArgumentException($"The edge has more than {MostLines} lines.");
            Places[c++] = k;
            if (k == verges[k].First + verges[k].Count - 1) { Places[c] = verges[k].First; c += 2; }
        }

        var ways = new Way[verges.Length];
        Each(verges.Length, k => ways[k] = new Way(inside, verges[k]));
        // How wide the land is there changes by leaps where the way inwards forks. What is seen from it must not.
        float[] wide = Even(Array.ConvertAll(ways, w => w.Deepest), verges, 6), room = Even(Array.ConvertAll(ways, w => w.Meets), verges, 3);

        var corners = new Vector3[verges.Length * Rows];
        Each(verges.Length, k =>
        {
            Verge v = verges[k];
            Way way = ways[k];
            Vector2 at = v.At * 0.045f;
            // Where the land is narrow it is thin as well, and its sides are not as far apart below as they could be, but do not meet.
            float deep = MathF.Min(6f + 15f * Ease(-0.35f, 0.35f, Noise.Gradient(at.X, at.Y, seed)), 2.5f + 1.1f * wide[k]);
            float most = MathF.Min(1f, 0.8f * MathF.Min(room[k], way.Meets) / Backwards), back = 0f;
            for (int r = 0; r < SideRows; r++)
            {
                float down = MathF.Max(r - 1, 0) / (SideRows - 2f), y = -deep * down;
                back = r == 0 ? Tucked : r == 1 ? 0f : Drawn(v.At, y, down, seed) * most;
                Vector2 here = r == 0 ? v.At - v.Out * Tucked : way.At(back);
                corners[k * Rows + r] = new Vector3(here.X, y - (r == 0 ? Hidden : Below * (1f - down)), here.Y);
            }
            for (int r = 0; r < UnderRows; r++)
            {
                float part = r / (UnderRows - 1f), t = part * (0.35f + 0.65f * part), gone = back + (way.Long - back) * t, met = Math.Clamp((gone - back) / MathF.Max(way.Meets - back, 0.1f), 0f, 1f);
                Vector2 here = way.At(gone);
                float full = Under(here, MathF.Max(inside(here.X, here.Y), 0f), seed, out float broken), share = 1f - (1f - met) * (1f - met);
                corners[k * Rows + SideRows + r] = new Vector3(here.X, -float.Lerp(deep, full, share) - broken * Ease(0f, 0.25f, met), here.Y);
            }
        });

        Each(Columns, c =>
        {
            int k = Places[c];
            for (int r = 0; r < Rows; r++)
            {
                ref Vector4 place = ref Picture[r * Columns + c], faces = ref Picture[(Rows + r) * Columns + c], rim = ref Picture[(2 * Rows + r) * Columns + c];
                if (k < 0) { place = faces = rim = new Vector4(float.NaN); continue; }
                Verge v = verges[k];
                bool side = r < SideRows;
                place = new Vector4(corners[k * Rows + r], side ? 1f - MathF.Max(r - 1, 0) / (SideRows - 2f) : 0f);
                faces = new Vector4(Facing(corners, verges, k, Math.Max(r, 1)), side ? -corners[k * Rows + SideRows - 1].Y : 0f);
                Vector2 looks = r == 0 ? v.At - v.Out * Tucked : v.At;
                rim = new Vector4(looks, v.Out.X, v.Out.Y);
            }
        });
    }

    /// <summary>The mesh for it: for each corner its column and its row as plain numbers, and all triangles. A corner that is no number takes those that touch it with it.</summary>
    public static (Vector3[] Corners, int[] Triangles) Sheet(int columns)
    {
        var corners = new Vector3[columns * Rows];
        for (int i = 0; i < corners.Length; i++) corners[i] = new Vector3(i / Rows, i % Rows, 0f);
        var triangles = new int[(columns - 1) * (Rows - 2) * 6];
        for (int c = 0, t = 0; c < columns - 1; c++)
            for (int r = 0; r < Rows - 1; r++)
            {
                if (r == SideRows - 1) continue;
                int a = c * Rows + r, b = a + 1, d = a + Rows, e = d + 1;
                foreach (int i in (ReadOnlySpan<int>)[a, b, d, d, b, e]) triangles[t++] = i;
            }
        return (corners, triangles);
    }

    private static Vector3 Facing(Vector3[] corners, Verge[] verges, int k, int r)
    {
        var (first, last) = r < SideRows ? (1, SideRows - 1) : (SideRows, Rows - 1);
        Vector3 At(int by, int row) => corners[verges[k].Along(k, by) * Rows + row];
        // In a corner, and where the ways run together, many corners share one spot. Look past them.
        Vector3 here = At(0, r), before = here, after = here;
        for (int i = 1; i < 24 && Vector3.DistanceSquared(before, here) < 0.01f; i++) before = At(-i, r);
        for (int i = 1; i < 24 && Vector3.DistanceSquared(after, here) < 0.01f; i++) after = At(i, r);
        Vector3 facing = Vector3.Cross(after - before, At(0, Math.Min(r + 1, last)) - At(0, Math.Max(r - 1, first)));
        if (facing.LengthSquared() < 1e-8f) return -Vector3.UnitY;
        facing = Vector3.Normalize(facing);
        // Ways that lie across each other for a bit would turn it over.
        var out_ = new Vector3(verges[k].Out.X, 0f, verges[k].Out.Y);
        if (r < SideRows ? Vector3.Dot(facing, out_) < 0f : facing.Y > 0.1f) facing = r < SideRows ? Vector3.Normalize(facing - 2f * Vector3.Dot(facing, out_) * out_) : -facing;
        return facing;
    }

    /// <summary>How far a side has drawn back from the edge, at a place and so high up, "down" of the way to its lower edge.</summary>
    private static float Drawn(Vector2 at, float y, float down, uint seed) => down * down * 2.5f + Pieces(new Vector3(at.X * 0.09f, y * 0.12f, at.Y * 0.09f), seed + 1) * 2.4f * Ease(0f, 0.25f, down);

    /// <summary>How deep the middle of the underside hangs at a place so far inside the edge, and how much more for the pieces that hang there.</summary>
    private static float Under(Vector2 at, float inside, uint seed, out float broken)
    {
        broken = (Pieces(new Vector3(at.X * 0.05f, 0.5f, at.Y * 0.05f), seed + 2) * 11f + Pieces(new Vector3(at.X * 0.14f, 0.5f, at.Y * 0.14f), seed + 3) * 3.5f - 6f) * MathF.Min(inside / 9f, 1f);
        return 3f + 42f * (1f - MathF.Exp(-inside / 22f));
    }

    /// <summary>The way that leads from a place on the edge straight away from it, until it meets what comes from the other side, and a little further.</summary>
    private sealed class Way
    {
        private const float Step = 0.4f, Feels = 1f;
        private readonly List<Vector2> _line = [];

        /// <summary>How long it is, how much of that until it meets the others, and how far from any edge that is.</summary>
        public float Long { get; }
        public float Meets { get; }
        public float Deepest { get; }

        public Way(Func<float, float, float> inside, Verge from)
        {
            Vector2 at = from.At, way = -from.Out;
            _line.Add(at);
            for (int i = 0; i < 200; i++)
            {
                var steep = new Vector2(inside(at.X + Feels, at.Y) - inside(at.X - Feels, at.Y), inside(at.X, at.Y + Feels) - inside(at.X, at.Y - Feels)) / (2f * Feels);
                // Right at the edge the edge itself says best which way is inwards.
                if (i >= 2)
                {
                    if (steep.Length() < 0.5f) break;
                    way = Vector2.Normalize(steep);
                }
                at += way * Step;
                Deepest = MathF.Max(Deepest, inside(at.X, at.Y));
                _line.Add(at);
            }
            Meets = (_line.Count - 1) * Step;
            for (float more = 0f; more < MathF.Min(1.8f, Deepest); more += Step) _line.Add(at += way * Step);
            Long = (_line.Count - 1) * Step;
        }

        public Vector2 At(float gone)
        {
            float along = Math.Clamp(gone / Step, 0f, _line.Count - 1f);
            int i = Math.Min((int)along, _line.Count - 2);
            return Vector2.Lerp(_line[i], _line[i + 1], along - i);
        }
    }

    /// <summary>First the least of those near by on the same line, and then their average, so that nothing is more than it was, and nothing leaps.</summary>
    private static float[] Even(float[] what, Verge[] verges, int near)
    {
        var least = new float[what.Length];
        var even = new float[what.Length];
        for (int k = 0; k < what.Length; k++)
        {
            least[k] = what[k];
            for (int by = -near; by <= near; by++) least[k] = MathF.Min(least[k], what[verges[k].Along(k, by)]);
        }
        for (int k = 0; k < what.Length; k++)
        {
            for (int by = -near; by <= near; by++) even[k] += least[verges[k].Along(k, by)];
            even[k] /= 2 * near + 1;
        }
        return even;
    }

    /// <summary>
    /// Flat facets that tilt every way: the height of the nearest of many scattered planes, about 0 to 1. Where two of them meet
    /// one goes over into the other within a strip. A step would lie between two rows of corners and show as a thin, sharp slit.
    /// </summary>
    private static float Pieces(Vector3 at, uint seed)
    {
        const int around = 2, wide = 2 * around + 1, all = wide * wide * wide;
        const float strip = 0.3f;
        int column = (int)MathF.Floor(at.X), row = (int)MathF.Floor(at.Y), layer = (int)MathF.Floor(at.Z);
        Span<float> far = stackalloc float[all], heights = stackalloc float[all];
        float nearest = 9f;
        for (int n = 0; n < all; n++)
        {
            int i = column + n % wide - around, j = row + n / wide % wide - around, l = layer + n / (wide * wide) - around;
            uint own = seed + (uint)l * 0x9e3779b1u, h = Noise.Hash(i, j, own), more = Noise.Hash(j, i, own ^ 0x5bd1e995u), last = Noise.Hash(i, l, own ^ 0x2545f491u);
            static float Part(uint h, int at) => ((h >> at) & 1023) / 1023f;
            var off = new Vector3(i + Part(h, 0), j + Part(h, 10), l + Part(last, 0)) - at;
            far[n] = off.Length();
            heights[n] = 0.2f + 0.6f * Part(h, 20) + 0.9f * Vector3.Dot(off, new Vector3(Part(more, 0) - 0.5f, Part(more, 10) - 0.5f, Part(more, 20) - 0.5f));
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
