using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Util;
using SecretGame.Game.World;
using Num2 = System.Numerics.Vector2;
using Num3 = System.Numerics.Vector3;

namespace SecretGame.Game.Play;

/// <summary>
/// Whoever is played, and the eye that follows. Both move in steps of a 120th of a second, whatever the picture rate, and are drawn
/// between the last two. It must come after the land in the tree, so that its feet are on the ground that this frame shows.
/// </summary>
public sealed partial class Player : Node3D
{
    private readonly record struct Shown(Num3 At, Num3 Eye, Num3 Target, float Fov, Num3 Drop, Num2 Slosh, Num3 From, Num3 Bob, float Size);

    private readonly LandView _view;
    private readonly Controls _controls;
    private readonly Fray _fray;
    private readonly FoeView _foes;
    private readonly SiltView _silts;
    private readonly Somebody _who;
    private readonly Camera3D _camera;
    private readonly Figurine _figure, _husk;
    private readonly Tether _tether;
    private readonly Cord _cord = new();
    private readonly Plumb _plumb = new();
    private readonly Traces _traces;
    private readonly Wakes _wakes;
    private readonly Likeness _likeness = new(Build.Default);
    private readonly Veil _veil;
    private readonly Hints _hints;
    private readonly InnerView _inside;
    private readonly Pose _drawn = new(), _left = new();
    /// <summary>How much the bob is held by the hand and not by the hip, 0 to 1, and where it was when it was last swung, as seen from the feet.</summary>
    private float _held;
    private Num3 _swung;
    /// <summary>For how long what a slip left behind has stood there, and where.</summary>
    private float _shed = 9f;
    private Num3 _shedAt;
    private Pose _poseBefore = new(), _poseNow = new();
    private Num3[] _cordBefore = new Num3[Cord.Points], _cordNow = new Num3[Cord.Points];
    private readonly Func<Num2, Num2> _meant;
    private double _clock;
    private Shown _before, _now;
    /// <summary>The last places where it stood well, the older one first, and for how long it has been standing well.</summary>
    private Num3 _safe, _safer;
    private float _stood;
    /// <summary>Whether they have stood well for a moment since the program began.</summary>
    public bool Stands { get; private set; }
    /// <summary>How thick the haze before the eye is.</summary>
    private float _haze;

    /// <summary>Whether there is another land to fall to. Without one, whoever goes over an edge comes back to the same.</summary>
    public bool Travels { get; }
    /// <summary>They have left the land. While away only the air has the hands and the eye.</summary>
    public bool Away { get; private set; }
    public Descent? Air { get; }
    public StrandView Depths { get; }
    private bool _touch;
    public int Landings { get; private set; }

    public Body Body => _who.Body;
    /// <summary>Everybody who is there.</summary>
    public Fray Fray => _fray;
    public Onlooker Eye { get; }
    /// <summary>Where the picture is taken from, if not from the eye: from place, target and width of view as seen by whoever films it.</summary>
    public Func<Vector3, (Vector3 Eye, Vector3 Target, float Fov)>? Filmed { get; set; }
    /// <summary>What whoever comes back after a while sees first.</summary>
    public Greeting? Greeting { get; private set; }
    /// <summary>From where one hears. What they are shown they hear from close by as well.</summary>
    public Num3 Ears => Greeting is { } g ? Num3.Lerp(g.Sight.At, Body.At, g.Back) : Body.At;
    private readonly List<Num2> _pools = [];
    /// <summary>When they had seen that, and it was their turn again, in seconds since they have started the program.</summary>
    public double Returned { get; private set; }
    /// <summary>Who decides what to do, if not the hands on the keys: a bot, asked before every step.</summary>
    public Func<Fray, Wish>? Led { get; set; }

