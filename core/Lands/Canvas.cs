using System.Numerics;
using System.Runtime.CompilerServices;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>
/// A land while it is being made: heights and what else is known about every cell, before there is a <see cref="FlowGrid"/>. Rivers and machines are pressed into it one after the other.
/// </summary>
internal sealed class Canvas
{
    public const int Size = 256;
    public const float Cell = 100f / Size;

    public readonly Brink Brink;
    public readonly Rng Rng;
    /// <summary>Of every cell: the height of the ground, how much of it is loose, up to where fluid stands, by how much its rock is tougher, and by how much it lifts the beds.</summary>
    public readonly float[] High = new float[Size * Size], Loose = new float[Size * Size], Level = new float[Size * Size], Tough = new float[Size * Size], Bend = new float[Size * Size];
    /// <summary>How far it is to the nearest river, in metres, as far as that matters.</summary>
    public readonly float[] River = new float[Size * Size];
    /// <summary>What wells up, what drains away and what stands about, to be put there once the ground is done.</summary>
    public readonly List<(Vector2 At, float Radius, float Rate)> Springs = [], Drains = [];

    /// <summary>Only for <see cref="Carve"/>: of every cell how far the nearest place on the line is, how high the bed is there, how wide half of it, and how much deeper it is in the middle.</summary>
    private readonly float[] _near = new float[Size * Size], _low = new float[Size * Size], _half = new float[Size * Size], _pit = new float[Size * Size];
    private readonly List<int> _touched = [];

    public Canvas(Brink brink, Rng rng)
    {
        Array.Fill(_near, float.MaxValue);
        (Brink, Rng) = (brink, rng);
        Array.Fill(Level, float.MinValue);
        Array.Fill(Tough, 1f);
        Array.Fill(River, 99f);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Metres(int cell) => (cell + 0.5f) * Cell - 50f;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CellAt(float metres) => Math.Clamp((int)MathF.Floor((metres + 50f) / Cell), 0, Size - 1);
    public static int At(Vector2 at) => CellAt(at.Y) * Size + CellAt(at.X);
    public static Vector2 Middle(int i) => new(Metres(i % Size), Metres(i / Size));

    public bool Is(int i) => Brink.Inside[i] > 0f;

    public delegate void Touch(int i, float x, float z, float away);

    /// <summary>Goes over all cells within a circle. "away" is how far they are from its middle.</summary>
    public void Around(Vector2 at, float radius, Touch touch)
    {
        int left = CellAt(at.X - radius), right = CellAt(at.X + radius), top = CellAt(at.Y - radius), bottom = CellAt(at.Y + radius);
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                float mx = Metres(x), mz = Metres(y), away = Length(mx - at.X, mz - at.Y);
                if (away <= radius) touch(y * Size + x, mx, mz, away);
            }
    }

    /// <summary>Brings the ground within a circle to a height. Its border is as wide as "soft" to either side, and nothing is as round as if it had been turned.</summary>
    public void To(Vector2 at, float radius, float soft, Func<float, float, float> height, uint noise, float bent = 0.14f)
    {
        Around(at, (radius + soft) * (1f + 1.2f * bent), (i, x, z, away) =>
        {
            float share = 1f - Ease(radius - soft, radius + soft, away * (1f + bent * Rough(x, z, 7f, noise, 2)));
            if (share > 0f) High[i] += (height(x, z) - High[i]) * share;
        });
    }

    public void To(Vector2 at, float radius, float soft, float height, uint noise, float bent = 0.14f) => To(at, radius, soft, (_, _) => height, noise, bent);

    /// <summary>Makes the rock around a place tougher, so that it keeps its shape for a while.</summary>
    public void Harden(Vector2 at, float radius, float soft, float times) =>
        Around(at, radius + soft, (i, _, _, away) => Tough[i] = MathF.Max(Tough[i], 1f + (times - 1f) * (1f - Ease(radius - soft, radius + soft, away))));

    /// <summary>Fills everything around a place that is lower than a level.</summary>
    public void Fill(Vector2 at, float radius, float level) => Around(at, radius, (i, _, _, _) => { if (High[i] < level) Level[i] = MathF.Max(Level[i], level); });

