using System.Numerics;
using System.Runtime.CompilerServices;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>
/// Where somebody of a certain weight can get to on a land, on their own feet and by jumping, and from where. It knows the same rules as <see cref="Body"/>, only coarser: how steep a slope still holds
/// them, how high a ledge they get up, how far they jump, and that they slide down whatever is too steep. It is asked for places 0.78 m apart.
/// It is careful rather than bold: what it says can be reached, a bot reaches.
/// </summary>
public sealed class Reach
{
    /// <summary>One place for every second cell.</summary>
    private const int Each = 2;
    /// <summary>As far as a jump is looked at, in places.</summary>
    private const int Far = 5;

    private static readonly (int X, int Z, float Length, int Parts)[] Around = (
        from z in Enumerable.Range(-Far, 2 * Far + 1) from x in Enumerable.Range(-Far, 2 * Far + 1)
        where (x != 0 || z != 0) && x * x + z * z <= Far * Far
        orderby x * x + z * z
        select (x, z, Length(x, z), Math.Max(Math.Abs(x), Math.Abs(z)))).ToArray();

    public int Size { get; }
    /// <summary>Metres from one place to the next.</summary>
    public float Apart { get; }
    public float Weight { get; }

    /// <summary>How high whatever carries them is at each place, whether there is land, and whether they can stand there.</summary>
    private readonly float[] _high;
    private readonly bool[] _is, _stands;
    private readonly Vector2[] _slope;
    private readonly float _grip, _ledge, _speed, _jump, _rising, _falling, _half;