    /// <param name="fray">With everybody in it who will ever be there.</param>
    public Player(LandView view, Heavens heavens, Controls controls, Fray fray, Camera3D camera, Hints hints, bool travels)
    {
        (_view, _controls, _camera, _fray, _who) = (view, controls, camera, fray, fray.Who);
        AddChild(_hints = hints);
        AddChild(_inside = new InnerView(controls, fray.Who.Slope, hints.Shows));
        Eye = new Onlooker(Heavens.Towards.In());
        _meant = Eye.Meant;
        AddChild(_figure = new Figurine(Build.Default, heavens, view) { Inked = 1f });
        AddChild(_tether = new Tether(heavens, view));
        AddChild(_husk = new Figurine(_figure, heavens, view));
        PrepareFittings(heavens);
        for (int i = 0; i < _stone.Length; i++)
            view.AddChild(_stone[i] = new Figurine(_figure, heavens, view) { Visible = false });
        AddChild(_foes = new FoeView(fray, view, heavens));
        view.AddChild(_silts = new SiltView(view, heavens));
        AddChild(_wakes = new Wakes(1 + Fray.Most, heavens));
        view.Know(_likeness.Picture);
        AddChild(_traces = new Traces(view, heavens, controls, fray, _foes, Eye, _likeness));
        AddChild(_veil = new Veil(heavens));
        AddChild(Depths = new StrandView(view, heavens, fray, controls, camera, hints.Shows));
        Travels = travels;
        if (travels)
        {
            Clouds(heavens);
            AddChild(Air = new Descent(heavens, view, controls, camera, _figure, _tether, _veil));
        }
    }

    /// <summary>Puts it somewhere above the land, looking that way.</summary>
    public void Begin(float x, float z, float above, float yaw)
    {
        _safe = _safer = new Num3(x, _view.Seen.GroundAt(x, z) + _view.Seen.DepthAt(x, z), z);
        (_stood, _haze) = (0f, 0f);
        Appear(_safe + new Num3(0f, above, 0f), default, yaw, yaw);
    }

    /// <summary>There is no land yet. They are somewhere in the haze until <see cref="Arrive"/>.</summary>
    public void Wait() => (Away, _haze) = (true, 1f);

    /// <summary>Everybody here belongs to another land now. Call it while they are <see cref="Away"/>, once the others are on that one.</summary>
    public void Enter()
    {
        Array.Clear(_shownSites);
        foreach (Figurine figure in _stone) figure.Visible = false;
        _foes.Take();
        _silts.Show(_fray.Silts, 1, _camera.Position);
        _traces.Forget();
        _wakes.Forget();
        _shed = 9f;
    }

    /// <summary>They come out of the haze, high above the place where they are to land, and see all of the land below them.</summary>
    public void Arrive(Num2 at, float facing)
    {
        SeenLand land = _view.Seen;
        bool flew = Air?.Flight != null;
        (Away, _stood, _haze) = (false, 0f, flew ? 0f : 1f);
        _safe = _safer = new Num3(at.X, land.GroundAt(at.X, at.Y) + land.DepthAt(at.X, at.Y), at.Y);
        Num3 above = _safe + new Num3(0f, Voyage.High, 0f);
        float speed = Body.Tuning.Fastest.At(_who.Exchange.Weight);
        if (Air?.Flight is { } flight)
        {
            _touch = true;
            speed = flight.Speed;
            flight.Arrive(_who.Exchange, _view.Land, above, new(MathF.Sin(facing), MathF.Cos(facing)));
            _view.Sleeps = false;
            _view.Visible = _hints.Visible = _foes.Visible = _wakes.Visible = _traces.Visible = true;
        }
        Air?.End();
        Appear(above, new Num3(0f, -speed, 0f), facing, facing, flew);
    }

    /// <summary>They have been away, and everything went on without them. They stand there as if they had only closed their eyes for a moment.</summary>
    public void Return(Homecoming home)
    {
        _safe = _safer = Body.At;
        (_stood, _shed, _touch, Greeting) = (0f, 9f, false, home.Greeting);
        Appear(Body.At, default, Body.Facing, Eye.Yaw, stands: true);
        _haze = 1f;
        _view.Lapse = home.Lapse;
        // The little ones are only to be asked between two steps. So they are not as smooth as everything else, but they are in a hurry.
        _view.Lapses = lapse =>
        {
            _silts.Show(lapse.Silts, 1f, _camera.Position);
            Gather(lapse.Silts);
        };
    }

    private void Gather(Silts silts)
    {
        _pools.Clear();
        foreach (House b in silts.Banks) if (b.Sings && !b.Hushed) _pools.Add(b.Pool);
    }

