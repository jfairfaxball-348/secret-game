using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Game.World;
using Num3 = System.Numerics.Vector3;
using Num4 = System.Numerics.Vector4;

namespace SecretGame.Game.Play;

/// <summary>Draws what a figure has about it that is not itself: the cord, the drop that floats in the ring, and the plumb bob on its line.</summary>
public sealed partial class Tether : Node3D
{
    private readonly byte[] _bytes = new byte[Cord.Points * 16];
    private readonly Image _image = Image.CreateEmpty(Cord.Points, 1, false, Image.Format.Rgbaf);
    private readonly ImageTexture _points;
    private readonly MeshInstance3D _cord, _drop, _bob, _line;
    private readonly ShaderMaterial _cordLook, _lineLook;

    public Tether(Heavens heavens, LandView land)
    {
        _points = ImageTexture.CreateFromImage(_image);
        ShaderMaterial Look(string name, bool lit = true)
        {
            var look = new ShaderMaterial { Shader = Shaders.Load($"res://shaders/{name}.gdshader") };
            heavens.Dress(look);
            if (lit) land.Dress(look);
            return look;
        }
        MeshInstance3D Part(Mesh mesh, ShaderMaterial look, bool shadow)
        {
            var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(part);
            return part;
        }
        ShaderMaterial silver = Look("bead");
        _cord = Part(Tube(), _cordLook = Look("cord"), true);
        _cordLook.SetShaderParameter("points", _points);
        _drop = Part(new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 20, Rings = 10 }, silver, false);
        _bob = Part(Lathe([(0f, 0.034f), (0.006f, 0.030f), (0.007f, 0.018f), (0.022f, 0.010f), (0.027f, 0f), (0.024f, -0.012f), (0.010f, -0.055f), (0f, -0.088f)], 14), silver, true);
        _line = Part(Ribbon(), _lineLook = Look("line", false), false);
    }

    /// <param name="points">Those of the cord.</param>
    /// <param name="root">Any place close to it.</param>
    public void Show(ReadOnlySpan<Num3> points, Num3 drop, Num3 from, Num3 bob, float weight, Vector3 root, Vector3 eye)
    {
        Span<Num4> row = MemoryMarshal.Cast<byte, Num4>(_bytes.AsSpan());
        Num3 middle = root.In();
        for (int i = 0; i < points.Length; i++) row[i] = new Num4(points[i] - middle, 0f);
        _image.SetData(Cord.Points, 1, false, Image.Format.Rgbaf, _bytes);
        _points.Update(_image);
        _cord.Position = root;
        _cordLook.SetShaderParameter(Soaked, Mathf.SmoothStep(0.35f, 1f, weight) * 0.9f);
        _drop.Transform = new Transform3D(Basis.FromScale(Vector3.One * 0.033f), drop.Out());
        // The further away the bob is, the larger, so that it can still be seen where one will come down.
        Vector3 at = bob.Out();
        float size = Mathf.Max(1f, (eye - at).Length() / 13f);
        _bob.Transform = new Transform3D(Basis.FromScale(Vector3.One * size), at + new Vector3(0f, 0.05f * (size - 1f), 0f));
        _lineLook.SetShaderParameter(From, from.Out());
        _lineLook.SetShaderParameter(To, at + new Vector3(0f, 0.034f, 0f));
        _line.CustomAabb = new Aabb(at, Vector3.Zero).Expand(from.Out()).Grow(0.5f);
    }

    private static readonly StringName Soaked = "soaked", From = "from", To = "to";

    /// <summary>The cord and the strands at its end, as corners that only know how far along they are.</summary>
    private static ArrayMesh Tube()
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

    private static ArrayMesh Lathe((float Radius, float Height)[] outline, int sides)
    {
        var made = new SurfaceTool();
        made.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r < outline.Length; r++)
        {
            var (above, below) = (outline[Math.Max(r - 1, 0)], outline[Math.Min(r + 1, outline.Length - 1)]);
            var slope = new Vector2(above.Height - below.Height, below.Radius - above.Radius).Normalized();
            for (int s = 0; s <= sides; s++)
            {
                var (sin, cos) = MathF.SinCos(Mathf.Tau * s / sides);
                made.SetNormal(new Vector3(cos * slope.X, slope.Y, sin * slope.X));
                made.AddVertex(new Vector3(cos * outline[r].Radius, outline[r].Height, sin * outline[r].Radius));
            }
        }
        for (int r = 0; r + 1 < outline.Length; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s, b = a + sides + 1;
                foreach (int i in (ReadOnlySpan<int>)[a, b, a + 1, a + 1, b, b + 1]) made.AddIndex(i);
            }
        return made.Commit();
    }

    private static ArrayMesh Ribbon()
    {
        var made = new SurfaceTool();
        made.Begin(Mesh.PrimitiveType.TriangleStrip);
        for (int i = 0; i < 4; i++)
        {
            made.SetUV(new Vector2(i % 2 * 2 - 1, i / 2));
            made.AddVertex(new Vector3(i % 2, i / 2, 0f));
        }
        return made.Commit();
    }
}
