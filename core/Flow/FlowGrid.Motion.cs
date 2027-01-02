using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SecretGame.Core.Flow;

/// <summary>The passes that move fluid.</summary>
public sealed partial class FlowGrid
{
    private const float MaxCrossed = 0.65f;
    private const int MaxParts = 12;

    private float _seconds;
    private float[] _nextX, _nextY;
    private readonly float[] _moveX, _moveY, _siltX, _siltY, _share, _load, _felt;

    /// <summary>Fluid thinner than this is treated as this deep when its speed is worked out.</summary>
    private const float Shallow = 0.03f;

    /// <summary>How many parts the last step was split into.</summary>
    public int Parts { get; private set; } = 1;

    /// <summary>Advances by one fixed step.</summary>
    public void Step(bool wear = true)
    {
        Parts = PartsFor(WakeRows());
        SpreadAwake();
        _seconds = Settings.StepSeconds / Parts;
        Array.Clear(RimNow);
        Raised.Clear();
        LowerLips();
        float[] felt = Ground;
        for (int part = 0; part < Parts; part++)
        {
            if (Brink == null) RefreshRim();
            else CarryEddies();
            if (Leans > 0f)
            {
                felt = ApplyLean();
                Raised.Clear();
                AddPresses();
            }
            else if (part == 0 && _presses.Count + _stands.Count > 0) felt = ApplyPresses();
            MeasureSpeed();
            StillLips();
            Accelerate(felt);
            (FlowX, _nextX) = (_nextX, FlowX);
            (FlowY, _nextY) = (_nextY, FlowY);
            Limit();
            Transfer();
            if (Brink == null) CountSpill();
            Apply();
            EmptyLips();
        }
        _presses.Clear();
        _stands.Clear();
        _held.Clear();
        if (wear) WearGround();
        CarryGround();
        Steps++;
    }

    /// <summary>Works out what follows from the state, such as <see cref="Speed"/>, for a grid that was just filled from a file.</summary>
    internal void Remeasure()
    {
        WakeRows();
        SpreadAwake();
        MeasureSpeed();
        StillLips();
    }

    // ---- what is awake ----------------------------------------------------------------------------------

    /// <summary>
    /// For each row, the columns between which anything can happen in this step. Most of a land is dry, or wet only with a film
    /// too thin to move, and every pass would leave it exactly as it is. Row by row is enough: it saves about half.
    /// </summary>
    private readonly int[] _from, _to;
    /// <summary>The same for the row of vertical pipes above each row of cells: wide enough for the cells on both sides.</summary>
    private readonly int[] _pipeFrom, _pipeTo;
    private readonly int[] _raw;

    /// <summary>Work on every cell, awake or not. Slower, with the same result to the last bit. For the test that proves it.</summary>
    public bool NothingSleeps { get; set; }

