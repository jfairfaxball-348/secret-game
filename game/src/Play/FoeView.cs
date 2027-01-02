using System;
using System.Linq;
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
/// a figure, and drawn with the same material. There is room for as many as there are on any land, and nothing is made for those of the next one, for that would hold up the picture: they are
/// given the shapes of the last. Everybody who will ever be on a land has to be there when this takes them over.
/// </summary>
public sealed partial class FoeView : Node3D
{
    /// <summary>Room for one, and whoever has it now.</summary>
    private sealed class One(MeshInstance3D shape, MeshInstance3D rope, MeshInstance3D patch, int row)
    {
        public readonly MeshInstance3D Shape = shape, Rope = rope, Patch = patch;
        /// <summary>Which row of the lines is its own. Of the bones it has so many times <see cref="Bones"/> from there.</summary>
        public readonly int Row = row;
        public Foe Foe = null!;
        public Guise Guise = null!;
        public Pose Drawn = null!, Before = null!, Now = null!;
        public Num3[] LineBefore = new Num3[Cord.Points], LineNow = new Num3[Cord.Points];
        public (Num3 At, Num2 Slosh, float Weight, float Stirs) WasThen, IsNow;
        public Gleam[] GleamsBefore = new Gleam[Guise.MostGleams], GleamsNow = new Gleam[Guise.MostGleams];
        public bool Roped => Guise.Mould.Coarse > 0f;

        public void Shows(bool body, bool rope)
        {
            if (Shape.Visible != body) Shape.Visible = Patch.Visible = body;
            if (Rope.Visible != rope) Rope.Visible = rope;
        }

        public void Is(Foe foe)
        {
            (Foe, Guise) = (foe, Guise.Of(foe));
            int joints = Guise.Pose.Joints.Length, fronts = Guise.Pose.Fronts.Length;
            (Drawn, Before, Now) = (new Pose(joints, fronts), new Pose(joints, fronts), new Pose(joints, fronts));
        }
    }

    /// <summary>Those of Quarter are as dark as iron where they are empty. Whoever is played is pale, and would be lost among them if they were as well.</summary>
    private static readonly Vector3 Iron = new(0.36f, 0.36f, 0.46f);
    /// <summary>More bones than any of them has.</summary>
    private static readonly int Bones = Enumerable.Range(0, Mould.Kinds).Max(kind => Mould.Of((Kind)kind).Between.Length);

    private readonly SeenLand _seen;
    private readonly Fray _fray;
    private readonly One[] _all = new One[Fray.Most];
    private readonly MeshInstance3D _shadow;
    /// <summary>The weight that is to be seen in them or on its way from them.</summary>
    private readonly MultiMesh _gleams;
    private readonly float[] _gleamsAt;
    /// <summary>For each kind its shape and what that is drawn with.</summary>
    private readonly (ArrayMesh Mesh, ShaderMaterial Look)[] _shapes = new (ArrayMesh, ShaderMaterial)[Mould.Kinds];
    private int _many;
    private readonly byte[] _bytes, _lineBytes;
    private readonly Image _image, _lineImage;
    private readonly ImageTexture _joints, _points;
    /// <summary>All of it has to be drawn in the first pictures, wherever the eye looks, or the graphics driver would prepare it in the middle of a fight.</summary>
    private int _rehearses = 4;