    /// <summary>Where those are who are one and can be heard, in whatever time is being looked at.</summary>
    public List<Num2> Pools()
    {
        if (_view.Lapse == null) Gather(_fray.Silts);
        return _pools;
    }

    /// <summary>Whether what they see now is over already, and goes by in a hurry.</summary>
    public bool Recalls => _view.Lapse != null;

    /// <summary>The time that they were away for goes by on the land, and they stand there as they did when they left. Nobody may change anything as long as it does, themselves included.</summary>
    private void Watch(Core.Lands.Lapse lapse, double delta)
    {
        _clock += Math.Min(delta, 0.1);
        Wish wish = Led == null ? _controls.Hands.Wish(_meant) : default;
        Num2 nudge = _controls.Hands.Eye;
        for (; _clock >= Body.StepSeconds; _clock -= Body.StepSeconds, wish = wish.Again)
        {
            Greeting?.Step(wish, nudge);
            _haze = MathF.Max(0f, _haze - Body.StepSeconds / Clears);
            _who.Stand();
            _cord.Step(Body, _who.Bearing.Pose, _who.Ground);
            _plumb.Step(Body, _who.Bearing.Pose, _who.Ground);
            Remember();
        }
        lapse.Due = (int)((Greeting?.Gone ?? 1f) * Core.Lands.Lapse.All);
        if (Greeting?.Over == true) Seen();
        _hints.Visible = false;
        Draw((float)(_clock / Body.StepSeconds));
    }

    private void Seen() => (Greeting, Returned) = (null, Harness.Report.SinceLaunch() / 1000.0);

    /// <summary>And it has been long enough to forget how all this goes.</summary>
    public void Welcome(double hours)
    {
        if (hours < Core.Lands.Away.Long) return;
        _fray.Welcome(hours);
        _hints.Remind();
    }

    public void First(ulong seed)
    {
        _fray.Origin.Begin(seed);
        BeginForms();
    }

    private void BeginForms()
    {
        HideLand();
        _view.Sleeps = true;
        _hints.Visible = !_fray.Origin.Again;
        Air!.First(_fray.Origin, Body.Weight);
    }

    public Func<Hollows, Wish>? Steer { get; set; }

    private void Choosing(double delta)
    {
        Origin o = _fray.Origin;
        _figure.Dress(_who.Practice.Look);
        _clock += Math.Min(delta, 0.1);
        Wish wish = _controls.Hands.Wish(static stick => stick);
        while (_clock >= Body.StepSeconds && o.Aloft)
        {
            _clock -= Body.StepSeconds;
            if (Steer != null)
                wish = Air!.Seen is { } seen ? Steer(seen) : default;
            o.Fall(wish, _who.Bearing);
            if (o.Within == Origin.Catch + 1) _controls.Rumble(0.14f, 0.34f, 0.16f);
        }
        _hints.InAir(o);
        if (o.Aloft)
        {
            Air!.Forms(o, Body.Weight);
            return;
        }
        Air!.End();
        _view.Sleeps = false;
        _view.Visible = _hints.Visible = _foes.Visible = _wakes.Visible = _traces.Visible = true;
        _haze = 1f;
        if (!Body.OnGround) Appear(Body.At, Body.Speed, Body.Facing, Eye.Yaw);
        else
        {
            _who.Bearing.Begin(Body, _who.Ground);
            _cord.Begin(Body, _who.Bearing.Pose);
            for (int i = 0; i < 2; i++) Remember();
            Draw(1f);
        }
    }

    public void Leave(ulong seed, float metres, int side)
    {
        HideLand();
        Air!.Begin(new Dive(seed, metres, _who.Exchange), side);
    }

    private void HideLand()
    {
        RenderingServer.GlobalShaderParameterSet(Standing, Vector4.Zero);
        if (_rain != null) _rain.View.Visible = false;
        _loose.Visible = _thread.View.Visible = false;
        _view.Visible = _hints.Visible = _foes.Visible = _traces.Visible = _husk.Visible = _wakes.Visible = false;
    }

    /// <summary>From one step to the next it is somewhere else.</summary>
    private void Appear(Num3 at, Num3 speed, float facing, float yaw, bool flew = false, bool stands = false)
    {
        _who.Begin(at, speed, facing);
        if (stands) _who.Alight();
        Eye.Begin(Body, yaw, flew);
        _cord.Begin(Body, _who.Bearing.Pose);
        _plumb.Begin(Body, _who.Bearing.Pose);
        (_held, _swung) = (0f, _plumb.At - Body.At);
        for (int i = 0; i < 2; i++) Remember();
        _clock = 0;
        Draw(1f);
    }

