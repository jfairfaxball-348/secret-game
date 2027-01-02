using System.Numerics;
using System.Runtime.CompilerServices;

namespace SecretGame.Core.Flow;

/// <summary>
/// A thick fluid running over a height grid of layered ground, wearing it down and leaving silt where it slows.
///
/// Method: every edge between two cells is a pipe holding a flow. In a step each pipe takes on some of the motion of
/// the pipes beside it and of those the fluid has just come through, is pushed by the difference in surface height, and is
/// damped by the drag of the ground, solved implicitly (so thick, slow fluid stays stable). Then every cell is
/// limited to giving away less than it holds, and the fluid moves.
///
/// Two properties are load-bearing and must survive any rewrite:
/// 1. Exact conservation. Every field is a whole number of <see cref="Unit"/>, and every
///    transfer is truncated to whole units before it is taken from one cell and given to another. Whole
///    units below 256 m add and subtract without rounding in a 32-bit float, so volume is conserved
///    to the last bit, for ever, without a correction pass. It is also what lets the state be saved exactly.
/// 2. Repeatability. All arithmetic is per cell, never a sum across vector lanes, so the result does not
///    depend on how wide this processor's vectors are or on how many threads ran.
///
/// This file holds the state and what others may do to it. The motion is in FlowGrid.Motion.cs, the wear in FlowGrid.Wear.cs.
/// </summary>
public sealed partial class FlowGrid
{
    /// <summary>The quantum of volume: metres of depth over one cell. 2^-16, about 15 micrometres.</summary>
    public const float Unit = 1f / 65536f;
    public const float PerUnit = 65536f;
    /// <summary>Width and height must be multiples of this.</summary>
    public const int Pad = 16;
    /// <summary>Cells of rim counted together in <see cref="RimUnits"/>.</summary>
    public const int StretchCells = 8;
    private const float WallHeight = 1e4f;

    public readonly FlowSettings Settings;
    public readonly int Width, Height;

    /// <summary>Distance in the arrays between a cell and the one below it.</summary>
    public readonly int Stride;

    /// <summary>Height of the ground, loose matter included.</summary>
    public readonly float[] Ground;
    public readonly float[] Depth;
    /// <summary>Solid matter carried by the fluid in each cell, in metres of ground.</summary>
    public readonly float[] Silt;
    /// <summary>How much of the top of <see cref="Ground"/> is loose: silt that settled, or rock that toppled.</summary>
    public readonly float[] Loose;
    /// <summary>Resistance to wear of the rock now under each cell. 1 is soft earth. Follows from <see cref="Layers"/> as the ground is cut.</summary>
    public readonly float[] Hardness;
    public readonly Layers Layers;
    /// <summary>How fast the fluid in each cell was moving after the last step, m/s. Follows from the flows. Means nothing where there is no fluid.</summary>
    public readonly float[] Speed;
    /// <summary>The velocity of the fluid in each cell, m/s, whose length is <see cref="Speed"/>.</summary>
    public readonly float[] AlongX, AlongY;
    /// <summary>How hard fluid is falling into each cell over a sheer drop: the square of the speed it gained on the way, m²/s². Follows from the state too.</summary>
    public readonly float[] Falls;

    /// <summary>
    /// What went over the rim in the last step alone, for every cell of it, in metres of depth. In the same order as <see cref="RimUnits"/>.
    /// For whoever draws it falling.
    /// </summary>
    public readonly float[] RimNow;

    /// <summary>Flow across each cell's left edge and top edge, in m²/s. Positive runs right and down.</summary>
    public float[] FlowX { get; private set; }
    public float[] FlowY { get; private set; }

