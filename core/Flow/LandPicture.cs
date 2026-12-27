using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SecretGame.Core.Flow;

/// <summary>
/// What a renderer needs to know about a land at one moment: ground height, depth of fluid, silt and speed for every cell.
///
/// The depth is the one to draw, not the true one, and its zero is the edge of what is seen. A cell is much larger than a pixel, so
/// everything depends on where between two cells that edge lies. It has to be right in two ways that pull against each other:
///
/// - A still lake must end in a smooth line, not in a staircase of cells. So where the ground rises out of the fluid, a dry cell gets a
///   negative depth: how far the surface of the fluid beside it, carried on level, passes under the ground there.
/// - The front of a stream must glide, not hop from cell to cell. The fluid tapers off towards a front like the square of the way, so
///   the root of the depth is what runs straight through it, and goes on below zero in the dry cells ahead. How full the last wet cell
///   is then says how far the front has come.
/// </summary>
public sealed class LandPicture
{
    /// <summary>
    /// Fluid that hardly moves is not drawn when it is thinner than this, in metres, and this much more for every metre in a metre
    /// that the ground slopes. Fast fluid is drawn however thin it is, or falls would vanish.
    /// </summary>
    private const float Film = 0.025f, FilmOnSlope = 0.02f;

    /// <summary>How much less deep each cell beyond a front counts than the one behind it. Anything from half of this to twice glides as well.</summary>
    private const float Ahead = 0.06f;

    /// <summary>
    /// Whether an edge is a front or the shore of a lake is told by how much the ground rises from the fluid to the dry cell, in metres:
    /// up to the first it is all front, from the second on all shore.
    /// </summary>
    private const float RiseOfFront = 0.04f, RiseOfShore = 0.2f;

    /// <summary>Its skin holds the fluid back until it stands this high over dry ground. A shore creeps on during that time instead of waiting.</summary>
    private const float Skin = 0.08f;

    /// <summary>
    /// Beside thin fluid on a slope, the level surface would pass so far under the ground that no smooth line could show the
    /// fluid at all. So it passes no deeper than this and so many times the depth of that fluid, unless the ground rises like a wall.
    /// </summary>
    private const float Tuck = 0.03f, Steepest = 1.5f, WallFrom = 0.25f, WallTo = 0.6f;

    /// <summary>
    /// Fluid at least this deep knows its own level. Anything thinner, such as the last wet cell of a bank, leans on that of
    /// the fluid beside it: down by any amount, but up only by a little, and only beside deep fluid. Without this a slanting bank is hung with a row of beads.
    /// </summary>
    private const float Sure = 0.15f, LeastSure = 0.05f, Raise = 0.12f;

    private readonly FlowGrid _grid;
    /// <summary>
    /// For each cell the depth to draw, how surely it is known (0 for dry cells with no fluid near), and two sums in the making: the height of the
    /// surface and the depth, each times how surely it is known.
    /// </summary>
    private float[] _shown, _sure, _top, _near, _nextShown, _nextSure, _nextTop, _nextNear;

    public LandPicture(FlowGrid grid)
    {
        _grid = grid;
        float[] Field() => new float[grid.Depth.Length];
        (_shown, _sure, _top, _near) = (Field(), Field(), Field(), Field());
        (_nextShown, _nextSure, _nextTop, _nextNear) = (Field(), Field(), Field(), Field());
    }

    /// <summary>
    /// The height of a field at a place between cells, exactly as the shaders draw it: a smooth surface through the cells that
    /// bends without a kink (a quadratic B-spline). Position in cells.
    /// </summary>
    public static float Smooth(FlowGrid grid, float[] field, float x, float y)
    {
        int middleX = (int)MathF.Floor(x + 0.5f), middleY = (int)MathF.Floor(y + 0.5f);
        float fx = x - middleX, fy = y - middleY, sum = 0f;
        static float Weight(int k, float f) => k == 0 ? 0.75f - f * f : 0.5f * (0.5f + k * f) * (0.5f + k * f);
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
                sum += Weight(i, fx) * Weight(j, fy) * field[grid.At(Math.Clamp(middleX + i, 0, grid.Width - 1), Math.Clamp(middleY + j, 0, grid.Height - 1))];
        return sum;
    }

