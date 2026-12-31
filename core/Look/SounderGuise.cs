using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>A fluted sounding vessel, with a fan of hollow ribs that turn
/// through the vertical as it lifts. The last length of the plumb line extends
/// below the point and brushes the exact mark it is about to make.</summary>
public sealed class SounderGuise : Guise
{
    private const int Foot = 0, Cup = 1, Point = 2, First = 3, Ribs = 7, Bones = First + Ribs;
    private static readonly Vector3 Y = Vector3.UnitY;

    public static readonly Mould Cast = new(Mould.Still(Rest(), Bones),
        [.. Enumerable.Range(0, Bones).Select(k => (k * 2, k * 2 + 1))],
        Shape, 0.48f, 5.05f, 3.3f, Point, Point, 6f, new(22, 12, 22));
    private readonly Sounder _g;
    public SounderGuise(Sounder g) : base(g, Cast) => _g = g;

    private static Vector3[] Rest()
    {
        Vector3[] joint = new Vector3[2 * Bones];
        for (int i = 0; i < Bones; i++)
        {
            joint[2 * i] = Y * (i switch { Cup => 0.55f, Point => 2.5f, >= First => 3.25f, _ => 0f });
            joint[2 * i + 1] = joint[2 * i] + Y;
        }
        return joint;
    }

    // Turn the clay on a wheel. Each rib is thrown around an empty centre
    // and pinched to one side. Keep the walls separate where they fold.
    private static Solid.Mesh Shape()
    {
        List<Vector3> vertices = [], normals = [];
        List<float> bones = [], shares = [];
        List<int> indices = [];
        void Surface(int bone, int rows, int sides, Func<float, float, Vector3> at)
        {
            int start = vertices.Count;
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= sides; j++)
                {
                    float t = (float)i / rows, a = j * MathF.Tau / sides;
                    Vector3 pt = at(t, a);
                    Vector3 u = at(t, a + 0.006f) - at(t, a - 0.006f);
                    Vector3 v = at(t + 0.001f, a) - at(t - 0.001f, a);
                    Vector3 n = Vector3.Cross(u, v);
                    vertices.Add(pt);
                    normals.Add(n.LengthSquared() < 1e-19f ? Y : Vector3.Normalize(n));
                    bones.AddRange([bone, 0, 0, 0]);
                    shares.AddRange([1, 0, 0, 0]);
                    if (i == rows || j == sides) continue;
                    int h = start + i * (sides + 1) + j, k = h + sides + 1;
                    indices.AddRange([h, k, h + 1, h + 1, k, k + 1]);
                }
        }

        void Wheel(int bone, int sides, params (float Height, float Radius)[] profile)
        {
            Surface(bone, profile.Length - 1, sides, (t, a) =>
            {
                float part = t * (profile.Length - 1);
                int k = Math.Clamp((int)part, 0, profile.Length - 2);
                var p = profile[k];
                var q = profile[k + 1];
                float y = p.Height + (q.Height - p.Height) * (part - k);
                float r = p.Radius + (q.Radius - p.Radius) * (part - k);
                if (bone == Cup) r *= 1f + 0.07f * MathF.Cos(a * 9f - 0.63f * y);
                return new(MathF.Sin(a) * r, y, MathF.Cos(a) * r);
            });
        }
        Wheel(Foot, 60, (-1.3f, 1.6f), (0.08f, 1.97f), (0.28f, 1.86f), (0.32f, 1.65f),
            (0.68f, 1.4f), (0.77f, 1.2f), (0.79f, 0.12f), (0.76f, 0f));
        for (int k = 0; k < 4; k++)
        {
            Vector3 z = k switch { 0 => Vector3.UnitX, 1 => Vector3.UnitZ, 2 => -Vector3.UnitX, _ => -Vector3.UnitZ };
            Surface(Foot, 14, 24, (t, a) => z * (0.6f + (Sounder.Span - 0.6f) * t)
                + new Vector3(z.Z, 0, -z.X) * (MathF.Sin(a) * (0.96f - t * 0.43f))
                + Y * (MathF.Cos(a) * (0.82f - t * 0.45f) - 0.37f * t));
        }

