using System.Numerics;
using System.Runtime.CompilerServices;
using SecretGame.Core.Util;

namespace SecretGame.Core.Lands;

/// <summary>Small sums from which the forms of lands are put together. Lengths are in metres.</summary>
internal static class Shapes
{
    /// <summary>From 0 to 1 while x goes from one value to another, without a bend at either end. The first may be the larger one.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Ease(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>The lower of two, with the corner between them rounded over about so many metres.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Lower(float a, float b, float soft)
    {
        float h = MathF.Max(soft - MathF.Abs(a - b), 0f);
        return MathF.Min(a, b) - h * h / (4f * soft);
    }

    public static float Higher(float a, float b, float soft) => -Lower(-a, -b, soft);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Length(float x, float y) => MathF.Sqrt(x * x + y * y);

    /// <summary>Uneven by about -1 to 1, with features about so many metres across.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Rough(float x, float z, float across, uint seed, int octaves = 3) => Noise.Fractal(x / across, z / across, seed, octaves);

    /// <summary>A bump of height 1 with nothing beyond about two and a half times its width.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Bump(float x, float wide) => MathF.Exp(-(x * x) / (wide * wide));

    /// <summary>How far it is from a place to a line between two others, and how far along it that is, 0 to 1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (float Away, float Along) Line(float ax, float ay, float bx, float by, float x, float y)
    {
        float dx = bx - ax, dy = by - ay, t = Math.Clamp(((x - ax) * dx + (y - ay) * dy) / MathF.Max(dx * dx + dy * dy, 1e-6f), 0f, 1f);
        return (Length(x - ax - dx * t, y - ay - dy * t), t);
    }

    /// <summary>Angles go from -pi to pi.</summary>
    public static float Turned(float angle) => MathF.IEEERemainder(angle, MathF.Tau);

    /// <summary>A line through some places that has no corners, with a place every so many metres. The first and the last stay where they are.</summary>
    public static List<Vector2> Curve(IReadOnlyList<Vector2> through, float apart)
    {
        var fine = new List<Vector2>();
        Vector2 Of(int i) => through[Math.Clamp(i, 0, through.Count - 1)];
        for (int i = 0; i + 1 < through.Count; i++)
        {
            Vector2 a = Of(i - 1), b = Of(i), c = Of(i + 1), d = Of(i + 2);
            int parts = Math.Max(2, (int)(Vector2.Distance(b, c) / (0.25f * apart)));
            for (int k = 0; k < parts; k++)
            {
                float t = k / (float)parts;
                fine.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
            }
        }
        fine.Add(through[^1]);
        var even = new List<Vector2> { fine[0] };
        float gone = 0f;
        for (int i = 1; i < fine.Count; i++)
        {
            gone += Vector2.Distance(fine[i], fine[i - 1]);
            if (gone >= apart || i == fine.Count - 1) (gone, _) = (0f, Add(fine[i]));
        }
        return even;

        bool Add(Vector2 at) { even.Add(at); return true; }
    }
}

/// <summary>Which way a land is turned, and whether it is seen in a mirror. A form is thought out along p and across q, and every seed turns it another way.</summary>
/// <param name="middle">Where the middle of the form lies on the land.</param>
internal readonly struct Frame(float turn, bool mirrored, Vector2 middle)
{
    private readonly float _cos = MathF.Cos(turn), _sin = MathF.Sin(turn), _side = mirrored ? -1f : 1f, _x = middle.X, _z = middle.Y;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public (float P, float Q) In(float x, float z) => (_cos * (x - _x) + _sin * (z - _z), _side * (_cos * (z - _z) - _sin * (x - _x)));

    public Vector2 Out(float p, float q) => new(_x + _cos * p - _sin * _side * q, _z + _sin * p + _cos * _side * q);
    public Vector2 Out(Vector2 at) => Out(at.X, at.Y);

    /// <summary>Turns a form in one of the ways in which all of it finds room on the grid, and puts it into the middle of that.</summary>
    public static Frame For(Func<float, float, float> inside, ref Rng rng)
    {
        const float room = 95f;
        var land = new List<Vector2>();
        for (float q = -64f; q <= 64f; q += 2f) for (float p = -64f; p <= 64f; p += 2f) if (inside(p, q) > 0f) land.Add(new Vector2(p, q));
        bool mirrored = rng.Chance(0.5f);
        Frame best = default;
        float least = float.MaxValue;
        for (int tries = 0; tries < 30 && least > room; tries++)
        {
            float turn = rng.Range(0f, MathF.Tau);
            var frame = new Frame(turn, mirrored, default);
            Vector2 low = new(999f), high = new(-999f);
            foreach (Vector2 at in land) if (frame.Out(at) is var there) (low, high) = (Vector2.Min(low, there), Vector2.Max(high, there));
            float wide = MathF.Max(high.X - low.X, high.Y - low.Y);
            if (wide < least) (least, best) = (wide, new Frame(turn, mirrored, -0.5f * (low + high)));
        }
        return best;
    }
}
