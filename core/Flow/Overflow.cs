namespace SecretGame.Core.Flow;

/// <summary>
/// Remembers what went over the rim in the last few seconds, for every cell of it. Whatever falls past the rim left it a known
/// time ago and has only fallen since, so this is all that is needed to draw it: every surge can be seen going down.
/// </summary>
public sealed class Overflow
{
    /// <summary>How many steps are remembered: six seconds and a half.</summary>
    public const int Rows = 196;

    private readonly FlowGrid _grid;
    private readonly float[] _raw, _even, _deep, _high;
    /// <summary>For each place on the rim the ones on both sides of it whose fluid it is evened out with, and what makes a flow for every metre of the rim out of what left there in a step.</summary>
    private readonly int[] _before, _after;
    private readonly float[] _perSecond;
    private readonly long[] _lastFlow;
    private long _latest = -1;

    /// <summary>The rim is cut into pieces of so many cells, and what falls from each is drawn or left out as a whole.</summary>
    public const int PieceCells = 32;
    public int Pieces => _lastFlow.Length;

    /// <summary>Cells of rim, clockwise from the top left corner, as in <see cref="FlowGrid.RimNow"/>.</summary>
    public int Around => _grid.RimNow.Length;

    /// <summary>
    /// For each remembered step a row of rim cells, and for each of those four numbers: the flow in m² a second, how fast it left in
    /// m/s, and the heights of the fluid and of the ground there. The row of a step is its number modulo <see cref="Rows"/>.
    /// </summary>
    public readonly float[] Trail;

    public Overflow(FlowGrid grid)
    {
        _grid = grid;
        (_raw, _even, _deep, _high) = (new float[Around], new float[Around], new float[Around], new float[Around]);
        Trail = new float[Rows * Around * 4];
        _lastFlow = new long[Around / PieceCells];
        Array.Fill(_lastFlow, long.MinValue / 2);
        (_before, _after, _perSecond) = (new int[Around], new int[Around], new float[Around]);
        float cell = grid.Settings.CellSize;
        for (int k = 0; k < Around; k++)
        {
            Verge v = grid.Verges[k];
            // Not around the corner of a land that fills its grid: single cells would hang there like the teeth of a comb.
            bool square = grid.Brink == null;
            (_before[k], _after[k]) = (v.Along(k, -1), v.Along(k, 1));
            if (square && Side(_before[k]) != Side(k)) _before[k] = k;
            if (square && Side(_after[k]) != Side(k)) _after[k] = k;
            _perSecond[k] = cell * cell / (v.Apart * grid.Settings.StepSeconds);
        }
    }

    public ReadOnlySpan<float> Row(long step) => Trail.AsSpan((int)(step % Rows) * Around * 4, Around * 4);

    /// <summary>Whether anything that left a piece of the rim is still falling, as far as is remembered.</summary>
    public bool Falling(int piece) => _latest - _lastFlow[piece] < Rows;

    /// <summary>Whether anything that left the rim anywhere is still falling.</summary>
    public bool Any
    {
        get
        {
            foreach (long last in _lastFlow) if (_latest - last < Rows) return true;
            return false;
        }
    }

    /// <summary>Call after every step of the land.</summary>
    public void Record()
    {
        FlowGrid g = _grid;
        _latest = g.Watched;
        int n = Around;
        for (int k = 0; k < n; k++) _raw[k] = g.RimNow[k] * _perSecond[k];
        Even(_raw);
        // An edge that runs at a slant lets its fluid go in steps, so there it is evened out twice.
        if (g.Brink != null) Even(_raw);
        for (int k = 0; k < n; k++)
        {
            Verge v = g.Verges[k];
            int i = g.At(v.X, v.Y);
            (_high[k], _deep[k]) = (g.Ground[i], g.Depth[i]);
            if (_raw[k] <= 0f || g.Brink == null) continue;
            // Between the cells, as the surface is drawn there.
            float x = v.At.X / g.Settings.CellSize + 0.5f * g.Width - 0.5f, y = v.At.Y / g.Settings.CellSize + 0.5f * g.Height - 0.5f;
            (_high[k], _deep[k]) = (LandPicture.Smooth(g, g.Ground, x, y), MathF.Max(_deep[k], LandPicture.Smooth(g, g.Depth, x, y)));
        }
        if (g.Brink != null) Even(_deep);
        ReadOnlySpan<float> last = Row(g.Watched + Rows - 1);
        Span<float> row = Trail.AsSpan((int)(g.Watched % Rows) * n * 4, n * 4);
        for (int k = 0; k < n; k++)
        {
            float flow = _raw[k], fast = Math.Clamp(flow / MathF.Max(_deep[k], 0.05f), 0.4f, 9f), top = _high[k] + _deep[k];
            // What left a moment earlier falls right in front of it. If one were much faster than the other, the sheet would lie in pleats.
            if (last[4 * k] > 0f) (fast, top) = (float.Lerp(last[4 * k + 1], fast, 0.12f), float.Lerp(last[4 * k + 2], top, 0.25f));
            (row[4 * k], row[4 * k + 1], row[4 * k + 2], row[4 * k + 3]) = (flow, fast, top, _high[k]);
            if (flow > 1e-3f) _lastFlow[k / PieceCells] = g.Watched;
        }
    }

    /// <summary>Evens something out along the rim.</summary>
    private void Even(float[] what)
    {
        for (int k = 0; k < what.Length; k++) _even[k] = 0.5f * what[k] + 0.25f * what[_before[k]] + 0.25f * what[_after[k]];
        _even.CopyTo(what, 0);
    }

    private int Side(int k)
    {
        int w = _grid.Width, h = _grid.Height;
        return k < w ? 0 : k < w + h ? 1 : k < 2 * w + h ? 2 : 3;
    }
}
