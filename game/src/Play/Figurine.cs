using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Look;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>Draws a figure of ours in any pose. The shape is worked out once from its measures, and bent by the graphics chip.</summary>
public sealed partial class Figurine : MeshInstance3D
{
    private readonly Pose _rest;
    private readonly byte[] _bytes = new byte[Build.Bones * 3 * 16];
    private readonly Image _image = Image.CreateEmpty(3, Build.Bones, false, Image.Format.Rgbaf);
    private readonly ImageTexture _joints;
    private readonly ShaderMaterial _material;
    private readonly float _top;

    public Build Build { get; }
    private readonly float[] _width = new float[Build.Bones];
    private Imprint _cut;
    public Build Measures { get; private set; } = Build.Default;
    private static readonly StringName Pattern = "pattern", Light = "lifted";
    private bool _light;
    private Patina _signs;
    private static readonly StringName Signs = "signs", Worn = "worn", Loose = "loose";
    public void Dress(Patina marks)
    {
        if (marks == _signs) return;
        _signs = marks;
        float Cut(Slot slot) => (int)marks.Worn(slot) + 16 * marks.Stage(slot);
        SetInstanceShaderParameter(Signs, (int)(marks.Code & 0xfffff));
        SetInstanceShaderParameter(Worn, new Vector3(Cut(Slot.Hand), Cut(Slot.Back), Cut(Slot.Line)));
    }

    public void Unworn()
    {
        SetInstanceShaderParameter(Loose, 1f);
        Show(_rest, Vector3.Zero, 0.5f, Vector2.Zero, 0f);
    }
    public bool InAir
    {
        set
        {
            if (_light == value) return;
            _light = value;
            SetInstanceShaderParameter(Light, value ? 1f : 0f);
        }
    }

    public void Fit(Imprint cut)
    {
        if (_cut == cut) return;
        _cut = cut;
        Measures = cut.Measures;
        for (int b = 0; b < _width.Length; b++)
            _width[b] = b == (int)Bone.Head ? 1f : Measures.Stout;
        SetInstanceShaderParameter(Pattern, new Vector3(cut.Glaze, cut.Cloth, cut.Oddity));
    }

    /// <summary>How much darker its edges are than those of others, 0 to 1. Among many of the same clay, and before bright fluid, it is what tells one from the rest.</summary>
    public float Inked { init => _material.SetShaderParameter("inked", value); }

    public Figurine(Build build, Heavens heavens, LandView land)
    {
        Build = build;
        _rest = build.Rest();
        _top = _rest[Joint.Crown].Y + 0.25f;
        _joints = ImageTexture.CreateFromImage(_image);
        MaterialOverride = _material = new ShaderMaterial { Shader = Shaders.Load("res://shaders/figure.gdshader") };
        heavens.Dress(_material);
        land.Dress(_material);
        _material.SetShaderParameter("joints", _joints);
        _material.SetShaderParameter("shoulders", _rest[Joint.ShoulderL].Y);
        Mesh = Made(build == Build.Default ? Ahead.Figure.Result : Idol.Shape(build).Triangles(Idol.Cell));
    }

    /// <summary>One more of the same shape.</summary>
    public Figurine(Figurine like, Heavens heavens, LandView land)
    {
        (Build, _rest, _top) = (like.Build, like._rest, like._top);
        _joints = ImageTexture.CreateFromImage(_image);
        MaterialOverride = _material = new ShaderMaterial { Shader = Shaders.Load("res://shaders/figure.gdshader") };
        heavens.Dress(_material);
        land.Dress(_material);
        _material.SetShaderParameter("joints", _joints);
        _material.SetShaderParameter("shoulders", _rest[Joint.ShoulderL].Y);
        Mesh = like.Mesh;
    }

    /// <summary>A shape that bends with its bones, for figure.gdshader.</summary>
    internal static ArrayMesh Made(Solid.Mesh solid)
    {
        static Vector3[] Three(System.Numerics.Vector3[] from) => MemoryMarshal.Cast<System.Numerics.Vector3, Vector3>(from).ToArray();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Three(solid.Corners);
        arrays[(int)Mesh.ArrayType.Normal] = Three(solid.Facing);
        arrays[(int)Mesh.ArrayType.Custom0] = solid.Bones;
        arrays[(int)Mesh.ArrayType.Custom1] = solid.Shares;
        arrays[(int)Mesh.ArrayType.Index] = solid.Triangles;
        const long four = (long)Mesh.ArrayCustomFormat.RgbaFloat;
        return new ArrayMesh { CustomAabb = new Aabb(-3f, -3f, -3f, 6f, 6f, 6f) }
            .Take(arrays, (Mesh.ArrayFormat)(four << (int)Mesh.ArrayFormat.FormatCustom0Shift | four << (int)Mesh.ArrayFormat.FormatCustom1Shift));
    }

    internal static readonly StringName Level = "level", Slosh = "slosh", Stirs = "stirs";

    /// <param name="pose">Where its joints are, in the world.</param>
    /// <param name="root">Any place close to it.</param>
    /// <param name="weight">How full it is, 0 to 1.</param>
    /// <param name="slosh">How the level of what is in it slopes to its left and to the front.</param>
    /// <param name="stirs">How much that stirs, 0 to 1.</param>
    public void Show(Pose pose, Vector3 root, float weight, Vector2 slosh, float stirs)
    {
        Span<System.Numerics.Vector4> rows = MemoryMarshal.Cast<byte, System.Numerics.Vector4>(_bytes.AsSpan());
        pose.Write(_rest, Build.Pairs, _cut == default ? default : _width, rows);
        for (int b = 0; b < Build.Bones; b++)
        {
            rows[3 * b].W -= root.X;
            rows[3 * b + 1].W -= root.Y;
            rows[3 * b + 2].W -= root.Z;
        }
        _image.SetData(3, Build.Bones, false, Image.Format.Rgbaf, _bytes);
        _joints.Update(_image);
        Position = root;
        SetInstanceShaderParameter(Level, Mathf.Lerp(-0.20f, _top, weight));
        SetInstanceShaderParameter(Slosh, slosh);
        SetInstanceShaderParameter(Stirs, stirs);
    }
}
