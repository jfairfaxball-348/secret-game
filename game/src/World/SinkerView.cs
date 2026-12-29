using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;
using Num3 = System.Numerics.Vector3;
using Num4 = System.Numerics.Vector4;

namespace SecretGame.Game.World;

/// <summary>
/// Draws the <see cref="Sinkers"/> of a land: the lumps themselves, what is left of their lines, and how each of them darkens what is below it, so that one
/// sees how high it hangs. It belongs below the <see cref="LandView"/> in the tree. There is room in it for as many as any land has, so that it serves for all of them.
/// </summary>
public sealed partial class SinkerView : Node3D
{
    private sealed class One(MeshInstance3D lump, MeshInstance3D long_, MeshInstance3D short_, MeshInstance3D patch)
    {
        public readonly MeshInstance3D Lump = lump, Long = long_, Short = short_, Patch = patch;
        public Tow Tow = new(0);
        public float Full, Change;

        public void Shows(bool so)
        {
            if (Lump.Visible != so) Lump.Visible = Long.Visible = Short.Visible = Patch.Visible = so;
        }
    }

    /// <summary>Two on one line: how high above them that runs over whatever it is.</summary>
    private const float Over = 420f;

    private readonly SeenLand _seen;
    private readonly One[] _all;
    private readonly byte[] _bytes;
    private readonly Image _image;
    private readonly ImageTexture _points;
    private int _many;

    public SinkerView(LandView land, Heavens heavens)
    {
        _seen = land.Seen;
        _all = new One[Sinkers.Most];
        const int rows = 2 * Sinkers.Most;
        _bytes = new byte[Tow.Points * rows * 16];
        _points = ImageTexture.CreateFromImage(_image = Image.CreateEmpty(Tow.Points, rows, false, Image.Format.Rgbaf));
        ShaderMaterial Look(string name, int order = 0)
        {
            var look = new ShaderMaterial { Shader = Shaders.Load($"res://shaders/{name}.gdshader"), RenderPriority = order };
            heavens.Dress(look);
            land.Dress(look);
            return look;
        }
        ShaderMaterial clay = Look("clay"), cord = Look("cord"), under = Look("under", 1);
        cord.SetShaderParameter("points", _points);
        cord.SetShaderParameter("soaked", 0.25f);
        cord.SetShaderParameter("hanging", true);
        var kinds = new ArrayMesh[LoomWeight.Kinds];
        for (int k = 0; k < kinds.Length; k++) kinds[k] = Made(Ahead.Lumps[k].Result);
        ArrayMesh line = Lines.Tube();
        var patch = new PlaneMesh { Size = new Vector2(2f, 2f), SubdivideWidth = 15, SubdivideDepth = 15 };
        MeshInstance3D Part(Mesh mesh, ShaderMaterial look, bool shadow)
        {
            var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(part);
            return part;
        }
        for (int k = 0; k < _all.Length; k++)
        {
            _all[k] = new One(Part(kinds[k % kinds.Length], clay, true), Part(line, cord, true), Part(line, cord, true), Part(patch, under, false));
            _all[k].Lump.SetInstanceShaderParameter("own", k * 0.37f);
            _all[k].Long.SetInstanceShaderParameter("row", 2 * k);
            _all[k].Short.SetInstanceShaderParameter("row", 2 * k + 1);
            _all[k].Patch.CustomAabb = new Aabb(-200f, -80f, -200f, 400f, 300f, 400f);
        }
        Take();
    }

    /// <summary>Shows those of the land that is seen now.</summary>
    public void Take()
    {
        if ((_many = _seen.Sinkers) > Sinkers.Most) throw new ArgumentException($"There are {_many} on this land, and only {Sinkers.Most} can be drawn.");
        for (int k = 0; k < _all.Length; k++)
        {
            One one = _all[k];
            one.Shows(k < _many);
            if (k >= _many) continue;
            SeenSinker s = _seen.SinkerAt(k);
            one.Tow = new Tow(k);
            (one.Full, one.Change) = (s.Full, 0f);
            one.Lump.SetInstanceShaderParameter(Change, 0f);
            one.Lump.SetInstanceShaderParameter(Size, s.Radius);
            foreach (MeshInstance3D part in (ReadOnlySpan<MeshInstance3D>)[one.Long, one.Short])
            {
                part.SetInstanceShaderParameter(Coarse, 2.9f * s.Radius);
                part.CustomAabb = s.Hung == null ? new Aabb(-7f * s.Radius, -7f * s.Radius, -7f * s.Radius, 14f * s.Radius, 14f * s.Radius, 14f * s.Radius) : new Aabb(-9f, -9f, -9f, 18f, 120f, 18f);
            }
        }
        Show(1f / 60f);
        Send();
    }

