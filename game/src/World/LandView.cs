using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;

namespace SecretGame.Game.World;

/// <summary>
/// Draws a <see cref="FlowGrid"/>. The state goes to the graphics chip as one texture per step, and the
/// shaders blend the last two, so that thirty steps a second look continuous at any frame rate.
/// </summary>
public sealed partial class LandView : Node3D
{
    public const float Extent = 100f;

    private readonly FlowGrid _grid;
    private readonly byte[] _bytes;
    private readonly Image _image;
    private readonly ImageTexture[] _states = new ImageTexture[2];
    private readonly ShaderMaterial _land, _fluid;
    private readonly PlaneMesh _mesh;
    private double _clock;
    private int _now;

    /// <summary>Called before every fixed step.</summary>
    public Action<FlowGrid>? BeforeStep { get; set; }

    public LandView(FlowGrid grid, int meshCells)
    {
        _grid = grid;
        _bytes = new byte[grid.Width * grid.Height * 16];
        _image = Image.CreateEmpty(grid.Width, grid.Height, false, Image.Format.Rgbaf);
        Encode();
        for (int i = 0; i < 2; i++) _states[i] = ImageTexture.CreateFromImage(_image);

        _mesh = new PlaneMesh
        {
            Size = new Vector2(Extent, Extent),
            CustomAabb = new Aabb(-Extent / 2, -60, -Extent / 2, Extent, 160, Extent),
        };
        SetMeshCells(meshCells);
        _land = Material("res://shaders/land.gdshader");
        _fluid = Material("res://shaders/fluid.gdshader");
        AddChild(new MeshInstance3D { Mesh = _mesh, MaterialOverride = _land });
        AddChild(new MeshInstance3D { Mesh = _mesh, MaterialOverride = _fluid });
        Bind();
    }

    /// <summary>How finely the surfaces are drawn. Independent of the simulation's own grid.</summary>
    public void SetMeshCells(int cells)
    {
        _mesh.SubdivideWidth = cells - 2;
        _mesh.SubdivideDepth = cells - 2;
    }

    private ShaderMaterial Material(string path)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(path) };
        material.SetShaderParameter("cells", (float)_grid.Width);
        material.SetShaderParameter("extent", Extent);
        return material;
    }

    public override void _Process(double delta)
    {
        double step = _grid.Settings.StepSeconds;
        _clock += delta;
        for (int done = 0; _clock >= step; _clock -= step)
        {
            // Never try to catch up more than a few steps: a slow frame must not make the next one slower.
            if (++done > 4) { _clock = 0; break; }
            BeforeStep?.Invoke(_grid);
            _grid.Step();
            // Captures skip drawing most frames. Preparing pictures nobody will see would be most of their cost.
            if (!RenderingServer.RenderLoopEnabled) continue;
            Encode();
            _now ^= 1;
            _states[_now].Update(_image);
            Bind();
        }
        float blend = (float)(_clock / step);
        _land.SetShaderParameter("blend", blend);
        _fluid.SetShaderParameter("blend", blend);
    }

    private void Bind()
    {
        foreach (ShaderMaterial material in (ShaderMaterial[])[_land, _fluid])
        {
            material.SetShaderParameter("state_before", _states[_now ^ 1]);
            material.SetShaderParameter("state_now", _states[_now]);
        }
    }

    private void Encode()
    {
        Span<float> pixels = MemoryMarshal.Cast<byte, float>(_bytes.AsSpan());
        int p = 0;
        for (int y = 0; y < _grid.Height; y++)
        {
            int row = _grid.At(0, y);
            for (int x = 0; x < _grid.Width; x++, p += 4)
            {
                int i = row + x;
                float depth = _grid.Depth[i];
                pixels[p] = _grid.Ground[i];
                pixels[p + 1] = depth;
                pixels[p + 2] = _grid.Silt[i];
                float fx = (_grid.FlowX[i] + _grid.FlowX[i + 1]) * 0.5f, fy = (_grid.FlowY[i] + _grid.FlowY[i + _grid.Stride]) * 0.5f;
                pixels[p + 3] = MathF.Sqrt(fx * fx + fy * fy) / MathF.Max(depth, 0.05f);
            }
        }
        _image.SetData(_grid.Width, _grid.Height, false, Image.Format.Rgbaf, _bytes);
    }
}
