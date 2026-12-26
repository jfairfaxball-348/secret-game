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
    private readonly float[] _raw;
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
        _raw = new float[Around];
        Trail = new float[Rows * Around * 4];
        _lastFlow = new long[Around / PieceCells];
        Array.Fill(_lastFlow, long.MinValue / 2);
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
        _latest = g.Steps;
        float perSecond = g.Settings.CellSize / g.Settings.StepSeconds;
        int n = Around;
        for (int k = 0; k < n; k++) _raw[k] = g.RimNow[k] * perSecond;
        Span<float> row = Trail.AsSpan((int)(g.Steps % Rows) * n * 4, n * 4);
        for (int k = 0; k < n; k++)
        {
            var (x, y) = g.RimCell(k);
            int i = g.At(x, y);
            // Evened out along the rim, but not around a corner: single cells would hang there like the teeth of a comb.
            bool first = k == 0 || Side(k - 1) != Side(k), last = k == n - 1 || Side(k + 1) != Side(k);
            float flow = 0.5f * _raw[k] + 0.25f * _raw[first ? k : k - 1] + 0.25f * _raw[last ? k : k + 1];
            row[4 * k] = flow;
            row[4 * k + 1] = Math.Clamp(flow / MathF.Max(g.Depth[i], 0.05f), 0.4f, 9f);
            row[4 * k + 2] = g.Ground[i] + g.Depth[i];
            row[4 * k + 3] = g.Ground[i];
            if (flow > 1e-3f) _lastFlow[k / PieceCells] = g.Steps;
        }
    }

    private int Side(int k)
    {
        int w = _grid.Width, h = _grid.Height;
        return k < w ? 0 : k < w + h ? 1 : k < 2 * w + h ? 2 : 3;
    }
}
