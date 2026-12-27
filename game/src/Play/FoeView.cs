using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;
using SecretGame.Core.Play;
using SecretGame.Game.World;
using Num2 = System.Numerics.Vector2;
using Num3 = System.Numerics.Vector3;
using Num4 = System.Numerics.Vector4;

namespace SecretGame.Game.Play;

/// <summary>
/// Draws the others of a <see cref="Fray"/>: each in the shape of its kind, bent as its <see cref="Guise"/> says, with its rope and the shade below it. All of them are of the same clay as
/// a figure, and drawn with the same material. Everybody who will ever be there has to be there when this is made.
/// </summary>
public sealed partial class FoeView : Node3D
{
    private sealed class One(Foe foe, Guise guise, MeshInstance3D shape, MeshInstance3D? rope, MeshInstance3D patch, int first, int line)
    {
        public readonly Foe Foe = foe;
        public readonly Guise Guise = guise;
        public readonly MeshInstance3D Shape = shape, Patch = patch;
        public readonly MeshInstance3D? Rope = rope;
        public readonly int First = first, Line = line;
        public readonly Pose Drawn = new(guise.Pose.Joints.Length, guise.Pose.Fronts.Length);
        public Pose Before = new(guise.Pose.Joints.Length, guise.Pose.Fronts.Length), Now = new(guise.Pose.Joints.Length, guise.Pose.Fronts.Length);
        public Num3[] LineBefore = new Num3[Cord.Points], LineNow = new Num3[Cord.Points];
        public (Num3 At, Num2 Slosh, float Weight, float Stirs) WasThen, IsNow;
        public bool Shows = true;
    }

    private readonly SeenLand _seen;
    private readonly List<One> _all = [];
    private readonly byte[] _bytes, _lineBytes;
    private readonly Image _image, _lineImage;
    private readonly ImageTexture _joints, _points;
    /// <summary>All of it has to be drawn in the first pictures, wherever the eye looks, or the graphics driver would prepare it in the middle of a fight.</summary>
    private int _rehearses = 4;

    public FoeView(Fray fray, LandView land, Heavens heavens)
    {
        _seen = land.Seen;
        int bones = 0, lines = 0;
        foreach (Foe foe in fray.Foes) (bones, lines) = (bones + Mould.Of(foe.Kind).Between.Length, lines + (Mould.Of(foe.Kind).Coarse > 0f ? 1 : 0));
        _bytes = new byte[Math.Max(bones, 1) * 3 * 16];
        _joints = ImageTexture.CreateFromImage(_image = Image.CreateEmpty(3, Math.Max(bones, 1), false, Image.Format.Rgbaf));
        _lineBytes = new byte[Cord.Points * Math.Max(lines, 1) * 16];
        _points = ImageTexture.CreateFromImage(_lineImage = Image.CreateEmpty(Cord.Points, Math.Max(lines, 1), false, Image.Format.Rgbaf));
        ShaderMaterial Look(string name, int order = 0)
        {
            var look = new ShaderMaterial { Shader = Shaders.Load($"res://shaders/{name}.gdshader"), RenderPriority = order };
            heavens.Dress(look);
            land.Dress(look);
            return look;
        }
        ShaderMaterial cord = Look("cord"), under = Look("under", 1);
        cord.SetShaderParameter("points", _points);
        cord.SetShaderParameter("soaked", 0.3f);
        ArrayMesh tube = Lines.Tube();
        var patch = new PlaneMesh { Size = new Vector2(2f, 2f), SubdivideWidth = 15, SubdivideDepth = 15 };
        var shapes = new (ArrayMesh Mesh, ShaderMaterial Look)?[Mould.Kinds];
        MeshInstance3D Part(Mesh mesh, ShaderMaterial look, bool shadow)
        {
            var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(part);
            return part;
        }
        (bones, lines) = (0, 0);
        foreach (Foe foe in fray.Foes)
        {
            Guise guise = Guise.Of(foe);
            Mould mould = guise.Mould;
            if (shapes[(int)foe.Kind] is not { } shape)
            {
                ShaderMaterial clay = Look("figure");
                clay.SetShaderParameter("joints", _joints);
                clay.SetShaderParameter("shoulders", mould.Shoulders);
                clay.SetShaderParameter("arms", new Vector2I(mould.First, mould.Last));
                clay.SetShaderParameter("sways", 0.2f);
                shapes[(int)foe.Kind] = shape = (Figurine.Made(Ahead.Others[(int)foe.Kind].Result), clay);
            }
            Vector3 around = mould.Around.Out();
            var room = new Aabb(-around.X, -around.Y, -around.X, 2f * around.X, around.Y + around.Z, 2f * around.X);
            MeshInstance3D body = Part(shape.Mesh, shape.Look, true), below = Part(patch, under, false);
            body.CustomAabb = room;
            body.SetInstanceShaderParameter("first", bones);
            below.CustomAabb = new Aabb(-200f, -80f, -200f, 400f, 300f, 400f);
            MeshInstance3D? rope = null;
            if (mould.Coarse > 0f)
            {
                rope = Part(tube, cord, true);
                rope.CustomAabb = room;
                rope.SetInstanceShaderParameter("row", lines);
                rope.SetInstanceShaderParameter("coarse", mould.Coarse);
            }
            _all.Add(new One(foe, guise, body, rope, below, bones, rope != null ? lines++ : -1));
            bones += mould.Between.Length;
        }
        Step();
        Step();
        Show(1f);
    }