    /// <summary>
    /// Everything that has gone over the rim since the start, in units, by stretch of <see cref="StretchCells"/> cells.
    /// Clockwise from the top left corner: along the top, down the right, back along the bottom, up the left.
    /// </summary>
    public readonly long[] RimUnits, RimSiltUnits;
    public long SpilledUnits => RimUnits.Sum();
    public long SpilledSiltUnits => RimSiltUnits.Sum();
    public long Steps { get; internal set; }
    /// <summary>Steps that went by between two pictures, when more than one did at once because somebody looks at a longer time in a shorter one. Nothing that is real depends on it.</summary>
    public long Unwatched { get; set; }
    /// <summary>The clock for everything that is only there to be seen. It never skips anything.</summary>
    public long Watched => Steps - Unwatched;

    /// <param name="brink">Where the land ends, if that is before its grid does.</param>
    public FlowGrid(int width, int height, FlowSettings? settings = null, Brink? brink = null)
    {
        if (width % Pad != 0 || height % Pad != 0) throw new ArgumentException($"Width and height must be multiples of {Pad}.");
        Settings = settings ?? new FlowSettings();
        Width = width;
        Height = height;
        Stride = Pad + width + Pad;
        // Two rows above and two below: every pipe, those on the rim included, looks at two cells to either side of it.
        int n = Stride * (height + 4);
        float[] Field() => new float[n];
        Ground = Field();
        Depth = Field();
        Silt = Field();
        Loose = Field();
        Hardness = Field();
        Array.Fill(Hardness, 1f);
        Layers = new Layers(n);
        FlowX = Field();
        FlowY = Field();
        _nextX = Field();
        _nextY = Field();
        _moveX = Field();
        _moveY = Field();
        _siltX = Field();
        _siltY = Field();
        _share = Field();
        _load = Field();
        _felt = Field();
        Speed = Field();
        AlongX = Field();
        AlongY = Field();
        Falls = Field();
        _from = new int[height];
        _to = new int[height];
        _pipeFrom = new int[height + 1];
        _pipeTo = new int[height + 1];
        _raw = new int[2 * height];
        RimUnits = new long[2 * (width + height) / StretchCells];
        RimSiltUnits = new long[RimUnits.Length];
        RimNow = new float[2 * (width + height)];
        if (brink == null) return;
        Brink = brink;
        _solid = FindBrink(brink);
        _lips = FindLips(brink, _solid);
        FindEddies(_solid);
        FindBeyond(_solid);
        ClearBeyond();
    }

    /// <summary>Array index of a cell. Column and row -1 and Width/Height are the void beyond the rim.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int At(int x, int y) => (y + 2) * Stride + Pad + x;

    public static float Quantise(float metres) => MathF.Round(metres * PerUnit) * Unit;

    /// <summary>Volume in units, and back. One unit of depth over one cell.</summary>
    public long UnitsOf(double cubicMetres) => (long)Math.Round(cubicMetres / (Settings.CellSize * (double)Settings.CellSize) * PerUnit);
    public double CubicMetresOf(long units) => units * (double)Unit * Settings.CellSize * Settings.CellSize;