    public Reach(FlowGrid grid, float weight, BodyTuning? tuning = null)
    {
        BodyTuning t = tuning ?? BodyTuning.Default;
        float cell = grid.Settings.CellSize;
        (Size, Apart, Weight, _half) = (grid.Width / Each, cell * Each, weight, 0.5f * grid.Width * cell);
        (_grip, _speed, _jump, _rising, _falling) = (0.94f * t.Grip.At(weight), t.AirSpeed.At(weight), t.Jump.At(weight), t.Rising.At(weight), t.Falling.At(weight));
        // Whoever is not heavy gets up more than one jump, for they kick themselves off the face and jump again.
        _ledge = new ByWeight(4.6f, 3.8f, 1.5f).At(weight);
        float draft = t.Draft.At(weight);
        (_high, _is, _stands, _slope) = (new float[Size * Size], new bool[Size * Size], new bool[Size * Size], new Vector2[Size * Size]);
        float[] ground = grid.Ground, depth = grid.Depth;
        for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                int i = z * Size + x, c = grid.At(x * Each, z * Each), over = grid.At(0, 1) - grid.At(0, 0);
                if (x == 0 || z == 0 || x == Size - 1 || z == Size - 1 || grid.Brink is { } brink && brink.Inside[z * Each * grid.Width + x * Each] < 0.5f) continue;
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                float High(int k) => ground[k] + MathF.Max(depth[k] - draft, 0f);
                _is[i] = true;
                _high[i] = 0.5f * High(c) + 0.125f * (High(c - 1) + High(c + 1) + High(c - over) + High(c + over));
                _slope[i] = new Vector2(High(c + 1) - High(c - 1), High(c + over) - High(c - over)) / (2f * cell);
                _stands[i] = _slope[i].LengthSquared() <= _grip * _grip;
            }
    }

    public bool Is(int i) => _is[i];
    /// <summary>Whether somebody can stand there without sliding.</summary>
    public bool Stands(int i) => _stands[i];
    public int At(Vector2 at) => Math.Clamp((int)MathF.Round((at.Y + _half) / Apart - 0.25f), 0, Size - 1) * Size + Math.Clamp((int)MathF.Round((at.X + _half) / Apart - 0.25f), 0, Size - 1);
    public Vector2 Middle(int i) => new((i % Size + 0.25f) * Apart - _half, (i / Size + 0.25f) * Apart - _half);

    /// <summary>The place nearest to another at which one can stand, or -1.</summary>
    public int Near(Vector2 at, float within = 4f)
    {
        int best = -1, middle = At(at), reach = (int)(within / Apart) + 1;
        float least = within * within;
        for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                int px = middle % Size + x, pz = middle / Size + z, i = pz * Size + px;
                if ((uint)px >= (uint)Size || (uint)pz >= (uint)Size || !_stands[i]) continue;
                float far = Vector2.DistanceSquared(Middle(i), at);
                if (far < least) (least, best) = (far, i);
            }
        return best;
    }

    /// <summary>Whether somebody gets from one place straight to another, which lies so many places further on.</summary>
    private bool Can(int from, int to, in (int X, int Z, float Length, int Parts) step)
    {
        float far = step.Length * Apart, rise = _high[to] - _high[from];
        bool next = step.Parts == 1;
        if (!_stands[from])
        {
            // They slide down, and have no say in where.
            Vector2 slope = _slope[from];
            return next && rise < 0f && slope.X * step.X + slope.Y * step.Z < -0.6f * step.Length * slope.Length();
        }
        if (next && (_stands[to] ? rise <= _grip * far : rise < 0f)) return true;
        if (!_stands[to] || rise > _ledge) return false;
        // Jumping: how far they get until they are down there.
        float up = MathF.Min(rise, _jump), air = MathF.Sqrt(2f * _jump / _rising) + MathF.Sqrt(2f * (_jump - up) / _falling);
        if (far > 0.65f * _speed * air) return false;
        // Nothing that is higher than they get may stand in between.
        float most = _high[from] + MathF.Min(_ledge, _jump);
        for (int k = 1; k < step.Parts; k++)
        {
            int c = from + (int)MathF.Round(k * step.X / (float)step.Parts) + (int)MathF.Round(k * step.Z / (float)step.Parts) * Size;
            if (_is[c] && _high[c] > most) return false;
        }
        return true;
    }

    /// <summary>All places that can be reached from one, or from which that one can be reached. For each also how many steps it is there, or -1.</summary>
    public int[] From(int start, bool backwards = false)
    {
        var steps = new int[Size * Size];
        Array.Fill(steps, -1);
        if (start < 0 || !_is[start]) return steps;
        var open = new Queue<int>();
        steps[start] = 0;
        open.Enqueue(start);
        while (open.TryDequeue(out int i))
        {
            int x = i % Size, z = i / Size;
            foreach (ref readonly var step in Around.AsSpan())
            {
                int px = x + step.X, pz = z + step.Z, j = pz * Size + px;
                if ((uint)px >= (uint)Size || (uint)pz >= (uint)Size || steps[j] >= 0 || !_is[j]) continue;
                if (backwards ? !Can(j, i, (-step.X, -step.Z, step.Length, step.Parts)) : !Can(i, j, step)) continue;
                steps[j] = steps[i] + 1;
                open.Enqueue(j);
            }
        }
        return steps;
    }

    /// <summary>
    /// How far the way is from one place to every other that can be reached, in metres, or infinite. Jumps count as much as twice their length, so that whoever follows it walks where they can.
    /// </summary>
    /// <param name="backwards">The way from every other place to this one.</param>
    /// <param name="next">For every place the one before it on that way: backwards, that is where to go next.</param>
    public float[] Ways(int start, bool backwards, out int[] next)
    {
        var ways = new float[Size * Size];
        next = new int[Size * Size];
        Array.Fill(ways, float.PositiveInfinity);
        Array.Fill(next, -1);
        if (start < 0 || !_is[start]) return ways;
        var open = new PriorityQueue<int, float>();
        ways[start] = 0f;
        open.Enqueue(start, 0f);
        while (open.TryDequeue(out int i, out float gone))
        {
            if (gone > ways[i]) continue;
            int x = i % Size, z = i / Size;
            foreach (ref readonly var step in Around.AsSpan())
            {
                int px = x + step.X, pz = z + step.Z, j = pz * Size + px;
                if ((uint)px >= (uint)Size || (uint)pz >= (uint)Size || !_is[j]) continue;
                float way = gone + step.Length * Apart * (step.Parts == 1 ? 1f : 2f) + (_stands[j] ? 0f : 1f);
                if (way >= ways[j] || (backwards ? !Can(j, i, (-step.X, -step.Z, step.Length, step.Parts)) : !Can(i, j, step))) continue;
                (ways[j], next[j]) = (way, i);
                open.Enqueue(j, way);
            }
        }
        return ways;
    }
}
