using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SecretGame.Core.Flow;

/// <summary>
/// What a renderer needs to know about a land at one moment: ground height, depth of fluid, silt and speed for every cell.
///
/// The depth is the one to draw, not the true one. A film too thin to see counts as no fluid, only as damp ground. And where a
/// cell is dry but has fluid beside it, the depth is negative: it is how far that fluid's surface, carried on level, passes
/// under the ground here. The shore is then wherever the two surfaces cross, which can be anywhere inside a cell, and not a
/// staircase of cell edges.
/// </summary>
public sealed class LandPicture
{
    /// <summary>
    /// Fluid that hardly moves is not drawn when it is thinner than this, in metres, and this much more for every metre in a metre
    /// that the ground slopes. Fast fluid is drawn however thin it is, or falls would vanish.
    /// </summary>
    private const float Film = 0.025f, FilmOnSlope = 0.02f;

    /// <summary>How far under the ground the surface is tucked where there is no fluid near, or only fluid that stands higher.</summary>
    private const float Tuck = 0.03f;

    /// <summary>
    /// Beside thin fluid on a slope, the level surface would pass so far under the ground that no smooth line could show the
    /// fluid at all. So it passes no deeper than the tuck and this many times the depth of that fluid, unless the ground rises like a wall.
    /// </summary>
    private const float Steepest = 1.5f, WallFrom = 0.25f, WallTo = 0.6f;

    /// <summary>
    /// Fluid at least this deep knows its own level. Anything thinner, such as the last wet cell of a bank, leans on that of
    /// the fluid beside it: down by any amount, but up only by a little, and only beside deep fluid. Without this a slanting bank is hung with a row of beads.
    /// </summary>
    private const float Sure = 0.15f, LeastSure = 0.05f, Raise = 0.12f;

    private readonly FlowGrid _grid;
    /// <summary>Depth to draw before any of it is carried on under the ground: zero where a film just begins to show.</summary>
    private readonly float[] _shown;
    /// <summary>How surely the height of the fluid's surface is known (0 is not at all), that height times this, and the depth of the fluid it belongs to times this.</summary>
    private float[] _sure, _top, _near, _nextSure, _nextTop, _nextNear;

    public LandPicture(FlowGrid grid)
    {
        _grid = grid;
        float[] Field() => new float[grid.Depth.Length];
        _shown = Field();
        (_sure, _top, _near) = (Field(), Field(), Field());
        (_nextSure, _nextTop, _nextNear) = (Field(), Field(), Field());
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
        // Two rings of cells beyond the shore: one for its position, another for the slope of the surface beside it.
        Extend();
        Extend();
        FlowGrid g = _grid;
        int p = 0;
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            ReadOnlySpan<float> ground = g.Ground.AsSpan(row, g.Width), silt = g.Silt.AsSpan(row, g.Width), speed = g.Speed.AsSpan(row, g.Width);
            ReadOnlySpan<float> top = _top.AsSpan(row, g.Width), sure = _sure.AsSpan(row, g.Width), shown = _shown.AsSpan(row, g.Width);
            for (int x = 0; x < ground.Length; x++, p += 4)
            {
                into[p] = ground[x];
                into[p + 1] = sure[x] > 0f ? top[x] / sure[x] - ground[x] : MathF.Max(shown[x], -Tuck);
                into[p + 2] = silt[x];
                into[p + 3] = speed[x];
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

    private void FindSurface()
    {
        FlowGrid g = _grid;
        var zero = Vector<float>.Zero;
        var one = Vector<float>.One;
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
                var shown = Load(ref depths, i) - hidden;
                var sure = Vector.ConditionalSelect(Vector.GreaterThan(shown, zero), Vector.Min(Vector.Max(shown * perSure, least), one), zero);
                shown.CopyTo(_shown, i);
                sure.CopyTo(_sure, i);
                (shown * sure).CopyTo(_near, i);
                ((Load(ref grounds, i) + shown) * sure).CopyTo(_top, i);
            }
        }
    }

    private void Extend()
    {
        var zero = Vector<float>.Zero;
        var one = Vector<float>.One;
        var half = new Vector<float>(0.5f);
        var tiny = new Vector<float>(1e-6f);
        var tuck = new Vector<float>(Tuck);
        var steepest = new Vector<float>(Steepest);
        var wallFrom = new Vector<float>(WallFrom);
        var raise = new Vector<float>(-Raise);
        var perSure = new Vector<float>(1f / Sure);
        var perWall = new Vector<float>(1f / (WallTo - WallFrom));
        ref float grounds = ref MemoryMarshal.GetArrayDataReference(_grid.Ground);
        ref float sures = ref MemoryMarshal.GetArrayDataReference(_sure);
        ref float tops = ref MemoryMarshal.GetArrayDataReference(_top);
        ref float nears = ref MemoryMarshal.GetArrayDataReference(_near);
        int down = _grid.Stride;
        for (int y = 0; y < _grid.Height; y++)
        {
            int row = _grid.At(0, y);
            for (int i = row; i < row + _grid.Width; i += Vector<float>.Count)
            {
                var sure = Load(ref sures, i);
                var wet = Vector.GreaterThan(sure, zero);
                var around = Around(ref sures, i, down, half);
                var share = one / (around + tiny);
                var close = Around(ref nears, i, down, half) * share;
                var beside = Around(ref tops, i, down, half) * share;
                var ground = Load(ref grounds, i);
                var rise = ground - beside;
                // Only where the ground is higher than the fluid beside it. Where it is lower the fluid ends in a front of its own.
                var bank = Vector.BitwiseAnd(Vector.GreaterThan(around, zero), Vector.GreaterThan(rise, zero));
                var gentle = Vector.Min(rise, tuck + steepest * close);
                var wall = Vector.Min(Vector.Max((rise - wallFrom) * perWall, zero), one);
                var level = Vector.ConditionalSelect(bank, ground - gentle - wall * (rise - gentle), beside);

                var own = Load(ref tops, i) / (sure + tiny);
                var eased = own - (one - sure) * Vector.Max(own - level, raise * Vector.Min(close * perSure, one));
                own = Vector.ConditionalSelect(Vector.GreaterThan(around, zero), eased, own);

                var nextSure = Vector.ConditionalSelect(wet, sure, Vector.ConditionalSelect(bank, half, zero));
                nextSure.CopyTo(_nextSure, i);
                (nextSure * Vector.ConditionalSelect(wet, own, level)).CopyTo(_nextTop, i);
                Vector.ConditionalSelect(wet, Load(ref nears, i), nextSure * close).CopyTo(_nextNear, i);
            }
        }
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
