using System;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;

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
    private readonly Surroundings _surroundings;
    private readonly Shade _shade;
    private readonly Moving _state, _shadow, _quick, _sluggish, _churn;
    private readonly Moving[] _moving;
    private readonly byte[] _slowBytes;
    private readonly byte[] _nearBytes;
    private readonly Image _slowImage, _nearImage;
    private readonly ImageTexture _slow, _near;
    private readonly ShaderMaterial[] _materials;
    private readonly ShaderMaterial _surface;
    private readonly RimFalls _falls;
    private readonly SprayView _spray;

    /// <summary>Draws whatever is poured from above the land.</summary>
    public Stream Stream { get; }
    /// <summary>The land is drawn in this many tiles a side, so that whatever is out of sight, out of a shadow's reach or dry costs nothing.</summary>
    private const int Tiles = 8;
    private readonly MeshInstance3D[] _ground = new MeshInstance3D[Tiles * Tiles], _fluid = new MeshInstance3D[Tiles * Tiles];
    private readonly MeshInstance3D _sides;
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
        _surroundings = new Surroundings(_grid);
        Vector3 sun = heavens.Towards;
        float level = new Vector2(sun.X, sun.Z).Length();
        _shade = new Shade(_grid, sun.X / level, sun.Z / level, sun.Y / level);
        _state = new Moving(_grid, Image.Format.Rgbaf, 16, "state_before", "state_now");
        _shadow = new Moving(_grid, Image.Format.Rgf, 8, "shade_before", "shade_now");
        _quick = new Moving(_grid, Image.Format.Rgba16, 8, "quick_before", "quick_now");
        _sluggish = new Moving(_grid, Image.Format.Rgba16, 8, "slow_before", "slow_now");
        _churn = new Moving(_grid, Image.Format.Rgba16, 8, "churn_before", "churn_now");
        _moving = [_state, _shadow, _quick, _sluggish, _churn];
        _slowBytes = new byte[_grid.Width * _grid.Height * 16];
        _slowImage = Image.CreateEmpty(_grid.Width, _grid.Height, false, Image.Format.Rgbaf);
        _nearBytes = new byte[_surroundings.Width * _surroundings.Height * 16];
        _nearImage = Image.CreateEmpty(_surroundings.Width, _surroundings.Height, false, Image.Format.Rgbaf);
        Encode();
        EncodeSlow();
        foreach (Moving moving in _moving) moving.Begin();
        _slow = ImageTexture.CreateFromImage(_slowImage);
        _near = ImageTexture.CreateFromImage(_nearImage);
        ImageTexture layers = LayerTexture(_grid.Layers);

        ShaderMaterial ground = Material("res://shaders/land.gdshader"), sides = Material("res://shaders/land_side.gdshader");
        _surface = Material("res://shaders/fluid.gdshader");
        ShaderMaterial falls = Material("res://shaders/falls.gdshader"), drops = Material("res://shaders/rim_drop.gdshader"), droplets = Material("res://shaders/droplet.gdshader"), stream = Material("res://shaders/stream.gdshader");
        _materials = [ground, sides, _surface, falls, drops, droplets, stream];
        foreach (ShaderMaterial material in _materials)
        {
            heavens.Dress(material);
            material.SetShaderParameter("layers", layers);
        }
        AddChild(_sides = new MeshInstance3D { Mesh = SideMesh(), MaterialOverride = sides, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int t = 0; t < Tiles * Tiles; t++)
        {
            // The land's shadow on itself comes from Shade, at a tenth of the price.
            AddChild(_ground[t] = new MeshInstance3D { MaterialOverride = ground, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_fluid[t] = new MeshInstance3D { MaterialOverride = _surface, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        AddChild(_falls = new RimFalls(land, falls, drops));
        AddChild(_spray = new SprayView(land, droplets));
        AddChild(Stream = new Stream(land, stream));
        SetMeshSquares(2 * (_grid.Width - 1));
        Bind();
    }

    /// <summary>Leaves parts out, so that their price can be measured.</summary>
    public (bool Ground, bool Fluid, bool Sides) Shown
    {
        get => _shown;
        set
        {
            _shown = value;
            _sides.Visible = value.Sides;
            foreach (MeshInstance3D tile in _ground) tile.Visible = value.Ground;
            Bind();
        }
    }
    private (bool Ground, bool Fluid, bool Sides) _shown = (true, true, true);

    /// <summary>For trying things out: sets a value in all shaders of the land.</summary>
    public void Set(string name, Variant value)
    {
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter(name, value);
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

    private ArrayMesh SideMesh()
    {
        // As many corners as the ground's mesh has along a side, or cracks would show between the two.
        var stone = new BrokenStone(_land.Wide, 2 * (_grid.Width - 1), 1);
        static Vector3[] Three(System.Numerics.Vector3[] from) => MemoryMarshal.Cast<System.Numerics.Vector3, Vector3>(from).ToArray();
        static Vector2[] Two(System.Numerics.Vector2[] from) => MemoryMarshal.Cast<System.Numerics.Vector2, Vector2>(from).ToArray();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Three(stone.Corners);
        arrays[(int)Mesh.ArrayType.TexUV] = Two(stone.Rim);
        arrays[(int)Mesh.ArrayType.TexUV2] = Two(stone.Follows);
        arrays[(int)Mesh.ArrayType.Index] = stone.Triangles;
        var mesh = new ArrayMesh { CustomAabb = new Aabb(-0.6f * _land.Wide, -80, -0.6f * _land.Deep, 1.2f * _land.Wide, 160, 1.2f * _land.Deep) };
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
            _falls.Step();
            _spray.Step();
            Stream.Step();
            if (_grid.Steps % SlowEvery == 0) _surroundings.Follow(0.25f);
            // Captures skip drawing most frames. Preparing pictures nobody will see would be most of their cost.
            if (!RenderingServer.RenderLoopEnabled) continue;
            Encode();
            _now ^= 1;
            foreach (Moving moving in _moving) moving.Send(_now);
            Bind();
            _falls.Send();
            _spray.Send();
            Stream.Send();
            if (_grid.Steps % SlowEvery != 0) continue;
            EncodeSlow();
            _slow.Update(_slowImage);
            _near.Update(_nearImage);
        }
        double blend = _clock / step;
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter("blend", (float)blend);
        _falls.Move(blend);
        _spray.Move(blend);
        Stream.Move(blend);
        var (a, b, c, d) = _drift.Shares(blend);
        _surface.SetShaderParameter("shares", new Vector4(a, b, c, d));
        _surface.SetShaderParameter("turns", new Vector4(_drift.Turn(0, blend), _drift.Turn(1, blend) + 0.37f, _drift.Turn(2, blend) + 0.71f, _drift.Turn(3, blend) + 0.13f));
    }

    private void Bind()
    {
        foreach (ShaderMaterial material in _materials)
        {
            _state.Bind(material, _now);
            _shadow.Bind(material, _now);
            material.SetShaderParameter("slow", _slow);
            material.SetShaderParameter("near_by", _near);
        }
        _quick.Bind(_surface, _now);
        _sluggish.Bind(_surface, _now);
        _churn.Bind(_surface, _now);
        _surface.SetShaderParameter("heights", _state.Picture(_now));
        // What is drawn lies between the last two states, so a tile shows fluid if either did.
        for (int t = 0; t < Tiles * Tiles; t++) _fluid[t].Visible = _shown.Fluid && (_wet[t] || _wasWet[t]);
    }

    private void Encode()
    {
        _picture.Write(_state.As<float>());
        _shade.Update();
        _shade.Write(_shadow.As<float>());
        _drift.Write(_quick.As<ulong>(), 0);
        _drift.Write(_sluggish.As<ulong>(), 1);
        _drift.WriteChurn(_churn.As<ulong>());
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
        _surroundings.Write(MemoryMarshal.Cast<byte, float>(_nearBytes.AsSpan()));
        _nearImage.SetData(_surroundings.Width, _surroundings.Height, false, Image.Format.Rgbaf, _nearBytes);
    }
}
