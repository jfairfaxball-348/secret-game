using System;
using Godot;
using SecretGame.Core.Figure;

namespace SecretGame.Game.World;

/// <summary>The mesh that every cord is drawn with (see cord.gdshader).</summary>
public static class Lines
{
    /// <summary>The cord and the strands at its end, as corners that only know how far along they are.</summary>
    public static ArrayMesh Tube()
    {
        var made = new SurfaceTool();
        made.Begin(Mesh.PrimitiveType.Triangles);
        int first = 0;
        void Along(int rings, int sides, Func<float, float> along, int strand)
        {
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float share = r / (float)rings;
                    made.SetUV(new Vector2(along(share), s / (float)sides));
                    made.SetUV2(new Vector2(strand, share));
                    made.SetNormal(Vector3.Up);
                    made.AddVertex(new Vector3(share, s, strand));
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * (sides + 1) + s, b = a + sides + 1;
                    foreach (int i in (ReadOnlySpan<int>)[a, b, a + 1, a + 1, b, b + 1]) made.AddIndex(i);
                }
            first += (rings + 1) * (sides + 1);
        }
        const float last = Cord.Points - 1;
        Along(84, 7, x => x * last, 0);
        for (int strand = 1; strand <= 11; strand++) Along(9, 3, x => Mathf.Lerp(last - 4.6f, last - 0.12f * (strand % 5), x), strand);
        ArrayMesh mesh = made.Commit();
        mesh.CustomAabb = new Aabb(-3f, -3f, -3f, 6f, 6f, 6f);
        return mesh;
    }
}
