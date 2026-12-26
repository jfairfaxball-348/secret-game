using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;

namespace SecretGame.Game.World;

/// <summary>
/// Draws a <see cref="Land"/>. The moving state goes to the graphics chip as one texture per step, and the
/// shaders blend the last two, so that thirty steps a second look continuous at any frame rate. What changes slowly
/// goes in a second texture, less often.
/// </summary>
public sealed partial class LandView : Node3D
{
    private const int SlowEvery = 6;

    /// <summary>Something that is new after every step. The shaders blend between its last two pictures.</summary>
    private sealed class Moving
    {
        private readonly Image _image;
        private readonly ImageTexture[] _pictures = new ImageTexture[2];
        private readonly Image.Format _format;
        private readonly string _before, _now;
        public readonly byte[] Bytes;

        public Moving(FlowGrid grid, Image.Format format, int bytesPerCell, string before, string now)
        {
            (_format, _before, _now) = (format, before, now);
            Bytes = new byte[grid.Width * grid.Height * bytesPerCell];
            _image = Image.CreateEmpty(grid.Width, grid.Height, false, format);
        }

        public Span<T> As<T>() where T : struct => MemoryMarshal.Cast<byte, T>(Bytes.AsSpan());

        public void Begin()
        {
            _image.SetData(_image.GetWidth(), _image.GetHeight(), false, _format, Bytes);
            for (int i = 0; i < 2; i++) _pictures[i] = ImageTexture.CreateFromImage(_image);
        }

        public void Send(int which)
        {
            _image.SetData(_image.GetWidth(), _image.GetHeight(), false, _format, Bytes);
            _pictures[which].Update(_image);
        }

        public ImageTexture Picture(int which) => _pictures[which];

        public void Bind(ShaderMaterial material, int now)
        {
            material.SetShaderParameter(_before, _pictures[now ^ 1]);
            material.SetShaderParameter(_now, _pictures[now]);
        }
    }

    private readonly Land _land;
    private readonly FlowGrid _grid;
    private readonly LandPicture _picture;
    private readonly Drift _drift;
    private readonly NearLight _nearLight;
    private readonly Moving _state, _quick, _sluggish, _churn;
    private readonly byte[] _slowBytes;
    private readonly Image _slowImage, _lightImage;
    private readonly ImageTexture _slow, _lightPicture;
    private readonly byte[] _lightBytes;
    private readonly ShaderMaterial[] _materials;
    private readonly ShaderMaterial _surface;
    /// <summary>The land is drawn in this many tiles a side, so that whatever is out of sight, out of a shadow's reach or dry costs nothing.</summary>
    private const int Tiles = 8;
    private readonly MeshInstance3D[] _ground = new MeshInstance3D[Tiles * Tiles], _fluid = new MeshInstance3D[Tiles * Tiles];
    private readonly bool[] _wet = new bool[Tiles * Tiles], _wasWet = new bool[Tiles * Tiles];
    private double _clock;
    private int _now;

    /// <summary>Called before every fixed step.</summary>
    public Action<Land>? BeforeStep { get; set; }