    private static ArrayMesh Made(Solid.Mesh solid)
    {
        static Vector3[] Three(Num3[] from) => MemoryMarshal.Cast<Num3, Vector3>(from).ToArray();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Three(solid.Corners);
        arrays[(int)Mesh.ArrayType.Normal] = Three(solid.Facing);
        arrays[(int)Mesh.ArrayType.Index] = solid.Triangles;
        return new ArrayMesh().Take(arrays);
    }

    private static readonly StringName Level = "level", Where = "where", Size = "size", Coarse = "coarse", Change = "change";

    public override void _Process(double delta)
    {
        if (_many == 0) return;
        Show((float)Math.Clamp(delta, 1.0 / 400, 1.0 / 30));
        Send();
    }

    private void Show(float dt)
    {
        Span<Num4> points = MemoryMarshal.Cast<byte, Num4>(_bytes.AsSpan());
        for (int k = 0; k < _many; k++)
        {
            SeenSinker s = _seen.SinkerAt(k);
            One one = _all[k];
            one.Shows(!s.Gone);
            if (s.Gone) continue;
            // It leans by its slope and is turned about its own axis.
            Vector3 up = new Vector3(-s.Tilt.X, 1f, -s.Tilt.Y).Normalized();
            Quaternion lean = new(Vector3.Up, up), turned = lean * new Quaternion(Vector3.Up, s.Turn);
            Vector3 at = s.At.Out();
            one.Lump.Transform = new Transform3D(new Basis(turned).Scaled(Vector3.One) * Basis.FromScale(new Vector3(s.Radius, s.Tall / LoomWeight.Tall, s.Radius)), at);
            // The height in the world up to which it is full. The level stays level, however it leans.
            one.Lump.SetInstanceShaderParameter(Level, at.Y + s.Tall * Mathf.Lerp(-0.10f, 1.08f, s.Full));
            // A wet edge shows where fluid actually entered or left, even in the shade.
            float before = one.Change;
            one.Change = Math.Clamp(before * MathF.Exp(-dt * 6f) + (s.Full - one.Full) * 10f, -1f, 1f);
            one.Full = s.Full;
            if (MathF.Abs(one.Change) < 0.001f) one.Change = 0f;
            if (before != one.Change) one.Lump.SetInstanceShaderParameter(Change, one.Change);
            Num3? over = s.Hung is { } hung ? new Num3(hung.X, Over, hung.Y) : null;
            one.Tow.Step(dt, s, new System.Numerics.Quaternion(turned.X, turned.Y, turned.Z, turned.W), _seen, over);
            Write(points.Slice(2 * k * Tow.Points, Tow.Points), one.Tow.Long, s.At);
            Write(points.Slice((2 * k + 1) * Tow.Points, Tow.Points), one.Tow.Short, s.At);
            one.Long.Position = one.Short.Position = at;
            float under = _seen.Has(at.X, at.Z) ? _seen.GroundAt(at.X, at.Z) + _seen.DepthAt(at.X, at.Z) : -99f, above = Math.Max(at.Y - under, 0f);
            one.Patch.SetInstanceShaderParameter(Where, new Vector4(at.X, at.Z, s.Radius * (1.45f + 0.05f * above), 0.85f / (1f + 0.11f * above)));
        }
    }

    private static void Write(Span<Num4> to, Num3[] from, Num3 middle)
    {
        for (int i = 0; i < from.Length; i++) to[i] = new Num4(from[i] - middle, 0f);
    }

    private void Send()
    {
        _image.SetData(_image.GetWidth(), _image.GetHeight(), false, Image.Format.Rgbaf, _bytes);
        _points.Update(_image);
    }
}
