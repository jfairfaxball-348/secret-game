using System.Runtime.InteropServices;

namespace SecretGame.Core.Flow;

/// <summary>
/// What is different for a land that ends before its grid does (see <see cref="Flow.Brink"/>).
///
/// Cells without land take part in every pass like all others. What keeps the fluid out of them is that the first row of them, the lips, is emptied after every part of a step, and what was in
/// them goes on the books as spilled. So the edge may run anywhere, and the passes need to know nothing about it. While fluid moves, the ground of a lip lies one cell lower than the lowest
/// land beside it. At all other times it goes on level with that land, and so does the row behind it, so that whoever looks between two cells at the edge sees no cliff there.
/// </summary>
public sealed partial class FlowGrid
{
    /// <summary>How high the ground of all cells far from any land is.</summary>
    public const float Nowhere = -48f;

    /// <summary>Where the land ends, or null if it fills the whole grid.</summary>
    public readonly Brink? Brink;

    /// <summary>1 for cells that are land and 0 for all others, or null if all are.</summary>
    private readonly float[]? _solid;
    private readonly Lip[] _lips = [];
    private readonly Beside _eddyX = new(), _eddyY = new();

    /// <summary>Cells beyond the edge, the nearest row first and then the next, and which cells before them they go on from.</summary>
    private readonly Beside _beyond = new();

    /// <summary>A cell beyond the edge into which fluid falls, up to four cells of land beside it, and between which two places of the edge it lies.</summary>
    private readonly record struct Lip(int Cell, int A, int B, int C, int D, int One, int Two, float Share);

    /// <summary>For each of some cells a few others, of which it is to be the average.</summary>
    private sealed class Beside
    {
        public readonly List<int> To = [], Ends = [], From = [];

        /// <summary>The same three lists, for reading quickly. The others of each begin where those of the one before end.</summary>
        public void All(out ReadOnlySpan<int> to, out ReadOnlySpan<int> ends, out ReadOnlySpan<int> from)
        {
            to = CollectionsMarshal.AsSpan(To);
            ends = CollectionsMarshal.AsSpan(Ends);
            from = CollectionsMarshal.AsSpan(From);
        }

        public void Add(int to, ReadOnlySpan<int> from)
        {
            To.Add(to);
            foreach (int f in from) From.Add(f);
            Ends.Add(From.Count);
        }
    }

    /// <summary>The edge, in as many places as <see cref="RimNow"/> has numbers and in the same order.</summary>
    public Verge[] Verges => _verges ??= Brink?.Verges ?? Brink.OfSquare(Width, Height, Settings.CellSize);
    private Verge[]? _verges;

    /// <summary>Whether a cell is land.</summary>
    public bool Is(int x, int y) => Brink?.Is(x, y) ?? ((uint)x < (uint)Width && (uint)y < (uint)Height);

