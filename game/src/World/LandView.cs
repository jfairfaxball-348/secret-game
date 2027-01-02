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

    private Land _land;
    private FlowGrid _grid;
    private LandPicture _picture;
    private Drift _drift;
    private Surroundings _surroundings;
    private Shade _shade;
    private readonly Moving _state, _shadow, _quick, _sluggish, _churn;
    private readonly Moving[] _moving;
    private readonly byte[] _slowBytes;
    private readonly byte[] _nearBytes;
    private readonly Image _slowImage, _nearImage;
    private readonly ImageTexture _slow, _near, _layers, _stone;
    private ShaderMaterial[] _materials;
    private readonly ShaderMaterial _surface;
    private Rid[] _handles;
    private readonly RimFalls _falls;
    private readonly SprayView _spray;
    private readonly Cataracts _cataracts;
    /// <summary>What lies about where weight leans towards weight, and shows it.</summary>
    public Filings Filings { get; }

    /// <summary>Whatever somebody pours, what they draw into each hand, then what runs over a full sinker, and last what a script pours.</summary>
    private readonly Stream[] _ropes = new Stream[Exchange.Ropes + 2];
    private List<Knock> _knocks = [], _knocksNext = [];
    /// <summary>Where a pour lands, how wide it is there, and how much of a stir it makes, 0 to 1.</summary>
    private Vector4 _landing;
    private bool _pouring;
    /// <summary>The land is drawn in this many tiles a side, so that whatever is out of sight, out of a shadow's reach or dry costs nothing.</summary>
    internal const int Tiles = 8;
    private readonly MeshInstance3D[] _ground = new MeshInstance3D[Tiles * Tiles], _fluid = new MeshInstance3D[Tiles * Tiles];
    private readonly MeshInstance3D _sides;
    /// <summary>Which tiles have any land in them.</summary>
    private bool[] _solid;
    private readonly bool[] _wet = new bool[Tiles * Tiles], _wasWet = new bool[Tiles * Tiles], _wetNext = new bool[Tiles * Tiles];
    private readonly Helper _helper;
    private int _toDo, _now;
    private bool _draws, _slowNew;
    private long _steps, _unwatched, _slowSent = -1;
    /// <summary>How many steps of a <see cref="Lapse"/> come before the next picture, or 0 if there is none. Never more than that, however far behind it is.</summary>
    private int _hastes;
    private const int Hasty = 48;
    private double _clock;
    /// <summary>The land that comes next, what is to be done as soon as nobody works on the last one any more, and how far it has got with that.</summary>
    private Staged? _coming;
    private Action? _then;
    private int _part;

    /// <summary>What the last frame spent on the land, before any drawing.</summary>
    public Laps Laps { get; } = new("waiting for the land", "handing pictures over", "going over to another land");
    /// <summary>What the thread of the land spent on the step that the last frame took over from it, if it did.</summary>
    public Laps Aside { get; } = new("aside, the land's own step", "aside, what follows it for the eye", "aside, writing pictures");
    private readonly Laps _work = new("", "", "");

    /// <summary>The land as it is on the screen. May be asked at any time.</summary>
    public SeenLand Seen { get; private set; }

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
    /// While there is one, a longer time goes by here in a shorter one: the land takes as many steps from one picture to the next as it says, and with its own people. Nobody else may change anything until it
    /// is over. Then it is gone from here, and everything goes on as always.
    /// </summary>
    public Core.Lands.Lapse? Lapse { get; set; }
    /// <summary>The print of the land when the last of it was over.</summary>
    public ulong Lapsed { get; private set; }

    /// <summary>Called on the main thread meanwhile for every new picture, as long as no step is under way.</summary>
    public Action<Core.Lands.Lapse>? Lapses { get; set; }

    /// <summary>
    /// For captures and tests, where frame N has to be the same picture every time: wait for a step that is not ready when its
    /// time has come. In play the last picture stays for another frame instead, which nobody sees.
    /// </summary>
    public bool Exact { get; set; }

    /// <summary>The land that is shown, or the last one while it goes over to another. It may only be touched when <see cref="BeforeWork"/> says so.</summary>
    public Land Land => _land;

    // Appended only in BeforeWork. Both the posture and the site are fixed.
    public System.Collections.Generic.IReadOnlyList<Remnant> Remains => _land.Remains;
    public long SeenSteps => _steps;

    // A completed but as yet unseen step is safe to copy. Do not take it over early:
    // that would change the very ground someone's next foot is going to meet.
    public bool CanCopy => !_helper.Busy || _helper.Ready;

    public Core.Saving.FootingTime SaveTime(System.IO.MemoryStream buffer)
    {
        bool pending = _helper.Busy;
        if (!CanCopy) _helper.Finish(); // only on exit, when the scene is already paused
        return Core.Saving.FootingTime.Take(Seen, _clock, pending, _steps, buffer);
    }

    public void RestoreTime(Core.Saving.FootingTime saved)
    {
        saved.Restore(Seen);
        (_clock, _steps) = (saved.Clock, saved.Step);
        _state.Put(Seen.Previous);
        _state.Send(_now ^ 1);
        _state.Put(Seen.Now);
        _state.Send(_now);
        if (saved.Pending) Again(); // rebuild the waiting picture, without a second Act or Step
    }

    public LandView(Staged staged, Heavens heavens)
    {
        Land land = _land = staged.Land;
        _grid = land.Grid;
        (_picture, Seen, _drift, _surroundings, _shade, _solid) = (staged.Picture, staged.Seen, staged.Drift, staged.Surroundings, staged.Shade, staged.Solid);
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
        Encode();
        _wetNext.CopyTo(_wet, 0);
        _steps = _grid.Steps;
        EncodeSlow();
        foreach (Moving moving in _moving) moving.Begin();
        _slow = ImageTexture.CreateFromImage(_slowImage);
        _near = ImageTexture.CreateFromImage(_nearImage);
        _layers = Handing.Picture(staged.Layers);
        _stone = Handing.Picture(staged.Stone);

        ShaderMaterial ground = Material("res://shaders/land.gdshader"), sides = Material("res://shaders/land_side.gdshader");
        _surface = Material("res://shaders/fluid.gdshader");
        ShaderMaterial falls = Material("res://shaders/falls.gdshader"), drops = Material("res://shaders/rim_drop.gdshader"), droplets = Material("res://shaders/droplet.gdshader");
        ShaderMaterial[] ropes = Array.ConvertAll(_ropes, _ => Material("res://shaders/stream.gdshader"));
        ShaderMaterial columns = Material("res://shaders/cataract.gdshader");
        _materials = [ground, sides, _surface, falls, drops, droplets, columns, .. ropes];
        foreach (ShaderMaterial material in _materials)
        {
            heavens.Dress(material);
            Maps(material);
        }
        _handles = Array.ConvertAll(_materials, m => m.GetRid());
        sides.SetShaderParameter("stone", _stone);
        Columns = staged.Stone.GetWidth();
        AddChild(_sides = new MeshInstance3D { Mesh = SideMesh(Columns), MaterialOverride = sides, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int t = 0; t < Tiles * Tiles; t++)
        {
            // The land's shadow on itself comes from Shade, at a tenth of the price.
            AddChild(_ground[t] = new MeshInstance3D { MaterialOverride = ground, Visible = _solid[t], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_fluid[t] = new MeshInstance3D { MaterialOverride = _surface, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        AddChild(_falls = new RimFalls(staged, falls, drops));
        AddChild(_spray = new SprayView(staged, droplets));
        AddChild(_cataracts = new Cataracts(staged, columns));
        for (int i = 0; i < _ropes.Length; i++) AddChild(_ropes[i] = new Stream(land, ropes[i]));
        AddChild(Filings = new Filings(this, heavens));
        SetMeshSquares(2 * (_grid.Width - 1));
        Bind();
        Rehearse();
        Ahead.Practice.Wait();
        _helper = new Helper("land", Work);
    }

    public override void _ExitTree() => _helper.Dispose();

    /// <summary>
    /// Has every material drawn in the first pictures, until the first step is taken over, though none of them shows anything yet. The
    /// graphics driver prepares a material when it is first drawn, and on a machine that has never seen it this can take a tenth of a second.
    /// </summary>
    private void Rehearse()
    {
        foreach (MeshInstance3D tile in _fluid) tile.Visible = true;
        _falls.Rehearse();
        _cataracts.Rehearse();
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

    void IShows.Rope(int which, System.Numerics.Vector3 from, System.Numerics.Vector3 speed, float flow, float seconds, System.Numerics.Vector2 bent) =>
        _ropes[which].Pour(from.Out(), speed.Out(), flow, seconds, new Vector2(bent.X, bent.Y));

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
            if (l.Into >= 0 || l.Units <= most || ComesAnyway(l)) continue;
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

    /// <summary>Whether that is part of what comes down there all the time. The one ring there can be belongs to somebody's hands.</summary>
    private bool ComesAnyway(in Landing l)
    {
        foreach (Fall f in _land.Falls)
        {
            float x = l.At.X - f.X, z = l.At.Z - f.Y, near = f.Radius + 0.3f;
            if (x * x + z * z < near * near && l.Speed.Y < -0.9f * Fall.Fast && l.Speed.X * l.Speed.X + l.Speed.Z * l.Speed.Z < 0.04f) return true;
        }
        return false;
    }

    /// <summary>The shape in which every land broke off. Where its corners are is in a picture with so many columns.</summary>
    public Mesh Sides => _sides.Mesh;
    public int Columns { get; }

    /// <summary>Whether it is seen from so far that somebody else draws what falls from it and on it.</summary>
    public bool Distant
    {
        set => _falls.Visible = _spray.Visible = _cataracts.Visible = Filings.Visible = !value;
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
            for (int t = 0; t < Tiles * Tiles; t++) _ground[t].Visible = value.Ground && _solid[t];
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
        // It reaches from the middles of the outermost cells to those on the other side.
        float span = _land.Wide * (_grid.Width - 1) / _grid.Width;
        for (int t = 0; t < Tiles * Tiles; t++)
        {
            int left = t % Tiles * squares / Tiles, right = (t % Tiles + 1) * squares / Tiles, top = t / Tiles * squares / Tiles, bottom = (t / Tiles + 1) * squares / Tiles;
            var from = new Vector2(left / (float)squares - 0.5f, top / (float)squares - 0.5f) * span;
            var to = new Vector2(right / (float)squares - 0.5f, bottom / (float)squares - 0.5f) * span;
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

    private ArrayMesh SideMesh(int columns)
    {
        var (corners, triangles) = BrokenStone.Sheet(columns);
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = MemoryMarshal.Cast<System.Numerics.Vector3, Vector3>(corners).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = triangles;
        return new ArrayMesh { CustomAabb = new Aabb(-0.6f * _land.Wide, -80, -0.6f * _land.Deep, 1.2f * _land.Wide, 160, 1.2f * _land.Deep) }.Take(arrays);
    }

    // Names made once: every text handed to the engine is a new object for it.
    private static readonly StringName BlendName = "blend", SharesName = "shares", TurnsName = "turns", LandingName = "landing", HeightsName = "heights";

    /// <summary>Whether it is on its way from one land to another. Until it is there neither of them is fit to be seen, and nobody may be on it.</summary>
    public bool Enters => _coming != null;

    /// <summary>While travelling the old land ends with its last outstanding step. The new one waits for the traveller.</summary>
    public bool Sleeps { get; set; }
    public bool Asleep => Sleeps && !_helper.Busy && !Enters;
    /// <summary>Even the last pending picture stays in place while looking within.</summary>
    public bool Held { get; set; }

    /// <summary>
    /// Shows another land from now on. Everything in it that takes long has been made elsewhere, and what is left is done a little in each of the next frames, so that none of them takes longer than usual.
    /// Nothing is built or taken apart: all lands are drawn by the same shapes and materials, and only the pictures change.
    /// </summary>
    /// <param name="then">Called once, as soon as nobody works on the last land any more. Everybody else who knows it has to change over to this one in there. <see cref="Seen"/> is this one by then.</param>
    public void Enter(Staged staged, Action then)
    {
        FlowGrid grid = staged.Land.Grid;
        if (grid.Width != _grid.Width || grid.Height != _grid.Height || grid.Settings.CellSize != _grid.Settings.CellSize) throw new ArgumentException("A land that is to be shown after another has to be of the same size.");
        if (_coming != null) throw new InvalidOperationException("It is still on its way to another land.");
        (_coming, _then, _part) = (staged, then, 0);
    }

    /// <summary>One part of that, in each frame. No step of the land begins until it is over, and nobody waits for the last one of the old land.</summary>
    private void Change(Staged staged)
    {
        if (_helper.Busy && !Exact && !_helper.Ready) return;
        switch (_part++)
        {
            case 0:
                _helper.Finish();
                _land = staged.Land;
                _grid = _land.Grid;
                (_picture, _drift, _surroundings, _shade, _solid) = (staged.Picture, staged.Drift, staged.Surroundings, staged.Shade, staged.Solid);
                Seen.Become(staged.Seen);
                _spray.Take(staged);
                _cataracts.Take(staged);
                foreach (Stream rope in _ropes) rope.Take(_land);
                for (int t = 0; t < Tiles * Tiles; t++) _ground[t].Visible = _shown.Ground && _solid[t];
                (_landing, _pouring, _slowSent) = (default, false, -1);
                _knocks.Clear();
                _knocksNext.Clear();
                _then?.Invoke();
                Again();
                break;
            case 1:
                _falls.Take(staged);
                TakeOver();
                // The other one of the two pictures that show.
                Again();
                break;
            case 2:
                TakeOver();
                _layers.Update(staged.Layers);
                break;
            case 3:
                _stone.Update(staged.Stone);
                break;
            default:
                if (!_falls.Send(Most)) break;
                (_coming, _then, _clock) = (null, null, 0);
                break;
        }
        GC.KeepAlive(staged);
    }

    /// <summary>Rows of what falls that are sent in one frame.</summary>
    private const int Most = 40;

    /// <summary>Has the thread of the land write its pictures without taking a step.</summary>
    private void Again()
    {
        (_toDo, _draws) = (0, true);
        _helper.Start();
    }

    public override void _Process(double delta)
    {
        double step = _grid.Settings.StepSeconds;
        Laps.Clear();
        Aside.Clear();
        _knocks.Clear();
        if (Held) return;
        if (_coming is { } staged)
        {
            Laps.Begin();
            Change(staged);
            Laps.Lap(2);
            return;
        }
        if (Sleeps)
        {
            if (_helper.Busy && (Exact || _helper.Ready)) TakeOver();
            return;
        }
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
            if (Lapse is { Over: true }) (Lapsed, Lapse) = (_land.Fingerprint(), null);
            if (Lapse is { } lapse)
            {
                (_toDo, _hastes) = (1, Math.Clamp(lapse.Due - lapse.Done, 1, Hasty));
                Lapses?.Invoke(lapse);
            }
            else
            {
                _hastes = 0;
                BeforeWork?.Invoke(_land);
            }
            _helper.Start();
        }
        // While a step is under way, the pictures are those of the two before it.
        double blend = Math.Clamp((_clock - Behind) / step + (_helper.Busy ? 1 : 0), 0, 1), moment = _steps - _unwatched - 1 + blend, now = moment * step;
        Seen.Blend = (float)blend;
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter(BlendName, (float)blend);
        _falls.Move(now);
        _spray.Move(now);
        _cataracts.Move(now);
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
            if (_hastes > 0)
            {
                for (int k = 0; k < _hastes; k++) Lapse!.Step();
                _grid.Unwatched += _hastes - 1;
            }
            else
            {
                BeforeStep?.Invoke(_land);
                _land.Step();
            }
            Landed();
            _work.Lap(0);
            _drift.Step();
            _falls.Step();
            _cataracts.Step();
            _spray.Step();
            foreach (Stream rope in _ropes) rope.Step();
            // The ring of ripples comes and goes in a third of a second.
            _landing.W = Mathf.MoveToward(_landing.W, _pouring ? 1f : 0f, 3f * _grid.Settings.StepSeconds);
            if (_pouring) _drift.Churned(_land.CellX(_landing.X), _land.CellY(_landing.Y), _landing.Z / _grid.Settings.CellSize, 0.62f);
            _pouring = false;
            if (_grid.Watched % SlowEvery == 0) _surroundings.Follow(0.25f);
            _work.Lap(1);
        }
        // Whoever stands on the land asks what is in here, whether anything is drawn or not.
        Seen.Take(_land, _picture);
        if (_draws)
        {
            Encode();
            _slowNew = _grid.Watched / SlowEvery != _slowSent;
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
        (_steps, _unwatched) = (_grid.Steps, _grid.Unwatched);
        Seen.Turn();
        (_knocks, _knocksNext) = (_knocksNext, _knocks);
        if (!_draws) return;
        _now ^= 1;
        foreach (Moving moving in _moving) moving.Send(_now);
        _wet.CopyTo(_wasWet, 0);
        _wetNext.CopyTo(_wet, 0);
        Bind();
        _surface.SetShaderParameter(LandingName, _landing);
        if (_coming == null) _falls.Send();
        _spray.Send();
        _cataracts.Send();
        foreach (Stream rope in _ropes) rope.Send();
        if (_slowNew)
        {
            _slowSent = _grid.Watched / SlowEvery;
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
        float[]? inside = _grid.Brink?.Inside;
        int p = 0;
        for (int y = 0, cell = 0; y < _grid.Height; y++)
        {
            int row = _grid.At(0, y);
            for (int i = row; i < row + _grid.Width; i++, cell++)
            {
                pixels[p++] = _grid.Loose[i];
                pixels[p++] = _grid.Layers.Bend[i];
                pixels[p++] = _drift.Damp[i];
                // A land that fills its grid ends with its mesh, and so nowhere before.
                pixels[p++] = inside != null ? inside[cell] : 9f;
            }
        }
        _slowImage.SetData(_grid.Width, _grid.Height, false, Image.Format.Rgbaf, _slowBytes);
        _surroundings.Write(MemoryMarshal.Cast<byte, float>(_nearBytes.AsSpan()));
        _nearImage.SetData(_surroundings.Width, _surroundings.Height, false, Image.Format.Rgbaf, _nearBytes);
    }
}