    /// <summary>The ground between the cells, near enough.</summary>
    public float HighAt(Vector2 at)
    {
        float px = Math.Clamp((at.X + 50f) / Cell - 0.5f, 0f, Size - 1.001f), pz = Math.Clamp((at.Y + 50f) / Cell - 0.5f, 0f, Size - 1.001f);
        int x = (int)px, y = (int)pz, i = y * Size + x;
        float fx = px - x, fz = pz - y;
        return (High[i] * (1f - fx) + High[i + 1] * fx) * (1f - fz) + (High[i + Size] * (1f - fx) + High[i + Size + 1] * fx) * fz;
    }

    // ---- rivers ----------------------------------------------------------------------------------------

    /// <summary>
    /// Cuts a bed for a river along a line, always downhill, and lets some fluid into it. Where the ground falls the bed falls with it, so a ledge makes a fall. Where the ground rises, it cuts through.
    /// Returns the line and how high the bed is along it.
    /// </summary>
    /// <param name="sill">If it begins in a lake: how high its bed is where it leaves that.</param>
    public (List<Vector2> Line, float[] Bed) Carve(IReadOnlyList<Vector2> through, float wide, float deep, float wall, float full, float winds, uint noise, float? sill = null, float falls = 0.012f)
    {
        const float apart = 0.5f;
        List<Vector2> line = Curve(through, apart);
        if (winds > 0f)
        {
            var bent = new List<Vector2>(line);
            for (int k = 1; k < line.Count - 1; k++)
            {
                Vector2 along = Vector2.Normalize(line[k + 1] - line[k - 1] + new Vector2(1e-5f, 0f));
                float room = MathF.Min(1f, MathF.Min(k, line.Count - 1 - k) * apart / 6f);
                bent[k] = line[k] + new Vector2(-along.Y, along.X) * (winds * room * 1.6f * Rough(line[k].X, line[k].Y, 11f, noise, 2));
            }
            line = Curve(bent, apart);
        }
        var bed = new float[line.Count];
        float last = sill ?? HighAt(line[0]) - 0.5f * deep;
        bool left = sill == null;
        // One that comes from a lake lies just as deep as its sill at first.
        float under = sill == null ? 1f : 0f;
        for (int k = 0; k < line.Count; k++)
        {
            float ground = HighAt(line[k]);
            if (left && k > 0)
            {
                under = MathF.Min(under + apart / 5f, 1f);
                last = MathF.Min(last - falls * Vector2.Distance(line[k], line[k - 1]), ground - deep * under);
            }
            left |= ground >= sill;
            bed[k] = last;
        }

        // Nowhere is it as wide as anywhere else, and at the foot of a fall there is a pool.
        var halves = new float[line.Count];
        var pits = new float[line.Count];
        for (int k = 0; k < line.Count; k++)
        {
            halves[k] = 0.5f * wide * (1f + 0.55f * Rough(line[k].X, line[k].Y, 8f, noise + 5, 2));
            float fell = bed[Math.Max(0, k - 3)] - bed[k];
            if (fell < 1f) continue;
            for (int n = 0; n < 8 && k + n < line.Count; n++) pits[k + n] = MathF.Max(pits[k + n], MathF.Min(0.4f * fell, 1.1f) * (1f - n / 8f));
        }

        _touched.Clear();
        for (int k = 0; k < line.Count; k++)
        {
            float half = halves[k] * (1f + 0.35f * pits[k]), low = bed[k], pit = pits[k], reach = half + 1.5f + MathF.Max(HighAt(line[k]) - low, 0f) / wall + 1f;
            Around(line[k], MathF.Min(reach, 16f), (i, _, _, far) =>
            {
                if (_near[i] == float.MaxValue) _touched.Add(i);
                if (far < _near[i]) (_near[i], _low[i], _half[i], _pit[i]) = (far, low, half, pit);
            });
        }
        foreach (int i in _touched)
        {
            float far = _near[i], half = _half[i], low = _low[i], in_ = far / half;
            float side = far < half ? (0.3f * deep + _pit[i]) * in_ * in_ - _pit[i] : 0.3f * deep + wall * (far - half);
            High[i] = MathF.Min(High[i], Lower(High[i], low + side, 0.35f));
            River[i] = MathF.Min(River[i], MathF.Max(far - half + 0.5f * wide, 0f));
            if (far < half * 1.25f) Level[i] = MathF.Max(Level[i], low + full);
            if (far < half + 2f) Tough[i] = MathF.Max(Tough[i], 2.5f);
            _near[i] = float.MaxValue;
        }
        return (line, bed);
    }

