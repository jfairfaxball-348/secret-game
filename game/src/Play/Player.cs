using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;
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
    private readonly Exchange _exchange;
    private readonly Camera3D _camera;
    private readonly Figurine _figure;
    private readonly Bearing _bearing = new();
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
    /// <summary>How much it pours and draws at the moment, 0 to 1, as its arms show it.</summary>
    private float _pours, _draws;
    /// <summary>The last places where it stood well, the older one first, and for how long it has been standing well.</summary>
    private Num3 _safe, _safer;
    private float _stood;
    /// <summary>How thick the haze before the eye is.</summary>
    private float _haze;

    public Body Body { get; } = new();
    public Onlooker Eye { get; }
    /// <summary>Where the picture is taken from, if not from the eye: from place, target and width of view as seen by whoever films it.</summary>
    public Func<Vector3, (Vector3 Eye, Vector3 Target, float Fov)>? Filmed { get; set; }

    public Player(LandView view, Heavens heavens, Controls controls, Exchange exchange, Camera3D camera, Hints hints)
    {
        (_view, _controls, _exchange, _camera) = (view, controls, exchange, camera);
        AddChild(_hints = hints);
        Eye = new Onlooker(heavens.Towards.In());
        _meant = Eye.Meant;
        AddChild(_figure = new Figurine(Build.Default, heavens, view));
        AddChild(_tether = new Tether(heavens, view));
        view.Know(_likeness.Picture);
        AddChild(_traces = new Traces(view, heavens, controls, exchange, Eye, _likeness));
        AddChild(_veil = new Veil(heavens));
    }

    /// <summary>Puts it somewhere above the land, looking that way.</summary>
    public void Begin(float x, float z, float above, float yaw)
    {
        Body.Weight = _exchange.Weight;
        _safe = _safer = new Num3(x, _view.Seen.GroundAt(x, z) + _view.Seen.DepthAt(x, z), z);
        (_stood, _haze) = (0f, 0f);
        Appear(_safe + new Num3(0f, above, 0f), default, yaw, yaw);
    }

    /// <summary>From one step to the next it is somewhere else.</summary>
    private void Appear(Num3 at, Num3 speed, float facing, float yaw)
    {
        Body.Drop(at, speed, facing);
        Eye.Begin(Body, yaw);
        _bearing.Begin(Body, _view.Seen);
        _cord.Begin(Body, _bearing.Pose);
        _plumb.Begin(Body, _bearing.Pose);
        for (int i = 0; i < 2; i++) Remember();
        _clock = 0;
        Draw(1f);
    }

    /// <summary>Keeps what is to be drawn, and what was before.</summary>
    private void Remember()
    {
        (_poseBefore, _poseNow) = (_poseNow, _poseBefore);
        (_cordBefore, _cordNow) = (_cordNow, _cordBefore);
        _bearing.Pose.CopyTo(_poseNow);
        _cord.CopyTo(_cordNow);
        _before = _now;
        _now = new Shown(Body.At, Eye.Eye, Eye.Target, Eye.Fov, _bearing.Drop, _bearing.Slosh, _plumb.From, _plumb.At);
    }

    /// <summary>Where the time goes, for measuring.</summary>
    public Laps Laps { get; } = new("whoever is played, moving", "whoever is played, drawing");

    public override void _Process(double delta)
    {
        Laps.Clear();
        Laps.Begin();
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
                Body.Weight += (_exchange.Weight - Body.Weight) * 0.12f;
                Body.Step(wish, _view.Seen);
                tidings |= Body.Tidings;
                _bearing.Step(Body, _view.Seen);
                _cord.Step(Body, _bearing.Pose, _view.Seen);
                _plumb.Step(Body, _bearing.Pose, _view.Seen);
                _traces.Step(Body, _bearing);
                Eye.Step(Body, _view.Seen, nudge);
                Arms(wish);
                Remember();
                Fall();
            }
            Work(wish);
            Num3 at = Body.At;
            bool wet = _view.Seen.Has(at.X, at.Z) && _view.Seen.DepthAt(at.X, at.Z) > 0.08f;
            _hints.Watch(due * Body.StepSeconds, Body, tidings, wish.Move.LengthSquared() > 0.1f, wet, _pour.Much, _draws > 0.5f && wet ? wish.Draw : 0f);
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

    /// <summary>One arm holds out what it pours. Both go down to what it draws.</summary>
    private void Arms(in Wish wish)
    {
        bool inside = _view.Seen.Has(Body.At.X, Body.At.Z);
        const float quick = 1f / 12f;
        _pours += ((inside && _exchange.Weight > 0f ? MathF.Min(wish.Pour * 3f, 1f) : 0f) - _pours) * quick;
        _draws += ((inside && Body.OnGround ? MathF.Min(wish.Draw * 3f, 1f) : 0f) - _draws) * quick;
        if (_pours < 1e-3f) _pours = 0f;
        if (_draws < 1e-3f) _draws = 0f;
        _bearing.Stooping = _draws * (1f - _pours);
        var ahead = new Num3(Body.Ahead.X, 0f, Body.Ahead.Y);
        var left = new Num3(ahead.Z, 0f, -ahead.X);
        Num3 low = Body.At + ahead * 0.42f + new Num3(0f, 0.42f, 0f);
        _bearing.Reaching[0] = (low + left * 0.17f, _draws * (1f - 0.4f * _pours));
        _bearing.Reaching[1] = _pours > _draws ? (_bearing.Pose[Joint.ShoulderR] + ahead * 0.54f - left * 0.05f + new Num3(0f, 0.10f, 0f), _pours) : (low - left * 0.17f, _draws);
    }

    /// <summary>What runs from its hand: from where, how fast, down to where, and how much, 0 to 1.</summary>
    private (Vector3 From, Vector3 Speed, Vector2 Lands, float Much) _pour;

    /// <summary>What the body does to the land.</summary>
    private void Work(in Wish wish)
    {
        Num3 at = Body.At;
        Num2 ahead = Body.Ahead;
        // Out of the hand, as soon as that is raised.
        Vector3 from = _bearing.Pose[Joint.FingersR].Out();
        // Far enough that what piles up there does not bury whoever pours.
        var speed = new Vector3(Body.Speed.X + ahead.X * 6.5f, 2.2f + Mathf.Max(Body.Speed.Y, -8f) * 0.5f, Body.Speed.Z + ahead.Y * 6.5f);
        bool inside = _view.Seen.Has(at.X, at.Z);
        _pour = (from, speed, Lands(from, speed), inside && _pours > 0.5f && _exchange.Weight > 0f ? wish.Pour : 0f);
        _exchange.Want(_pour.Much, from, speed, _pour.Lands, inside && Body.OnGround ? wish.Draw : 0f, new Vector2(at.X, at.Z));
    }

    /// <summary>Where something that leaves there comes down.</summary>
    private Vector2 Lands(Vector3 from, Vector3 speed)
    {
        const float dt = 0.03f;
        for (int i = 0; i < 120; i++)
        {
            speed.Y -= _exchange.Gravity * dt;
            from += speed * dt;
            if (_view.Seen.Has(from.X, from.Z) && from.Y < _view.Seen.GroundAt(from.X, from.Z) + _view.Seen.DepthAt(from.X, from.Z)) break;
        }
        return new Vector2(from.X, from.Z);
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
        bool pours = _pour.Much > 0f;
        _likeness.Show(_drawn, cord, Body.Weight, pours, _drawn[Joint.FingersR], _pour.Speed.In(), _exchange.Gravity, pours ? _view.Seen.GroundAt(_pour.Lands.X, _pour.Lands.Y) + _view.Seen.DepthAt(_pour.Lands.X, _pour.Lands.Y) : 0f,
            0.7f * Mathf.Sqrt(_pour.Much * Exchange.PourRate * Exchange.Shown / (Mathf.Pi * Mathf.Max(_pour.Speed.Length(), 1f))));
    }
}