    /// <summary>Finds the awake part of each row and returns the greatest depth.</summary>
    private float WakeRows()
    {
        // Half as deep again is the most that sharpening can add to a film at an edge.
        var still = new Vector<float>(Settings.ClingDepth / 1.6f);
        var zero = Vector<float>.Zero;
        var deepest = zero;
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float silt = ref MemoryMarshal.GetArrayDataReference(Silt);
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y), first = Width, last = 0;
            for (int x = 0; x < Width; x += Vector<float>.Count)
            {
                int i = row + x;
                var held = Load(ref depth, i);
                deepest = Vector.MaxNative(deepest, held);
                var moving = (Vector.Abs(Load(ref flowX, i)) + Vector.Abs(Load(ref flowX, i + 1))) + (Vector.Abs(Load(ref flowY, i)) + Vector.Abs(Load(ref flowY, i + Stride)));
                if (!NothingSleeps && !Vector.GreaterThanAny(held, still) && Vector.EqualsAll(moving + Load(ref silt, i), zero)) continue;
                if (first == Width) first = x;
                last = x + Vector<float>.Count;
            }
            _raw[2 * y] = first;
            _raw[2 * y + 1] = last;
        }
        float most = 0f;
        for (int i = 0; i < Vector<float>.Count; i++) most = MathF.Max(most, deepest[i]);
        return most;
    }

    /// <summary>
    /// Widens the awake part by as far as fluid can get in one step, one cell for each part of it, and a little more. Then
    /// clears old flows where rows have fallen asleep since the last step: both copies are always zero outside the awake part.
    /// </summary>
    private void SpreadAwake()
    {
        int reach = Parts + 2;
        for (int y = 0; y < Height; y++)
        {
            int first = Width, last = 0;
            for (int near = Math.Max(0, y - reach); near <= Math.Min(Height - 1, y + reach); near++)
            {
                first = Math.Min(first, _raw[2 * near]);
                last = Math.Max(last, _raw[2 * near + 1]);
            }
            bool any = first < last;
            int from = any ? Math.Max(0, first - reach) / Vector<float>.Count * Vector<float>.Count : 0;
            int to = any ? Math.Min(Width, (last + reach + Vector<float>.Count - 1) / Vector<float>.Count * Vector<float>.Count) : 0;
            Forget(FlowX, _nextX, y, _from[y], _to[y], from, to, Vector<float>.Count);
            _from[y] = from;
            _to[y] = to;
        }
        for (int y = 0; y <= Height; y++)
        {
            int above = Math.Max(0, y - 1), below = Math.Min(Height - 1, y);
            bool one = _from[above] < _to[above], two = _from[below] < _to[below];
            int from = one && two ? Math.Min(_from[above], _from[below]) : one ? _from[above] : _from[below];
            int to = Math.Max(_to[above], _to[below]);
            Forget(FlowY, _nextY, y, _pipeFrom[y], _pipeTo[y], from, to, 0);
            _pipeFrom[y] = from;
            _pipeTo[y] = to;
        }
    }

    /// <param name="beyond">How far past the end of a row its pipes are worked out. Horizontal ones go one block on, for the right edge of the last cell.</param>
    private void Forget(float[] one, float[] other, int y, int oldFrom, int oldTo, int from, int to, int beyond)
    {
        if (oldFrom >= oldTo || (from <= oldFrom && to >= oldTo)) return;
        int row = At(0, y), end = oldTo + beyond;
        foreach (float[] flows in (ReadOnlySpan<float[]>)[one, other])
        {
            if (from >= to) { flows.AsSpan(row + oldFrom, end - oldFrom).Clear(); continue; }
            if (from > oldFrom) flows.AsSpan(row + oldFrom, Math.Min(from, end) - oldFrom).Clear();
            int rest = Math.Max(to + beyond, oldFrom);
            if (rest < end) flows.AsSpan(row + rest, end - rest).Clear();
        }
    }

    /// <summary>
    /// Waves in deep fluid are fast. One that crosses more than about a cell per step makes the surface explode into a
    /// checkerboard (measured: at half-metre cells one step copes with 10 m of depth and fails at 15 m), so deep fluid
    /// gets several shorter steps. The deepest cell decides, and a maximum does not depend on the order it is taken in.
    /// </summary>
    private int PartsFor(float deepest)
    {
        float crossed = MathF.Sqrt(2f * Settings.Gravity * deepest) * Settings.StepSeconds / Settings.CellSize;
        return Math.Clamp((int)MathF.Ceiling(crossed / MaxCrossed), 1, MaxParts);
    }

    /// <summary>How fast the fluid in each cell is moving, and which way.</summary>
    private void MeasureSpeed()
    {
        var half = new Vector<float>(0.5f);
        var shallow = new Vector<float>(Shallow);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        ref float speed = ref MemoryMarshal.GetArrayDataReference(Speed);
        ref float speedX = ref MemoryMarshal.GetArrayDataReference(AlongX);
        ref float speedY = ref MemoryMarshal.GetArrayDataReference(AlongY);
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row + _from[y]; i < row + _to[y]; i += Vector<float>.Count)
            {
                var deep = Vector.MaxNative(Load(ref depth, i), shallow);
                var alongX = (Load(ref flowX, i) + Load(ref flowX, i + 1)) * half / deep;
                var alongY = (Load(ref flowY, i) + Load(ref flowY, i + Stride)) * half / deep;
                Store(alongX, ref speedX, i);
                Store(alongY, ref speedY, i);
                Store(Vector.SquareRoot(alongX * alongX + alongY * alongY), ref speed, i);
            }
        }
    }

    /// <summary>The ground as the fluid feels it while something leans on it.</summary>
    private float[] ApplyPresses()
    {
        Ground.CopyTo(_felt, 0);
        AddPresses();
        return _felt;
    }

    private void AddPresses()
    {
        foreach (var (patch, metres) in _presses)
            for (int y = patch.Y0; y <= patch.Y1; y++)
                for (int x = patch.X0; x <= patch.X1; x++) _felt[At(x, y)] += metres * patch.Cone(x, y);
        // What stands there is as hard as it is high, whatever leans on the fluid beside it.
        const float steep = 3f;
        foreach (var (patch, radius, top) in _stands)
            for (int y = patch.Y0; y <= patch.Y1; y++)
                for (int x = patch.X0; x <= patch.X1; x++)
                {
                    float off = patch.Away(x, y) - radius, high = top - MathF.Max(off, 0f) * steep - LeanAt(x, y);
                    int i = At(x, y);
                    if (off >= 1.5f || high <= _felt[i]) continue;
                    Raised.Add((i, high - _felt[i]));
                    _felt[i] = high;
                }
    }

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

    /// <summary>Constants of one part of a step, spread across vector lanes once.</summary>
    private readonly struct PipeConstants(FlowSettings s, float seconds)
    {
        public readonly Vector<float> Push = new(s.Gravity * seconds / s.CellSize);
        public readonly Vector<float> Drag = new(3f * s.Viscosity * seconds);
        public readonly Vector<float> Slip = new(s.Slip);
        public readonly Vector<float> Cling = new(s.ClingDepth);
        public readonly Vector<float> Rough = new(s.Roughness * seconds);
        public readonly Vector<float> Fastest = new(s.MaxSpeed);
        public readonly Vector<float> Skin = new(s.BeadHeight);
        public readonly Vector<float> PerBead = new(1f / s.BeadDepth);
        public readonly Vector<float> Sharp = new(0.5f * s.Sharpness);
    }

    /// <summary>
    /// The share of its neighbours' motion that a pipe takes on in one part of a step. Beyond a half, pipes that alternate
    /// swap signs every step instead of calming down (measured: a checkerboard a centimetre high that never dies).
    /// </summary>
    public static float Cohesion(FlowSettings s, float seconds) => MathF.Min(0.5f, 4f * s.Cohesion * seconds / (s.CellSize * s.CellSize));

    private void Accelerate(float[] felt)
    {
        var k = new PipeConstants(Settings, _seconds);
        float cohesion = Cohesion(Settings, _seconds);
        var own = new Vector<float>(1f - cohesion);
        var others = new Vector<float>(cohesion * 0.25f);
        var carry = new Vector<float>(0.5f * Settings.Carry * _seconds / Settings.CellSize);
        ref float ground = ref MemoryMarshal.GetArrayDataReference(felt);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        ref float speed = ref MemoryMarshal.GetArrayDataReference(Speed);
        ref float speedX = ref MemoryMarshal.GetArrayDataReference(AlongX);
        ref float speedY = ref MemoryMarshal.GetArrayDataReference(AlongY);
        // Results go to a second pair of arrays: updating in place would make each pipe depend on the order of the work.
        ref float nextX = ref MemoryMarshal.GetArrayDataReference(_nextX);
        ref float nextY = ref MemoryMarshal.GetArrayDataReference(_nextY);
        for (int y = 0; y <= Height; y++)
        {
            int row = At(0, y);
            if (y < Height && _from[y] < _to[y])
                for (int i = row + _from[y]; i <= row + _to[y]; i += Vector<float>.Count)
                    Store(Pipe(Load(ref depth, i - 2), Load(ref ground, i - 1), Load(ref depth, i - 1), Load(ref ground, i), Load(ref depth, i), Load(ref depth, i + 1),
                        Blend(ref flowX, ref speedX, ref speedY, i, 1), Vector.MaxNative(Load(ref speed, i - 1), Load(ref speed, i)), k), ref nextX, i);
            // There is one more row of vertical pipes than of cells: the last one is the bottom rim.
            for (int i = row + _pipeFrom[y]; i < row + _pipeTo[y]; i += Vector<float>.Count)
                Store(Pipe(Load(ref depth, i - 2 * Stride), Load(ref ground, i - Stride), Load(ref depth, i - Stride), Load(ref ground, i), Load(ref depth, i), Load(ref depth, i + Stride),
                    Blend(ref flowY, ref speedX, ref speedY, i, Stride), Vector.MaxNative(Load(ref speed, i - Stride), Load(ref speed, i)), k), ref nextY, i);
        }

        // What a pipe carries on with: its own motion, a little of that of the four beside it, and in place of some of its own
        // that of the ones upstream, which the fluid has brought along.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Vector<float> Blend(ref float flow, ref float speedX, ref float speedY, int i, int back)
        {
            var zero = Vector<float>.Zero;
            var alongX = carry * (Load(ref speedX, i - back) + Load(ref speedX, i));
            var alongY = carry * (Load(ref speedY, i - back) + Load(ref speedY, i));
            var left = Vector.MaxNative(alongX, zero);
            var right = Vector.MaxNative(-alongX, zero);
            var above = Vector.MaxNative(alongY, zero);
            var below = Vector.MaxNative(-alongY, zero);
            var total = (left + right) + (above + below);
            // Never more than it has to give up.
            var part = Vector.MinNative(Vector<float>.One, own / (total + new Vector<float>(1e-6f)));
            return (own - total * part) * Load(ref flow, i)
                + (((others + left * part) * Load(ref flow, i - 1) + (others + right * part) * Load(ref flow, i + 1))
                + ((others + above * part) * Load(ref flow, i - Stride) + (others + below * part) * Load(ref flow, i + Stride)));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Pipe(Vector<float> beyondA, Vector<float> groundA, Vector<float> depthA, Vector<float> groundB, Vector<float> depthB, Vector<float> beyondB,
        Vector<float> flow, Vector<float> speed, in PipeConstants k)
    {
        var surfaceA = groundA + depthA;
        var surfaceB = groundB + depthB;
        // Depth of fluid that can actually pass over the higher of the two floors.
        var film = Vector.MaxNative(surfaceA, surfaceB) - Vector.MaxNative(groundA, groundB);
        var head = (surfaceA + Skin(depthA, k)) - (surfaceB + Skin(depthB, k));
        // The depth at the edge itself, and not at the middle of the cell it comes from: half way along the gentler of the two
        // slopes on either side of that cell, or no slope at all where it is a crest or a trough.
        var forward = Vector.GreaterThan(head, Vector<float>.Zero);
        var from = Vector.ConditionalSelect(forward, depthA, depthB);
        var behind = from - Vector.ConditionalSelect(forward, beyondA, beyondB);
        var ahead = Vector.ConditionalSelect(forward, depthB, depthA) - from;
        var gentler = Vector.MaxNative(Vector.MinNative(behind, ahead), Vector<float>.Zero) + Vector.MinNative(Vector.MaxNative(behind, ahead), Vector<float>.Zero);
        film *= Vector<float>.One + k.Sharp * gentler / (from + new Vector<float>(1e-6f));
        // Thick fluid sticks to the ground, and all fluid drags on it by the square of its speed. The speed is that of the
        // whole cell and not of this one pipe, so that both parts of a slanting motion are slowed alike and it stays straight.
        var drag = k.Drag / (film * (film + k.Slip) + new Vector<float>(1e-6f)) + k.Rough * speed / Vector.MaxNative(film, k.Cling);
        var next = (flow + k.Push * film * head) / (Vector<float>.One + drag);
        var limit = film * k.Fastest;
        next = Vector.MinNative(Vector.MaxNative(next, -limit), limit);
        return Vector.ConditionalSelect(Vector.GreaterThan(film, k.Cling), next, Vector<float>.Zero);
    }

    /// <summary>
    /// The push of the fluid's own skin, in metres of head: greatest where there is no fluid, gone where it is as thick as a
    /// bead. It holds back a front on level ground until it has a rounded edge, and draws thin films into thicker fluid.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> Skin(Vector<float> depth, in PipeConstants k) =>
        k.Skin * Vector.MaxNative(Vector<float>.Zero, Vector<float>.One - depth * k.PerBead);

    private void Limit()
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
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row + _from[y]; i < row + _to[y]; i += Vector<float>.Count)
            {
                var leaving = Vector.MaxNative(Load(ref flowX, i + 1), zero) - Vector.MinNative(Load(ref flowX, i), zero)
                    + Vector.MaxNative(Load(ref flowY, i + Stride), zero) - Vector.MinNative(Load(ref flowY, i), zero);
                var held = Load(ref depth, i);
                Store(Vector.MinNative(one, most * held / (leaving * perStep + tiny)), ref share, i);
                Store(Load(ref silt, i) / (held + tiny), ref load, i);
            }
        }
    }

    private void Transfer()
    {
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        ref float moveX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float moveY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float siltX = ref MemoryMarshal.GetArrayDataReference(_siltX);
        ref float siltY = ref MemoryMarshal.GetArrayDataReference(_siltY);
        for (int y = 0; y <= Height; y++)
        {
            int row = At(0, y);
            if (y < Height && _from[y] < _to[y])
                for (int i = row + _from[y]; i <= row + _to[y]; i += Vector<float>.Count)
                    Move(ref flowX, ref moveX, ref siltX, i, 1);
            for (int i = row + _pipeFrom[y]; i < row + _pipeTo[y]; i += Vector<float>.Count)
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
        // The flow itself is kept in whole units too. It is finer than anything that can be seen, and lets a save be exact and small.
        given = Vector.Truncate(given * perUnit) * unit;
        var moved = Vector.Truncate(given * perStep) * unit;
        var carried = Vector.Truncate(moved * Vector.ConditionalSelect(forward, Load(ref load, i - back), Load(ref load, i)) * perUnit) * unit;
        Store(given, ref flow, i);
        Store(moved, ref move, i);
        Store(carried, ref silt, i);
    }

    private void CountSpill()
    {
        int top = At(0, 0), bottom = At(0, Height);
        for (int x = _pipeFrom[0]; x < _pipeTo[0]; x++) Count(x, -_moveY[top + x], -_siltY[top + x]);
        for (int x = _pipeFrom[Height]; x < _pipeTo[Height]; x++) Count(Width + Height + (Width - 1 - x), _moveY[bottom + x], _siltY[bottom + x]);
        for (int y = 0; y < Height; y++)
        {
            int left = At(0, y), right = At(Width, y);
            if (_from[y] >= _to[y]) continue;
            if (_to[y] == Width) Count(Width + y, _moveX[right], _siltX[right]);
            if (_from[y] == 0) Count(2 * Width + Height + (Height - 1 - y), -_moveX[left], -_siltX[left]);
        }

        // The rim cells are counted clockwise, and so are the stretches of them.
        void Count(int k, float fluid, float silt)
        {
            if (fluid == 0f) return;
            RimNow[k] += fluid;
            RimUnits[k / StretchCells] += (long)(fluid * PerUnit);
            RimSiltUnits[k / StretchCells] += (long)(silt * PerUnit);
        }
    }

    private void Apply()
    {
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float silt = ref MemoryMarshal.GetArrayDataReference(Silt);
        ref float moveX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float moveY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float siltX = ref MemoryMarshal.GetArrayDataReference(_siltX);
        ref float siltY = ref MemoryMarshal.GetArrayDataReference(_siltY);
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row + _from[y]; i < row + _to[y]; i += Vector<float>.Count)
            {
                Store(Load(ref depth, i) + (Load(ref moveX, i) - Load(ref moveX, i + 1))
                    + (Load(ref moveY, i) - Load(ref moveY, i + Stride)), ref depth, i);
                Store(Load(ref silt, i) + (Load(ref siltX, i) - Load(ref siltX, i + 1))
                    + (Load(ref siltY, i) - Load(ref siltY, i + Stride)), ref silt, i);
            }
        }
    }
}
