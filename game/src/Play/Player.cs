using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;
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
    private readonly record struct Shown(Num3 At, Num3 Eye, Num3 Target, float Fov, Num3 Drop, Num2 Slosh, Num3 From, Num3 Bob);

    private readonly LandView _view;
    private readonly Controls _controls;
    private readonly Somebody _who;
    private readonly Camera3D _camera;
    private readonly Figurine _figure;
    private readonly Tether _tether;
    private readonly Cord _cord = new();
    private readonly Plumb _plumb = new();
    private readonly Traces _traces;
    private readonly Likeness _likeness = new(Build.Default);
    private readonly Veil _veil;
    private readonly Hints _hints;
    private readonly Pose _drawn = new();
    private Pose _poseBefore = new(), _poseNow = new();
    private Num3[] _cordBefore = new Num3[Cord.Points], _cordNow = new Num3[Cord.Points];
    private readonly Func<Num2, Num2> _meant;
    private double _clock;
    private Shown _before, _now;
    /// <summary>The last places where it stood well, the older one first, and for how long it has been standing well.</summary>
    private Num3 _safe, _safer;
    private float _stood;
    /// <summary>How thick the haze before the eye is.</summary>
    private float _haze;

    public Body Body => _who.Body;
    public Onlooker Eye { get; }
    /// <summary>Where the picture is taken from, if not from the eye: from place, target and width of view as seen by whoever films it.</summary>
    public Func<Vector3, (Vector3 Eye, Vector3 Target, float Fov)>? Filmed { get; set; }

    public Player(LandView view, Heavens heavens, Controls controls, Exchange exchange, Camera3D camera, Hints hints)
    {
        (_view, _controls, _camera) = (view, controls, camera);
        _who = new Somebody(view.Seen, exchange);
        AddChild(_hints = hints);
        Eye = new Onlooker(heavens.Towards.In());
        _meant = Eye.Meant;
        AddChild(_figure = new Figurine(Build.Default, heavens, view));
        AddChild(_tether = new Tether(heavens, view));
        view.Know(_likeness.Picture);
        AddChild(_traces = new Traces(view, heavens, controls, _who, Eye, _likeness));
        AddChild(_veil = new Veil(heavens));
    }

    /// <summary>Puts it somewhere above the land, looking that way.</summary>
    public void Begin(float x, float z, float above, float yaw)
    {
        _safe = _safer = new Num3(x, _view.Seen.GroundAt(x, z) + _view.Seen.DepthAt(x, z), z);
        (_stood, _haze) = (0f, 0f);
        Appear(_safe + new Num3(0f, above, 0f), default, yaw, yaw);
    }

    /// <summary>From one step to the next it is somewhere else.</summary>
    private void Appear(Num3 at, Num3 speed, float facing, float yaw)
    {
        _who.Begin(at, speed, facing);
        Eye.Begin(Body, yaw);
        _cord.Begin(Body, _who.Bearing.Pose);
        _plumb.Begin(Body, _who.Bearing.Pose);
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
        _now = new Shown(Body.At, Eye.Eye, Eye.Target, Eye.Fov, _who.Bearing.Drop, _who.Bearing.Slosh, _plumb.From, _plumb.At);
    }

    /// <summary>Where the time goes, for measuring.</summary>
    public Laps Laps { get; } = new("whoever is played, moving", "whoever is played, drawing");

    public override void _Process(double delta)
    {
        Laps.Clear();
        Laps.Begin();
        foreach (Knock knock in _view.Knocks) _traces.Knocked(knock);
        _clock += Math.Min(delta, 0.1);
        int due = (int)(_clock / Body.StepSeconds);
        if (due > 0)
        {
            _clock -= due * (double)Body.StepSeconds;
            Wish wish = _controls.Hands.Wish(_meant);
            Num2 nudge = _controls.Hands.Eye;
            Tidings tidings = Tidings.None;
            for (int i = 0; i < due; i++, wish = wish.Again)
            {
                _who.Step(wish);
                tidings |= Body.Tidings;
                _cord.Step(Body, _who.Bearing.Pose, _who.Ground, _who.Hoisted);
                _plumb.Step(Body, _who.Bearing.Pose, _who.Ground);
                _traces.Step();
                Num3 busy = (_who.Pouring > 0f ? _who.Aim.Place : _who.Drawing > 0f ? _who.Aim.Source : Body.At) - Body.At;
                Eye.Heeds = new Num2(busy.X, busy.Z);
                Eye.Step(Body, _view.Seen, nudge);
                Remember();
                Fall();
            }
            Num3 at = Body.At;
            bool wet = _who.Ground.Has(at.X, at.Z) && _who.Ground.DepthAt(at.X, at.Z) > 0.08f;
            _hints.Watch(due * Body.StepSeconds, Body, tidings, wish.Move.LengthSquared() > 0.1f, wet, _who.Pouring, _who.Exchange.Came > 0f ? _who.Drawing : 0f);
            Laps.Lap(0);
        }
        Draw((float)(_clock / Body.StepSeconds));
        Laps.Lap(1);
    }

    /// <summary>
    /// The land ends in broken rims, and going over one is no end of anything: it falls into the haze below, and out of the haze above, over the
    /// place where it last stood well.
    /// </summary>
    private void Fall()
    {
        const float gone = 1.3f, back = 0.9f;
        SeenLand land = _view.Seen;
        Num3 at = Body.At;
        if (Body.OnGround && !Body.Losing && !Body.Scrambling && Body.Submerged < 1f && land.Has(at.X - 3f, at.Z - 3f) && land.Has(at.X + 3f, at.Z + 3f))
        {
            if ((_stood += Body.StepSeconds) > 0.6f) (_safe, _safer, _stood) = (_safer, at, 0f);
        }
        _haze = Body.Lost > 0f ? MathF.Max(_haze, Body.Lost / gone) : MathF.Max(0f, _haze - Body.StepSeconds / back);
        if (Body.Lost < gone) return;
        // High enough to see where it comes down, and to choose.
        float fast = Body.Tuning.Fastest.At(Body.Weight), high = Math.Clamp(1.5f * fast, 22f, 60f);
        Num3 over = _safe with { Y = land.GroundAt(_safe.X, _safe.Z) + high };
        _haze = 1f;
        Appear(over, new Num3(0f, -fast, 0f), Body.Facing, Eye.Yaw);
    }

    private static readonly StringName Standing = "standing";

    private void Draw(float share)
    {
        Vector3 at = Num3.Lerp(_before.At, _now.At, share).Out();
        RenderingServer.GlobalShaderParameterSet(Standing, new Vector4(at.X, at.Y, at.Z, 1f));
        _traces.Send();
        _veil.Show(_haze);
        _drawn.Between(_poseBefore, _poseNow, share);
        Num2 slosh = Num2.Lerp(_before.Slosh, _now.Slosh, share);
        _figure.Show(_drawn, at, Body.Weight, new Vector2(slosh.X, slosh.Y));
        var (eye, target, fov) = Filmed?.Invoke(at) ?? (Num3.Lerp(_before.Eye, _now.Eye, share).Out(), Num3.Lerp(_before.Target, _now.Target, share).Out(), Mathf.Lerp(_before.Fov, _now.Fov, share));
        _camera.Fov = fov;
        _camera.LookAtFromPosition(eye, target);
        Span<Num3> cord = stackalloc Num3[Cord.Points];
        for (int i = 0; i < cord.Length; i++) cord[i] = Num3.Lerp(_cordBefore[i], _cordNow[i], share);
        _tether.Show(cord, Num3.Lerp(_before.Drop, _now.Drop, share), Num3.Lerp(_before.From, _now.From, share), Num3.Lerp(_before.Bob, _now.Bob, share), Body.Weight, at, eye);
        _view.Hands(_drawn[Joint.FingersL].Out(), _drawn[Joint.FingersR].Out());
        float pours = _who.Pouring;
        Num3 speed = _who.Aim.Speed;
        _likeness.Show(_drawn, cord, Body.Weight, pours > 0f, _drawn[Joint.FingersR], speed, Flights.Pull, _who.Aim.Place.Y,
            0.7f * Mathf.Sqrt(pours * Vessel.PourRate * Exchange.Shown / (Mathf.Pi * Mathf.Max(speed.Length(), 1f))));
    }
}
