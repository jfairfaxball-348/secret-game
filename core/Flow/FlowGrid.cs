using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SecretGame.Core.Flow;

/// <summary>
/// A thick fluid running over a height grid, wearing it down and leaving silt where it slows.
///
/// Method: every edge between two cells is a pipe holding a flow. A step accelerates each pipe by the
/// difference in surface height, damps it by a laminar drag solved implicitly (so thick, slow fluid
/// stays stable), limits every cell to giving away less than it holds, then moves the fluid.
///
/// Two properties are load-bearing and must survive any rewrite:
/// 1. Exact conservation. Every depth, silt and ground value is a whole number of <see cref="Unit"/>, and every
///    transfer is truncated to whole units before it is taken from one cell and given to another. Whole
///    units below 256 m add and subtract without rounding in a 32-bit float, so volume is conserved
///    to the last bit, for ever, without a correction pass.
/// 2. Repeatability. All arithmetic is per cell, never a sum across vector lanes, so the result does not
///    depend on how wide this processor's vectors are or on how many threads ran.
/// </summary>
public sealed class FlowGrid
{
    /// <summary>The quantum of volume: metres of depth over one cell. 2^-16, about 15 micrometres.</summary>
    public const float Unit = 1f / 65536f;
    private const float PerUnit = 65536f;
    private const int Pad = 16;
    private const float WallHeight = 1e4f;
    private const float MaxCrossed = 0.65f;
    private const int MaxParts = 12;

    public readonly FlowSettings Settings;
    public readonly int Width, Height;

    /// <summary>Distance in the arrays between a cell and the one below it.</summary>
    public readonly int Stride;

    public readonly float[] Ground;
    public readonly float[] Depth;
    /// <summary>Solid matter carried by the fluid in each cell, in metres of ground.</summary>
    public readonly float[] Silt;
    /// <summary>Resistance to wear. 1 is soft earth; larger is harder.</summary>
    public readonly float[] Hardness;

    /// <summary>Flow across each cell's left edge and top edge, in m²/s. Positive runs right and down.</summary>
    public float[] FlowX { get; private set; }
    public float[] FlowY { get; private set; }

    private float _seconds;
    private float[] _nextX, _nextY;
    private readonly float[] _moveX, _moveY, _siltX, _siltY, _share, _load;

    /// <summary>Everything that has gone over the rim since the start, in units.</summary>
    public long SpilledUnits { get; private set; }
    public long SpilledSiltUnits { get; private set; }
    public long Steps { get; private set; }

    public FlowGrid(int width, int height, FlowSettings? settings = null)
    {
        if (width % Pad != 0) throw new ArgumentException($"Width must be a multiple of {Pad}.", nameof(width));
        Settings = settings ?? new FlowSettings();
        Width = width;
        Height = height;
        Stride = Pad + width + Pad;
        // One row above, and two below: the lowest pipes sit on the bottom edge and look at a neighbour beyond it.
        int n = Stride * (height + 3);
        Ground = new float[n];
        Depth = new float[n];
        Silt = new float[n];
        Hardness = new float[n];
        Array.Fill(Hardness, 1f);
        FlowX = new float[n];
        FlowY = new float[n];
        _nextX = new float[n];
        _nextY = new float[n];
        _moveX = new float[n];
        _moveY = new float[n];
        _siltX = new float[n];
        _siltY = new float[n];
        _share = new float[n];
        _load = new float[n];
    }

    /// <summary>Array index of a cell. Column and row -1 and Width/Height are the void beyond the rim.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int At(int x, int y) => (y + 1) * Stride + Pad + x;

    public static float Quantise(float metres) => MathF.Round(metres * PerUnit) * Unit;

    public void SetGround(Func<int, int, float> height)
    {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                Ground[At(x, y)] = Quantise(height(x, y));
    }

