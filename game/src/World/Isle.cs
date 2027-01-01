using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Look;

namespace SecretGame.Game.World;

/// <summary>A land that hangs somewhere else on the strand. It is the same shape for all of them. Only its two pictures change, and they are sent long before anybody looks.</summary>
internal sealed partial class Isle : Node3D
{
    private readonly Image _cells = Image.CreateEmpty(Vista.Size, Vista.Size, false, Image.Format.Rgbaf), _stone, _bands = Image.CreateEmpty(Core.Flow.Layers.Bands, 1, false, Image.Format.Rgf);
    private readonly ImageTexture _map, _broken, _layers;
    private readonly ShaderMaterial _top = new() { Shader = Shaders.Load("res://shaders/isle.gdshader") }, _side = new() { Shader = Shaders.Load("res://shaders/isle_side.gdshader") };
    private static readonly StringName Shows = "shows", Soft = "soft_stone", Hard = "hard_stone", Powder = "powder", Wide = "wide";
    private float _shows = -1f;

    /// <summary>What is shown now.</summary>
    public Vista? Vista { get; private set; }

    /// <param name="sides">The mesh of <see cref="BrokenStone.Sheet"/>, with so many columns.</param>
    public Isle(Heavens heavens, Mesh top, Mesh sides, int columns)
    {
        _stone = Image.CreateEmpty(columns, BrokenStone.Rows * BrokenStone.Blocks, false, Image.Format.Rgbaf);
        (_map, _broken, _layers) = (Handing.Picture(_cells), Handing.Picture(_stone), Handing.Picture(_bands));
        heavens.Dress(_top);
        heavens.Dress(_side);
        _top.SetShaderParameter("cells", _map);
        _side.SetShaderParameter("cells", _map);
        _side.SetShaderParameter("stone", _broken);
        _top.SetShaderParameter("layers", _layers);
        _side.SetShaderParameter("layers", _layers);
        foreach (var (mesh, look) in new[] { (top, _top), (sides, _side) })
            AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-60f, -60f, -60f, 120f, 140f, 120f) });
    }

    /// <summary>The shape of every top.</summary>
    public static Mesh TopMesh() => new PlaneMesh { Size = Vector2.One * (100f * (Vista.Size - 1) / Vista.Size), SubdivideWidth = Vista.Size - 2, SubdivideDepth = Vista.Size - 2 };

    public void Take(Vista vista)
    {
        Vista = vista;
        _cells.SetData(Vista.Size, Vista.Size, false, Image.Format.Rgbaf, MemoryMarshal.AsBytes(vista.Cells.AsSpan()));
        _map.Update(_cells);
        _stone.SetData(_stone.GetWidth(), _stone.GetHeight(), false, Image.Format.Rgbaf, MemoryMarshal.AsBytes(vista.Stone.AsSpan()));
        _broken.Update(_stone);
        _bands.SetData(Core.Flow.Layers.Bands, 1, false, Image.Format.Rgf, MemoryMarshal.AsBytes(vista.Bands.AsSpan()));
        _layers.Update(_bands);
        var (bone, slate, dust) = Palette.At(vista.Below).Shade(vista.Seed);
        foreach (ShaderMaterial look in new[] { _top, _side })
        {
            look.SetShaderParameter(Soft, bone);
            look.SetShaderParameter(Hard, slate);
            look.SetShaderParameter(Wide, vista.Wide);
        }
        _top.SetShaderParameter(Powder, dust);
    }

    public void Clear(float shows)
    {
        if (shows == _shows) return;
        _shows = shows;
        _top.SetShaderParameter(Shows, shows);
        _side.SetShaderParameter(Shows, shows);
    }
}
