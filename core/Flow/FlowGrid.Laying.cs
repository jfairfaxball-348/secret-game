using System.Buffers;

namespace SecretGame.Core.Flow;

/// <summary>One cell of a land as somebody finds it who wants to change it. Metres, from the middle of the land.</summary>
/// <param name="Speed">How fast the fluid runs there, in m/s.</param>
/// <param name="Inside">How far it is from there to the edge.</param>
public readonly record struct Spot(float X, float Z, float Ground, float Depth, float Speed, float Inside)
{
    public float Surface => Ground + Depth;
    /// <summary>It can stay as it is.</summary>
    public Ask As => new(Ground, Ground, Ground);
}

/// <summary>How high the ground is wanted somewhere.</summary>
/// <param name="Low">Whatever is missing elsewhere may be dug out here, down to this.</param>
/// <param name="High">Whatever is left over elsewhere may be heaped up here, as high as this.</param>
/// <param name="Rank">If there is not enough to fill everything, this is filled before whatever has a higher one. So some of it gets done, and not a little of all of it.</param>
public readonly record struct Ask(float Height, float Low, float High, float Rank = 0f)
{
    /// <summary>It is to be so high, and no other.</summary>
    public static Ask To(float height, float rank = 0f) => new(height, height, height, rank);
}

public sealed partial class FlowGrid
{
    /// <summary>The hardest that a whole column can be.</summary>
    private const float Toughest = 60f;

    /// <summary>
    /// Ground is moved by hands that have time. It is taken from where it stands higher than it should, and packed where it lies lower. What is missing is dug where that does no harm, and what is left
    /// over is heaped up where there is room for it. Nothing is lost on the way and nothing is added: if there is too little, only what comes first is filled, and if there is no room, less is dug.
    /// </summary>
    /// <param name="x0">The corners of the square it is about, in cells.</param>
    /// <param name="firm">What was dug or laid is at least this hard afterwards, so that it stands for a while.</param>
    /// <param name="over">Whether what finds no room goes over the nearest edge with the fluid, instead of staying where it was. It is counted with the silt that does.</param>
    /// <returns>How many units were moved.</returns>
    public long Lay(float x0, float y0, float x1, float y1, Func<Spot, Ask> wants, float firm, bool over = false)
    {
        int left = Math.Clamp((int)MathF.Floor(x0), 1, Width - 2), right = Math.Clamp((int)MathF.Ceiling(x1), 1, Width - 2);
        int top = Math.Clamp((int)MathF.Floor(y0), 1, Height - 2), bottom = Math.Clamp((int)MathF.Ceiling(y1), 1, Height - 2);
        int wide = right - left + 1, n = wide * (bottom - top + 1);
        if (wide <= 0 || n <= 0) return 0;
        // Of every cell: what has to be added, or taken away if that is below zero, and after that what could be as well.
        int[] has = ArrayPool<int>.Shared.Rent(n), may = ArrayPool<int>.Shared.Rent(n), which = ArrayPool<int>.Shared.Rent(n);
        float[] rank = ArrayPool<float>.Shared.Rent(n);
        try
        {
            long above = 0, below = 0, room = 0, pits = 0;
            int low = 0;
            float cell = Settings.CellSize;
            for (int y = top, k = 0; y <= bottom; y++)
                for (int x = left; x <= right; x++, k++)
                {
                    has[k] = may[k] = 0;
                    if (Void(x, y)) continue;
                    int i = At(x, y);
                    float ground = Ground[i], inside = Brink?.Inside[y * Width + x] ?? cell * Math.Min(Math.Min(x, Width - 1 - x), Math.Min(y, Height - 1 - y));
                    Ask wish = wants(new Spot((x - 0.5f * (Width - 1)) * cell, (y - 0.5f * (Height - 1)) * cell, ground, Depth[i], Speed[i], inside));
                    // Most places stay as they are.
                    if (wish.Height == ground && wish.Low == ground && wish.High == ground && ground >= 0.5f) continue;
                    // Never down to nothing: under the ground there is no more ground.
                    int Units(float height) => (int)((MathF.Max(height, 0.5f) - Ground[i]) * PerUnit);
                    int to = Units(wish.Height);
                    // Right at an edge nothing can be heaped up. But it can be cut.
                    bool edge = Outermost(x, y);
                    if (edge) to = Math.Min(to, 0);
                    has[k] = to;
                    if (to < 0) above -= to;
                    else if (to > 0)
                    {
                        below += to;
                        (rank[low], which[low++]) = (wish.Rank, k);
                    }
                    if (wish.High > wish.Height && to >= 0 && !edge) room += may[k] = Math.Max(Units(wish.High) - to, 0);
                    else if (wish.Low < wish.Height && to <= 0) pits -= may[k] = Math.Min(Units(wish.Low) - to, 0);
                }
            long more = Math.Min(Math.Max(below - above, 0), pits), dug = over ? above + more : Math.Min(above + more, below + room);
            long must = Math.Min(dug, above), filled = Math.Min(dug, below), heaped = Math.Min(dug - filled, room);
            if (dug == 0) return 0;
            if (dug - filled - heaped is > 0 and var gone) RimSiltUnits[NearestStretch(0.5f * (x0 + x1), 0.5f * (y0 + y1))] += gone;
            // As in Pour: each gets the difference between two running totals, so the parts always add up to the whole.
            Share high = new(must, above), pit = new(dug - must, pits), spare = new(heaped, room);
            if (filled < below)
            {
                Array.Sort(rank, which, 0, low);
                long rest = filled;
                // Those with the same rank share what there is for them.
                for (int i = 0, next; i < low; i = next)
                {
                    long all = 0;
                    for (next = i; next < low && rank[next] == rank[i]; next++) all += has[which[next]];
                    Share among = new(Math.Min(rest, all), all);
                    rest -= Math.Min(rest, all);
                    for (int j = i; j < next; j++) has[which[j]] = (int)among.Of(has[which[j]]);
                }
            }
            for (int y = top, k = 0; y <= bottom; y++)
                for (int x = left; x <= right; x++, k++)
                {
                    if (has[k] == 0 && may[k] == 0) continue;
                    int i = At(x, y);
                    long change = has[k] < 0 ? -high.Of(-has[k]) : has[k];
                    change += may[k] < 0 ? -pit.Of(-may[k]) : spare.Of(may[k]);
                    if (change == 0) continue;
                    if (change < 0) Loose[i] -= Math.Min((long)(Loose[i] * PerUnit), -change) * Unit;
                    Ground[i] += change * Unit;
                    float hard = Layers.At(i, Ground[i] - Loose[i]);
                    if (hard < firm && hard > 0f) Layers.Tough[i] = Layers.Quantise(MathF.Min(Layers.Tough[i] * firm / hard, Toughest));
                    Hardness[i] = Layers.At(i, Ground[i] - Loose[i]);
                }
            return dug;
        }
        finally
        {
            ArrayPool<int>.Shared.Return(has);
            ArrayPool<int>.Shared.Return(may);
            ArrayPool<int>.Shared.Return(which);
            ArrayPool<float>.Shared.Return(rank);
        }
    }

    /// <summary>Divides so much among many who want so much altogether.</summary>
    private struct Share(long all, long wanted)
    {
        private long _soFar, _given;

        public long Of(long wants)
        {
            if (wanted == 0) return 0;
            _soFar += wants;
            long upToHere = (long)((Int128)all * _soFar / wanted), part = upToHere - _given;
            _given = upToHere;
            return part;
        }
    }
}