    /// <summary>Keeps what is to be drawn, and what was before.</summary>
    private void Remember()
    {
        (_poseBefore, _poseNow) = (_poseNow, _poseBefore);
        (_cordBefore, _cordNow) = (_cordNow, _cordBefore);
        _who.Bearing.Pose.CopyTo(_poseNow);
        _cord.CopyTo(_cordNow);
        _before = _now;
        Num3 hand = _who.Bearing.Pose[Joint.FingersR];
        _now = new Shown(Body.At, Eye.Eye, Eye.Target, Eye.Fov, _who.Bearing.Drop, _who.Bearing.Slosh, Num3.Lerp(_plumb.From, hand, _held), Num3.Lerp(_plumb.At, Body.At + _swung, _held), _who.Swing.Size * _held);
    }

    /// <summary>The bob goes from the hip to the hand when it is to be swung, and home afterwards.</summary>
    private void Swings()
    {
        Swing swing = _who.Swing;
        bool busy = swing.Busy;
        if (busy) _swung = swing.Bob - Body.At;
        else if (_held >= 1f) _plumb.Take(Body.At + _swung, Body.Speed);
        _held = busy ? MathF.Min(_held + Body.StepSeconds / 0.05f, 1f) : MathF.Max(_held - Body.StepSeconds / 0.10f, 0f);
        _wakes.Step(0, Body.At + _swung, busy && (swing.Stage == Stage.Flies || swing.Fell) ? swing.Size : 0f);
        foreach (Foe foe in _fray.Foes)
        {
            // The wake follows the point, not the whole width of the cup.
            float width = foe.Kind switch { Kind.Ewer => 0.13f, Kind.Toller => 0.42f, Kind.Sounder => 0.16f * foe.Size, Kind.Gemel => 0.38f, Kind.Ladle => 0.20f, _ => 0f };
            if (foe is Orrery great) Circles(great);
            _wakes.Step(1 + foe.Which, foe.Tip, foe.Mood == Mood.Strikes || foe.Fell ? width : 0f);
        }
        if ((Body.Tidings & Tidings.Slipped) != 0 && Body.Weight > 0.02f)
        {
            // What it was a moment ago.
            _poseNow.CopyTo(_left);
            (_shed, _shedAt) = (0f, _now.At);
        }
        else if (_who.Halts <= 0f) _shed += Body.StepSeconds;
    }

    /// <summary>What goes round that one strikes by itself. It has nobody with it, so there is room for the wakes of them all.</summary>
    private void Circles(Orrery great)
    {
        for (int i = 0; i < Orrery.Many; i++)
        {
            if (i >= great.Moons.Length) { _wakes.Step(Fray.Most - i, default, 0f); continue; }
            Orrery.Moon moon = great.Moons[i];
            var s = great.Ground.Land.SinkerAt(moon.Which);
            bool flies = moon.Bound == Bound.Back || great.Mood == Mood.Strikes && (moon.Bound == Bound.Slung || moon.Bound == Bound.Its && great.Round is Round.Bursts or Round.Shuts);
            _wakes.Step(Fray.Most - i, s.At + new Num3(0f, 0.5f * s.Tall, 0f), flies && !s.Gone ? 0.42f * s.Radius : 0f);
        }
    }

