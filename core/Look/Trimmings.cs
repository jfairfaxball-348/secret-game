using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Look;

/// <summary>Strips cut on the fold. The last bone number, unused on these rigid roots,
/// carries a negative pattern number to the figure material. Sew every cut on the one skin.</summary>
public static class Trimmings
{
    public static Solid.Mesh Sew(Solid.Mesh skin)
    {
        List<Vector3> points = [], normals = [];
        List<float> bones = [], shares = [];
        List<int> triangles = [];
        var rest = Build.Default.Rest();
        float hip = rest[Joint.Pelvis].Y, neck = rest[Joint.Neck].Y;

        void Strip(int pattern, Bone bone, int rows, int sides, Func<float, float, Vector3> cut)
        {
            int first = skin.Corners.Length + points.Count;
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= sides; j++)
                {
                    float t = i / (float)rows, u = j / (float)sides;
                    Vector3 p = cut(t, u);
                    Vector3 a = cut(t + 0.001f, u) - p, b = cut(t, u + 0.001f) - p;
                    Vector3 normal = Vector3.Cross(b, a);
                    if (normal.LengthSquared() < 1e-20f) normal = Vector3.UnitY;
                    points.Add(p);
                    normals.Add(Vector3.Normalize(normal));
                    bones.Add((int)bone); bones.Add(0); bones.Add(0); bones.Add(-pattern);
                    shares.Add(1); shares.Add(0); shares.Add(0); shares.Add(0);
                    if (i == rows || j == sides) continue;
                    int h = first + i * (sides + 1) + j, k = h + sides + 1;
                    // A sliver with two faces so the pleats read even from underneath.
                    triangles.AddRange([h, k, h + 1, h + 1, k, k + 1, h + 1, k, h, k + 1, k, h + 1]);
                }
        }

        // A single long bias cut from the left shoulder, a divided apron, a fluted mantle.
        Strip(1, Bone.Chest, 16, 10, (t,u) =>
            new(0.05f + 0.25f * t + (0.14f + 0.19f * t) * u,
                neck - 0.04f - (1.12f - 0.31f * u) * t, -0.044f - t * 0.37f + MathF.Sin(13f * u + t) * 0.025f));
        for (int s = -1; s <= 1; s += 2)
        {
            int side = s;
            Strip(2, Bone.Pelvis, 14, 12, (t,u) =>
            {
                float a = u * 2.20f + 0.05f;
                float r = 0.105f + 0.29f * t + (0.011f + 0.038f * t) * MathF.Cos(18f * u);
                return new(side * MathF.Sin(a) * r, hip + 0.09f - t * (0.87f - u * 0.39f), -MathF.Cos(a) * r - t * 0.095f);
            });
        }
        Strip(3, Bone.Chest, 12, 40, (t,u) =>
        {
            float a = 4.32f * (u - 0.5f), r = 0.088f + 0.44f * t + 0.07f * t * MathF.Cos(u * 62.83f);
            return new(MathF.Sin(a) * r, neck + 0.015f - t * (0.42f + 0.10f * MathF.Cos(a)), -MathF.Cos(a) * r * 0.78f);
        });

        // A second hollow through the first, an incomplete wheel grown out of one
        // shoulder, or a row of diminishing sounding rings up the spine.
        void Ring(int cut, Bone b, Vector3 centre, Vector3 x, Vector3 y, float thick, float arc)
        {
            Vector3 z = Vector3.Normalize(Vector3.Cross(x, y));
            Strip(cut, b, 44, 8, (t,u) =>
            {
                var (s, c) = MathF.SinCos((t - 0.09f) * arc);
                var (a, h) = MathF.SinCos(u * MathF.Tau);
                Vector3 radial = x * c + y * s;
                return centre + radial + thick * (z * a + Vector3.Normalize(radial) * h);
            });
        }
        Ring(4, Bone.Head, rest[Joint.Head] + new Vector3(0f, 0.14f, 0f),
            new(0.25f, 0.103f, 0), new(0, 0.09f, 0.21f), 0.026f, MathF.Tau);
        Ring(5, Bone.Chest, new(-0.22f, neck - 0.025f, -0.16f),
            new(0.365f, 0f, -0.065f), new(0f, 0.365f, 0f), 0.038f, 5.18f);
        for (int i = 0; i < 3; i++)
        {
            float r = 0.38f - 0.064f * i;
            Ring(6, Bone.Chest, new(0f, neck - 0.39f + 0.19f * i, -0.235f),
                new(r, (i - 1) * 0.053f, 0), new(0, 0.086f, 0.213f), 0.024f, MathF.Tau);
        }
        Fittings.Sew(rest, Strip);
        return new([.. skin.Corners, .. points], [.. skin.Facing, .. normals],
            [.. skin.Bones, .. bones], [.. skin.Shares, .. shares], [.. skin.Triangles, .. triangles]);
    }
}
