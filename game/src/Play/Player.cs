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
    private readonly record struct Shown(Num3 At, float Facing, Num3 Eye, Num3 Target, float Fov);

    private readonly LandView _view;
    private readonly Controls _controls;
    private readonly Exchange _exchange;
    private readonly Camera3D _camera;
    private readonly MeshInstance3D _figure;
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
        AddChild(_figure = new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.34f, Height = 1.8f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.06f), Roughness = 0.7f },
        });
    }

    /// <summary>Puts it somewhere above the land, looking that way.</summary>
    public void Begin(float x, float z, float above, float yaw)
    {
        Body.Weight = _exchange.Weight;
        Body.Drop(new Num3(x, _view.Seen.GroundAt(x, z) + _view.Seen.DepthAt(x, z) + above, z), facing: yaw);
        Eye.Begin(Body, yaw);
        _before = _now = Now();
        _clock = 0;
        Draw(1f);
    }

    private Shown Now() => new(Body.At, Body.Facing, Eye.Eye, Eye.Target, Eye.Fov);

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
                _before = _now;
                Body.Weight += (_exchange.Weight - Body.Weight) * 0.12f;
                Body.Step(wish, _view.Seen);
                Eye.Step(Body, _view.Seen, nudge);
                _now = Now();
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
        _figure.Position = at + Vector3.Up * 0.9f;
        var (eye, target, fov) = Filmed?.Invoke(at) ?? (Num3.Lerp(_before.Eye, _now.Eye, share).Out(), Num3.Lerp(_before.Target, _now.Target, share).Out(), Mathf.Lerp(_before.Fov, _now.Fov, share));
        _camera.Fov = fov;
        _camera.LookAtFromPosition(eye, target);
    }
}
