using System.Numerics;
using System.Runtime.CompilerServices;

namespace SecretGame.Core.Flow;

/// <summary>One of the places, evenly far apart, at which the edge of a land is known. All of them lie on closed lines, one after the other.</summary>
/// <param name="At">Metres from the middle of the land, along x and z.</param>
/// <param name="Out">The way out over the edge. Its length is one.</param>
/// <param name="Metres">How far along the edge it is. Every line goes on where the one before ended, so that no two are alike.</param>
/// <param name="Apart">How far it is to the next one, in metres.</param>
/// <param name="First">The number of the first one on the same line, and how many there are on it. The ends of a line are joined.</param>
/// <param name="X">Column and row of the cell at the edge from which fluid leaves there.</param>
public readonly record struct Verge(Vector2 At, Vector2 Out, float Metres, float Apart, int First, int Count, int X, int Y)
{
    /// <summary>The number of the one that comes so many places after it on the same line, or before it if that is below zero.</summary>
    /// <param name="own">Its own number.</param>
    public int Along(int own, int by) => First + ((own - First + by) % Count + Count) % Count;
}

/// <summary>
/// Where a land ends, if that is not at the end of its grid: how far every cell is from the edge, in metres, above zero on the land and below zero where there is none.
/// The edge itself lies between the cells, where a smooth surface through these distances (the one of <see cref="LandPicture.Smooth"/>) crosses zero. Shaders draw it there,
/// feet end there, and fluid falls there. A land may have holes, and may be in several pieces.
/// </summary>
public sealed class Brink
{
    /// <summary>Distances are kept in steps of 1/256 m, so that they can be saved exactly and small.</summary>
    public const float PerMetre = 256f;
    /// <summary>So many cells all around the grid are never land, because nothing outside looks after them.</summary>
    public const int Margin = 4;
    /// <summary>Pieces of land and holes in it that are smaller than this, in square metres, are left out.</summary>
    private const float Crumb = 30f, Pinhole = 9f;

    public readonly int Width, Height;
    /// <summary>How wide a cell is, in metres.</summary>
    public readonly float Cell;
    /// <summary>For every cell, row by row, how far inside the edge its middle is.</summary>
    public readonly float[] Inside;
    /// <summary>The edge, in as many places as the grid has cells around it.</summary>
    public readonly Verge[] Verges;
    /// <summary>For every cell close to the edge the place on it that is nearest, and -1 for all others.</summary>
    private readonly int[] _nearest;
    /// <summary>How long the edge is, in metres, and of how many closed lines it is made.</summary>
    public float Around { get; }
    public int Lines { get; }
    /// <summary>How much land there is, in square metres.</summary>
    public float Area { get; }

    /// <param name="shape">Above zero where there is to be land, in metres from the middle. It should change by about a metre in a metre near zero, but need not be exact.</param>
    public Brink(int width, int height, float cell, Func<float, float, float> shape) : this(width, height, cell, Measured(width, height, cell, shape)) { }