    public FoeView(Fray fray, LandView land, Heavens heavens)
    {
        (_seen, _fray) = (land.Seen, fray);
        _bytes = new byte[_all.Length * Bones * 3 * 16];
        _joints = ImageTexture.CreateFromImage(_image = Image.CreateEmpty(3, _all.Length * Bones, false, Image.Format.Rgbaf));
        _lineBytes = new byte[Cord.Points * _all.Length * 16];
        _points = ImageTexture.CreateFromImage(_lineImage = Image.CreateEmpty(Cord.Points, _all.Length, false, Image.Format.Rgbaf));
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
        cord.SetShaderParameter("hanging", true);
        ArrayMesh tube = Lines.Tube();
        var patch = new PlaneMesh { Size = new Vector2(2f, 2f), SubdivideWidth = 15, SubdivideDepth = 15 };
        for (int kind = 0; kind < _shapes.Length; kind++)
        {
            Mould mould = Mould.Of((Kind)kind);
            ShaderMaterial clay = Look("figure");
            clay.SetShaderParameter("joints", _joints);
            clay.SetShaderParameter("shoulders", mould.Shoulders);
            clay.SetShaderParameter("arms", new Vector2I(mould.First, mould.Last));
            clay.SetShaderParameter("sways", 0.2f);
            clay.SetShaderParameter("sounding", kind == (int)Kind.Sounder);
            if (kind > (int)Kind.Sounder) clay.SetShaderParameter("dipped", Iron);
            _shapes[kind] = (Figurine.Made(Ahead.Others[kind].Result), clay);
        }
        MeshInstance3D Part(Mesh mesh, ShaderMaterial look, bool shadow)
        {
            var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(part);
            return part;
        }
        // A sphere with few corners: all of them are small, and nobody looks at their edge.
        _gleams = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 28, Rings = 13 }, InstanceCount = _all.Length * Guise.MostGleams };
        _gleamsAt = new float[_gleams.InstanceCount * 12];
        AddChild(new MultiMeshInstance3D { Multimesh = _gleams, MaterialOverride = Look("bead"), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-400f, -200f, -400f, 800f, 500f, 800f) });
        _shadow = Part(patch, under, false);
        _shadow.CustomAabb = new Aabb(-200f, -80f, -200f, 400f, 300f, 400f);
        for (int k = 0; k < _all.Length; k++)
        {
            // Until it is given one, each has the shape of some kind, so that all of them are drawn in the first pictures.
            var (mesh, look) = _shapes[k % _shapes.Length];
            _all[k] = new One(Part(mesh, look, true), Part(tube, cord, true), Part(patch, under, false), k);
            _all[k].Patch.CustomAabb = new Aabb(-200f, -80f, -200f, 400f, 300f, 400f);
            _all[k].Rope.SetInstanceShaderParameter("row", k);
        }
        Take();
    }

    /// <summary>Shows those of the fray who are there now, and nobody else.</summary>
    public void Take()
    {
        if ((_many = _fray.Foes.Count) > _all.Length) throw new ArgumentException($"There are {_many} others on this land, and only {_all.Length} can be drawn.");
        for (int k = 0; k < _many; k++)
        {
            One one = _all[k];
            one.Is(_fray.Foes[k]);
            Mould mould = one.Guise.Mould;
            (one.Shape.Mesh, one.Shape.MaterialOverride) = _shapes[(int)one.Foe.Kind];
            Vector3 around = mould.Around.Out();
            one.Shape.CustomAabb = one.Rope.CustomAabb = new Aabb(-around.X, -around.Y, -around.X, 2f * around.X, around.Y + around.Z, 2f * around.X);
            one.Shape.SetInstanceShaderParameter(First, k * Bones);
            one.Rope.SetInstanceShaderParameter(Coarse, mould.Coarse);
        }
        for (int k = _many; k < _all.Length; k++) _all[k].Shows(_rehearses > 0, _rehearses > 0);
        Step();
        Step();
        Show(1f);
    }

    /// <summary>How the one with this number carries itself.</summary>
    public Guise this[int which] => _all[which].Guise;

    private ReadOnlySpan<One> There => _all.AsSpan(0, _many);

    /// <summary>Call after every step of the fray.</summary>
    public void Step()
    {
        foreach (One one in There)
        {
            Guise guise = one.Guise;
            guise.Step();
            if (!guise.Shows) continue;
            (one.Before, one.Now) = (one.Now, one.Before);
            (one.LineBefore, one.LineNow) = (one.LineNow, one.LineBefore);
            (one.GleamsBefore, one.GleamsNow) = (one.GleamsNow, one.GleamsBefore);
            guise.Pose.CopyTo(one.Now);
            guise.Line.CopyTo(one.LineNow, 0);
            guise.Gleams.CopyTo(one.GleamsNow, 0);
            one.WasThen = one.IsNow;
            one.IsNow = (one.Foe.At + guise.Shaken, guise.Slosh, guise.Fullness, guise.Stirs);
            // There is no path from a buried sleeper's old home into view.
            if (one.Foe.Mood == Mood.Rises && one.Foe.Since < 1.5f * Body.StepSeconds || guise.Anew)
            {
                one.Now.CopyTo(one.Before);
                one.LineNow.CopyTo(one.LineBefore, 0);
                one.GleamsNow.CopyTo(one.GleamsBefore, 0);
                one.WasThen = one.IsNow;
            }
            if (guise.Shaken == Num3.Zero) continue;
            for (int i = 0; i < one.Now.Joints.Length; i++) one.Now.Joints[i] += guise.Shaken;
        }
    }

    private static readonly StringName Where = "where", First = "first", Coarse = "coarse";

    /// <summary>Call once a frame.</summary>
    /// <param name="share">How far it is from the step before the last to the last, 0 to 1.</param>
    public void Show(float share)
    {
        bool rehearses = _rehearses > 0;
        if (rehearses && --_rehearses == 0) for (int k = _many; k < _all.Length; k++) _all[k].Shows(false, false);
        // The bob darkens the ground where it will fall. On the sideways
        // stroke let the shadow pass along the furrow ahead of it.
        _shadow.Visible = rehearses || _fray.Guardian is { Engaged: true };
        if (_fray.Guardian is { Engaged: true } g)
        {
            Num3 contact = g.Tip;
            if (g.Mood == Mood.Gathers)
                contact = g.Cut == Cut.Score ? g.SweepAt(g.Tell * 0.5f) : g.Aimed;
            _shadow.SetInstanceShaderParameter(Where, new Vector4(contact.X, contact.Z, 1.75f * g.Size, 0.22f + 0.65f * g.Tell));
        }
        if (_many == 0) { _gleams.VisibleInstanceCount = rehearses ? 1 : 0; return; }
        int gleams = 0;
        Span<Num4> all = MemoryMarshal.Cast<byte, Num4>(_bytes.AsSpan()), points = MemoryMarshal.Cast<byte, Num4>(_lineBytes.AsSpan());
        foreach (One one in There)
        {
            bool shows = rehearses || one.Guise.Shows && !_fray.Buried(one.Foe);
            one.Shows(shows, shows && one.Roped && one.Foe.There);
            if (!shows) continue;
            if (!rehearses) for (int i = 0; i < one.GleamsNow.Length; i++) Gleam(one.GleamsBefore[i], one.GleamsNow[i], share, ref gleams);
            Num3 root = Num3.Lerp(one.WasThen.At, one.IsNow.At, share);
            Mould mould = one.Guise.Mould;
            one.Drawn.Between(one.Before, one.Now, share);
            Span<Num4> rows = all.Slice(3 * one.Row * Bones, 3 * mould.Between.Length);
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
            if (one.Roped)
            {
                Span<Num4> line = points.Slice(one.Row * Cord.Points, Cord.Points);
                for (int i = 0; i < line.Length; i++) line[i] = new Num4(Num3.Lerp(one.LineBefore[i], one.LineNow[i], share) - root, 0f);
                one.Rope.Position = at;
            }
            float under = _seen.Has(at.X, at.Z) ? _seen.GroundAt(at.X, at.Z) + _seen.DepthAt(at.X, at.Z) : -99f, above = Math.Max(at.Y - under, 0f);
            one.Patch.SetInstanceShaderParameter(Where, new Vector4(at.X, at.Z, one.Foe.Wide * (1.75f + 0.05f * above), (!one.Guise.Shades ? 0f : one.Foe.Mood == Mood.Sleeps ? 0.25f : 0.62f) / (1f + 0.25f * above)));
        }
        if (gleams > 0) _gleams.Buffer = _gleamsAt;
        _gleams.VisibleInstanceCount = rehearses ? 1 : gleams;
        _image.SetData(_image.GetWidth(), _image.GetHeight(), false, Image.Format.Rgbaf, _bytes);
        _joints.Update(_image);
        _lineImage.SetData(_lineImage.GetWidth(), _lineImage.GetHeight(), false, Image.Format.Rgbaf, _lineBytes);
        _points.Update(_lineImage);
    }

    /// <summary>One of them, as long as it is there: a ball, drawn out or pressed flat along one way.</summary>
    private void Gleam(in Gleam before, in Gleam now, float share, ref int many)
    {
        if (now.Wide <= 0f) return;
        // One that has just come, or that is somewhere else all at once, has not been on its way.
        bool same = before.Wide > 0f && Num3.DistanceSquared(before.At, now.At) < 1f;
        Num3 at = same ? Num3.Lerp(before.At, now.At, share) : now.At, way = same ? Num3.Lerp(before.Way, now.Way, share) : now.Way;
        float wide = same ? float.Lerp(before.Wide, now.Wide, share) : now.Wide, length = MathF.Max(way.Length(), 0.02f);
        way /= length;
        Num3 x = Num3.Normalize(Num3.Cross(way, MathF.Abs(way.Y) < 0.9f ? Num3.UnitY : Num3.UnitX)) * wide, z = Num3.Normalize(Num3.Cross(x, way)) * wide, y = way * (length * wide);
        ReadOnlySpan<float> matrix = [x.X, y.X, z.X, at.X, x.Y, y.Y, z.Y, at.Y, x.Z, y.Z, z.Z, at.Z];
        matrix.CopyTo(_gleamsAt.AsSpan(12 * many++));
    }
}