    /// <summary>What the eye should have in the picture besides, as seen from the body, and how much goes on there, 0 to 1.</summary>
    private Num2 Minds(out float throng)
    {
        Num3 at = Body.At;
        Num2 to = default;
        float all = 0f;
        foreach (Foe foe in _fray.Foes)
        {
            if (!foe.Awake) continue;
            var off = new Num2(foe.At.X - at.X, foe.At.Z - at.Z);
            float near = Math.Clamp(1f - off.Length() / 17f, 0f, 1f);
            near = near * near * (3f - 2f * near);
            to += off * near;
            all += near;
        }
        throng = MathF.Min(0.55f * all, 1f);
        if (_fray.Great is Orrery { Engaged: true } o)
        {
            // All that goes round it has to be in the picture, and what it throws behind it.
            throng = 1f;
            return new(o.At.X - at.X, o.At.Z - at.Z);
        }
        if (_fray.Guardian is { Engaged: true } g)
        {
            Num2 off = new(g.At.X - at.X, g.At.Z - at.Z);
            // Keep the point in frame as it climbs. Come nearer when its
            // path is low and the hands are hidden by the bright current.
            throng = g.Phase == Measure.Lifted ? 0.61f : 0.81f;
            return off;
        }
        if (_fray.Origin.Revealing) return to / MathF.Max(all, 0.6f);
        Num3 busy = (_who.Pouring > 0f ? PourAt() : _who.Drawing > 0f ? _who.Aim.Source : at) - at;
        if (_who.Known(_who.Heeds, out Other one)) return one.From(at);
        // Let the suspended piece clear the head when the hands are free.
        if (all == 0f && busy == default && _who.Nearby) return _who.Find.At - new Num2(at.X, at.Z);
        return busy != default ? new Num2(busy.X, busy.Z) : to / MathF.Max(all, 0.6f);
    }

    /// <summary>Where the time goes, for measuring.</summary>
    public Laps Laps { get; } = new("whoever is played, moving", "whoever is played, drawing", "a bot, thinking");

    public override void _Process(double delta)
    {
        Laps.Clear();
        if (Waiting) return;
        Laps.Begin();
        if (_fray.Origin.Aloft)
        {
            Choosing(delta);
            Laps.Lap(1);
            return;
        }
        if (Away)
        {
            _clock = 0;
            if (Air?.Flight != null)
            {
                if (_hints.Visible) _hints.Visible = false;
                Air.Advance(delta, Eye.ShakeShare);
                _view.Visible = Air.ShowsLand;
            }
            else Draw(1f);
            Laps.Lap(1);
            return;
        }
        if (_view.Lapse is { } lapse)
        {
            Watch(lapse, delta);
            Laps.Lap(1);
            return;
        }
        foreach (Knock knock in _view.Knocks) _traces.Knocked(knock);
        _clock += Math.Min(delta, 0.1);
        int due = (int)(_clock / Body.StepSeconds);
        if (due > 0)
        {
            _clock -= due * (double)Body.StepSeconds;
            bool inside = _fray.Within;
            Wish wish = _controls.Hands.Wish(inside ? static stick => stick : _meant);
            if (inside || (wish.Pressed & Deeds.Depths) != 0 && _fray.CanLook && Led == null)
            {
                wish = wish with { Move = _controls.Hands.Stick };
                _fray.Still = _view.CanCopy;
                for (int i = 0; i < due; i++, wish = wish.Again)
                {
                    _fray.Inward(Led?.Invoke(_fray) ?? wish);
                    if (!_fray.Within) break;
                }
                Look(inside);
                return;
            }
            Num2 nudge = _controls.Hands.Eye;
            Tidings tidings = Tidings.None;
            bool moves = false;
            for (int i = 0; i < due && !Away; i++, wish = wish.Again)
            {
                Wish does = wish;
                if (Led != null)
                {
                    Laps.Lap(0);
                    does = Led(_fray);
                    Laps.Lap(2);
                }
                if (Travels)
                {
                    if (!_who.Slope.Returning && !_fray.Tackle.Returning) does = _fray.Origin.Hands(does, Body,
                        _fray.Great?.Engaged == true ? 0 : _fray.Nearest);
                    if (_fray.Origin.Aloft)
                    {
                        BeginForms();
                        Laps.Lap(0);
                        return;
                    }
                }
                moves |= does.Move.LengthSquared() > 0.1f;
                _fray.Step(does, Eye);
                if (Greeting != null)
                {
                    Greeting.Step(does, nudge);
                    if (Greeting.Over || _fray.Within) Seen();
                }
                if (_fray.Within)
                {
                    Look(false);
                    return;
                }
                if (_touch && Body.OnGround) { _touch = false; Landings++; }
                _foes.Step();
                tidings |= Body.Tidings;
                _cord.Step(Body, _who.Bearing.Pose, _who.Ground, _who.Hoisted);
                _plumb.Step(Body, _who.Bearing.Pose, _who.Ground);
                Swings();
                _traces.Step();
                Eye.Heeds = Minds(out float throng);
                bool great = _fray.Great?.Engaged == true, tall = great && _fray.Guardian != null;
                (Eye.Throng, Eye.Holds, Eye.Raise) = (throng, great || _who.Heeds >= 0, tall ? 1.9f : 0f);
                Eye.Step(Body, _view.Seen, nudge, QuietBank());
                Remember();
                Fall();
            }
            Num3 at = Body.At;
            bool wet = _who.Ground.Has(at.X, at.Z) && _who.Ground.DepthAt(at.X, at.Z) > 0.08f;
            Origin o = _fray.Origin;
            bool trickle = o.Quiet && o.MovingOn && (wet || Num2.DistanceSquared(o.Trickle, new(at.X, at.Z)) < 49f);
            // Nothing is explained while somebody else has all their attention.
            bool met = Greeting != null || _fray.Silts.Gaze;
            _hints.Visible = !o.Revealing && !met;
            if (!met) _hints.Watch(due * Body.StepSeconds, _who, tidings, moves, wet, _fray.Nearest, trickle, o.Quiet, Landings > 0 && _fray.CanTie);
            Laps.Lap(0);
        }
        Draw((float)(_clock / Body.StepSeconds));
        Laps.Lap(1);
    }

