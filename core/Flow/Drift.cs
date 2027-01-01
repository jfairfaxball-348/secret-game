using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SecretGame.Core.Util;

namespace SecretGame.Core.Flow;

/// <summary>
/// What the eye follows in the fluid. It decides nothing: a land goes on the same with or without it, and it is not saved.
///
/// To show motion, a pattern has to travel with the fluid. So for every cell this keeps where the fluid now in it was some
/// time ago, and a shader draws the pattern of that place. The answer is as sharp as the pattern, however coarse the grid,
/// and the pattern is stretched, folded and turned exactly as the fluid is.
///
/// After a while every pattern is stretched beyond recognition, so there are two layers that begin anew by turns, each while
/// the other shows. Fast fluid needs that every few seconds. A lake may take its time. So there are two such pairs.
/// </summary>
public sealed class Drift
{
    /// <summary>Steps between new beginnings of one layer of a pair. The other begins half way between.</summary>
    public const int QuickPeriod = 96, SlowPeriod = 540;

    /// <summary>The farthest that can be told, in metres either way.</summary>
    public const float Farthest = 64f;

    /// <summary>
    /// Deep fluid is never quite at rest: wide, slow eddies wander through it. This is how strong they are, in m²/s, and how
    /// wide in metres, and how many seconds they take to change.
    /// </summary>
    private const float Eddy = 0.62f, EddyWidth = 13f, EddySeconds = 75f;

    private readonly FlowGrid _grid;
    /// <summary>Metres from each cell to where its fluid was: along x and along y for the two quick layers, then for the two slow ones.</summary>
    private readonly float[][] _back = new float[8][];
    private readonly float[] _weight, _weightX, _weightY, _moveX, _moveY, _eddy, _eddyOne, _eddyTwo;
    private readonly float[] _above, _own, _last;

    /// <summary>How stirred up the fluid is, 0 to 1. It travels along, and calms down in a few seconds.</summary>
    public readonly float[] Churn;

    /// <summary>1 where there is fluid, and falling to 0 in the time that ground takes to dry.</summary>
    public readonly float[] Damp;

    /// <summary>Seconds in which churned fluid calms down by two thirds, and in which wet ground dries.</summary>
    private const float CalmSeconds = 2.2f, DrySeconds = 50f;
    private const int DampEvery = 6;

