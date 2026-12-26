using System.Numerics;
using System.Runtime.InteropServices;

namespace SecretGame.Core.Flow;

/// <summary>
/// The shadow that a land casts on itself: for every cell, how high the shadow stands there, and how far away is what casts it.
/// A place is lit when it lies above that height, so one map does for the ground, the fluid and anything that stands on them.
///
/// It is worked out in one sweep away from the sun. Each row takes over the shadow of the row before, a little lower, or starts
/// a new one where the land itself is higher. That costs almost nothing, while drawing a height grid of this size into the
/// engine's own shadow pictures cost 2.8 ms of every frame. The edges come out softer the further they are from what casts them.
/// Nothing in the simulation depends on it.
/// </summary>
public sealed class Shade
{
    private const float None = -1000f;

    private readonly FlowGrid _grid;
    private readonly float[] _top, _far;
    private readonly int _aside, _rowStep;
    private readonly float _share, _drop, _away;

    /// <summary>For each cell of the grid, in its own order.</summary>
    public readonly float[] Height, Far;

    /// <param name="grid">The land.</param>
    /// <param name="x">Towards the sun along the rows,</param>
    /// <param name="y">and down the rows. The sun must stand more over the end of the columns than over that of the rows.</param>
    /// <param name="rise">How high it stands: metres up for each metre along the ground.</param>
    public Shade(FlowGrid grid, float x, float y, float rise)
    {
        if (MathF.Abs(x) > MathF.Abs(y) * 1.5f) throw new ArgumentException("The sun has to stand more over y than over x.");
        _grid = grid;
        (_top, _far, Height, Far) = (new float[grid.Depth.Length], new float[grid.Depth.Length], new float[grid.Depth.Length], new float[grid.Depth.Length]);
        Array.Fill(_top, None);
        Array.Fill(Height, None);
        float aside = x / MathF.Abs(y);
        _aside = (int)MathF.Floor(aside);
        _share = aside - _aside;
        _rowStep = Math.Sign(y);
        _away = grid.Settings.CellSize * MathF.Sqrt(1f + aside * aside);
        _drop = _away * rise;
    }

    public void Update()
    {
        FlowGrid g = _grid;
        int first = _rowStep > 0 ? g.Height - 1 : 0;
        var drop = new Vector<float>(_drop);
        var away = new Vector<float>(_away);
        var share = new Vector<float>(_share);
        ref float grounds = ref MemoryMarshal.GetArrayDataReference(g.Ground);
        ref float depths = ref MemoryMarshal.GetArrayDataReference(g.Depth);
        ref float tops = ref MemoryMarshal.GetArrayDataReference(_top);
        ref float fars = ref MemoryMarshal.GetArrayDataReference(_far);
        for (int k = 0; k < g.Height; k++)
        {
            int row = g.At(0, first - k * _rowStep), before = row + _rowStep * g.Stride + _aside;
            for (int x = 0; x < g.Width; x += Vector<float>.Count)
            {
                Vector<float> height = new(None), far = Vector<float>.Zero;
                if (k > 0)
                {
                    var a = Vector.LoadUnsafe(ref tops, (nuint)(before + x));
                    var b = Vector.LoadUnsafe(ref tops, (nuint)(before + x + 1));
                    var farA = Vector.LoadUnsafe(ref fars, (nuint)(before + x));
                    height = a + (b - a) * share - drop;
                    far = farA + (Vector.LoadUnsafe(ref fars, (nuint)(before + x + 1)) - farA) * share + away;
                }
                var surface = Vector.LoadUnsafe(ref grounds, (nuint)(row + x)) + Vector.LoadUnsafe(ref depths, (nuint)(row + x));
                var over = Vector.GreaterThan(surface, height);
                height.CopyTo(Height, row + x);
                far.CopyTo(Far, row + x);
                Vector.Max(surface, height).CopyTo(_top, row + x);
                Vector.ConditionalSelect(over, Vector<float>.Zero, far).CopyTo(_far, row + x);
            }
        }
    }

    /// <summary>Two numbers for each cell, row by row: height and distance.</summary>
    public void Write(Span<float> into)
    {
        for (int y = 0, p = 0; y < _grid.Height; y++)
        {
            int row = _grid.At(0, y);
            for (int i = row; i < row + _grid.Width; i++, p += 2) (into[p], into[p + 1]) = (Height[i], Far[i]);
        }
    }
}