    /// <summary>From distances that are known, such as saved ones. All that follows from them is worked out again, and comes out the same.</summary>
    public Brink(int width, int height, float cell, float[] inside)
    {
        if (inside.Length != width * height) throw new ArgumentException("There has to be a distance for every cell.");
        (Width, Height, Cell, Inside) = (width, height, cell, inside);
        int land = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (inside[y * width + x] <= 0f) continue;
                land++;
                if (x < 2 || y < 2 || x >= width - 2 || y >= height - 2) throw new ArgumentException("The outermost cells cannot be land.");
            }
        if (land == 0) throw new ArgumentException("There is no land at all.");
        Area = land * cell * cell;
        List<List<Vector2>> lines = Trace();
        Lines = lines.Count;
        (Verges, Around) = Divide(lines, 2 * (width + height));
        _nearest = Nearest();
    }

    /// <summary>Whether a cell is land.</summary>
    public bool Is(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height && Inside[y * Width + x] > 0f;

    // ---- asking about places --------------------------------------------------------------------------

    /// <summary>How far inside the edge a place is, in metres, negative if it is beyond. Exactly as it is drawn. A place far from the edge is told only roughly.</summary>
    public float At(float x, float z)
    {
        float px = x / Cell + Width * 0.5f - 0.5f, pz = z / Cell + Height * 0.5f - 0.5f;
        int column = (int)MathF.Floor(px + 0.5f), row = (int)MathF.Floor(pz + 0.5f);
        if (column < 1 || row < 1 || column >= Width - 1 || row >= Height - 1)
        {
            // Beside the grid it goes on getting further away. If it did not, the way back from there would lead anywhere.
            float inX = Math.Clamp(x, (1f - 0.5f * Width) * Cell, (0.5f * Width - 1f) * Cell), inZ = Math.Clamp(z, (1f - 0.5f * Height) * Cell, (0.5f * Height - 1f) * Cell);
            return Smooth(inX, inZ) - new Vector2(x - inX, z - inZ).Length();
        }
        float middle = Inside[row * Width + column];
        // The nine cells of the surface lie within a cell and a half.
        return MathF.Abs(middle) > 2f * Cell ? middle : Surface(column, row, px - column, pz - row);
    }

    /// <summary>The same as <see cref="At"/>, but told exactly everywhere on the grid, which takes longer.</summary>
    public float Smooth(float x, float z)
    {
        float px = Math.Clamp(x / Cell + Width * 0.5f - 0.5f, 1f, Width - 2f), pz = Math.Clamp(z / Cell + Height * 0.5f - 0.5f, 1f, Height - 2f);
        int column = Math.Min((int)(px + 0.5f), Width - 2), row = Math.Min((int)(pz + 0.5f), Height - 2);
        return Surface(column, row, px - column, pz - row);
    }

    private float Surface(int column, int row, float fx, float fz)
    {
        float sum = 0f;
        for (int j = -1; j <= 1; j++)
        {
            int p = (row + j) * Width + column;
            sum += Weight(j, fz) * (Weight(-1, fx) * Inside[p - 1] + Weight(0, fx) * Inside[p] + Weight(1, fx) * Inside[p + 1]);
        }
        return sum;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Weight(int k, float f) => k == 0 ? 0.75f - f * f : 0.5f * (0.5f + k * f) * (0.5f + k * f);

    /// <summary>The way inwards from a place, away from the nearest edge or back to it from outside. Its length is one.</summary>
    public Vector2 Inwards(float x, float z)
    {
        float e = 1.5f * Cell;
        var way = new Vector2(At(x + e, z) - At(x - e, z), At(x, z + e) - At(x, z - e));
        float steep = way.Length();
        if (steep > 0.2f * e) return way / steep;
        var middle = new Vector2(-x, -z);
        return middle.LengthSquared() > 1e-6f ? Vector2.Normalize(middle) : Vector2.UnitX;
    }

    /// <summary>The place itself if there is land there, and otherwise the nearest where there is.</summary>
    public Vector2 Onto(float x, float z)
    {
        var at = new Vector2(x, z);
        for (int i = 0; i < 4; i++)
        {
            float off = At(at.X, at.Y);
            if (off >= 0f) break;
            at += Inwards(at.X, at.Y) * (0.02f - off);
        }
        return at;
    }

    /// <summary>For a cell close to the edge: the two neighbouring places on it between which it lies, and how far it is from the first to the second, 0 to 1.</summary>
    internal (int One, int Two, float Share) Beside(int x, int y)
    {
        int k = _nearest[y * Width + x];
        var at = new Vector2((x + 0.5f - 0.5f * Width) * Cell, (y + 0.5f - 0.5f * Height) * Cell);
        if (k < 0)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Verges.Length; i++)
                if (Vector2.DistanceSquared(Verges[i].At, at) is var far && far < best) (k, best) = (i, far);
        }
        Verge v = Verges[k];
        float along = ((at.X - v.At.X) * -v.Out.Y + (at.Y - v.At.Y) * v.Out.X) / v.Apart;
        return along >= 0f ? (k, v.Along(k, 1), MathF.Min(along, 0.5f)) : (v.Along(k, -1), k, 1f - MathF.Min(-along, 0.5f));
    }

    private int[] Nearest()
    {
        const int reach = 2;
        var nearest = new int[Width * Height];
        var far = new float[Width * Height];
        Array.Fill(nearest, -1);
        Array.Fill(far, float.MaxValue);
        for (int k = 0; k < Verges.Length; k++)
        {
            Vector2 at = Verges[k].At;
            float px = at.X / Cell + Width * 0.5f - 0.5f, py = at.Y / Cell + Height * 0.5f - 0.5f;
            int column = (int)MathF.Round(px), row = (int)MathF.Round(py);
            for (int y = Math.Max(0, row - reach); y <= Math.Min(Height - 1, row + reach); y++)
                for (int x = Math.Max(0, column - reach); x <= Math.Min(Width - 1, column + reach); x++)
                {
                    float away = (x - px) * (x - px) + (y - py) * (y - py);
                    if (away < far[y * Width + x]) (far[y * Width + x], nearest[y * Width + x]) = (away, k);
                }
        }
        return nearest;
    }

    // ---- from a shape to distances --------------------------------------------------------------------

    private static float[] Measured(int width, int height, float cell, Func<float, float, float> shape)
    {
        var raw = new float[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Beyond the last line of cells that may be land.
                float room = (MathF.Min(MathF.Min(x, width - 1 - x), MathF.Min(y, height - 1 - y)) - Margin + 0.5f) * cell;
                raw[y * width + x] = MathF.Min(shape((x + 0.5f - 0.5f * width) * cell, (y + 0.5f - 0.5f * height) * cell), room);
            }
        Soften(raw, width, height);
        Tidy(raw, width, height, true, (int)(Crumb / (cell * cell)));
        Tidy(raw, width, height, false, (int)(Pinhole / (cell * cell)));
        float[] far = Distances(raw, width, height, cell);
        for (int i = 0; i < far.Length; i++)
        {
            float steps = MathF.Max(MathF.Round(far[i] * PerMetre), 1f);
            far[i] = (raw[i] > 0f ? steps : -steps) / PerMetre;
        }
        return far;
    }

    /// <summary>Takes away whatever is only one cell wide, which no edge could go round.</summary>
    private static void Soften(float[] raw, int width, int height)
    {
        var copy = new float[raw.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    copy[i] = 0.5f * raw[i] + 0.25f * (raw[x > 0 ? i - 1 : i] + raw[x < width - 1 ? i + 1 : i]);
                }
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    raw[i] = 0.5f * copy[i] + 0.25f * (copy[y > 0 ? i - width : i] + copy[y < height - 1 ? i + width : i]);
                }
        }
    }

    /// <summary>Turns every piece of land (or of nothing) that is smaller than so many cells into its opposite.</summary>
    private static void Tidy(float[] raw, int width, int height, bool land, int least)
    {
        var seen = new bool[raw.Length];
        var piece = new List<int>();
        for (int start = 0; start < raw.Length; start++)
        {
            if (seen[start] || raw[start] > 0f != land) continue;
            piece.Clear();
            piece.Add(start);
            seen[start] = true;
            for (int n = 0; n < piece.Count; n++)
            {
                int i = piece[n], x = i % width;
                if (x > 0) Reach(i - 1);
                if (x < width - 1) Reach(i + 1);
                if (i >= width) Reach(i - width);
                if (i < raw.Length - width) Reach(i + width);
            }
            if (piece.Count >= least) continue;
            foreach (int i in piece) raw[i] = land ? MathF.Min(-raw[i], -0.1f) : MathF.Max(-raw[i], 0.1f);

            void Reach(int i)
            {
                if (seen[i] || raw[i] > 0f != land) return;
                seen[i] = true;
                piece.Add(i);
            }
        }
    }

    /// <summary>How far each cell is from where the values change their sign, in metres. Beside the edge it is worked out from the values, and carried on from there.</summary>
    private static float[] Distances(float[] raw, int width, int height, float cell)
    {
        const float unknown = 1e6f;
        var far = new float[raw.Length];
        var known = new bool[raw.Length];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                float here = raw[i];
                float To(int j) => raw[j] > 0f == here > 0f ? unknown : MathF.Abs(here) / MathF.Max(MathF.Abs(here) + MathF.Abs(raw[j]), 1e-6f);
                float across = MathF.Min(x > 0 ? To(i - 1) : unknown, x < width - 1 ? To(i + 1) : unknown);
                float down = MathF.Min(y > 0 ? To(i - width) : unknown, y < height - 1 ? To(i + width) : unknown);
                far[i] = across < unknown && down < unknown ? across * down / MathF.Max(MathF.Sqrt(across * across + down * down), 1e-6f) : MathF.Min(across, down);
                known[i] = far[i] < unknown;
            }
        // Four sweeps, one from every corner, carry the distances over all of the grid. The second time only evens out what little is left.
        for (int sweep = 0; sweep < 8; sweep++)
        {
            bool right = (sweep & 1) == 0, lower = (sweep & 2) == 0;
            for (int n = 0; n < height; n++)
            {
                int y = lower ? n : height - 1 - n;
                for (int m = 0; m < width; m++)
                {
                    int x = right ? m : width - 1 - m, i = y * width + x;
                    if (known[i]) continue;
                    float a = MathF.Min(x > 0 ? far[i - 1] : unknown, x < width - 1 ? far[i + 1] : unknown);
                    float b = MathF.Min(y > 0 ? far[i - width] : unknown, y < height - 1 ? far[i + width] : unknown);
                    float apart = MathF.Abs(a - b), next = apart >= 1f ? MathF.Min(a, b) + 1f : 0.5f * (a + b + MathF.Sqrt(2f - apart * apart));
                    if (next < far[i]) far[i] = next;
                }
            }
        }
        for (int i = 0; i < far.Length; i++) far[i] *= cell;
        return far;
    }

    // ---- from distances to the edge -------------------------------------------------------------------

    /// <summary>
    /// The lines along which the smooth surface crosses zero, each with the land to its right for whoever goes along it as seen from above, x to the right and z down.
    /// They are looked for between the corners of the mesh with which the ground is drawn: two of them to a cell.
    /// </summary>
    private List<List<Vector2>> Trace()
    {
        int wide = 2 * Width - 1, tall = 2 * Height - 1;
        var fine = new float[wide * tall];
        var row = new float[wide * Height];
        for (int y = 0; y < Height; y++)
            for (int i = 0; i < wide; i++)
            {
                int x = i >> 1, p = y * Width + x;
                row[y * wide + i] = (i & 1) == 1 ? 0.5f * (Inside[p] + Inside[p + 1]) : 0.75f * Inside[p] + 0.125f * (Inside[x > 0 ? p - 1 : p] + Inside[x < Width - 1 ? p + 1 : p]);
            }
        for (int j = 0; j < tall; j++)
        {
            int p = (j >> 1) * wide;
            for (int i = 0; i < wide; i++, p++)
                fine[j * wide + i] = (j & 1) == 1 ? 0.5f * (row[p] + row[p + wide]) : 0.75f * row[p] + 0.125f * (row[j > 0 ? p - wide : p] + row[j < tall - 1 ? p + wide : p]);
        }
        // Where the edge crosses a side of a square: sides that run along x first, by the corner where they begin, then those that run along z.
        int sides = wide * tall;
        var next = new Dictionary<int, int>();
        var order = new List<int>();
        for (int j = 0; j < tall - 1; j++)
            for (int i = 0; i < wide - 1; i++)
            {
                int p = j * wide + i;
                bool a = fine[p] > 0f, b = fine[p + 1] > 0f, c = fine[p + wide + 1] > 0f, d = fine[p + wide] > 0f;
                if (a == b && b == c && c == d) continue;
                int top = p, right = sides + p + 1, bottom = p + wide, left = sides + p;
                // It enters where, going round clockwise, land ends, and leaves where land begins.
                if (a && c && !b && !d || !a && !c && b && d)
                {
                    bool joined = fine[p] + fine[p + 1] + fine[p + wide + 1] + fine[p + wide] > 0f;
                    if (a) { Join(top, joined ? right : left); Join(bottom, joined ? left : right); }
                    else { Join(right, joined ? bottom : top); Join(left, joined ? top : bottom); }
                    continue;
                }
                int enters = a && !b ? top : b && !c ? right : c && !d ? bottom : left, leaves = !a && b ? top : !b && c ? right : !c && d ? bottom : left;
                Join(enters, leaves);
            }

        void Join(int from, int to)
        {
            next.Add(from, to);
            order.Add(from);
        }

        Vector2 Place(int side)
        {
            bool down = side >= sides;
            int p = down ? side - sides : side;
            float one = fine[p], two = fine[down ? p + wide : p + 1], share = one / (one - two);
            float i = p % wide + (down ? 0f : share), j = p / wide + (down ? share : 0f);
            return new Vector2((0.5f * i + 0.5f - 0.5f * Width) * Cell, (0.5f * j + 0.5f - 0.5f * Height) * Cell);
        }

        var lines = new List<List<Vector2>>();
        foreach (int start in order)
        {
            if (!next.ContainsKey(start)) continue;
            var line = new List<Vector2>();
            for (int at = start; next.Remove(at, out int on); at = on) line.Add(Place(at));
            if (line.Count >= 8) lines.Add(line);
        }
        return lines;
    }

    /// <summary>Puts so many places on the lines, all about equally far apart.</summary>
    private (Verge[], float) Divide(List<List<Vector2>> lines, int many)
    {
        var lengths = new float[lines.Count];
        float total = 0f;
        for (int l = 0; l < lines.Count; l++)
        {
            List<Vector2> line = lines[l];
            for (int i = 0; i < line.Count; i++) lengths[l] += Vector2.Distance(line[i], line[(i + 1) % line.Count]);
            total += lengths[l];
        }
        var verges = new Verge[many];
        int first = 0;
        float soFar = 0f;
        for (int l = 0; l < lines.Count; l++)
        {
            List<Vector2> line = lines[l];
            // As with everything that has to add up: each gets the difference between two rounded running totals.
            float began = soFar;
            soFar += lengths[l];
            int end = l == lines.Count - 1 ? many : (int)MathF.Round(many * (soFar / total)), count = end - first;
            float apart = lengths[l] / count, gone = 0f;
            var at = new Vector2[count];
            for (int k = 0, i = 0; k < count; k++)
            {
                float want = k * apart;
                float piece;
                while (gone + (piece = Vector2.Distance(line[i], line[(i + 1) % line.Count])) < want && i < line.Count - 1) (gone, i) = (gone + piece, i + 1);
                at[k] = Vector2.Lerp(line[i], line[(i + 1) % line.Count], Math.Clamp((want - gone) / MathF.Max(piece, 1e-6f), 0f, 1f));
            }
            // The way out is evened out over about a metre to either side, or whatever falls there would be combed by every tooth of the edge.
            int smooth = Math.Clamp((int)MathF.Round(1f / apart), 1, Math.Max(count / 6, 1));
            for (int k = 0; k < count; k++)
            {
                Vector2 along = at[(k + smooth) % count] - at[(k - smooth + count) % count];
                along = along.LengthSquared() > 1e-8f ? Vector2.Normalize(along) : Vector2.UnitX;
                var out_ = new Vector2(along.Y, -along.X);
                var (x, y) = Within(at[k] - out_ * (0.4f * Cell));
                verges[first + k] = new Verge(at[k], out_, began + k * apart, apart, first, count, x, y);
            }
            first = end;
        }
        return (verges, total);
    }

    /// <summary>The cell of land that is nearest to a place at the edge.</summary>
    private (int X, int Y) Within(Vector2 at)
    {
        float px = at.X / Cell + Width * 0.5f - 0.5f, py = at.Y / Cell + Height * 0.5f - 0.5f, best = float.MaxValue;
        int column = (int)MathF.Round(px), row = (int)MathF.Round(py);
        var found = (column, row);
        for (int reach = 1; reach <= 3 && best == float.MaxValue; reach++)
            for (int y = row - reach; y <= row + reach; y++)
                for (int x = column - reach; x <= column + reach; x++)
                {
                    float away = (x - px) * (x - px) + (y - py) * (y - py);
                    if (away < best && Is(x, y)) (best, found) = (away, (x, y));
                }
        return found;
    }

    /// <summary>The edge of a land that fills its whole grid: the middles of the outermost cells, clockwise from the top left corner, with every corner on both of its sides.</summary>
    internal static Verge[] OfSquare(int width, int height, float cell)
    {
        var verges = new Verge[2 * (width + height)];
        for (int k = 0; k < verges.Length; k++)
        {
            var (x, y, out_) = k < width ? (k, 0, -Vector2.UnitY) : k < width + height ? (width - 1, k - width, Vector2.UnitX)
                : k < 2 * width + height ? (2 * width + height - 1 - k, height - 1, Vector2.UnitY) : (0, verges.Length - 1 - k, -Vector2.UnitX);
            verges[k] = new Verge(new Vector2((x + 0.5f - 0.5f * width) * cell, (y + 0.5f - 0.5f * height) * cell), out_, k * cell, cell, 0, verges.Length, x, y);
        }
        return verges;
    }
}
