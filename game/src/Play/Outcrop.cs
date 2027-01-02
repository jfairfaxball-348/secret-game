using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Lands;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>What is actually below, one corner for every other cell. The same three shapes and pictures serve for the whole voyage.</summary>
internal sealed partial class Outcrop : MeshInstance3D
{
    private const int Size = 128;
    private readonly Image _image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgbaf);
    private readonly byte[] _data = new byte[Size * Size * 16];
    private readonly ImageTexture _map;
    private readonly ShaderMaterial _look = new() { Shader = Shaders.Load("res://shaders/outcrop.gdshader") };
    private static readonly StringName Soft = "tint", Hard = "ink", Powder = "powder", Comes = "comes";
    public float Yaw { get; private set; }
    public Vector3 Start { get; private set; }
    public Vector3? Cut { get; private set; }

    public Outcrop(Heavens heavens)
    {
        _map = Handing.Picture(_image);
        heavens.Dress(_look);
        _look.SetShaderParameter("heights", _map);
        MaterialOverride = _look;
        Mesh = new PlaneMesh { Size = Vector2.One * (100f * (Size - 1) / Size), SubdivideWidth = Size - 2, SubdivideDepth = Size - 2 };
        CustomAabb = new Aabb(-60f, -60f, -60f, 120f, 150f, 120f);
        CastShadow = ShadowCastingSetting.Off;
    }

    public void Take(Shard shard, Palette palette)
    {
        var land = shard.Land;
        var grid = land.Grid;
        Span<Vector4> data = MemoryMarshal.Cast<byte, Vector4>(_data.AsSpan());
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int k = grid.At(2 * x, 2 * y);
                data[y * Size + x] = new Vector4(grid.Ground[k] + grid.Depth[k], grid.Depth[k], grid.Brink!.Inside[2 * y * grid.Width + 2 * x],
                    Math.Clamp((grid.Layers.Hardness[grid.Layers.BandAt(k, grid.Ground[k] - grid.Loose[k])] - 1.5f) / 3.5f, 0f, 1f));
            }
        _image.SetData(Size, Size, false, Image.Format.Rgbaf, _data);
        _map.Update(_image);
        var (bone, slate, dust) = palette.Shade(shard.Seed);
        _look.SetShaderParameter(Soft, bone);
        _look.SetShaderParameter(Hard, slate);
        _look.SetShaderParameter(Powder, dust);
        Cut = null;
        if (land.Remains.Count > 0)
        {
            var p = land.Remains[^1].At;
            Cut = new Vector3(p.X, land.GroundAt(p.X, p.Z), p.Z);
        }
        Yaw = shard.Facing;
        Basis = new Basis(Vector3.Up, MathF.PI - Yaw);
        var at = shard.Start;
        Start = new Vector3(at.X, land.GroundAt(at.X, at.Y) + land.DepthAt(at.X, at.Y), at.Y);
    }

    public void ShowAt(Vector3 where, float align, float clear)
    {
        Position = where - Basis * Start * align;
        _look.SetShaderParameter(Comes, clear);
    }
}