    public LandView(Land land, Heavens heavens)
    {
        _land = land;
        _grid = land.Grid;
        _picture = new LandPicture(_grid);
        _drift = new Drift(_grid);
        _nearLight = new NearLight(_grid);
        _state = new Moving(_grid, Image.Format.Rgbaf, 16, "state_before", "state_now");
        _quick = new Moving(_grid, Image.Format.Rgba16, 8, "quick_before", "quick_now");
        _sluggish = new Moving(_grid, Image.Format.Rgba16, 8, "slow_before", "slow_now");
        _churn = new Moving(_grid, Image.Format.Rg16, 4, "churn_before", "churn_now");
        _slowBytes = new byte[_grid.Width * _grid.Height * 16];
        _slowImage = Image.CreateEmpty(_grid.Width, _grid.Height, false, Image.Format.Rgbaf);
        _lightBytes = new byte[_nearLight.Width * _nearLight.Height * 8];
        _lightImage = Image.CreateEmpty(_nearLight.Width, _nearLight.Height, false, Image.Format.Rgf);
        Encode();
        EncodeSlow();
        foreach (Moving moving in (Moving[])[_state, _quick, _sluggish, _churn]) moving.Begin();
        _slow = ImageTexture.CreateFromImage(_slowImage);
        _lightPicture = ImageTexture.CreateFromImage(_lightImage);
        ImageTexture layers = LayerTexture(_grid.Layers);

        ShaderMaterial ground = Material("res://shaders/land.gdshader"), sides = Material("res://shaders/land_side.gdshader");
        _surface = Material("res://shaders/fluid.gdshader");
        _materials = [ground, sides, _surface];
        foreach (ShaderMaterial material in _materials)
        {
            heavens.Dress(material);
            material.SetShaderParameter("layers", layers);
        }
        AddChild(new MeshInstance3D { Mesh = SideMesh(), MaterialOverride = sides });
        for (int t = 0; t < Tiles * Tiles; t++)
        {
            AddChild(_ground[t] = new MeshInstance3D { MaterialOverride = ground });
            AddChild(_fluid[t] = new MeshInstance3D { MaterialOverride = _surface, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        SetMeshSquares(2 * (_grid.Width - 1));
        Bind();
    }

    /// <summary>
    /// How finely the surfaces are drawn. Two squares to a cell put a corner on every middle and every edge of a cell, which is
    /// where the smooth surface bends (see state.gdshaderinc). Slopes for lighting are worked out at the corners, so fewer look coarser.
    /// </summary>
    public void SetMeshSquares(int squares)
    {
        for (int t = 0; t < Tiles * Tiles; t++)
        {
            int left = t % Tiles * squares / Tiles, right = (t % Tiles + 1) * squares / Tiles, top = t / Tiles * squares / Tiles, bottom = (t / Tiles + 1) * squares / Tiles;
            var from = new Vector2(left / (float)squares - 0.5f, top / (float)squares - 0.5f) * _land.Wide;
            var to = new Vector2(right / (float)squares - 0.5f, bottom / (float)squares - 0.5f) * _land.Wide;
            _ground[t].Mesh = _fluid[t].Mesh = new PlaneMesh
            {
                Size = to - from,
                SubdivideWidth = right - left - 1,
                SubdivideDepth = bottom - top - 1,
                CenterOffset = new Vector3((from.X + to.X) * 0.5f, 0, (from.Y + to.Y) * 0.5f),
                CustomAabb = new Aabb(from.X, -60, from.Y, to.X - from.X, 160, to.Y - from.Y),
            };
        }
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter("squares", (float)squares);
    }

    private ShaderMaterial Material(string path)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(path) };
        material.SetShaderParameter("cells", (float)_grid.Width);
        material.SetShaderParameter("extent", _land.Wide);
        return material;
    }

    /// <summary>The rock itself: red is how hard each band is, green a tone of its own.</summary>
    private static ImageTexture LayerTexture(Layers layers)
    {
        var image = Image.CreateEmpty(Layers.Bands, 1, false, Image.Format.Rgf);
        float tone = 0.5f;
        for (int i = 0; i < Layers.Bands; i++)
        {
            uint h = (uint)i * 2654435761u;
            bool same = i > 0 && MathF.Abs(layers.Hardness[i] - layers.Hardness[i - 1]) < 0.01f;
            if (!same) tone = (h >> 16) / 65535f;
            image.SetPixel(i, 0, new Color(layers.Hardness[i], tone, 0));
        }
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A strip around the rim, from the ground's edge down to a broken underside. UV2.y is 0 at the top and 1 below.</summary>
    private ArrayMesh SideMesh()
    {
        const int rows = 40;
        // As many as the ground's mesh has along a side, or cracks would show between the two.
        int around = 2 * (_grid.Width - 1);
        var vertices = new Vector3[(around + 1) * 4 * (rows + 1)];
        var uv = new Vector2[vertices.Length];
        var down = new Vector2[vertices.Length];
        var normals = new Vector3[vertices.Length];
        var indices = new int[around * 4 * rows * 6];
        int v = 0, t = 0;
        Vector2[] corners = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        for (int side = 0; side < 4; side++)
        {
            Vector2 from = corners[side], to = corners[(side + 1) % 4], along = to - from;
            for (int k = 0; k <= around; k++)
                for (int r = 0; r <= rows; r++, v++)
                {
                    Vector2 at = from + along * k / around;
                    uv[v] = at;
                    down[v] = new Vector2(k / (float)around, r / (float)rows);
                    vertices[v] = new Vector3((at.X - 0.5f) * _land.Wide, 0, (at.Y - 0.5f) * _land.Deep);
                    normals[v] = new Vector3(along.Y, 0, -along.X);
                    if (k == around || r == rows) continue;
                    int a = v, b = v + 1, c = v + rows + 1, d = v + rows + 2;
                    foreach (int i in (ReadOnlySpan<int>)[a, b, c, c, b, d]) indices[t++] = i;
                }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.TexUV2] = down;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh { CustomAabb = new Aabb(-_land.Wide, -60, -_land.Deep, 2 * _land.Wide, 160, 2 * _land.Deep) };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    public override void _Process(double delta)
    {
        double step = _grid.Settings.StepSeconds;
        _clock += delta;
        for (int done = 0; _clock >= step; _clock -= step)
        {
            // Never try to catch up more than a few steps: a slow frame must not make the next one slower.
            if (++done > 4) { _clock = 0; break; }
            BeforeStep?.Invoke(_land);
            _land.Step();
            _drift.Step();
            if (_grid.Steps % SlowEvery == 0) _nearLight.Follow(0.25f);
            // Captures skip drawing most frames. Preparing pictures nobody will see would be most of their cost.
            if (!RenderingServer.RenderLoopEnabled) continue;
            Encode();
            _now ^= 1;
            foreach (Moving moving in (ReadOnlySpan<Moving>)[_state, _quick, _sluggish, _churn]) moving.Send(_now);
            Bind();
            if (_grid.Steps % SlowEvery != 0) continue;
            EncodeSlow();
            _slow.Update(_slowImage);
            _lightPicture.Update(_lightImage);
        }
        double blend = _clock / step;
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter("blend", (float)blend);
        var (a, b, c, d) = _drift.Shares(blend);
        _surface.SetShaderParameter("shares", new Vector4(a, b, c, d));
        _surface.SetShaderParameter("turns", new Vector4(_drift.Turn(0, blend), _drift.Turn(1, blend) + 0.37f, _drift.Turn(2, blend) + 0.71f, _drift.Turn(3, blend) + 0.13f));
    }

    private void Bind()
    {
        foreach (ShaderMaterial material in _materials)
        {
            _state.Bind(material, _now);
            material.SetShaderParameter("slow", _slow);
            material.SetShaderParameter("near_light", _lightPicture);
        }
        _quick.Bind(_surface, _now);
        _sluggish.Bind(_surface, _now);
        _churn.Bind(_surface, _now);
        _surface.SetShaderParameter("heights", _state.Picture(_now));
        // What is drawn lies between the last two states, so a tile shows fluid if either did.
        for (int t = 0; t < Tiles * Tiles; t++) _fluid[t].Visible = _wet[t] || _wasWet[t];
    }

    private void Encode()
    {
        _picture.Write(_state.As<float>());
        _drift.Write(_quick.As<ulong>(), 0);
        _drift.Write(_sluggish.As<ulong>(), 1);
        _drift.WriteChurn(_churn.As<uint>());
        _wet.CopyTo(_wasWet, 0);
        _picture.FindWetTiles(_wet, Tiles);
    }

    private void EncodeSlow()
    {
        Span<float> pixels = MemoryMarshal.Cast<byte, float>(_slowBytes.AsSpan());
        int p = 0;
        for (int y = 0; y < _grid.Height; y++)
        {
            int row = _grid.At(0, y);
            for (int i = row; i < row + _grid.Width; i++)
            {
                pixels[p++] = _grid.Loose[i];
                pixels[p++] = _grid.Layers.Bend[i];
                pixels[p++] = _drift.Damp[i];
                pixels[p++] = 0f;
            }
        }
        _slowImage.SetData(_grid.Width, _grid.Height, false, Image.Format.Rgbaf, _slowBytes);
        Span<float> light = MemoryMarshal.Cast<byte, float>(_lightBytes.AsSpan());
        p = 0;
        for (int y = 0; y < _nearLight.Height; y++)
            for (int x = 0; x < _nearLight.Width; x++) (light[p++], light[p++]) = _nearLight[x, y];
        _lightImage.SetData(_nearLight.Width, _nearLight.Height, false, Image.Format.Rgf, _lightBytes);
    }
}