    /// <summary>The land and the hints wait for as long as somebody looks at something else.</summary>
    /// <param name="before">Whether they did so already.</param>
    private void Look(bool before)
    {
        if (before != _fray.Within)
        {
            _view.Held = _fray.Within;
            _hints.Within();
            _inside.Beckons = _fray.CanTie && !_fray.Tackle.Last;
        }
        _hints.Visible = !_fray.Within;
        Laps.Lap(0);
    }

    /// <summary>
    /// The land ends in broken rims, and going over one is no end of anything: it falls into the haze below, and out of the haze above another land. If there is no other, or if it was
    /// cast off, it comes back over the place where it last stood well.
    /// </summary>
    private void Fall()
    {
        const float gone = 1.3f, up = 2.3f;
        SeenLand land = _view.Seen;
        Num3 at = Body.At;
        if (Body.OnGround && !Body.Losing && !Body.Scrambling && Body.Submerged < 1f && land.Has(at.X - 3f, at.Z - 3f) && land.Has(at.X + 3f, at.Z + 3f))
        {
            if ((_stood += Body.StepSeconds) > 0.6f) (_safe, _safer, _stood, Stands) = (_safer, at, 0f, true);
        }
        // Whoever is cast off falls the other way, into the same haze.
        bool cast = Body.Stance == Stance.Cast;
        _haze = cast ? MathF.Max(_haze, (Body.Since - 0.9f) / (up - 0.9f)) : Body.Lost > 0f ? MathF.Max(_haze, Body.Lost / gone * (Travels ? Descent.Cloud : 1f)) : MathF.Max(0f, _haze - Body.StepSeconds / Clears);
        if (cast ? Body.Since < up : Body.Lost < gone) return;
        if (Away = Travels && !cast) { _touch = false; return; }
        // High enough to see where it comes down, and to choose.
        float fast = Body.Tuning.Fastest.At(Body.Weight), high = Math.Clamp(1.5f * fast, 22f, 60f);
        Num2 start = new(_safe.X, _safe.Z);
        float yaw = Eye.Yaw;
        if (cast && _view.Remains.Count > 0)
            (start, yaw) = _view.Remains[^1].Bank(land, start);
        Num3 over = new(start.X, land.GroundAt(start.X, start.Y) + high, start.Y);
        _haze = 1f;
        Appear(over, new Num3(0f, -fast, 0f), cast ? yaw : Body.Facing, yaw);
    }

    private static readonly StringName Standing = "standing";
    /// <summary>In how many seconds the haze clears.</summary>
    private const float Clears = 0.9f;

    private Num3 PourAt() => _who.Exchange.Requested.Hand == Piece.Spout ? Body.At : _who.Aim.Place;

