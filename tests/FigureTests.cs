using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Look;

namespace SecretGame.Tests;

public sealed class FigureTests
{
    private static readonly Solid.Mesh Shape = Idol.Shape(Build.Default).Triangles(Idol.Cell);

    [Fact]
    public void Its_skin_is_closed_and_faces_outwards()
    {
        Solid.Mesh m = Shape;
        Assert.InRange(m.Corners.Length, 3000, 20000);
        Assert.Equal(0, m.Triangles.Length % 3);
        // Every edge belongs to two triangles that run along it in opposite directions.
        var edges = new Dictionary<(int, int), int>();
        int wrong = 0;
        for (int t = 0; t < m.Triangles.Length; t += 3)
        {
            var (a, b, c) = (m.Triangles[t], m.Triangles[t + 1], m.Triangles[t + 2]);
            foreach (var edge in new[] { (a, b), (b, c), (c, a) }) edges[edge] = edges.GetValueOrDefault(edge) + 1;
            Vector3 across = Vector3.Cross(m.Corners[b] - m.Corners[a], m.Corners[c] - m.Corners[a]);
            // Clockwise seen from outside, so this points inwards.
            if (across.Length() > 1e-7f && Vector3.Dot(across, m.Facing[a] + m.Facing[b] + m.Facing[c]) > 0f) wrong++;
        }
        Assert.True(wrong < m.Triangles.Length / 3 / 200, $"{wrong} of {m.Triangles.Length / 3} triangles face inwards");
        Assert.All(edges, e => Assert.True(edges.ContainsKey((e.Key.Item2, e.Key.Item1)), "the skin has a hole"));
    }

    [Fact]
    public void Every_corner_follows_the_bones_near_it()
    {
        Solid.Mesh m = Shape;
        Pose rest = Build.Default.Rest();
        for (int i = 0; i < m.Corners.Length; i++)
        {
            float all = 0f;
            for (int k = 0; k < 4; k++)
            {
                all += m.Shares[4 * i + k];
                Assert.InRange(m.Bones[4 * i + k], 0f, Build.Bones - 1);
                if (m.Shares[4 * i + k] < 0.2f) continue;
                var (from, to) = Build.Between[(int)m.Bones[4 * i + k]];
                Vector3 a = rest.Joints[(int)from], along = rest.Joints[(int)to] - a;
                float t = Math.Clamp(Vector3.Dot(m.Corners[i] - a, along) / along.LengthSquared(), 0f, 1f);
                Assert.True((m.Corners[i] - a - along * t).Length() < 0.21f, $"corner {i} at {m.Corners[i]} follows {(Bone)(int)m.Bones[4 * i + k]}");
            }
            Assert.Equal(1f, all, 3);
        }
    }

    [Fact]
    public void At_rest_nothing_moves_and_turned_it_only_turns()
    {
        Pose rest = Build.Default.Rest(), turned = new();
        Matrix4x4 turn = Matrix4x4.CreateFromYawPitchRoll(1.1f, 0.4f, -0.3f) * Matrix4x4.CreateTranslation(3f, 5f, -2f);
        for (int j = 0; j < Build.Joints; j++) turned.Joints[j] = Vector3.Transform(rest.Joints[j], turn);
        for (int b = 0; b < Build.Bones; b++) turned.Fronts[b] = Vector3.TransformNormal(rest.Fronts[b], turn);
        var rows = new Vector4[Build.Bones * 3];
        foreach (var (pose, by) in new[] { (rest, Matrix4x4.Identity), (turned, turn) })
        {
            pose.Write(rest, rows);
            foreach (Vector3 at in new[] { new Vector3(0.1f, 1.2f, 0.05f), new Vector3(-0.3f, 0.2f, 0.4f) })
                for (int b = 0; b < Build.Bones; b++)
                {
                    var p = new Vector4(at, 1f);
                    var moved = new Vector3(Vector4.Dot(rows[3 * b], p), Vector4.Dot(rows[3 * b + 1], p), Vector4.Dot(rows[3 * b + 2], p));
                    Assert.True((moved - Vector3.Transform(at, by)).Length() < 1e-3f, $"{(Bone)b}: {moved}");
                }
        }
    }
}