    /// <summary>The lowest place about another.</summary>
    public Vector2 Lowest(Vector2 at, float radius)
    {
        int best = At(at);
        float low = float.MaxValue;
        Around(at, radius, (i, _, _, _) => { if (Brink.Inside[i] > 3f && High[i] < low) (low, best) = (High[i], i); });
        return Middle(best);
    }

    /// <summary>
    /// For every cell the lowest level at which fluid would find its way from there to an edge, and the next cell on that way, or -1 at the edge itself.
    /// </summary>
    public (float[] Spill, int[] Next) Ways()
    {
        var spill = new float[Size * Size];
        var next = new int[Size * Size];
        Array.Fill(spill, float.MaxValue);
        Array.Fill(next, -2);
        var open = new PriorityQueue<int, float>();
        for (int i = 0; i < spill.Length; i++)
        {
            if (!Is(i) || Is(i - 1) && Is(i + 1) && Is(i - Size) && Is(i + Size)) continue;
            (spill[i], next[i]) = (High[i], -1);
            open.Enqueue(i, High[i]);
        }
        foreach (var (at, _, _) in Drains)
        {
            int i = At(at);
            (spill[i], next[i]) = (High[i], -1);
            open.Enqueue(i, High[i]);
        }
        while (open.TryDequeue(out int i, out float level))
        {
            if (level > spill[i]) continue;
            for (int n = 0; n < 8; n++)
            {
                int j = i + (n switch { 0 => -1, 1 => 1, 2 => -Size, 3 => Size, 4 => -Size - 1, 5 => -Size + 1, 6 => Size - 1, _ => Size + 1 });
                if (!Is(j)) continue;
                // It rises by next to nothing from cell to cell, so that there is a shortest way over level ground too.
                float up = MathF.Max(High[j], level + (n < 4 ? 0.0002f : 0.0003f));
                if (up >= spill[j]) continue;
                (spill[j], next[j]) = (up, i);
                open.Enqueue(j, up);
            }
        }
        return (spill, next);
    }

    /// <summary>The way that fluid would take from a place to the nearest river or edge, with a place every few metres, ready for <see cref="Carve"/>.</summary>
    public List<Vector2> Down(Vector2 from, float clear)
    {
        int[] next = Ways().Next;
        var way = new List<Vector2> { from };
        int at = At(from), steps = 0;
        while (at >= 0 && next[at] >= 0)
        {
            at = next[at];
            Vector2 here = Middle(at);
            if (++steps % 9 == 0 && Vector2.Distance(here, way[^1]) > 2f) way.Add(here);
            if (River[at] < 1f && Vector2.Distance(here, from) > clear) { way.Add(here); return way; }
        }
        if (at < 0) return way;
        // On over the edge, so that the bed goes right through it.
        Vector2 end = Middle(at), out_ = -Brink.Inwards(end.X, end.Y);
        way.Add(end);
        way.Add(end + out_ * 2.5f);
        return way;
    }

    /// <summary>Fills every hollow through which one of these lines goes, up to where it runs over, unless that would be too deep.</summary>
    public void Brim(IEnumerable<Vector2> line, float most)
    {
        float[] spill = Ways().Spill;
        var open = new Stack<int>();
        foreach (Vector2 at in line)
        {
            int start = At(at);
            float level = spill[start];
            if (!Is(start) || level - High[start] < 0.12f || level - High[start] > most || Level[start] >= level) continue;
            open.Push(start);
            while (open.TryPop(out int i))
            {
                if (!Is(i) || Level[i] >= level || High[i] >= level || MathF.Abs(spill[i] - level) > 0.25f) continue;
                Level[i] = level;
                open.Push(i - 1); open.Push(i + 1); open.Push(i - Size); open.Push(i + Size);
            }
        }
    }
}