    /// <summary>Writes four numbers for each cell, row by row: ground, depth to draw, silt, speed.</summary>
    public void Write(Span<float> into)
    {
        FindSurface();
        // Two rings of cells beyond the edge: one for its position, another for the slope of the surface beside it.
        Extend();
        Extend();
        FlowGrid g = _grid;
        int p = 0;
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            ReadOnlySpan<float> ground = g.Ground.AsSpan(row, g.Width), silt = g.Silt.AsSpan(row, g.Width), speed = g.Speed.AsSpan(row, g.Width);
            ReadOnlySpan<float> shown = _shown.AsSpan(row, g.Width);
            for (int x = 0; x < ground.Length; x++, p += 4)
            {
                into[p] = ground[x];
                into[p + 1] = shown[x];
                into[p + 2] = silt[x];
                into[p + 3] = speed[x];
            }
        }
        g.CarryOn(into, 4);
    }

    /// <summary>Writes two numbers for each cell, row by row: how fast the fluid runs along x and along y, in m/s. Nothing where there is too little to feel.</summary>
    public void WriteWays(Span<float> into)
    {
        FlowGrid g = _grid;
        int p = 0;
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            ReadOnlySpan<float> depth = g.Depth.AsSpan(row, g.Width), alongX = g.AlongX.AsSpan(row, g.Width), alongY = g.AlongY.AsSpan(row, g.Width);
            for (int x = 0; x < depth.Length; x++, p += 2)
            {
                bool runs = depth[x] > 0.03f;
                into[p] = runs ? alongX[x] : 0f;
                into[p + 1] = runs ? alongY[x] : 0f;
            }
        }
    }

    /// <summary>
    /// For a land cut into so many tiles a side, row by row: whether there was anything to draw in each at the last
    /// <see cref="Write"/>. Most of a land is dry most of the time, and drawing nothing still costs.
    /// </summary>
    public void FindWetTiles(Span<bool> wet, int across)
    {
        FlowGrid g = _grid;
        for (int t = 0; t < across * across; t++)
        {
            int column = t % across, row = t / across;
            int left = Math.Max(0, column * g.Width / across - 2), right = Math.Min(g.Width, (column + 1) * g.Width / across + 2);
            int top = Math.Max(0, row * g.Height / across - 2), bottom = Math.Min(g.Height, (row + 1) * g.Height / across + 2);
            wet[t] = false;
            for (int y = top; y < bottom && !wet[t]; y++) wet[t] = _sure.AsSpan(g.At(left, y), right - left).ContainsAnyExcept(0f);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Load(ref float origin, int i) => Vector.LoadUnsafe(ref origin, (nuint)i);

    /// <summary>
    /// The depth to draw of each cell by itself. It is the true one where the fluid is deep. Towards the film that is not drawn it goes over,
    /// without a kink, into a straight line in the root of the depth: zero at the film, and below zero where there is less.
    /// </summary>
    private void FindSurface()
    {
        FlowGrid g = _grid;
        var zero = Vector<float>.Zero;
        var one = Vector<float>.One;
        var four = new Vector<float>(4f);
        var film = new Vector<float>(Film);
        var perSlope = new Vector<float>(FilmOnSlope * 0.5f / g.Settings.CellSize);
        var perSure = new Vector<float>(1f / Sure);
        var least = new Vector<float>(LeastSure);
        ref float grounds = ref MemoryMarshal.GetArrayDataReference(g.Ground);
        ref float depths = ref MemoryMarshal.GetArrayDataReference(g.Depth);
        ref float speeds = ref MemoryMarshal.GetArrayDataReference(g.Speed);
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            for (int i = row; i < row + g.Width; i += Vector<float>.Count)
            {
                var alongX = Load(ref grounds, i + 1) - Load(ref grounds, i - 1);
                var alongY = Load(ref grounds, i + g.Stride) - Load(ref grounds, i - g.Stride);
                var hidden = (film + perSlope * Vector.SquareRoot(alongX * alongX + alongY * alongY)) / (one + Load(ref speeds, i));
                var depth = Load(ref depths, i);
                var shown = Vector.ConditionalSelect(Vector.GreaterThan(depth, four * hidden), depth, four * (Vector.SquareRoot(depth * hidden) - hidden));
                var sure = Vector.ConditionalSelect(Vector.GreaterThan(shown, zero), Vector.Min(Vector.Max(shown * perSure, least), one), zero);
                shown.CopyTo(_shown, i);
                sure.CopyTo(_sure, i);
                (shown * sure).CopyTo(_near, i);
                ((Load(ref grounds, i) + shown) * sure).CopyTo(_top, i);
            }
        }
        // Where something stands under the fluid, what is above it is not at the bottom.
        foreach (var (i, by) in g.Raised)
        {
            if (_shown[i] <= 0f) continue;
            _shown[i] += by;
            _sure[i] = 1f;
            _near[i] = _shown[i];
            _top[i] = g.Ground[i] + _shown[i];
        }
    }

    /// <summary>Carries the surface on into the cells beside those where it is known, and evens out the thin ones on banks.</summary>
    private void Extend()
    {
        var zero = Vector<float>.Zero;
        var one = Vector<float>.One;
        var half = new Vector<float>(0.5f);
        var three = new Vector<float>(3f);
        var tiny = new Vector<float>(1e-6f);
        var ahead = new Vector<float>(Ahead);
        var riseOfFront = new Vector<float>(RiseOfFront);
        var perRise = new Vector<float>(1f / (RiseOfShore - RiseOfFront));
        var skin = new Vector<float>(Skin);
        var tuck = new Vector<float>(Tuck);
        var steepest = new Vector<float>(Steepest);
        var wallFrom = new Vector<float>(WallFrom);
        var perWall = new Vector<float>(1f / (WallTo - WallFrom));
        var raise = new Vector<float>(-Raise);
        var perSure = new Vector<float>(1f / Sure);
        ref float grounds = ref MemoryMarshal.GetArrayDataReference(_grid.Ground);
        ref float showns = ref MemoryMarshal.GetArrayDataReference(_shown);
        ref float sures = ref MemoryMarshal.GetArrayDataReference(_sure);
        ref float tops = ref MemoryMarshal.GetArrayDataReference(_top);
        ref float nears = ref MemoryMarshal.GetArrayDataReference(_near);
        int down = _grid.Stride;
        for (int y = 0; y < _grid.Height; y++)
        {
            int row = _grid.At(0, y);
            for (int i = row; i < row + _grid.Width; i += Vector<float>.Count)
            {
                var ground = Load(ref grounds, i);
                var shown = Load(ref showns, i);
                var sure = Load(ref sures, i);
                var around = Around(ref sures, i, down, half);
                var share = one / (around + tiny);
                var close = Around(ref nears, i, down, half) * share;
                var beside = Around(ref tops, i, down, half) * share;
                var rise = ground - beside;
                // From the ground under the fluid beside it to the ground here.
                var bank = Vector.Min(Vector.Max((close + rise - riseOfFront) * perRise, zero), one);
                bank = bank * bank * (three - (bank + bank));

                // A dry cell beside fluid.
                var front = Vector.Min(shown, Vector.Min(-rise, close) - ahead);
                var gentle = Vector.Min(rise, tuck + steepest * Vector.Max(close, zero));
                var wall = Vector.Min(Vector.Max((rise - wallFrom) * perWall, zero), one);
                var shore = Vector.ConditionalSelect(Vector.GreaterThan(rise, zero), -(gentle + wall * (rise - gentle)), Vector.Min(-rise, skin));
                var carried = front + (shore - front) * bank;

                // A thin wet one.
                var eased = shown - bank * (one - sure) * Vector.Max(ground + shown - beside, raise * Vector.Min(close * perSure, one));

                var reached = Vector.GreaterThan(around, zero);
                var wet = Vector.GreaterThan(sure, zero);
                // What an earlier pass carried on stays as it is.
                var drawn = Vector.ConditionalSelect(Vector.GreaterThan(shown, zero), eased, shown);
                var next = Vector.ConditionalSelect(reached, Vector.ConditionalSelect(wet, drawn, carried), shown);
                var nextSure = Vector.ConditionalSelect(wet, sure, Vector.ConditionalSelect(reached, half, zero));
                next.CopyTo(_nextShown, i);
                nextSure.CopyTo(_nextSure, i);
                (nextSure * next).CopyTo(_nextNear, i);
                (nextSure * (ground + next)).CopyTo(_nextTop, i);
            }
        }
        (_shown, _nextShown) = (_nextShown, _shown);
        (_sure, _nextSure) = (_nextSure, _sure);
        (_top, _nextTop) = (_nextTop, _top);
        (_near, _nextNear) = (_nextNear, _near);
    }

    /// <summary>The sum of the eight cells around, corners counting half.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Around(ref float field, int i, int down, Vector<float> half)
    {
        var sides = (Load(ref field, i - 1) + Load(ref field, i + 1)) + (Load(ref field, i - down) + Load(ref field, i + down));
        var corners = (Load(ref field, i - down - 1) + Load(ref field, i - down + 1)) + (Load(ref field, i + down - 1) + Load(ref field, i + down + 1));
        return sides + half * corners;
    }
}