    public Drift(FlowGrid grid)
    {
        _grid = grid;
        float[] Field() => new float[grid.Depth.Length];
        for (int k = 0; k < _back.Length; k++) _back[k] = Field();
        (_weight, _weightX, _weightY, _moveX, _moveY) = (Field(), Field(), Field(), Field(), Field());
        (_eddy, _eddyOne, _eddyTwo, Churn, Damp) = (Field(), Field(), Field(), Field(), Field());
        (_above, _own, _last) = (new float[grid.Stride], new float[grid.Stride], new float[grid.Stride]);
        float per = grid.Settings.CellSize / EddyWidth;
        for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                int i = grid.At(x, y);
                _eddyOne[i] = Eddy * Noise.Fractal(x * per, y * per, 0xA11CE5u, 3, 2.1f, 0.42f);
                _eddyTwo[i] = Eddy * Noise.Fractal(x * per + 31.7f, y * per - 12.3f, 0xB0A7u, 3, 2.1f, 0.42f);
                if (grid.Depth[i] > Wet) Damp[i] = 1f;
            }
    }

    private const float Wet = 0.012f;

    /// <summary>
    /// How much each of the four layers shows. Squares of a pair add up to 1, so that a pattern mixed from both has the same
    /// contrast all the time.
    /// </summary>
    /// <param name="moment">In steps of the land, such as 99.5 for a picture half way between the steps 99 and 100.</param>
    public static (float QuickA, float QuickB, float SlowA, float SlowB) Shares(double moment) =>
        (Share(moment, QuickPeriod, 0), Share(moment, QuickPeriod, 1), Share(moment, SlowPeriod, 0), Share(moment, SlowPeriod, 1));

    private static float Share(double now, int period, int which) => (float)Math.Abs(Math.Sin(Math.PI * (now / period + 0.5 * which)));

    /// <summary>How often a layer has begun anew, so that a renderer can give it another part of the pattern each time.</summary>
    public static int Turn(int layer, double moment)
    {
        int period = layer < 2 ? QuickPeriod : SlowPeriod;
        return (int)Math.Floor(moment / period + 0.5 * (layer & 1));
    }

    /// <summary>Call after every step of the land.</summary>
    public void Step()
    {
        FindMotion();
        for (int layer = 0; layer < 4; layer++)
        {
            int period = layer < 2 ? QuickPeriod : SlowPeriod;
            if ((_grid.Watched + (layer & 1) * (period / 2)) % period == 0)
            {
                Array.Clear(_back[2 * layer]);
                Array.Clear(_back[2 * layer + 1]);
                continue;
            }
            Travel(_back[2 * layer], _moveX);
            Travel(_back[2 * layer + 1], _moveY);
        }
        Travel(Churn, null);
        Stir();
        if (_grid.Watched % DampEvery == 0) Dry();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Load(ref float origin, int i) => Vector.LoadUnsafe(ref origin, (nuint)i);

    /// <summary>
    /// The motion that patterns follow, in cells a step: that of the fluid, evened out a little and carried on past the shore,
    /// so that nothing tears there, and the slow eddies of deep fluid.
    /// </summary>
    private void FindMotion()
    {
        FlowGrid g = _grid;
        double angle = Math.Tau * g.Watched * g.Settings.StepSeconds / EddySeconds;
        var one = new Vector<float>((float)Math.Cos(angle));
        var two = new Vector<float>((float)Math.Sin(angle));
        var full = Vector<float>.One;
        var zero = Vector<float>.Zero;
        var tiny = new Vector<float>(1e-5f);
        var from = new Vector<float>(0.25f);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(g.Depth);
        ref float alongX = ref MemoryMarshal.GetArrayDataReference(g.AlongX);
        ref float alongY = ref MemoryMarshal.GetArrayDataReference(g.AlongY);
        ref float eddyOne = ref MemoryMarshal.GetArrayDataReference(_eddyOne);
        ref float eddyTwo = ref MemoryMarshal.GetArrayDataReference(_eddyTwo);
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            for (int i = row; i < row + g.Width; i += Vector<float>.Count)
            {
                var held = Load(ref depth, i);
                var weight = Vector.Min(held, full);
                weight.CopyTo(_weight, i);
                (weight * Load(ref alongX, i)).CopyTo(_weightX, i);
                (weight * Load(ref alongY, i)).CopyTo(_weightY, i);
                var deep = Vector.Min(Vector.Max(held - from, zero), full);
                (deep * (one * Load(ref eddyOne, i) + two * Load(ref eddyTwo, i))).CopyTo(_eddy, i);
            }
        }
        var perStep = new Vector<float>(g.Settings.StepSeconds / g.Settings.CellSize);
        var half = new Vector<float>(0.5f * g.Settings.StepSeconds / (g.Settings.CellSize * g.Settings.CellSize));
        ref float weights = ref MemoryMarshal.GetArrayDataReference(_weight);
        ref float weightsX = ref MemoryMarshal.GetArrayDataReference(_weightX);
        ref float weightsY = ref MemoryMarshal.GetArrayDataReference(_weightY);
        ref float eddy = ref MemoryMarshal.GetArrayDataReference(_eddy);
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            for (int i = row; i < row + g.Width; i += Vector<float>.Count)
            {
                var share = perStep / (Nine(ref weights, i, g.Stride) + tiny);
                var x = Nine(ref weightsX, i, g.Stride) * share + (Load(ref eddy, i + g.Stride) - Load(ref eddy, i - g.Stride)) * half;
                var z = Nine(ref weightsY, i, g.Stride) * share - (Load(ref eddy, i + 1) - Load(ref eddy, i - 1)) * half;
                Vector.Min(Vector.Max(x, -full), full).CopyTo(_moveX, i);
                Vector.Min(Vector.Max(z, -full), full).CopyTo(_moveY, i);
            }
        }
    }

    /// <summary>A cell and the eight around it: four parts, two for each side, one for each corner.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Nine(ref float field, int i, int down)
    {
        var two = new Vector<float>(2f);
        var here = Load(ref field, i - 1) + two * Load(ref field, i) + Load(ref field, i + 1);
        var above = Load(ref field, i - down - 1) + two * Load(ref field, i - down) + Load(ref field, i - down + 1);
        var below = Load(ref field, i + down - 1) + two * Load(ref field, i + down) + Load(ref field, i + down + 1);
        return above + two * here + below;
    }

    /// <summary>
    /// Moves a field along with the fluid by one step: each cell takes the value of the place its fluid has just come from. For a
    /// field of distances, that step is then added.
    /// </summary>
    /// <param name="step">The motion along the same axis as the distances in the field, or null if it does not hold distances.</param>
    private void Travel(float[] field, float[]? step)
    {
        FlowGrid g = _grid;
        int pad = FlowGrid.Pad, last = pad + g.Width - 1;
        var zero = Vector<float>.Zero;
        var cell = new Vector<float>(step == null ? 0f : g.Settings.CellSize);
        ref float add = ref MemoryMarshal.GetArrayDataReference(step ?? _moveX);
        ref float moveX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float moveY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float above = ref MemoryMarshal.GetArrayDataReference(_above);
        ref float own = ref MemoryMarshal.GetArrayDataReference(_own);
        ref float below = ref MemoryMarshal.GetArrayDataReference(_last);
        // It works in place, so the old values of this row and of the one above are kept aside.
        Lift(0, _own);
        _own.CopyTo(_above, 0);
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y) - pad;
            if (y + 1 < g.Height) Lift(y + 1, _last);
            for (int i = pad; i <= last; i += Vector<float>.Count)
            {
                var x = Load(ref moveX, row + i);
                var z = Load(ref moveY, row + i);
                var fromRight = Vector.LessThan(x, zero);
                var fromBelow = Vector.LessThan(z, zero);
                var partX = Vector.Abs(x);
                var here = Load(ref own, i);
                var side = Vector.ConditionalSelect(fromRight, Load(ref own, i + 1), Load(ref own, i - 1));
                var over = Vector.ConditionalSelect(fromBelow, Load(ref below, i), Load(ref above, i));
                var corner = Vector.ConditionalSelect(fromBelow,
                    Vector.ConditionalSelect(fromRight, Load(ref below, i + 1), Load(ref below, i - 1)),
                    Vector.ConditionalSelect(fromRight, Load(ref above, i + 1), Load(ref above, i - 1)));
                here += (side - here) * partX;
                over += (corner - over) * partX;
                (here + (over - here) * Vector.Abs(z) - Load(ref add, row + i) * cell).CopyTo(field, row + i);
            }
            _own.CopyTo(_above, 0);
            _last.CopyTo(_own, 0);
        }

        // Beyond the rim everything is as it is on it.
        void Lift(int y, float[] into)
        {
            field.AsSpan(g.At(0, y) - pad, g.Stride).CopyTo(into);
            into[pad - 1] = into[pad];
            into[last + 1] = into[last];
        }
    }

    /// <summary>Churned where it lands hard, and where fast fluid runs up against slow.</summary>
    private void Stir()
    {
        FlowGrid g = _grid;
        float seconds = g.Settings.StepSeconds;
        var keep = new Vector<float>(MathF.Exp(-seconds / CalmSeconds));
        var zero = Vector<float>.Zero;
        var one = Vector<float>.One;
        var perFall = new Vector<float>(6f * seconds / 5f);
        var fallMost = new Vector<float>(6f * seconds);
        var perSquash = new Vector<float>(0.5f * 1.1f);
        var squashFrom = new Vector<float>(1.4f * seconds);
        var perDepth = new Vector<float>(1f / 0.1f);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(g.Depth);
        ref float falls = ref MemoryMarshal.GetArrayDataReference(g.Falls);
        ref float moveX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float moveY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float churn = ref MemoryMarshal.GetArrayDataReference(Churn);
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            for (int i = row; i < row + g.Width; i += Vector<float>.Count)
            {
                var spread = Load(ref moveX, i + 1) - Load(ref moveX, i - 1) + (Load(ref moveY, i + g.Stride) - Load(ref moveY, i - g.Stride));
                var squash = Vector.Max(-spread - squashFrom, zero) * perSquash;
                var landing = Vector.Min(Load(ref falls, i) * perFall, fallMost);
                var enough = Vector.Min(Load(ref depth, i) * perDepth, one);
                Vector.Min(Vector.Max(Load(ref churn, i) * keep + (squash + landing) * enough, zero), one).CopyTo(Churn, i);
            }
        }
    }

    /// <summary>Churns the fluid around a place on the grid, as a pour does where it lands: most in a ring just outside it. Radius in cells.</summary>
    public void Churned(float x, float y, float radius, float much)
    {
        FlowGrid g = _grid;
        float reach = radius * 2.2f + 1f;
        for (int cy = Math.Max((int)(y - reach), 0); cy <= Math.Min((int)(y + reach) + 1, g.Height - 1); cy++)
            for (int cx = Math.Max((int)(x - reach), 0); cx <= Math.Min((int)(x + reach) + 1, g.Width - 1); cx++)
            {
                float away = MathF.Sqrt((cx - x) * (cx - x) + (cy - y) * (cy - y)), off = (away - radius * 1.1f) / (reach - radius * 1.1f);
                int i = g.At(cx, cy);
                float enough = MathF.Min(g.Depth[i] * 10f, 1f);
                Churn[i] = MathF.Max(Churn[i], much * enough * MathF.Max(1f - off * off, 0f));
            }
    }

    private void Dry()
    {
        var less = new Vector<float>(DampEvery * _grid.Settings.StepSeconds / DrySeconds);
        var wet = new Vector<float>(Wet);
        for (int y = 0; y < _grid.Height; y++)
        {
            int row = _grid.At(0, y);
            for (int i = row; i < row + _grid.Width; i += Vector<float>.Count)
                Vector.ConditionalSelect(Vector.GreaterThan(new Vector<float>(_grid.Depth, i), wet), Vector<float>.One,
                    Vector.Max(new Vector<float>(Damp, i) - less, Vector<float>.Zero)).CopyTo(Damp, i);
        }
    }

    /// <summary>How far away the fluid now in a cell was when a layer last began anew, in metres. Layers count from 0 as in <see cref="Shares"/>.</summary>
    public (float X, float Y) Back(int layer, int cell) => (_back[2 * layer][cell], _back[2 * layer + 1][cell]);

    /// <summary>
    /// Writes two layers for a renderer, row by row: x and y of the first, then of the second, as 16-bit whole numbers that run
    /// from <see cref="Farthest"/> one way to as far the other.
    /// </summary>
    /// <param name="pair">0 for the quick layers, 1 for the slow ones.</param>
    public void Write(Span<ulong> into, int pair)
    {
        FlowGrid g = _grid;
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            Span<ulong> to = into.Slice(y * g.Width, g.Width);
            for (int x = 0; x < g.Width; x += Vector<float>.Count)
            {
                var a = Pack(_back[4 * pair], row + x) | Vector.ShiftLeft(Pack(_back[4 * pair + 1], row + x), 16);
                var b = Pack(_back[4 * pair + 2], row + x) | Vector.ShiftLeft(Pack(_back[4 * pair + 3], row + x), 16);
                Vector.Widen(a, out Vector<ulong> a0, out Vector<ulong> a1);
                Vector.Widen(b, out Vector<ulong> b0, out Vector<ulong> b1);
                (a0 | Vector.ShiftLeft(b0, 32)).CopyTo(to[x..]);
                (a1 | Vector.ShiftLeft(b1, 32)).CopyTo(to[(x + Vector<ulong>.Count)..]);
            }
        }

        static Vector<uint> Pack(float[] field, int i)
        {
            var scaled = new Vector<float>(field, i) * new Vector<float>(32767f / Farthest) + new Vector<float>(32767.5f);
            return Vector.ConvertToUInt32(Vector.Min(Vector.Max(scaled, Vector<float>.Zero), new Vector<float>(65535f)));
        }
    }

    /// <summary>
    /// Writes for each cell how churned the fluid is, how hard it lands, and its velocity along x and y, as four 16-bit numbers.
    /// The first two run from 0 to 1, the others from <see cref="Quickest"/> one way to as much the other.
    /// </summary>
    public void WriteChurn(Span<ulong> into)
    {
        FlowGrid g = _grid;
        var most = new Vector<float>(65535f);
        var perFall = new Vector<float>(65535f / HardestFall);
        var perSpeed = new Vector<float>(32767f / Quickest);
        var still = new Vector<float>(32767.5f);
        for (int y = 0; y < g.Height; y++)
        {
            int row = g.At(0, y);
            for (int x = 0; x < g.Width; x += Vector<float>.Count)
            {
                var churn = Vector.ConvertToUInt32(new Vector<float>(Churn, row + x) * most);
                var fall = Vector.ConvertToUInt32(Vector.Min(new Vector<float>(g.Falls, row + x) * perFall, most));
                var alongX = Vector.ConvertToUInt32(Vector.Min(Vector.Max(new Vector<float>(g.AlongX, row + x) * perSpeed + still, Vector<float>.Zero), most));
                var alongY = Vector.ConvertToUInt32(Vector.Min(Vector.Max(new Vector<float>(g.AlongY, row + x) * perSpeed + still, Vector<float>.Zero), most));
                Vector.Widen(churn | Vector.ShiftLeft(fall, 16), out Vector<ulong> a0, out Vector<ulong> a1);
                Vector.Widen(alongX | Vector.ShiftLeft(alongY, 16), out Vector<ulong> b0, out Vector<ulong> b1);
                (a0 | Vector.ShiftLeft(b0, 32)).CopyTo(into[(y * g.Width + x)..]);
                (a1 | Vector.ShiftLeft(b1, 32)).CopyTo(into[(y * g.Width + x + Vector<ulong>.Count)..]);
            }
        }
    }

    private const float HardestFall = 20f;
    /// <summary>The fastest fluid that can be told apart from faster fluid, in m/s.</summary>
    public const float Quickest = 16f;
}
