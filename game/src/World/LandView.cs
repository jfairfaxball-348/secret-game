using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Game.World;

/// <summary>
/// Runs a <see cref="Land"/> and draws it. The moving state goes to the graphics chip as one texture per step, and the
/// shaders blend the last two, so that thirty steps a second look continuous at any frame rate. What changes slowly
/// goes in a second texture, less often.
///
/// The land, and all that follows it for the eye, is worked on by a thread of its own. A step with everything around it takes four
/// milliseconds, but now and then twenty, when Windows has put the thread on a core that was asleep. On the main thread each of those
/// would be a hitch. Here nobody notices. So while a step is under way nothing else may touch the land: whoever wants to know
/// where the ground is asks <see cref="Seen"/>, and whoever wants to change it does so in <see cref="BeforeStep"/>.
/// </summary>
public sealed partial class LandView : Node3D, IShows
{
    private const int SlowEvery = 6;

    /// <summary>
    /// How long after a step was due its picture begins to show, in seconds. The thread has that long to finish it. Just more than
    /// a frame at 60 pictures a second, so that at that rate every frame falls on the same side of it.
    /// </summary>
    private const double Behind = 0.017;

    /// <summary>Something that is new after every step. The shaders blend between its last two pictures.</summary>
    private sealed class Moving
    {
        private readonly Image _image;
        private readonly ImageTexture[] _pictures = new ImageTexture[2];
        private readonly Rid[] _handles = new Rid[2];
        private readonly Image.Format _format;
        private readonly StringName _before, _now;
        private readonly byte[] _bytes;

        /// <param name="bytesPerCell">0 if what it shows is written elsewhere.</param>
        public Moving(FlowGrid grid, Image.Format format, int bytesPerCell, string before, string now)
        {
            (_format, _before, _now) = (format, before, now);
            _bytes = new byte[grid.Width * grid.Height * bytesPerCell];
            _image = Image.CreateEmpty(grid.Width, grid.Height, false, format);
        }

        public Span<T> As<T>() where T : struct => MemoryMarshal.Cast<byte, T>(_bytes.AsSpan());

        /// <summary>Takes what was written, here or elsewhere, into the image. The thread of the land does this, for copying takes time too.</summary>
        public void Put(byte[]? bytes = null) => _image.SetData(_image.GetWidth(), _image.GetHeight(), false, _format, bytes ?? _bytes);

        public void Begin()
        {
            for (int i = 0; i < 2; i++) _handles[i] = (_pictures[i] = ImageTexture.CreateFromImage(_image)).GetRid();
        }

        public void Send(int which) => _pictures[which].Update(_image);

        public Rid Handle(int which) => _handles[which];

