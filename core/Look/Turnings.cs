using System.Numerics;

namespace SecretGame.Core.Look;

/// <summary>
/// Shapes that are drawn out along a line or turned on a wheel, where <see cref="Solid"/> would need far too many small cells: thin ribbons, hoops, and stones with an edge. Each surface is given
/// as a place for every step along it and round it.
/// </summary>
internal sealed class Turnings
{
    private readonly List<Vector3> _corners = [], _facing = [];
    private readonly List<float> _bones = [], _shares = [];
    private readonly List<int> _triangles = [];

    /// <param name="rows">In how many steps along it, from 0 to 1, and "sides" round it, in radians.</param>
    /// <param name="at">Going on along it, round it, and out of it have to lie to each other as y, x and z do, or everything is inside out.</param>
    public Turnings Surface(int bone, int rows, int sides, Func<float, float, Vector3> at)
    {
        int start = _corners.Count;
        for (int i = 0; i <= rows; i++)
            for (int j = 0; j <= sides; j++)
            {
                float t = (float)i / rows, a = j * MathF.Tau / sides, low = MathF.Max(t - 0.004f, 0f), high = MathF.Min(t + 0.004f, 1f);
                Vector3 facing = Vector3.Cross(at(t, a + 0.02f) - at(t, a - 0.02f), at(high, a) - at(low, a));
                // At a point everything meets. There the way out is the way along.
                if (facing.LengthSquared() < 1e-14f) facing = at(MathF.Min(t + 0.02f, 1f), a) - at(MathF.Max(t - 0.02f, 0f), a);
                _corners.Add(at(t, a));
                _facing.Add(facing.LengthSquared() < 1e-16f ? Vector3.UnitY : Vector3.Normalize(facing));
                _bones.AddRange([bone, 0f, 0f, 0f]);
                _shares.AddRange([1f, 0f, 0f, 0f]);
                if (i == rows || j == sides) continue;
                int h = start + i * (sides + 1) + j, k = h + sides + 1;
                _triangles.AddRange([h, k, h + 1, h + 1, k, k + 1]);
            }
        return this;
    }

    /// <summary>Turned about an upright axis: heights and how far out it is there, from the middle below round to the middle above.</summary>
    /// <param name="bends">How many times as far out it is in which direction and at which height, or nothing if it is round.</param>
    public Turnings Wheel(int bone, int sides, Vector3 foot, (float High, float Out)[] profile, Func<float, float, float>? bends = null) => Surface(bone, profile.Length - 1, sides, (t, a) =>
    {
        float part = t * (profile.Length - 1);
        int k = Math.Clamp((int)part, 0, profile.Length - 2);
        float s = part - k, high = profile[k].High + (profile[k + 1].High - profile[k].High) * s, far = profile[k].Out + (profile[k + 1].Out - profile[k].Out) * s;
        if (bends != null) far *= bends(a, high);
        return foot + new Vector3(MathF.Sin(a) * far, high, MathF.Cos(a) * far);
    });

    /// <summary>Something long and round from one place to another.</summary>
    /// <param name="thick">How thick it is so far along it, 0 to 1, and to that side. Both ends are rounded off.</param>
    public Turnings Rod(int bone, int rows, int sides, Vector3 a, Vector3 b, Func<float, float, float> thick)
    {
        Vector3 way = b - a, along = Vector3.Normalize(way), x = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ)), z = Vector3.Cross(x, along);
        float far = way.Length();
        return Surface(bone, rows, sides, (t, r) =>
        {
            // More steps near the ends, where it is round.
            float s = 0.5f - 0.5f * MathF.Cos(MathF.PI * t), wide = thick(s, r), end = Math.Clamp(MathF.Min(s, 1f - s) * far / MathF.Max(wide, 0.001f), 0f, 1f);
            var (sin, cos) = MathF.SinCos(r);
            return a + way * s + (x * sin + z * cos) * (wide * MathF.Sqrt(end * (2f - end)));
        });
    }

    /// <summary>A band round an axis.</summary>
    public Turnings Band(int bone, int rows, int sides, Vector3 middle, Vector3 axis, float wide, Func<float, float, float> thick)
    {
        Vector3 x = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ)), z = Vector3.Cross(x, axis);
        return Surface(bone, rows, sides, (t, a) =>
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * t);
            var (s, c) = MathF.SinCos(a);
            float far = thick(MathF.Tau * t, a);
            return middle + (x * cos + z * sin) * (wide + far * c) + axis * (far * s);
        });
    }

    public Solid.Mesh Mesh => new([.. _corners], [.. _facing], [.. _bones], [.. _shares], [.. _triangles]);
}