        Wheel(Cup, 108, (0.42f, 0f), (0.55f, 0.84f), (0.82f, 1.12f), (1.05f, 1.6f),
            (1.3f, 1.79f), (1.63f, 1.85f), (2.05f, 1.78f), (2.86f, 1.13f), (3.1f, 1.04f),
            (3.25f, 1.25f), (3.42f, 1.25f), (3.51f, 1.06f), (3.9f, 0.9f), (4.4f, 1.25f),
            (4.67f, 1.85f), (4.72f, 2f), (4.89f, 2f), (4.96f, 1.75f), (4.77f, 1.44f),
            (4.26f, 0.75f), (3.61f, 0.49f), (3.3f, 0f));
        Wheel(Point, 48, (1.3f, 0f), (1.93f, 0.42f), (2.55f, 1.18f), (2.77f, 1.15f),
            (2.83f, 0.94f), (2.93f, 1.12f), (3.1f, 1.08f), (3.46f, 0.43f),
            (3.92f, 0.28f), (4.02f, 0.29f), (4.05f, 0f));
        for (int k = First; k < Bones; k++)
        {
            Surface(k, 64, 16, (t, a) =>
            {
                var (s, c) = MathF.SinCos(t * MathF.Tau);
                float bend = 0.3f * (1 + s), width = 0.75f - 0.26f * s;
                // The cross section grows at the free end, like a weight on a thread.
                float size = 0.17f + 0.07f * c + 0.11f * s * s;
                return new Vector3(s * (width + MathF.Sin(a) * size),
                    3.25f + 2.58f * (1 - c) - c * MathF.Sin(a) * size,
                    MathF.Cos(a) * size * 0.84f + bend * (1 - c));
            });
        }
        return new([.. vertices], [.. normals], [.. bones], [.. shares], [.. indices]);
    }

    private void Place(int bone, Vector3 start, Vector3 axis, Vector3 front)
    {
        Pose.Joints[bone * 2] = start;
        Pose.Joints[bone * 2 + 1] = start + axis;
        Pose.Fronts[bone] = front;
        Wide[bone] = MathF.Sqrt(MathF.Max(0.2f, axis.Length()));
    }

    protected override void Move(bool first)
    {
        bool spent = !_g.There;
        float up = spent ? 0f : Smooth(0, 1, _g.Up), lift = _g.Lift * up;
        float seated = _g.Phase == Measure.Seated ? 1 - lift : 0;
        float wind = _g.Tell;
        float turn = _g.Bulk.Facing;
        Vector3 ahead = new(MathF.Sin(turn), 0, MathF.Cos(turn));
        Vector3 cup = _g.At + Y * (0.37f + 1.24f * lift);
        Place(Foot, _g.At, Y * (_g.Foot / 0.76f), Vector3.UnitZ);
        Place(Cup, cup, Y * (0.07f + 0.93f * up - seated * 0.2f), ahead);
        Vector3 hub = cup + Y * (2.7f * (0.07f + 0.93f * up - seated * 0.2f));
        for (int i = 0; i < Ribs; i++)
        {
            float a = turn + (i - 3) * 0.91f + 0.13f * MathF.Sin(2.6f * Time + i) * lift;
            Vector3 outwards = new(MathF.Sin(a), 0, MathF.Cos(a));
            float open = 1.83f - 1.34f * up + 0.86f * lift + 0.38f * seated;
            float angle = open - 0.42f * wind + 0.09f * MathF.Sin(2 * Time + i * 2.1f) * up;
            float long_ = 0.33f + up * (1f - 0.09f * MathF.Abs(i - 3));
            Vector3 way = outwards * MathF.Sin(angle) + Y * MathF.Cos(angle);
            Place(First + i, hub + outwards * 0.84f, way * long_, outwards);
        }
        Vector3 tip = Vector3.Lerp(_g.At, _g.Tip, up);
        Place(Point, tip, Y * (0.12f + 0.88f * up), ahead);
        Wide[Point] *= 0.45f + up * (_g.Size / 1.18f - 0.45f);
        Swash(MathF.Sin(Time * 3) * 0.06f, 0.12f * wind);
        // A cord leads out from the bottom of the cup, through the point,
        // then straight down to the ground. It draws tight as the blow locks.
        Vector3 end = tip + Y * (1.46f * up), from = hub + Y * up;
        Vector3 below = _g.Mood == Mood.Gathers && _g.Cut != Cut.Score ? _g.Aimed : tip - Y * up;
        for (int i = 0; i < Line.Length; i++)
        {
            float f = i / 19f;
            Line[i] = i <= 19
                ? Vector3.Lerp(from, end, f) + Y * (MathF.Sin(f * MathF.PI) * (0.2f + 1.74f * wind) * up)
                : Vector3.Lerp(end, below, (i - 19f) / (Line.Length - 20));
        }
    }
}
