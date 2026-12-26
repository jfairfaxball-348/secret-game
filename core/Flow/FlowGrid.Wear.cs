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
        FindFalls();
        Wear();
        if (Steps % SlideEvery == 0) Slide();
        // The rock at the surface changes slowly, so a few rows are looked up each step.
        LookUpHardness((int)(Steps % LookUpEvery), LookUpEvery);
    }

    private void LookUpHardness(int first, int every)
    {
        for (int y = first; y < Height; y += every)
            for (int i = At(0, y), end = i + Width; i < end; i++) Hardness[i] = Layers.At(i, Ground[i] - Loose[i]);
    }

    /// <summary>
    /// Works out the energy of fluid arriving over a sheer drop, as a squared speed, into the scratch field "share".
    /// Deep fluid at the foot cushions it.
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
        ref float falls = ref MemoryMarshal.GetArrayDataReference(_share);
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
        ref float falls = ref MemoryMarshal.GetArrayDataReference(_share);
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

    private void Slide()
    {
        ref float ground = ref MemoryMarshal.GetArrayDataReference(Ground);
        ref float loose = ref MemoryMarshal.GetArrayDataReference(Loose);
        ref float hardness = ref MemoryMarshal.GetArrayDataReference(Hardness);
        // Scratch: everything that goes over each edge, and the part of it that was loose before it went.
        ref float allX = ref MemoryMarshal.GetArrayDataReference(_moveX);
        ref float allY = ref MemoryMarshal.GetArrayDataReference(_moveY);
        ref float looseX = ref MemoryMarshal.GetArrayDataReference(_siltX);
        ref float looseY = ref MemoryMarshal.GetArrayDataReference(_siltY);
        var gentle = new Vector<float>(Settings.LooseSlope * Settings.CellSize);
        var earth = new Vector<float>(0.5f * Settings.EarthSlope * Settings.CellSize);
        var cliff = new Vector<float>(Settings.CliffSlope * Settings.CellSize);
        var portion = new Vector<float>(0.2f * PerUnit);
        var quarter = new Vector<float>(0.25f * PerUnit);
        var unit = new Vector<float>(Unit);
        var zero = Vector<float>.Zero;
        for (int y = 0; y <= Height; y++)
        {
            int row = At(0, y);
            for (int i = row; i <= row + Width; i += Vector<float>.Count)
            {
                Edge(ref ground, ref loose, ref hardness, ref allX, ref looseX, i, 1);
                Edge(ref ground, ref loose, ref hardness, ref allY, ref looseY, i, Stride);
            }
            // Ground never falls off the rim.
            _moveX[row] = _siltX[row] = _moveX[row + Width] = _siltX[row + Width] = 0f;
            if (y != 0 && y != Height) continue;
            _moveY.AsSpan(row, Width).Clear();
            _siltY.AsSpan(row, Width).Clear();
        }
        for (int y = 0; y < Height; y++)
        {
            int row = At(0, y);
            for (int i = row; i < row + Width; i += Vector<float>.Count)
            {
                var left = Load(ref allX, i);
                var right = Load(ref allX, i + 1);
                var above = Load(ref allY, i);
                var below = Load(ref allY, i + Stride);
                Store(Load(ref ground, i) + (left - right) + (above - below), ref ground, i);
                // What arrives is loose. What leaves takes away only the loose part of itself.
                var gained = (Vector.MaxNative(left, zero) - Vector.MinNative(right, zero)) + (Vector.MaxNative(above, zero) - Vector.MinNative(below, zero));
                var lost = (Vector.MaxNative(Load(ref looseX, i + 1), zero) - Vector.MinNative(Load(ref looseX, i), zero))
                    + (Vector.MaxNative(Load(ref looseY, i + Stride), zero) - Vector.MinNative(Load(ref looseY, i), zero));
                Store(Load(ref loose, i) + gained - lost, ref loose, i);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Edge(ref float g, ref float l, ref float h, ref float all, ref float part, int i, int back)
        {
            var fall = Load(ref g, i - back) - Load(ref g, i);
            var forward = Vector.GreaterThan(fall, zero);
            var height = Vector.Abs(fall);
            var lying = Vector.ConditionalSelect(forward, Load(ref l, i - back), Load(ref l, i));
            var sliding = Vector.MinNative(Vector.Truncate(Vector.MaxNative(height - gentle, zero) * portion), Vector.Truncate(lying * quarter)) * unit;
            // The face stands as steeply as the average of what it is made of and what it stands on allows.
            var steep = Vector.MinNative(earth * (Load(ref h, i - back) + Load(ref h, i)), cliff);
            var toppling = Vector.Truncate(Vector.MaxNative(height - lying - steep, zero) * portion) * unit;
            var total = sliding + toppling;
            Store(Vector.ConditionalSelect(forward, total, -total), ref all, i);
            Store(Vector.ConditionalSelect(forward, sliding, -sliding), ref part, i);
        }
    }
}