    /// <summary>
    /// Adds fluid in a soft round patch. Takes the volume in cubic metres and returns what was
    /// really added, in units, which differs from the request only by rounding.
    /// </summary>
    public long Pour(float centreX, float centreY, float radius, float cubicMetres)
    {
        int x0 = Math.Max(0, (int)MathF.Floor(centreX - radius)), x1 = Math.Min(Width - 1, (int)MathF.Ceiling(centreX + radius));
        int y0 = Math.Max(0, (int)MathF.Floor(centreY - radius)), y1 = Math.Min(Height - 1, (int)MathF.Ceiling(centreY + radius));
        float total = 0f;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++) total += Falloff(x - centreX, y - centreY, radius);
        if (total <= 0f) return 0;
        float depth = cubicMetres / (Settings.CellSize * Settings.CellSize) / total;
        long added = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Quantise(depth * Falloff(x - centreX, y - centreY, radius));
                Depth[At(x, y)] += d;
                added += (long)(d * PerUnit);
            }
        return added;
    }

    private static float Falloff(float dx, float dy, float radius)
    {
        float t = 1f - (dx * dx + dy * dy) / (radius * radius);
        return t <= 0f ? 0f : t * t;
    }

    public long FluidUnits() => Total(Depth);
    public long SiltUnits() => Total(Silt);
    public long GroundUnits() => Total(Ground);

    private long Total(float[] field)
    {
        long sum = 0;
        for (int y = 0; y < Height; y++)
            foreach (float v in field.AsSpan(At(0, y), Width)) sum += (long)(v * PerUnit);
        return sum;
    }

    /// <summary>A fingerprint of the whole state, for tests and for comparing runs.</summary>
    public ulong Fingerprint()
    {
        ulong h = 0xCBF29CE484222325UL;
        foreach (float[] field in (float[][])[Ground, Depth, Silt, FlowX, FlowY])
            for (int y = 0; y < Height; y++)
                foreach (float v in field.AsSpan(At(0, y), Width))
                    h = (h ^ BitConverter.SingleToUInt32Bits(v == 0f ? 0f : v)) * 0x100000001B3UL;
        return h;
    }

    /// <summary>How many parts the last step was split into.</summary>
    public int Parts { get; private set; } = 1;

    /// <summary>Advances by one fixed step.</summary>
    public void Step(bool wear = true)
    {
        Parts = PartsNeeded();
        _seconds = Settings.StepSeconds / Parts;
        for (int part = 0; part < Parts; part++)
        {
            RefreshRim();
            Accelerate(0, Height);
            (FlowX, _nextX) = (_nextX, FlowX);
            (FlowY, _nextY) = (_nextY, FlowY);
            Limit(0, Height);
            Transfer(0, Height);
            CountSpill();
            Apply(0, Height);
        }
        if (wear)
        {
            Wear(0, Height);
            if ((Steps & 3) == 0) Slump();
        }
        Steps++;
    }

    /// <summary>
    /// Waves in deep fluid are fast. One that crosses more than about a cell per step makes the surface explode into a
    /// checkerboard (measured: at half-metre cells one step copes with 10 m of depth and fails at 15 m), so deep fluid
    /// gets several shorter steps. The deepest cell decides, and a maximum does not depend on the order it is taken in.
    /// </summary>
    private int PartsNeeded()
    {
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        var deepest = Vector<float>.Zero;
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row; i < row + Width; i += Vector<float>.Count) deepest = Vector.MaxNative(deepest, Load(ref depth, i));
        }
        float most = 0f;
        for (int i = 0; i < Vector<float>.Count; i++) most = MathF.Max(most, deepest[i]);
        float crossed = MathF.Sqrt(2f * Settings.Gravity * most) * Settings.StepSeconds / Settings.CellSize;
        return Math.Clamp((int)MathF.Ceiling(crossed / MaxCrossed), 1, MaxParts);
    }

    // ---- passes ----------------------------------------------------------------------------------------

    private void RefreshRim()
    {
        bool wall = Settings.Rim == Rim.Wall;
        float drop = Settings.CellSize;
        for (int y = 0; y < Height; y++)
        {
            int left = At(0, y), right = At(Width - 1, y);
            Ground.AsSpan(left - Pad, Pad).Fill(wall ? WallHeight : Ground[left] - drop);
            Ground.AsSpan(right + 1, Pad).Fill(wall ? WallHeight : Ground[right] - drop);
        }
        int top = At(0, 0), bottom = At(0, Height - 1);
        for (int x = 0; x < Width; x++)
        {
            Ground[top + x - Stride] = wall ? WallHeight : Ground[top + x] - drop;
            Ground[bottom + x + Stride] = wall ? WallHeight : Ground[bottom + x] - drop;
        }
        // Beyond the rim, motion looks like its nearest neighbour inside, so that the edge itself exerts no drag.
        FlowX.AsSpan(top, Width + 1).CopyTo(FlowX.AsSpan(top - Stride));
        FlowX.AsSpan(bottom, Width + 1).CopyTo(FlowX.AsSpan(bottom + Stride));
        FlowY.AsSpan(top, Width).CopyTo(FlowY.AsSpan(top - Stride));
        FlowY.AsSpan(bottom + Stride, Width).CopyTo(FlowY.AsSpan(bottom + 2 * Stride));
        for (int y = 0; y <= Height; y++)
        {
            int left = At(0, y), right = At(Width - 1, y);
            FlowY[left - 1] = FlowY[left];
            FlowY[right + 1] = FlowY[right];
            if (y == Height) break;
            FlowX[left - 1] = FlowX[left];
            FlowX[right + 2] = FlowX[right + 1];
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Load(ref float origin, int i) => Vector.LoadUnsafe(ref origin, (nuint)i);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Store(Vector<float> v, ref float origin, int i) => v.StoreUnsafe(ref origin, (nuint)i);

    private void Accelerate(int fromRow, int toRow)
    {
        var s = Settings;
        var push = new Vector<float>(s.Gravity * _seconds / s.CellSize);
        var drag = new Vector<float>(3f * s.Viscosity * _seconds);
        var cling = new Vector<float>(s.ClingDepth);
        var fastest = new Vector<float>(s.MaxSpeed);
        float cohesion = s.Cohesion / Parts;
        var own = new Vector<float>(1f - cohesion);
        var others = new Vector<float>(cohesion * 0.25f);
        ref float ground = ref MemoryMarshal.GetArrayDataReference(Ground);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        // Results go to a second pair of arrays: updating in place would make each pipe depend on the order of the work.
        ref float nextX = ref MemoryMarshal.GetArrayDataReference(_nextX);
        ref float nextY = ref MemoryMarshal.GetArrayDataReference(_nextY);
        for (int y = fromRow; y <= toRow; y++)
        {
            int row = At(0, y);
            if (y < toRow)
                for (int i = row; i <= row + Width; i += Vector<float>.Count)
                    Store(Pipe(Load(ref ground, i - 1), Load(ref depth, i - 1), Load(ref ground, i), Load(ref depth, i),
                        Blend(ref flowX, i), push, drag, cling, fastest), ref nextX, i);
            // The last row of vertical pipes belongs to whoever owns the bottom edge.
            if (y < toRow || toRow == Height)
                for (int i = row; i < row + Width; i += Vector<float>.Count)
                    Store(Pipe(Load(ref ground, i - Stride), Load(ref depth, i - Stride), Load(ref ground, i), Load(ref depth, i),
                        Blend(ref flowY, i), push, drag, cling, fastest), ref nextY, i);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Vector<float> Blend(ref float flow, int i) => own * Load(ref flow, i)
            + others * ((Load(ref flow, i - 1) + Load(ref flow, i + 1)) + (Load(ref flow, i - Stride) + Load(ref flow, i + Stride)));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Pipe(Vector<float> groundA, Vector<float> depthA, Vector<float> groundB, Vector<float> depthB,
        Vector<float> flow, Vector<float> push, Vector<float> drag, Vector<float> cling, Vector<float> fastest)
    {
        var surfaceA = groundA + depthA;
        var surfaceB = groundB + depthB;
        // Depth of fluid that can actually pass over the higher of the two floors.
        var film = Vector.MaxNative(surfaceA, surfaceB) - Vector.MaxNative(groundA, groundB);
        var next = (flow + push * film * (surfaceA - surfaceB)) / (Vector<float>.One + drag / (film * film + new Vector<float>(1e-6f)));
        var limit = film * fastest;
        next = Vector.MinNative(Vector.MaxNative(next, -limit), limit);
        return Vector.ConditionalSelect(Vector.GreaterThan(film, cling), next, Vector<float>.Zero);
    }

    private void Limit(int fromRow, int toRow)
    {
        var perStep = new Vector<float>(_seconds / Settings.CellSize);
        var tiny = new Vector<float>(1e-9f);
        var most = new Vector<float>(0.999f);
        var one = Vector<float>.One;
        var zero = Vector<float>.Zero;
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float silt = ref MemoryMarshal.GetArrayDataReference(Silt);
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        ref float share = ref MemoryMarshal.GetArrayDataReference(_share);
        ref float load = ref MemoryMarshal.GetArrayDataReference(_load);
        for (int y = fromRow; y < toRow; y++)
        {
            int row = At(0, y);
            for (int i = row; i < row + Width; i += Vector<float>.Count)
            {
                var leaving = Vector.MaxNative(Load(ref flowX, i + 1), zero) - Vector.MinNative(Load(ref flowX, i), zero)
                    + Vector.MaxNative(Load(ref flowY, i + Stride), zero) - Vector.MinNative(Load(ref flowY, i), zero);
                var held = Load(ref depth, i);
                Store(Vector.MinNative(one, most * held / (leaving * perStep + tiny)), ref share, i);
                Store(Load(ref silt, i) / (held + tiny), ref load, i);
            }
        }
    }

    private void Transfer(int fromRow, int toRow)
    {
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        ref float moveX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float moveY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float siltX = ref MemoryMarshal.GetArrayDataReference(_siltX);
        ref float siltY = ref MemoryMarshal.GetArrayDataReference(_siltY);
        for (int y = fromRow; y <= toRow; y++)
        {
            int row = At(0, y);
            if (y < toRow)
                for (int i = row; i <= row + Width; i += Vector<float>.Count)
                    Move(ref flowX, ref moveX, ref siltX, i, 1);
            if (y < toRow || toRow == Height)
                for (int i = row; i < row + Width; i += Vector<float>.Count)
                    Move(ref flowY, ref moveY, ref siltY, i, Stride);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Move(ref float flow, ref float move, ref float silt, int i, int back)
    {
        ref float share = ref MemoryMarshal.GetArrayDataReference(_share);
        ref float load = ref MemoryMarshal.GetArrayDataReference(_load);
        var perStep = new Vector<float>(_seconds / Settings.CellSize * PerUnit);
        var unit = new Vector<float>(Unit);
        var perUnit = new Vector<float>(PerUnit);
        var wanted = Load(ref flow, i);
        var forward = Vector.GreaterThan(wanted, Vector<float>.Zero);
        var given = wanted * Vector.ConditionalSelect(forward, Load(ref share, i - back), Load(ref share, i));
        var moved = Vector.Truncate(given * perStep) * unit;
        var carried = Vector.Truncate(moved * Vector.ConditionalSelect(forward, Load(ref load, i - back), Load(ref load, i)) * perUnit) * unit;
        Store(given, ref flow, i);
        Store(moved, ref move, i);
        Store(carried, ref silt, i);
    }

    private void CountSpill()
    {
        long fluid = 0, silt = 0;
        for (int y = 0; y < Height; y++)
        {
            int left = At(0, y), right = At(Width, y);
            fluid += (long)((_moveX[right] - _moveX[left]) * PerUnit);
            silt += (long)((_siltX[right] - _siltX[left]) * PerUnit);
        }
        int top = At(0, 0), bottom = At(0, Height);
        for (int x = 0; x < Width; x++)
        {
            fluid += (long)((_moveY[bottom + x] - _moveY[top + x]) * PerUnit);
            silt += (long)((_siltY[bottom + x] - _siltY[top + x]) * PerUnit);
        }
        SpilledUnits += fluid;
        SpilledSiltUnits += silt;
    }

    private void Apply(int fromRow, int toRow)
    {
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float silt = ref MemoryMarshal.GetArrayDataReference(Silt);
        ref float moveX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float moveY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float siltX = ref MemoryMarshal.GetArrayDataReference(_siltX);
        ref float siltY = ref MemoryMarshal.GetArrayDataReference(_siltY);
        for (int y = fromRow; y < toRow; y++)
        {
            int row = At(0, y);
            for (int i = row; i < row + Width; i += Vector<float>.Count)
            {
                Store(Load(ref depth, i) + (Load(ref moveX, i) - Load(ref moveX, i + 1))
                    + (Load(ref moveY, i) - Load(ref moveY, i + Stride)), ref depth, i);
                Store(Load(ref silt, i) + (Load(ref siltX, i) - Load(ref siltX, i + 1))
                    + (Load(ref siltY, i) - Load(ref siltY, i + Stride)), ref silt, i);
            }
        }
    }

    private void Wear(int fromRow, int toRow)
    {
        var s = Settings;
        var half = new Vector<float>(0.5f);
        var shallow = new Vector<float>(0.05f);
        var capacity = new Vector<float>(s.CarryCapacity);
        var pick = new Vector<float>(s.PickUpRate * s.StepSeconds);
        var settle = new Vector<float>(s.SettleRate * s.StepSeconds);
        var unit = new Vector<float>(Unit);
        var perUnit = new Vector<float>(PerUnit);
        ref float ground = ref MemoryMarshal.GetArrayDataReference(Ground);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float silt = ref MemoryMarshal.GetArrayDataReference(Silt);
        ref float hardness = ref MemoryMarshal.GetArrayDataReference(Hardness);
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        for (int y = fromRow; y < toRow; y++)
        {
            int row = At(0, y);
            for (int i = row; i < row + Width; i += Vector<float>.Count)
            {
                var held = Load(ref depth, i);
                var alongX = (Load(ref flowX, i) + Load(ref flowX, i + 1)) * half;
                var alongY = (Load(ref flowY, i) + Load(ref flowY, i + Stride)) * half;
                var flow = Vector.SquareRoot(alongX * alongX + alongY * alongY);
                var speed = flow / Vector.MaxNative(held, shallow);
                var carried = Load(ref silt, i);
                var room = capacity * flow * speed - carried;
                var rate = Vector.ConditionalSelect(Vector.GreaterThan(room, Vector<float>.Zero), pick / Load(ref hardness, i), settle);
                // Positive takes from the ground, negative gives back. Truncation keeps it from giving more than it carries.
                var taken = Vector.Truncate(room * rate * perUnit) * unit;
                taken = Vector.MaxNative(taken, -carried);
                Store(Load(ref ground, i) - taken, ref ground, i);
                Store(carried + taken, ref silt, i);
            }
        }
    }

    private void Slump()
    {
        var steepest = new Vector<float>(Settings.ReposeSlope * Settings.CellSize);
        var portion = new Vector<float>(0.2f * PerUnit);
        var unit = new Vector<float>(Unit);
        ref float ground = ref MemoryMarshal.GetArrayDataReference(Ground);
        ref float moveX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float moveY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        for (int y = 0; y <= Height; y++)
        {
            int row = At(0, y);
            for (int i = row; i <= row + Width; i += Vector<float>.Count)
            {
                Slide(ref ground, ref moveX, i, 1);
                Slide(ref ground, ref moveY, i, Stride);
            }
            // Ground never falls off the rim.
            _moveX[row] = 0f;
            _moveX[row + Width] = 0f;
            if (y == 0 || y == Height) _moveY.AsSpan(row, Width).Clear();
        }
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row; i < row + Width; i += Vector<float>.Count)
                Store(Load(ref ground, i) + (Load(ref moveX, i) - Load(ref moveX, i + 1))
                    + (Load(ref moveY, i) - Load(ref moveY, i + Stride)), ref ground, i);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Slide(ref float g, ref float move, int i, int back)
        {
            var fall = Load(ref g, i - back) - Load(ref g, i);
            var excess = Vector.MaxNative(Vector.Abs(fall) - steepest, Vector<float>.Zero);
            var amount = Vector.Truncate(excess * portion) * unit;
            Store(Vector.ConditionalSelect(Vector.LessThan(fall, Vector<float>.Zero), -amount, amount), ref move, i);
        }
    }
}