    /// <summary>How the one with this number carries itself.</summary>
    public Guise this[int which] => _all[which].Guise;

    /// <summary>Call after every step of the fray.</summary>
    public void Step()
    {
        foreach (One one in _all)
        {
            Guise guise = one.Guise;
            guise.Step();
            if (!guise.Shows) continue;
            (one.Before, one.Now) = (one.Now, one.Before);
            (one.LineBefore, one.LineNow) = (one.LineNow, one.LineBefore);
            guise.Pose.CopyTo(one.Now);
            guise.Line.CopyTo(one.LineNow, 0);
            one.WasThen = one.IsNow;
            one.IsNow = (one.Foe.At + guise.Shaken, guise.Slosh, one.Foe.Weight, guise.Stirs);
            if (guise.Shaken == Num3.Zero) continue;
            for (int i = 0; i < one.Now.Joints.Length; i++) one.Now.Joints[i] += guise.Shaken;
        }
    }

    private static readonly StringName Where = "where";

    /// <summary>Call once a frame.</summary>
    /// <param name="share">How far it is from the step before the last to the last, 0 to 1.</param>
    public void Show(float share)
    {
        if (_all.Count == 0) return;
        Span<Num4> all = MemoryMarshal.Cast<byte, Num4>(_bytes.AsSpan()), points = MemoryMarshal.Cast<byte, Num4>(_lineBytes.AsSpan());
        foreach (One one in _all)
        {
            bool shows = one.Guise.Shows || _rehearses > 0;
            if (shows != one.Shows)
            {
                one.Shows = one.Shape.Visible = one.Patch.Visible = shows;
                if (one.Rope != null) one.Rope.Visible = shows;
            }
            if (!shows) continue;
            Num3 root = Num3.Lerp(one.WasThen.At, one.IsNow.At, share);
            Mould mould = one.Guise.Mould;
            one.Drawn.Between(one.Before, one.Now, share);
            Span<Num4> rows = all.Slice(3 * one.First, 3 * mould.Between.Length);
            one.Drawn.Write(mould.Rest, mould.Between, one.Guise.Wide, rows);
            for (int b = 0; b < mould.Between.Length; b++)
            {
                rows[3 * b].W -= root.X;
                rows[3 * b + 1].W -= root.Y;
                rows[3 * b + 2].W -= root.Z;
            }
            Vector3 at = root.Out();
            Num2 slosh = Num2.Lerp(one.WasThen.Slosh, one.IsNow.Slosh, share);
            one.Shape.Position = at;
            one.Shape.SetInstanceShaderParameter(Figurine.Level, Mathf.Lerp(mould.Empty, mould.Brimful, Mathf.Lerp(one.WasThen.Weight, one.IsNow.Weight, share)));
            one.Shape.SetInstanceShaderParameter(Figurine.Slosh, new Vector2(slosh.X, slosh.Y));
            one.Shape.SetInstanceShaderParameter(Figurine.Stirs, Mathf.Lerp(one.WasThen.Stirs, one.IsNow.Stirs, share));
            if (one.Rope != null)
            {
                Span<Num4> line = points.Slice(one.Line * Cord.Points, Cord.Points);
                for (int i = 0; i < line.Length; i++) line[i] = new Num4(Num3.Lerp(one.LineBefore[i], one.LineNow[i], share) - root, 0f);
                one.Rope.Position = at;
            }
            float under = _seen.Has(at.X, at.Z) ? _seen.GroundAt(at.X, at.Z) + _seen.DepthAt(at.X, at.Z) : -99f, above = Math.Max(at.Y - under, 0f);
            one.Patch.SetInstanceShaderParameter(Where, new Vector4(at.X, at.Z, one.Foe.Wide * (1.75f + 0.05f * above), (one.Foe.Mood == Mood.Sleeps ? 0.25f : 0.62f) / (1f + 0.25f * above)));
        }
        if (_rehearses > 0) _rehearses--;
        _image.SetData(_image.GetWidth(), _image.GetHeight(), false, Image.Format.Rgbaf, _bytes);
        _joints.Update(_image);
        _lineImage.SetData(_lineImage.GetWidth(), _lineImage.GetHeight(), false, Image.Format.Rgbaf, _lineBytes);
        _points.Update(_lineImage);
    }
}
