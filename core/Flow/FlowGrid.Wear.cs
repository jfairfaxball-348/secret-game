using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SecretGame.Core.Flow;

/// <summary>
/// The passes that change the ground. Fast fluid picks solid matter up, first whatever lies loose and then the rock beneath
/// it, by how hard that rock is. Slow fluid lets it settle, always as loose matter. Loose matter slides at a gentle slope.
/// Rock stands much steeper, by its hardness and by that of the floor at its foot, so that a hard layer over a soft one makes
/// a ledge, is undermined, and falls back.
/// </summary>
public sealed partial class FlowGrid
{
    /// <summary>A drop must be steeper than this between two cells to count as falling.</summary>
    private const float SheerSlope = 1f;
    private const int SlideEvery = 4;
    private const int LookUpEvery = 8;

    private void WearGround()
    {
        MeasureSpeed();
        StillLips();
        FindFalls();
        AddStrikes();
        foreach (ref readonly Lip lip in _lips.AsSpan()) Falls[lip.Cell] = 0f;
        Wear();
        // Straight across the edges of cells one time and across their corners the next, or every heap would be a pyramid.
        if (Steps % SlideEvery == 0) Slide(Steps % (2 * SlideEvery) != 0);
        // The rock at the surface changes slowly, so a few rows are looked up each step.
        LookUpHardness((int)(Steps % LookUpEvery), LookUpEvery);
    }

    private void LookUpHardness(int first, int every)
    {
        for (int y = first; y < Height; y += every)
            for (int i = At(0, y), end = i + Width; i < end; i++) Hardness[i] = Layers.At(i, Ground[i] - Loose[i]);
    }

    /// <summary>
    /// Works out the energy of fluid arriving over a sheer drop, as a squared speed. Deep fluid at the foot cushions it.
    /// </summary>
    private void FindFalls()
    {
        var sheer = new Vector<float>(SheerSlope * Settings.CellSize);
        var bite = new Vector<float>(2f * Settings.Gravity * Settings.FallBite);
        var tiny = new Vector<float>(1e-6f);
        var zero = Vector<float>.Zero;
        ref float ground = ref MemoryMarshal.GetArrayDataReference(Ground);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float flowX = ref MemoryMarshal.GetArrayDataReference(FlowX);
        ref float flowY = ref MemoryMarshal.GetArrayDataReference(FlowY);
        ref float falls = ref MemoryMarshal.GetArrayDataReference(Falls);
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row + _from[y]; i < row + _to[y]; i += Vector<float>.Count)
            {
                var held = Load(ref depth, i);
                var floor = Load(ref ground, i) + held + sheer;
                var left = Vector.MaxNative(Load(ref flowX, i), zero);
                var right = Vector.MaxNative(-Load(ref flowX, i + 1), zero);
                var above = Vector.MaxNative(Load(ref flowY, i), zero);
                var below = Vector.MaxNative(-Load(ref flowY, i + Stride), zero);
                var power = (left * Drop(ref ground, ref depth, i - 1, floor) + right * Drop(ref ground, ref depth, i + 1, floor))
                    + (above * Drop(ref ground, ref depth, i - Stride, floor) + below * Drop(ref ground, ref depth, i + Stride, floor));
                var arriving = (left + right) + (above + below);
                Store(bite * power / ((arriving + tiny) * (Vector<float>.One + held * held)), ref falls, i);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static Vector<float> Drop(ref float ground, ref float depth, int from, Vector<float> floor) =>
            Vector.MaxNative(Load(ref ground, from) + Load(ref depth, from) - floor, Vector<float>.Zero);
    }

    /// <summary>What was thrown falls too. It is narrower than a fall over an edge, and is lost sooner in deep fluid.</summary>
    private void AddStrikes()
    {
        const float cushion = 1f / 0.5f;
        foreach (var (patch, power) in _strikes)
            for (int y = patch.Y0; y <= patch.Y1; y++)
                for (int x = Math.Max(patch.X0, _from[y]), end = Math.Min(patch.X1, _to[y] - 1); x <= end; x++)
                {
                    int i = At(x, y);
                    float held = Depth[i] * cushion;
                    Falls[i] += power * patch.Soft(x, y) / (1f + held * held);
                }
        _strikes.Clear();
    }