        /// <summary>By their handles, because the engine wraps every object that is handed to it in a new one, which then has to be cleared away.</summary>
        public void Bind(Rid material, int now)
        {
            RenderingServer.MaterialSetParam(material, _before, _handles[now ^ 1]);
            RenderingServer.MaterialSetParam(material, _now, _handles[now]);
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
    private readonly ImageTexture _slow, _near, _layers;
    private ShaderMaterial[] _materials;
    private readonly ShaderMaterial _surface;
    private Rid[] _handles;
    private readonly RimFalls _falls;
    private readonly SprayView _spray;

    /// <summary>Whatever somebody pours, what they draw into each hand, then what runs over a full sinker, and last what a script pours.</summary>
    private readonly Stream[] _ropes = new Stream[Exchange.Ropes + 2];
    private List<Knock> _knocks = [], _knocksNext = [];
    /// <summary>Where a pour lands, how wide it is there, and how much of a stir it makes, 0 to 1.</summary>
    private Vector4 _landing;
    private bool _pouring;
    /// <summary>The land is drawn in this many tiles a side, so that whatever is out of sight, out of a shadow's reach or dry costs nothing.</summary>
    private const int Tiles = 8;
    private readonly MeshInstance3D[] _ground = new MeshInstance3D[Tiles * Tiles], _fluid = new MeshInstance3D[Tiles * Tiles];
    private readonly MeshInstance3D _sides;
    private readonly bool[] _wet = new bool[Tiles * Tiles], _wasWet = new bool[Tiles * Tiles], _wetNext = new bool[Tiles * Tiles];
    private readonly Helper _helper;
    private int _toDo, _now;
    private bool _draws, _slowNew;
    private long _steps, _slowSent = -1;
    private double _clock;

    /// <summary>What the last frame spent on the land, before any drawing.</summary>
    public Laps Laps { get; } = new("waiting for the land", "handing pictures over");
    /// <summary>What the thread of the land spent on the step that the last frame took over from it, if it did.</summary>
    public Laps Aside { get; } = new("aside, the land's own step", "aside, what follows it for the eye", "aside, writing pictures");
    private readonly Laps _work = new("", "", "");

    /// <summary>The land as it is on the screen. May be asked at any time.</summary>
    public SeenLand Seen { get; }

    /// <summary>What has happened to the sinkers since the last frame, for this frame only.</summary>
    public IReadOnlyList<Knock> Knocks => _knocks;

    /// <summary>
    /// Called before every fixed step, on the thread of the land, while the main thread draws. It may pour, draw and press, and call
    /// <see cref="Pour"/>, and must not touch the scene. What it needs from there has to be set down for it in <see cref="BeforeWork"/>.
    /// </summary>
    public Action<Land>? BeforeStep { get; set; }

    /// <summary>Called on the main thread before one or more steps begin, thirty times a second. The land may be touched here.</summary>
    public Action<Land>? BeforeWork { get; set; }

    /// <summary>
    /// For captures and tests, where frame N has to be the same picture every time: wait for a step that is not ready when its
    /// time has come. In play the last picture stays for another frame instead, which nobody sees.
    /// </summary>
    public bool Exact { get; set; }

    public LandView(Land land, Heavens heavens)
    {
        _land = land;
        _grid = land.Grid;
        _picture = new LandPicture(_grid);
        Seen = new SeenLand(_grid);
        _drift = new Drift(_grid);
        _surroundings = new Surroundings(_grid);
        Vector3 sun = heavens.Towards;
        float level = new Vector2(sun.X, sun.Z).Length();
        _shade = new Shade(_grid, sun.X / level, sun.Z / level, sun.Y / level);
        _state = new Moving(_grid, Image.Format.Rgbaf, 0, "state_before", "state_now");
        _shadow = new Moving(_grid, Image.Format.Rgf, 8, "shade_before", "shade_now");
        _quick = new Moving(_grid, Image.Format.Rgba16, 8, "quick_before", "quick_now");
        _sluggish = new Moving(_grid, Image.Format.Rgba16, 8, "slow_before", "slow_now");
        _churn = new Moving(_grid, Image.Format.Rgba16, 8, "churn_before", "churn_now");
        _moving = [_state, _shadow, _quick, _sluggish, _churn];
        _slowBytes = new byte[_grid.Width * _grid.Height * 16];
        _slowImage = Image.CreateEmpty(_grid.Width, _grid.Height, false, Image.Format.Rgbaf);
        _nearBytes = new byte[_surroundings.Width * _surroundings.Height * 16];
        _nearImage = Image.CreateEmpty(_surroundings.Width, _surroundings.Height, false, Image.Format.Rgbaf);
        // Both pictures that show, or the land would grow out of the plain at its first step.
        for (int i = 0; i < 2; i++)
        {
            Seen.Take(_land, _picture);
            Encode();
            Seen.Turn();
        }
        _wetNext.CopyTo(_wet, 0);
        _steps = _grid.Steps;
        EncodeSlow();
        foreach (Moving moving in _moving) moving.Begin();
        _slow = ImageTexture.CreateFromImage(_slowImage);
        _near = ImageTexture.CreateFromImage(_nearImage);
        _layers = LayerTexture(_grid.Layers);

        ShaderMaterial ground = Material("res://shaders/land.gdshader"), sides = Material("res://shaders/land_side.gdshader");
        _surface = Material("res://shaders/fluid.gdshader");
        ShaderMaterial falls = Material("res://shaders/falls.gdshader"), drops = Material("res://shaders/rim_drop.gdshader"), droplets = Material("res://shaders/droplet.gdshader");
        ShaderMaterial[] ropes = Array.ConvertAll(_ropes, _ => Material("res://shaders/stream.gdshader"));
        _materials = [ground, sides, _surface, falls, drops, droplets, .. ropes];
        foreach (ShaderMaterial material in _materials)
        {
            heavens.Dress(material);
            Maps(material);
        }
        _handles = Array.ConvertAll(_materials, m => m.GetRid());
        AddChild(_sides = new MeshInstance3D { Mesh = SideMesh(), MaterialOverride = sides, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int t = 0; t < Tiles * Tiles; t++)
        {
            // The land's shadow on itself comes from Shade, at a tenth of the price.
            AddChild(_ground[t] = new MeshInstance3D { MaterialOverride = ground, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_fluid[t] = new MeshInstance3D { MaterialOverride = _surface, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        AddChild(_falls = new RimFalls(land, falls, drops));
        AddChild(_spray = new SprayView(land, droplets));
        for (int i = 0; i < _ropes.Length; i++) AddChild(_ropes[i] = new Stream(land, ropes[i]));
        SetMeshSquares(2 * (_grid.Width - 1));
        Bind();
        Rehearse();
        WarmUp(_grid.Settings);
        _helper = new Helper("land", Work);
    }

    public override void _ExitTree() => _helper.Dispose();

    /// <summary>
    /// Code is slow the first time, for it is compiled then, and again better once it has run thirty times. This gets both over with,
    /// on a small land that nobody sees. Otherwise the first step would hold up the second or third picture for 40 ms.
    /// </summary>
    private static void WarmUp(FlowSettings settings)
    {
        var land = new Land(new FlowGrid(32, 32, settings));
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) land.Grid.Ground[land.Grid.At(x, y)] = x < 16 ? 6f : 0.2f * y;
        var drift = new Drift(land.Grid);
        var spray = new Spray(land);
        var overflow = new Overflow(land.Grid);
        var around = new Surroundings(land.Grid);
        for (int n = 0; n < 40; n++)
        {
            land.Pour(-0.05f * land.Wide, 0f, 0.2f * land.Wide, land.PerStep(20));
            land.Step();
            drift.Step();
            drift.Churned(16, 16, 2, 0.5f);
            spray.Step();
            overflow.Record();
            around.Follow(0.25f);
        }
    }

    /// <summary>
    /// Has every material drawn in the first pictures, until the first step is taken over, though none of them shows anything yet. The
    /// graphics driver prepares a material when it is first drawn, and on a machine that has never seen it this can take a tenth of a second.
    /// </summary>
    private void Rehearse()
    {
        foreach (MeshInstance3D tile in _fluid) tile.Visible = true;
        _falls.Rehearse();
        foreach (Stream rope in _ropes) rope.Visible = true;
    }

    /// <summary>
    /// Draws a pour during the coming step. It adds no fluid: that is <see cref="Land.Pour"/>, at the place where this one lands.
    /// Call it in <see cref="BeforeStep"/>.
    /// </summary>
    /// <param name="from">Where it leaves whoever pours.</param>
    /// <param name="speed">How fast it leaves, in m/s.</param>
    /// <param name="flow">How much, in m³ a second.</param>
    /// <param name="lands">Where it lands, along x and z.</param>
    public void Pour(Vector3 from, Vector3 speed, float flow, Vector2 lands)
    {
        _ropes[^1].Pour(from, speed, flow);
        float arrives = MathF.Sqrt(speed.LengthSquared() + 2f * Flights.Pull * MathF.Max(from.Y - LandPicture.Smooth(_grid, _grid.Ground, _land.CellX(lands.X), _land.CellY(lands.Y)), 0f));
        _landing = new Vector4(lands.X, lands.Y, MathF.Sqrt(flow / (MathF.PI * MathF.Max(arrives, 1f))), _landing.W);
        _pouring = true;
    }

    void IShows.Rope(int which, System.Numerics.Vector3 from, System.Numerics.Vector3 speed, float flow, float seconds) => _ropes[which].Pour(from.Out(), speed.Out(), flow, seconds);

    void IShows.Splash(System.Numerics.Vector2 at, float radius, float hard, int many) => _spray.Splash(at.Out(), radius, hard, many);

    /// <summary>Where the hands are that draw, in every frame.</summary>
    public void Hands(Vector3 left, Vector3 right)
    {
        _ropes[1].Towards(left);
        _ropes[2].Towards(right);
    }

    /// <summary>Something thrown has come down on the land: the fluid there is stirred. If several things do at once, the one with the most.</summary>
    private void Landed()
    {
        long most = 0;
        foreach (Landing l in _land.Flights.News)
        {
            if (l.Into >= 0 || l.Units <= most) continue;
            most = l.Units;
            float flow = (float)(_grid.CubicMetresOf(l.Units) / _grid.Settings.StepSeconds) * Exchange.Shown;
            _landing = new Vector4(l.At.X, l.At.Z, MathF.Sqrt(flow / (MathF.PI * MathF.Max(l.Speed.Length(), 1f))), _landing.W);
            _pouring = true;
        }
        most = 0;
        foreach (var (_, from, speed, units) in _land.Flights.Over)
        {
            if (units <= most) continue;
            most = units;
            _ropes[Exchange.Ropes].Pour(from.Out(), speed.Out(), (float)(_grid.CubicMetresOf(units) / _grid.Settings.StepSeconds) * Exchange.Shown);
        }
        foreach (Knock k in _land.Sinkers.News)
        {
            _knocksNext.Add(k);
            if (k.Wet && !k.Together) _spray.Splash(new Vector2(k.At.X, k.At.Z), k.Radius * 1.05f, 2f + 0.28f * k.Hard, 20 + (int)(9f * k.Hard * k.Radius));
        }
    }

    /// <summary>Lets the fluid know somebody by this picture. See likeness.gdshaderinc.</summary>
    public void Know(Texture2D likeness) => _surface.SetShaderParameter("likeness", likeness);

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
    private int _squares;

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
        if (squares == _squares) return;
        _squares = squares;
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
        var material = new ShaderMaterial { Shader = Shaders.Load(path) };
        Measures(material);
        return material;
    }

    private void Measures(ShaderMaterial material)
    {
        material.SetShaderParameter("cells", (float)_grid.Width);
        material.SetShaderParameter("extent", _land.Wide);
    }

    private void Maps(ShaderMaterial material)
    {
        material.SetShaderParameter("layers", _layers);
        material.SetShaderParameter("slow", _slow);
        material.SetShaderParameter("near_by", _near);
    }

    /// <summary>
    /// Lets a material of somebody else look up the land and the fluid as they are drawn: whatever state.gdshaderinc and shade.gdshaderinc need, now
    /// and after every step from here on.
    /// </summary>
    public void Dress(ShaderMaterial material)
    {
        Measures(material);
        Maps(material);
        _materials = [.. _materials, material];
        _handles = [.. _handles, material.GetRid()];
        material.SetShaderParameter("squares", (float)_squares);
        Bind();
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
        arrays[(int)Mesh.ArrayType.Normal] = Three(stone.Facing);
        arrays[(int)Mesh.ArrayType.TexUV] = Two(stone.Rim);
        arrays[(int)Mesh.ArrayType.TexUV2] = Two(stone.Follows);
        arrays[(int)Mesh.ArrayType.Index] = stone.Triangles;
        var mesh = new ArrayMesh { CustomAabb = new Aabb(-0.6f * _land.Wide, -80, -0.6f * _land.Deep, 1.2f * _land.Wide, 160, 1.2f * _land.Deep) };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // Names made once: every text handed to the engine is a new object for it.
    private static readonly StringName BlendName = "blend", SharesName = "shares", TurnsName = "turns", LandingName = "landing", HeightsName = "heights";

    public override void _Process(double delta)
    {
        double step = _grid.Settings.StepSeconds;
        Laps.Clear();
        Aside.Clear();
        _knocks.Clear();
        _clock += delta;
        // Never wait for a step that takes longer than usual: for a moment the land stands still, and everything else goes on.
        if (_helper.Busy && _clock >= Behind && (Exact || _helper.Ready)) TakeOver();
        if (_clock >= step && !_helper.Busy)
        {
            // Never try to catch up more than a few steps: a slow frame must not make the next one slower.
            const int most = 4;
            _toDo = Math.Min((int)(_clock / step), most);
            _clock = _toDo == most ? 0 : _clock - _toDo * step;
            // Captures skip drawing most frames. Preparing pictures nobody will see would be most of their cost.
            _draws = RenderingServer.RenderLoopEnabled;
            BeforeWork?.Invoke(_land);
            _helper.Start();
        }
        // While a step is under way, the pictures are those of the two before it.
        double blend = Math.Clamp((_clock - Behind) / step + (_helper.Busy ? 1 : 0), 0, 1), moment = _steps - 1 + blend, now = moment * step;
        Seen.Blend = (float)blend;
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter(BlendName, (float)blend);
        _falls.Move(now);
        _spray.Move(now);
        foreach (Stream rope in _ropes) rope.Move(now);
        var (a, b, c, d) = Drift.Shares(moment);
        _surface.SetShaderParameter(SharesName, new Vector4(a, b, c, d));
        _surface.SetShaderParameter(TurnsName, new Vector4(Drift.Turn(0, moment), Drift.Turn(1, moment) + 0.37f, Drift.Turn(2, moment) + 0.71f, Drift.Turn(3, moment) + 0.13f));
    }

    /// <summary>After this the land may be touched from the main thread until the next frame, for instance to save it.</summary>
    public void Settle()
    {
        if (_helper.Busy) TakeOver();
    }

    /// <summary>What the thread of the land does. Between here and <see cref="TakeOver"/> the main thread keeps its hands off all of it.</summary>
    private void Work()
    {
        _work.Clear();
        for (int n = 0; n < _toDo; n++)
        {
            _work.Begin();
            BeforeStep?.Invoke(_land);
            _land.Step();
            Landed();
            _work.Lap(0);
            _drift.Step();
            _falls.Step();
            _spray.Step();
            foreach (Stream rope in _ropes) rope.Step();
            // The ring of ripples comes and goes in a third of a second.
            _landing.W = Mathf.MoveToward(_landing.W, _pouring ? 1f : 0f, 3f * _grid.Settings.StepSeconds);
            if (_pouring) _drift.Churned(_land.CellX(_landing.X), _land.CellY(_landing.Y), _landing.Z / _grid.Settings.CellSize, 0.62f);
            _pouring = false;
            if (_grid.Steps % SlowEvery == 0) _surroundings.Follow(0.25f);
            _work.Lap(1);
        }
        // Whoever stands on the land asks what is in here, whether anything is drawn or not.
        Seen.Take(_land, _picture);
        if (_draws)
        {
            Encode();
            _slowNew = _grid.Steps / SlowEvery != _slowSent;
            if (_slowNew) EncodeSlow();
        }
        _work.Lap(2);
    }

    /// <summary>Takes back what the thread has done, waiting for it if need be, and hands the pictures to the graphics chip.</summary>
    private void TakeOver()
    {
        Laps.Begin();
        _helper.Finish();
        Laps.Lap(0);
        _work.Taken.CopyTo(Aside.Taken, 0);
        _steps = _grid.Steps;
        Seen.Turn();
        (_knocks, _knocksNext) = (_knocksNext, _knocks);
        if (!_draws) return;
        _now ^= 1;
        foreach (Moving moving in _moving) moving.Send(_now);
        _wet.CopyTo(_wasWet, 0);
        _wetNext.CopyTo(_wet, 0);
        Bind();
        _surface.SetShaderParameter(LandingName, _landing);
        _falls.Send();
        _spray.Send();
        foreach (Stream rope in _ropes) rope.Send();
        if (_slowNew)
        {
            _slowSent = _grid.Steps / SlowEvery;
            _slow.Update(_slowImage);
            _near.Update(_nearImage);
        }
        Laps.Lap(1);
    }

    private void Bind()
    {
        foreach (Rid material in _handles)
        {
            _state.Bind(material, _now);
            _shadow.Bind(material, _now);
        }
        Rid surface = _surface.GetRid();
        _quick.Bind(surface, _now);
        _sluggish.Bind(surface, _now);
        _churn.Bind(surface, _now);
        RenderingServer.MaterialSetParam(surface, HeightsName, _state.Handle(_now));
        // What is drawn lies between the last two states, so a tile shows fluid if either did.
        for (int t = 0; t < Tiles * Tiles; t++) _fluid[t].Visible = _shown.Fluid && (_wet[t] || _wasWet[t]);
    }

    /// <summary>All that only the graphics chip wants to know.</summary>
    private void Encode()
    {
        _shade.Update();
        _shade.Write(_shadow.As<float>());
        _drift.Write(_quick.As<ulong>(), 0);
        _drift.Write(_sluggish.As<ulong>(), 1);
        _drift.WriteChurn(_churn.As<ulong>());
        _picture.FindWetTiles(_wetNext, Tiles);
        foreach (Moving moving in _moving) moving.Put(moving == _state ? Seen.Next : null);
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