    /// <summary>Lays down solid ground, with nothing loose on it, and looks up what rock is at its surface.</summary>
    public void SetGround(Func<int, int, float> height)
    {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                Ground[At(x, y)] = Quantise(height(x, y));
                Loose[At(x, y)] = 0f;
            }
        Settled();
    }

    /// <summary>The cell at a place along the rim, counted as in <see cref="RimNow"/>.</summary>
    public (int X, int Y) RimCell(int k)
    {
        if (Brink != null) return (Verges[k].X, Verges[k].Y);
        if (k < Width) return (k, 0);
        if ((k -= Width) < Height) return (Width - 1, k);
        if ((k -= Height) < Width) return (Width - 1 - k, Height - 1);
        return (0, Height - 1 - (k - Width));
    }

    // ---- what others may do ----------------------------------------------------------------------------

    /// <summary>The middle of a stretch of rim, in cells, and the direction out over the edge.</summary>
    public (float X, float Y, int OutX, int OutY) StretchAt(int stretch)
    {
        if (Brink != null)
        {
            Verge v = Verges[stretch * StretchCells + StretchCells / 2];
            bool across_ = MathF.Abs(v.Out.X) > MathF.Abs(v.Out.Y);
            return (v.X, v.Y, across_ ? Math.Sign(v.Out.X) : 0, across_ ? 0 : Math.Sign(v.Out.Y));
        }
        int across = Width / StretchCells, down = Height / StretchCells;
        float Middle(int k) => (k + 0.5f) * StretchCells - 0.5f;
        if (stretch < across) return (Middle(stretch), 0, 0, -1);
        if ((stretch -= across) < down) return (Width - 1, Middle(stretch), 1, 0);
        if ((stretch -= down) < across) return (Middle(across - 1 - stretch), Height - 1, 0, 1);
        return (0, Middle(down - 1 - (stretch - across)), -1, 0);
    }

    /// <summary>
    /// Adds exactly this many units in a soft round patch, position and radius in cells. Returns what was added: all of
    /// it, or nothing if the patch misses the ground altogether.
    /// </summary>
    public long Pour(float centreX, float centreY, float radius, long units)
    {
        Patch patch = PatchOf(centreX, centreY, radius);
        double total = 0;
        for (int y = patch.Y0; y <= patch.Y1; y++)
            for (int x = patch.X0; x <= patch.X1; x++) if (!Void(x, y)) total += patch.Soft(x, y);
        if (total <= 0 || units <= 0) return 0;
        // Each cell gets the difference between two rounded running totals, so the parts always add up to the whole.
        double soFar = 0;
        long given = 0;
        for (int y = patch.Y0; y <= patch.Y1; y++)
            for (int x = patch.X0; x <= patch.X1; x++)
            {
                double share = patch.Soft(x, y);
                if (share == 0 || Void(x, y)) continue;
                soFar += share;
                long upToHere = soFar >= total ? units : (long)(units * (soFar / total));
                Depth[At(x, y)] += (upToHere - given) * Unit;
                given = upToHere;
            }
        return given;
    }

    /// <summary>How many units lie in a round patch, counting less towards its edge, as <see cref="Draw"/> does.</summary>
    public double Within(float centreX, float centreY, float radius)
    {
        Patch patch = PatchOf(centreX, centreY, radius);
        double within = 0;
        for (int y = patch.Y0; y <= patch.Y1; y++)
            for (int x = patch.X0; x <= patch.X1; x++) within += patch.Soft(x, y) * (Depth[At(x, y)] * PerUnit);
        return within;
    }

    /// <summary>
    /// Takes up to this many units from a round patch, most from where it is deepest and nearest. Returns what was really
    /// taken. What the fluid was carrying stays behind.
    /// </summary>
    public long Draw(float centreX, float centreY, float radius, long units)
    {
        double within = Within(centreX, centreY, radius);
        if (within <= 0 || units <= 0) return 0;
        Patch patch = PatchOf(centreX, centreY, radius);
        double part = Math.Min(1, units / within);
        long taken = 0;
        for (int y = patch.Y0; y <= patch.Y1; y++)
            for (int x = patch.X0; x <= patch.X1; x++)
            {
                int i = At(x, y);
                long held = (long)(Depth[i] * PerUnit);
                // Rounded up, or the last traces would never come away.
                long take = Math.Min(Math.Min(held, units - taken), (long)Math.Ceiling(held * part * patch.Soft(x, y)));
                Depth[i] = (held - take) * Unit;
                taken += take;
            }
        return taken;
    }

    /// <summary>
    /// Leans on the fluid for the next step only. The ground feels higher (positive metres: fluid is pushed away) or lower
    /// (negative: fluid runs in, uphill if need be) by this much at the centre, falling evenly to nothing at the radius.
    /// </summary>
    public void Press(float centreX, float centreY, float radius, float metres) => _presses.Add((PatchOf(centreX, centreY, radius), metres));

    /// <summary>Whether there is no land in a cell of the grid.</summary>
    private bool Void(int x, int y) => _solid != null && _solid[At(x, y)] == 0f;

    /// <summary>Whether a cell is no land, or lies right at the edge of it.</summary>
    private bool Outermost(int x, int y) => Brink != null && Brink.Inside[y * Width + x] <= Settings.CellSize;

    private readonly List<(Patch Patch, float Metres)> _presses = [];

    /// <summary>
    /// Something stands in the fluid during the next step only: within this radius the ground feels at least as high as "top", and falls away steeply beyond.
    /// So the fluid goes round it, or over it once it is deep enough.
    /// </summary>
    public void Stand(float centreX, float centreY, float radius, float top) => _stands.Add((PatchOf(centreX, centreY, radius + 1.5f), radius, top));

    private readonly List<(Patch Patch, float Radius, float Top)> _stands = [];

    // A sinker that hits after Grid.Step queues pressure for the following step.
    // Copy it along with the water. Patch bounds follow from the exact arguments.
    internal void CopyPending(FlowGrid source)
    {
        _presses.Clear();
        _presses.AddRange(source._presses);
        _stands.Clear();
        _stands.AddRange(source._stands);
    }

    internal void WritePending(BinaryWriter w)
    {
        void Put(Patch p, float radius, float value)
        {
            w.Write(p.CentreX); w.Write(p.CentreY); w.Write(radius); w.Write(value);
        }
        w.Write(_presses.Count);
        foreach (var (p, metres) in _presses) Put(p, p.Radius, metres);
        w.Write(_stands.Count);
        foreach (var (p, r, top) in _stands) Put(p, r, top);
    }

    internal void ReadPending(BinaryReader r)
    {
        int Count()
        {
            int count = r.ReadInt32();
            return count is >= 0 and <= 65536 ? count : throw new InvalidDataException("Invalid pending pressures.");
        }
        for (int i = Count(); i > 0; i--) Press(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = Count(); i > 0; i--) Stand(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }

    /// <summary>
    /// Fluid comes down there out of the air during the next step only, so hard (the square of a speed, as in <see cref="Falls"/>). It digs like any other fall, the less the
    /// deeper the fluid is that it falls into.
    /// </summary>
    public void Strike(float centreX, float centreY, float radius, float power) => _strikes.Add((PatchOf(centreX, centreY, radius), power));

    private readonly List<(Patch Patch, float Power)> _strikes = [];

    /// <summary>By how much whatever stood there in the last step was higher than the ground, for each cell where it was. If there is fluid in such a cell, that stands on top.</summary>
    internal readonly List<(int Cell, float By)> Raised = [];

    /// <summary>How far a dent throws what was in it, as a multiple of its own radius.</summary>
    public const float DentThrows = 1.8f;
    /// <summary>How much solid matter can be stirred up in fluid by force, as a share of its depth. More than it can hold for long.</summary>
    private const float Stirs = 0.6f;

    /// <summary>So near an edge rock has nothing behind it, in metres, and right at the edge it breaks that many times as easily.</summary>
    private const float Brittle = 5f, Snaps = 4f;

    /// <summary>How much more easily the rock in a cell breaks for being near an edge.</summary>
    public float Gives(int x, int y) => Brink == null ? 1f : 1f + (Snaps - 1f) * Math.Clamp(1f - Brink.Inside[y * Width + x] / Brittle, 0f, 1f);

    /// <summary>
    /// Beats a bowl into the ground and heaps what was in it up all round, as loose matter, or as silt where there is fluid. What lies loose gives way at once, and rock the
    /// less the harder it is. What would be heaped up beyond an edge breaks off, and is counted with the silt that goes over there. Returns how many units were moved.
    /// </summary>
    /// <param name="metres">How deep the middle gets in ground of hardness 1.</param>
    /// <param name="breaks">Whether it breaks rock, or only moves what lies loose.</param>
    public long Dent(float centreX, float centreY, float radius, float metres, bool breaks = true)
    {
        Patch around = PatchOf(centreX, centreY, radius * DentThrows);
        (int x0, int x1, int y0, int y1) = (Math.Max(1, around.X0), Math.Min(Width - 2, around.X1), Math.Max(1, around.Y0), Math.Min(Height - 2, around.Y1));
        double total = 0, past = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Outermost(x, y)) past += around.Heap(x, y, radius);
                else total += around.Heap(x, y, radius);
        if (total <= 0 || metres <= 0f) return 0;
        long dug = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float want = metres * around.Bowl(x, y, radius);
                if (want <= 0f || Void(x, y)) continue;
                int i = At(x, y);
                float lying = Loose[i], first = MathF.Min(lying, want);
                long loose = (long)(first * PerUnit), rock = breaks ? (long)(MathF.Min((want - first) * Gives(x, y) / Hardness[i], MathF.Max(Ground[i] - lying, 0f)) * PerUnit) : 0;
                Loose[i] -= loose * Unit;
                Ground[i] -= (loose + rock) * Unit;
                dug += loose + rock;
            }
        long moved = dug;
        if (breaks && past > 0)
        {
            long off = (long)(dug * (past / (total + past)));
            RimSiltUnits[NearestStretch(centreX, centreY)] += off;
            dug -= off;
        }
        // As in Pour: the parts always add up to the whole.
        double soFar = 0;
        long given = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (Outermost(x, y)) continue;
                double share = around.Heap(x, y, radius);
                int i = At(x, y);
                if (share > 0)
                {
                    soFar += share;
                    long upToHere = soFar >= total ? dug : (long)(dug * (soFar / total)), part = upToHere - given;
                    // What falls into fluid is stirred up in it, as much as that can take, and is carried off or settles later. So whoever breaks an edge at the
                    // waterline opens it, instead of heaping up a new one.
                    long stirred = Math.Clamp((long)((Stirs * Depth[i] - Silt[i]) * PerUnit), 0, part);
                    Silt[i] += stirred * Unit;
                    Loose[i] += (part - stirred) * Unit;
                    Ground[i] += (part - stirred) * Unit;
                    given = upToHere;
                }
                Hardness[i] = Layers.At(i, Ground[i] - Loose[i]);
            }
        return moved;
    }

    private int NearestStretch(float x, float y)
    {
        var at = new System.Numerics.Vector2((x - 0.5f * (Width - 1)) * Settings.CellSize, (y - 0.5f * (Height - 1)) * Settings.CellSize);
        int nearest = 0;
        float least = float.MaxValue;
        for (int k = 0; k < Verges.Length; k++)
            if (System.Numerics.Vector2.DistanceSquared(Verges[k].At, at) is var d && d < least) (least, nearest) = (d, k / StretchCells);
        return nearest;
    }

    /// <summary>Solid matter that comes down with fluid, in whole units. What the fluid there cannot carry lies down at once. Returns what was added:
    /// all of it, or nothing if the patch misses the land.</summary>
    public long Sow(float centreX, float centreY, float radius, long units)
    {
        Patch patch = PatchOf(centreX, centreY, radius);
        double total = 0;
        for (int y = patch.Y0; y <= patch.Y1; y++)
            for (int x = patch.X0; x <= patch.X1; x++) if (!Void(x, y) && !Outermost(x, y)) total += patch.Soft(x, y);
        if (total <= 0 || units <= 0) return 0;
        double soFar = 0;
        long given = 0;
        for (int y = patch.Y0; y <= patch.Y1; y++)
            for (int x = patch.X0; x <= patch.X1; x++)
            {
                double share = patch.Soft(x, y);
                if (share == 0 || Void(x, y) || Outermost(x, y)) continue;
                int i = At(x, y);
                soFar += share;
                long upToHere = soFar >= total ? units : (long)(units * (soFar / total)), part = upToHere - given;
                long stirred = Math.Clamp((long)((Stirs * Depth[i] - Silt[i]) * PerUnit), 0, part);
                Silt[i] += stirred * Unit;
                Loose[i] += (part - stirred) * Unit;
                Ground[i] += (part - stirred) * Unit;
                Hardness[i] = Layers.At(i, Ground[i] - Loose[i]);
                given = upToHere;
            }
        return given;
    }

    private Patch PatchOf(float x, float y, float radius) => new(x, y, radius,
        Math.Max(0, (int)MathF.Floor(x - radius)), Math.Min(Width - 1, (int)MathF.Ceiling(x + radius)),
        Math.Max(0, (int)MathF.Floor(y - radius)), Math.Min(Height - 1, (int)MathF.Ceiling(y + radius)));

    private readonly record struct Patch(float CentreX, float CentreY, float Radius, int X0, int X1, int Y0, int Y1)
    {
        /// <summary>1 in the middle, easing to 0 at the edge.</summary>
        public float Soft(int x, int y)
        {
            float dx = x - CentreX, dy = y - CentreY, t = 1f - (dx * dx + dy * dy) / (Radius * Radius);
            return t <= 0f ? 0f : t * t;
        }

        /// <summary>1 in the middle, falling at an even slope to 0 at the edge.</summary>
        public float Cone(int x, int y) => MathF.Max(0f, 1f - Away(x, y) / Radius);

        public float Away(int x, int y)
        {
            float dx = x - CentreX, dy = y - CentreY;
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>A round bowl of this radius in the middle of the patch: 1 at its deepest.</summary>
        public float Bowl(int x, int y, float radius)
        {
            float dx = x - CentreX, dy = y - CentreY;
            return MathF.Max(0f, 1f - (dx * dx + dy * dy) / (radius * radius));
        }

        /// <summary>The wall that is heaped up round that bowl: highest just outside its edge, and nothing at the edge of the patch.</summary>
        public float Heap(int x, int y, float radius)
        {
            float from = 0.72f * radius, t = (Away(x, y) - from) / (Radius - from);
            return t <= 0f || t >= 1f ? 0f : t * (1f - t) * (1f - t);
        }
    }

    // ---- accounts --------------------------------------------------------------------------------------

    public long FluidUnits() => Total(Depth);
    public long SiltUnits() => Total(Silt);
    public long GroundUnits() => Total(Ground);
    public long LooseUnits() => Total(Loose);

    private long Total(float[] field)
    {
        long sum = 0;
        for (int y = 0; y < Height; y++)
            for (int i = At(0, y), end = i + Width; i < end; i++)
                if (_solid == null || _solid[i] > 0f) sum += (long)(field[i] * PerUnit);
        return sum;
    }

    /// <summary>A fingerprint of the whole state, for tests and for comparing runs.</summary>
    public ulong Fingerprint()
    {
        ulong h = 0xCBF29CE484222325UL;
        void Mix(ulong v) => h = (h ^ v) * 0x100000001B3UL;
        foreach (float[] field in (float[][])[Ground, Depth, Silt, Loose, Hardness, FlowX, FlowY])
            for (int y = 0; y < Height; y++)
                foreach (float v in field.AsSpan(At(0, y), Width)) Mix(BitConverter.SingleToUInt32Bits(v == 0f ? 0f : v));
        foreach (long units in RimUnits) Mix((ulong)units);
        foreach (long units in RimSiltUnits) Mix((ulong)units);
        Mix((ulong)Steps);
        void Include(Patch p, float radius, float height)
        {
            Mix(BitConverter.SingleToUInt32Bits(p.CentreX));
            Mix(BitConverter.SingleToUInt32Bits(p.CentreY));
            Mix(BitConverter.SingleToUInt32Bits(radius));
            Mix(BitConverter.SingleToUInt32Bits(height));
        }
        foreach (var (p, metres) in _presses) { Mix(1); Include(p, p.Radius, metres); }
        foreach (var (p, r, top) in _stands) { Mix(2); Include(p, r, top); }
        return h;
    }
}