    private Num2? QuietBank()
    {
        if (_fray.Silts.Count == 0 || Eye.Heeds != default || Eye.Holds || Body.Wanted != default ||
            Body.Stance != Stance.Stand || _who.Swing.Busy || _who.Drawing > 0 || _who.Pouring > 0) return null;
        Num2 feet = new(Body.At.X, Body.At.Z);
        float cost = 6.7f * 6.7f;
        Num2? best = null;
        foreach (var b in _fray.Silts.Banks)
        {
            if (b.Count < 3) continue;
            Num2 to = b.Home - feet;
            if (to.LengthSquared() >= cost || Math.Abs(_view.Seen.GroundAt(b.Home.X, b.Home.Y) - Body.At.Y) > 2.6f) continue;
            (cost, best) = (to.LengthSquared(), to);
        }
        return best;
    }

    private void Draw(float share)
    {
        Vector3 at = Num3.Lerp(_before.At, _now.At, share).Out();
        RenderingServer.GlobalShaderParameterSet(Standing, new Vector4(at.X, at.Y, at.Z, 1f));
        _traces.Send();
        _veil.Show(_haze);
        _drawn.Between(_poseBefore, _poseNow, share);
        Num2 slosh = Num2.Lerp(_before.Slosh, _now.Slosh, share);
        _figure.Fit(_fray.Origin.Now);
        _figure.Dress(_who.Practice.Look);
        FittingsAt();
        _figure.Show(_drawn, at, Body.Weight, new Vector2(slosh.X, slosh.Y), _traces.Stirs);
        // It stands for a moment as they were, and then runs down into the ground.
        float melts = Math.Clamp((_shed - 0.10f) / 0.34f, 0f, 1f);
        if (_husk.Visible != melts < 1f) _husk.Visible = melts < 1f;
        if (melts < 1f)
        {
            _husk.Fit(_fray.Origin.Now);
            _husk.Dress(_who.Practice.Look);
            _husk.Show(_left, _shedAt.Out(), 3f, Vector2.Zero, 1f);
            _husk.Scale = new Vector3(1f + 0.9f * melts, 1f - melts * melts * 0.97f, 1f + 0.9f * melts);
        }
        _wakes.Send(share);
        _foes.Show(share);
        ShowSites(at);
        Rain();
        var (eye, target, fov) = Filmed?.Invoke(at) ?? (Num3.Lerp(_before.Eye, _now.Eye, share).Out(), Num3.Lerp(_before.Target, _now.Target, share).Out(), Mathf.Lerp(_before.Fov, _now.Fov, share));
        if (Greeting != null && Filmed == null)
        {
            var (from, to, wide) = Greeting.Look(_view.Seen, eye.In(), target.In(), fov, share);
            (eye, target, fov) = (from.Out(), to.Out(), wide);
        }
        _camera.Fov = fov;
        // Looking straight down a crack, keep the old bearing at the top of the picture.
        Vector3 up = Vector3.Up;
        if (Body.Lost > 0f && Filmed == null)
            up += new Vector3(Eye.Ahead.X, 0f, Eye.Ahead.Y) * Mathf.SmoothStep(0f, 0.4f, Body.Lost);
        _camera.LookAtFromPosition(eye, target, up);
        if (_view.Lapse == null) _silts.Show(_fray.Silts, share, eye, _drawn[Joint.Crown].Out(), at, _who.Sings);
        Span<Num3> cord = stackalloc Num3[Cord.Points];
        for (int i = 0; i < cord.Length; i++) cord[i] = Num3.Lerp(_cordBefore[i], _cordNow[i], share);
        _tether.Show(cord, Num3.Lerp(_before.Drop, _now.Drop, share), Num3.Lerp(_before.From, _now.From, share), Num3.Lerp(_before.Bob, _now.Bob, share), Mathf.Lerp(_before.Size, _now.Size, share), Body.Weight, at, eye);
        _view.Hands(_drawn[Joint.FingersL].Out(), _drawn[Joint.FingersR].Out());
        var order = _who.Exchange.Requested;
        var (speed, split) = order.Streams();
        _likeness.Show(_drawn, cord, Body.Weight, order.Pour > 0f, _drawn[Joint.FingersR], speed, Flights.Pull, PourAt().Y,
            0.7f * Mathf.Sqrt(order.Pour * Vessel.PourRate * Exchange.Shown / (Mathf.Pi * Mathf.Max(speed.Length(), 1f))), split);
    }
}