    private void Wear()
    {
        var s = Settings;
        var half = new Vector<float>(0.5f);
        var zero = Vector<float>.Zero;
        var one = Vector<float>.One;
        var shallow = new Vector<float>(Shallow);
        var most = new Vector<float>(s.MostSolid);
        var least2 = new Vector<float>(s.WearSpeed * s.WearSpeed);
        var full2 = new Vector<float>(s.FullSpeed * s.FullSpeed);
        var pick = new Vector<float>(s.PickUp * s.StepSeconds);
        var ease = new Vector<float>(s.LooseEase);
        var settle = new Vector<float>(s.Settle * s.StepSeconds);
        var unit = new Vector<float>(Unit);
        var perUnit = new Vector<float>(PerUnit);
        ref float ground = ref MemoryMarshal.GetArrayDataReference(Ground);
        ref float depth = ref MemoryMarshal.GetArrayDataReference(Depth);
        ref float silt = ref MemoryMarshal.GetArrayDataReference(Silt);
        ref float loose = ref MemoryMarshal.GetArrayDataReference(Loose);
        ref float hardness = ref MemoryMarshal.GetArrayDataReference(Hardness);
        ref float speeds = ref MemoryMarshal.GetArrayDataReference(Speed);
        ref float falls = ref MemoryMarshal.GetArrayDataReference(Falls);
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row + _from[y]; i < row + _to[y]; i += Vector<float>.Count)
            {
                var held = Load(ref depth, i);
                var carried = Load(ref silt, i);
                var lying = Load(ref loose, i);
                var top = Load(ref ground, i);
                var hard = Load(ref hardness, i);
                var deep = Vector.MaxNative(held, shallow);
                var speed = Load(ref speeds, i);
                var speed2 = speed * speed + Load(ref falls, i);
                var holds = most * held / (speed2 + full2);
                var roomLoose = holds * Vector.MaxNative(speed2 - least2, zero) - carried;
                var roomRock = holds * Vector.MaxNative(speed2 - least2 * hard, zero) - carried;
                var rate = pick / deep;

                var fromLoose = Vector.Truncate(Vector.MaxNative(roomLoose, zero) * Vector.MinNative(rate * ease, half) * perUnit) * unit;
                fromLoose = Vector.MinNative(fromLoose, lying);
                // Rock is only touched once nothing loose is left on it.
                var fromRock = Vector.Truncate(Vector.MaxNative(roomRock - fromLoose, zero) * Vector.MinNative(rate / hard, half) * perUnit) * unit;
                fromRock = Vector.ConditionalSelect(Vector.Equals(fromLoose, lying), Vector.MinNative(fromRock, Vector.MaxNative(top - lying, zero)), zero);

                // Giving back is never less than one unit, or the last traces would be cut to nothing every step and hang
                // in still fluid for ever.
                var giving = Vector.Truncate(-roomLoose * Vector.MinNative(settle / deep, one) * perUnit) * unit;
                giving = Vector.MinNative(Vector.MaxNative(giving, unit), carried);
                giving = Vector.ConditionalSelect(Vector.LessThan(roomLoose, zero), giving, zero);

                Store(top - fromLoose - fromRock + giving, ref ground, i);
                Store(lying - fromLoose + giving, ref loose, i);
                Store(carried + fromLoose + fromRock - giving, ref silt, i);
            }
        }
    }

    private void Slide(bool cornerwise)
    {
        // Each cell looks at two others: the ones to the left and above, or the two above it at the corners.
        int backA = cornerwise ? Stride + 1 : 1, backB = cornerwise ? Stride - 1 : Stride;
        float apart = Settings.CellSize * (cornerwise ? MathF.Sqrt(2f) : 1f);
        ref float ground = ref MemoryMarshal.GetArrayDataReference(Ground);
        ref float loose = ref MemoryMarshal.GetArrayDataReference(Loose);
        ref float hardness = ref MemoryMarshal.GetArrayDataReference(Hardness);
        // Scratch: everything that goes from each of those two into this cell, and the part of it that was loose before it went.
        ref float allA = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float allB = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float looseA = ref MemoryMarshal.GetArrayDataReference(_siltX);
        ref float looseB = ref MemoryMarshal.GetArrayDataReference(_siltY);
        bool ends = _solid != null;
        ref float solid = ref MemoryMarshal.GetArrayDataReference(_solid ?? Ground);
        var gentle = new Vector<float>(Settings.LooseSlope * apart);
        var earth = new Vector<float>(0.5f * Settings.EarthSlope * apart);
        var cliff = new Vector<float>(Settings.CliffSlope * apart);
        var portion = new Vector<float>(0.2f * PerUnit);
        var quarter = new Vector<float>(0.25f * PerUnit);
        var unit = new Vector<float>(Unit);
        var zero = Vector<float>.Zero;
        for (int y = 0; y <= Height; y++)
        {
            int row = At(0, y);
            // Ground never falls off the rim.
            if (y == 0 || y == Height)
            {
                foreach (float[] scratch in (ReadOnlySpan<float[]>)[_moveX, _moveY, _siltX, _siltY]) scratch.AsSpan(row - 1, Width + 2).Clear();
                continue;
            }
            for (int i = row; i <= row + Width; i += Vector<float>.Count)
            {
                Edge(ref ground, ref loose, ref hardness, ref solid, ref allA, ref looseA, i, backA);
                Edge(ref ground, ref loose, ref hardness, ref solid, ref allB, ref looseB, i, backB);
            }
            foreach (int x in (ReadOnlySpan<int>)[-1, 0, Width])
                _moveX[row + x] = _siltX[row + x] = 0f;
            foreach (int x in (ReadOnlySpan<int>)[-1, cornerwise ? Width - 1 : Width, Width])
                _moveY[row + x] = _siltY[row + x] = 0f;
        }
        // The top row has no neighbours above it, but across the left edges of its cells it slides like any other.
        if (!cornerwise)
        {
            int row = At(0, 0);
            for (int i = row; i <= row + Width; i += Vector<float>.Count) Edge(ref ground, ref loose, ref hardness, ref solid, ref allA, ref looseA, i, backA);
            foreach (int x in (ReadOnlySpan<int>)[0, Width]) _moveX[row + x] = _siltX[row + x] = 0f;
        }
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row; i < row + Width; i += Vector<float>.Count)
            {
                var inA = Load(ref allA, i);
                var outA = Load(ref allA, i + backA);
                var inB = Load(ref allB, i);
                var outB = Load(ref allB, i + backB);
                Store(Load(ref ground, i) + (inA - outA) + (inB - outB), ref ground, i);
                // What arrives is loose. What leaves takes away only the loose part of itself.
                var gained = (Vector.MaxNative(inA, zero) - Vector.MinNative(outA, zero)) + (Vector.MaxNative(inB, zero) - Vector.MinNative(outB, zero));
                var lost = (Vector.MaxNative(Load(ref looseA, i + backA), zero) - Vector.MinNative(Load(ref looseA, i), zero))
                    + (Vector.MaxNative(Load(ref looseB, i + backB), zero) - Vector.MinNative(Load(ref looseB, i), zero));
                Store(Load(ref loose, i) + gained - lost, ref loose, i);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Edge(ref float g, ref float l, ref float h, ref float s, ref float all, ref float part, int i, int back)
        {
            var fall = Load(ref g, i - back) - Load(ref g, i);
            var forward = Vector.GreaterThan(fall, zero);
            var height = Vector.Abs(fall);
            var lying = Vector.ConditionalSelect(forward, Load(ref l, i - back), Load(ref l, i));
            var sliding = Vector.MinNative(Vector.Truncate(Vector.MaxNative(height - gentle, zero) * portion), Vector.Truncate(lying * quarter)) * unit;
            // The face stands as steeply as the average of what it is made of and what it stands on allows.
            var steep = Vector.MinNative(earth * (Load(ref h, i - back) + Load(ref h, i)), cliff);
            var toppling = Vector.Truncate(Vector.MaxNative(height - lying - steep, zero) * portion) * unit;
            if (ends)
            {
                // Nor does it fall over an edge that lies inside the grid.
                var both = Load(ref s, i - back) * Load(ref s, i);
                sliding *= both;
                toppling *= both;
            }
            var total = sliding + toppling;
            Store(Vector.ConditionalSelect(forward, total, -total), ref all, i);
            Store(Vector.ConditionalSelect(forward, sliding, -sliding), ref part, i);
        }
    }
}
