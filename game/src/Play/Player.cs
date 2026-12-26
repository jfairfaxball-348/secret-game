using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Hands;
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
    private readonly Pose _drawn = new();
    private Pose _poseBefore = new(), _poseNow = new();
    private Num3[] _cordBefore = new Num3[Cord.Points], _cordNow = new Num3[Cord.Points];
    private readonly Func<Num2, Num2> _meant;
    private double _clock;
    private Shown _before, _now;

    public Body Body { get; } = new();
    public Onlooker Eye { get; }
    /// <summary>Where the picture is taken from, if not from the eye: from place, target and width of view as seen by whoever films it.</summary>
    public Func<Vector3, (Vector3 Eye, Vector3 Target, float Fov)>? Filmed { get; set; }

    public Player(LandView view, Heavens heavens, Controls controls, Exchange exchange, Camera3D camera)
    {
        (_view, _controls, _exchange, _camera) = (view, controls, exchange, camera);
        Eye = new Onlooker(heavens.Towards.In());
        _meant = Eye.Meant;
        AddChild(_figure = new Figurine(Build.Default, heavens, view));
        AddChild(_tether = new Tether(heavens, view));
    }

    /// <summary>Puts it somewhere above the land, looking that way.</summary>
    public void Begin(float x, float z, float above, float yaw)
    {
        Body.Weight = _exchange.Weight;
        Body.Drop(new Num3(x, _view.Seen.GroundAt(x, z) + _view.Seen.DepthAt(x, z) + above, z), facing: yaw);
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

    public override void _Process(double delta)
    {
        _clock += Math.Min(delta, 0.1);
        int due = (int)(_clock / Body.StepSeconds);
        if (due > 0)
        {
            _clock -= due * (double)Body.StepSeconds;
            Wish wish = _controls.Hands.Wish(_meant);
            Num2 nudge = _controls.Hands.Eye;
            for (int i = 0; i < due; i++, wish = wish.Again)
            {
                Body.Weight += (_exchange.Weight - Body.Weight) * 0.12f;
                Body.Step(wish, _view.Seen);
                _bearing.Step(Body, _view.Seen);
                _cord.Step(Body, _bearing.Pose, _view.Seen);
                _plumb.Step(Body, _bearing.Pose, _view.Seen);
                Eye.Step(Body, _view.Seen, nudge);
                Remember();
            }
            Work(wish);
        }
        Draw((float)(_clock / Body.StepSeconds));
    }

    /// <summary>What the body does to the land.</summary>
    private void Work(in Wish wish)
    {
        Num3 at = Body.At;
        Num2 ahead = Body.Ahead;
        var from = new Vector3(at.X + ahead.X * 0.5f, at.Y + 1.35f, at.Z + ahead.Y * 0.5f);
        var speed = new Vector3(Body.Speed.X + ahead.X * 5f, 1.5f + Mathf.Max(Body.Speed.Y, -8f) * 0.5f, Body.Speed.Z + ahead.Y * 5f);
        bool inside = _view.Seen.Has(at.X, at.Z);
        _exchange.Want(inside ? wish.Pour : 0f, from, speed, Lands(from, speed), inside && Body.OnGround ? wish.Draw : 0f, new Vector2(at.X, at.Z));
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

    private void Draw(float share)
    {
        Vector3 at = Num3.Lerp(_before.At, _now.At, share).Out();
        _drawn.Between(_poseBefore, _poseNow, share);
        Num2 slosh = Num2.Lerp(_before.Slosh, _now.Slosh, share);
        _figure.Show(_drawn, at, Body.Weight, new Vector2(slosh.X, slosh.Y));
        var (eye, target, fov) = Filmed?.Invoke(at) ?? (Num3.Lerp(_before.Eye, _now.Eye, share).Out(), Num3.Lerp(_before.Target, _now.Target, share).Out(), Mathf.Lerp(_before.Fov, _now.Fov, share));
        _camera.Fov = fov;
        _camera.LookAtFromPosition(eye, target);
        Span<Num3> cord = stackalloc Num3[Cord.Points];
        for (int i = 0; i < cord.Length; i++) cord[i] = Num3.Lerp(_cordBefore[i], _cordNow[i], share);
        _tether.Show(cord, Num3.Lerp(_before.Drop, _now.Drop, share), Num3.Lerp(_before.From, _now.From, share), Num3.Lerp(_before.Bob, _now.Bob, share), Body.Weight, at, eye);
    }
}