    private float[] FindBrink(Brink brink)
    {
        if (brink.Width != Width || brink.Height != Height || MathF.Abs(brink.Cell - Settings.CellSize) > 1e-6f) throw new ArgumentException("This edge belongs to another grid.");
        if (Settings.Rim != Rim.Spill) throw new ArgumentException("Only a land that fills its grid can have walls.");
        var solid = new float[Ground.Length];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) solid[At(x, y)] = brink.Is(x, y) ? 1f : 0f;
        return solid;
    }

    private Lip[] FindLips(Brink brink, float[] solid)
    {
        var lips = new List<Lip>();
        Span<int> found = stackalloc int[4];
        for (int y = 1; y < Height - 1; y++)
            for (int x = 1; x < Width - 1; x++)
            {
                int i = At(x, y), many = 0;
                if (solid[i] > 0f) continue;
                foreach (int to in (ReadOnlySpan<int>)[i - 1, i + 1, i - Stride, i + Stride]) if (solid[to] > 0f) found[many++] = to;
                if (many == 0) continue;
                for (int k = many; k < 4; k++) found[k] = found[0];
                var (one, two, share) = brink.Beside(x, y);
                lips.Add(new Lip(i, found[0], found[1], found[2], found[3], one, two, share));
            }
        return [.. lips];
    }

    /// <summary>
    /// Pipes that only run through the void, but lie right beside one that does not. Motion there looks like that of their neighbours, so that the edge itself exerts no drag. The same is done along
    /// the edges of a grid that is all land.
    /// </summary>
    private void FindEddies(float[] solid)
    {
        Span<int> found = stackalloc int[4];
        foreach (var (eddies, back) in (ReadOnlySpan<(Beside, int)>)[(_eddyX, 1), (_eddyY, Stride)])
            for (int y = 1; y < Height - 1; y++)
                for (int x = 1; x < Width - 1; x++)
                {
                    int i = At(x, y), many = 0;
                    if (solid[i] + solid[i - back] > 0f) continue;
                    foreach (int to in (ReadOnlySpan<int>)[i - 1, i + 1, i - Stride, i + Stride]) if (solid[to] + solid[to - back] > 0f) found[many++] = to;
                    if (many > 0) eddies.Add(i, found[..many]);
                }
    }

    private void FindBeyond(float[] solid)
    {
        var known = (float[])solid.Clone();
        Span<int> found = stackalloc int[8];
        for (int row = 0; row < 2; row++)
        {
            int first = _beyond.To.Count;
            for (int y = 1; y < Height - 1; y++)
                for (int x = 1; x < Width - 1; x++)
                {
                    int i = At(x, y), many = 0;
                    if (known[i] > 0f) continue;
                    foreach (int to in (ReadOnlySpan<int>)[i - 1, i + 1, i - Stride, i + Stride]) if (known[to] > 0f) found[many++] = to;
                    // Corners count only where there is nothing else.
                    if (many == 0) foreach (int to in (ReadOnlySpan<int>)[i - Stride - 1, i - Stride + 1, i + Stride - 1, i + Stride + 1]) if (known[to] > 0f) found[many++] = to;
                    if (many > 0) _beyond.Add(i, found[..many]);
                }
            for (int n = first; n < _beyond.To.Count; n++) known[_beyond.To[n]] = 1f;
        }
    }

    /// <summary>Lets the ground go on beyond the edge as high as it is there.</summary>
    private void CarryGround()
    {
        _beyond.All(out var to, out var ends, out var from);
        for (int n = 0, k = 0; n < to.Length; n++)
        {
            float sum = 0f;
            int many = ends[n] - k;
            for (; k < ends[n]; k++) sum += Ground[from[k]];
            Ground[to[n]] = many == 1 ? sum : Quantise(sum / many);
        }
    }

    /// <summary>
    /// Lets a picture of the land go on beyond its edge, where it would show what is not there otherwise: so many numbers for each cell, row by row.
    /// </summary>
    public void CarryOn(Span<float> picture, int numbers)
    {
        _beyond.All(out var to, out var ends, out var from);
        for (int n = 0, begin = 0; n < to.Length; begin = ends[n++])
            for (int k = 0, p = Place(to[n]) * numbers; k < numbers; k++, p++)
            {
                float sum = 0f;
                for (int i = begin; i < ends[n]; i++) sum += picture[Place(from[i]) * numbers + k];
                picture[p] = sum / (ends[n] - begin);
            }
    }

    /// <summary>The number of a cell counted row by row, from its place in the arrays.</summary>
    private int Place(int i) => (i / Stride - 2) * Width + i % Stride - Pad;

    /// <summary>Before fluid moves: it has to fall over the edge.</summary>
    private void LowerLips()
    {
        float drop = Settings.CellSize;
        foreach (ref readonly Lip lip in _lips.AsSpan())
            Ground[lip.Cell] = MathF.Min(MathF.Min(Ground[lip.A], Ground[lip.B]), MathF.Min(Ground[lip.C], Ground[lip.D])) - drop;
    }

    private void CarryEddies()
    {
        Carry(FlowX, _eddyX);
        Carry(FlowY, _eddyY);

        static void Carry(float[] flow, Beside eddies)
        {
            eddies.All(out var to, out var ends, out var from);
            for (int n = 0, k = 0; n < to.Length; n++)
            {
                float sum = 0f;
                int many = ends[n] - k;
                for (; k < ends[n]; k++) sum += flow[from[k]];
                flow[to[n]] = sum / many;
            }
        }
    }

    /// <summary>What falls past the edge is hardly there, and would seem to race. As beyond the edge of a grid that is all land, it counts as still.</summary>
    private void StillLips()
    {
        foreach (ref readonly Lip lip in _lips.AsSpan()) Speed[lip.Cell] = AlongX[lip.Cell] = AlongY[lip.Cell] = 0f;
    }

    /// <summary>Takes whatever has fallen over the edge off the land and puts it on the books.</summary>
    private void EmptyLips()
    {
        foreach (ref readonly Lip lip in _lips.AsSpan())
        {
            float fluid = Depth[lip.Cell], silt = Silt[lip.Cell];
            if (fluid == 0f && silt == 0f) continue;
            Depth[lip.Cell] = Silt[lip.Cell] = 0f;
            RimNow[lip.One] += fluid * (1f - lip.Share);
            RimNow[lip.Two] += fluid * lip.Share;
            int stretch = lip.One / StretchCells;
            RimUnits[stretch] += (long)(fluid * PerUnit);
            RimSiltUnits[stretch] += (long)(silt * PerUnit);
        }
    }

    /// <summary>Lays down solid ground on a land that ends before its grid does, or anything else that has to be lost beyond the edge.</summary>
    private void ClearBeyond()
    {
        for (int i = 0; i < _solid!.Length; i++)
            if (_solid[i] == 0f) (Ground[i], Loose[i], Depth[i], Silt[i]) = (Nowhere, 0f, 0f, 0f);
        CarryGround();
    }

    /// <summary>Call after the ground was changed from outside, such as while a land is made.</summary>
    public void Settled()
    {
        if (_solid != null) ClearBeyond();
        LookUpHardness(0, 1);
    }
}
