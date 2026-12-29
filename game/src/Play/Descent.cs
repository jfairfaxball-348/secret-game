using System;
using Godot;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Game.World;
using Num2 = System.Numerics.Vector2;

namespace SecretGame.Game.Play;

/// <summary>The air takes the very same hands, body, line and camera for a while. The land only has to be there for the last hundred metres.</summary>
public sealed partial class Descent : Node3D
{
    public const float Cloud = 0.81f;
    private readonly Controls _controls;
    private readonly Camera3D _camera;
    private readonly Figurine _figure;
    private readonly Tether _tether;
    private readonly Veil _veil;
    private readonly DivePose _pose = new();
    private readonly FallField _field;
    private readonly Outcrop[] _below = new Outcrop[3];
    private int _side;
    private bool _seen;
    private double _clock;
    private Num2 _before;
    private float _left, _pull, _sight;
    private Num2 _bob;

    public Dive? Flight { get; private set; }
    public bool ReadyBelow { get; set; }
    public bool ShowsLand { get; private set; }

    public Descent(Heavens heavens, Controls controls, Camera3D camera, Figurine figure, Tether tether, Veil veil)
    {
        (_controls, _camera, _figure, _tether, _veil) = (controls, camera, figure, tether, veil);
        AddChild(_field = new FallField(heavens));
        for (int i = 0; i < 3; i++) AddChild(_below[i] = new Outcrop(heavens));
    }

    public void Begin(Dive dive, int side)
    {
        (Flight, _side, _clock, _seen, _before, _left, _pull, _bob) = (dive, side, 0, false, default, dive.Left, 0, default);
        _sight = 0f;
        ReadyBelow = ShowsLand = false;
        foreach (var one in _below) one.Visible = false;
        _field.Begin(dive);
        Visible = true;
        Draw(dive, 0f, 0f);
    }

    public void Offer(int side, Shard shard)
    {
        _below[side].Take(shard);
        _seen = side == 2;
    }

    public void End()
    {
        Visible = false;
        Flight = null;
    }

    public void Advance(double delta, float shake)
    {
        Dive dive = Flight!;
        _clock += Math.Min(0.1, delta);
        if (_clock >= Body.StepSeconds)
        {
            Wish wish = _controls.Hands.Wish(static stick => stick);
            while (_clock >= Body.StepSeconds && !dive.Done)
            {
                (_before, _left) = (dive.At, dive.Left);
                _clock -= Body.StepSeconds;
                dive.Step(_side < 0 ? wish : Diver.Decide(dive, _side, true), _seen, ReadyBelow);
                if (dive.Since == 0f) _controls.Rumble(0.34f, 0.53f, 0.14f);
                Num2 to = dive.Below(dive.Near) - dive.At;
                _bob += (to / Math.Max(36f, to.Length()) - _bob) * 0.045f;
                _pull += (Math.Max(dive.Pours, dive.Draws) - _pull) * 0.09f;
                wish = wish.Again;
            }
        }
        Draw(dive, dive.Done ? 1f : (float)(_clock / Body.StepSeconds), shake);
    }

    private static float Ramp(float x)
    {
        x = Mathf.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private void Draw(Dive dive, float share, float shake)
    {
        float t = dive.Time, left = Mathf.Lerp(_left, dive.Left, share);
        Num2 at = Num2.Lerp(_before, dive.At, share);
        float down = dive.Distance - left, fast = dive.Speed / 60f;
        float opening = Ramp(t / 2.1f), landing = Ramp(1f - left / 103f), fold = Ramp(1f - left / 48f);
        if (_seen && _sight == 0f) _sight = Mathf.Max(0.001f, t);
        float see = _seen ? Ramp((1010f - left) / 220f) * Ramp((t - _sight) / 1.25f) : 0f;
        float take = dive.Caught ? Ramp((Dive.Catch - left) / 171f) : 0f;
        Outcrop chosen = _below[dive.Near];
        float yaw = Mathf.LerpAngle(1.72f, chosen.Yaw, take);
        Vector3 forward = new(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        Basis axes = new(forward.Cross(Vector3.Up), Vector3.Up, -forward);
        Vector3 foot = new(0f, left + Voyage.High, 0f);
        if (dive.Caught)
        {
            // Bring the old frame of reference round to that of the chosen land, without turning the picture.
            Num2 offset = at - dive.Below(dive.Near);
            foot += axes * new Vector3(offset.X, 0f, -offset.Y) + chosen.Start * dive.Guided;
        }
        Transform = new Transform3D(axes, foot);
        ShowsLand = ReadyBelow && left < 110f;
        for (int i = 0; i < 3; i++)
        {
            Outcrop one = _below[i];
            one.Visible = see > 0f && !(ShowsLand && dive.Near == i);
            if (!one.Visible) continue;
            Num2 off = dive.Below(i) - at;
            one.ShowAt(new Vector3(off.X, -left - Voyage.High, -off.Y), dive.Caught && dive.Near == i ? dive.Guided : 0f, see);
        }

        float hit = MathF.Exp(-dive.Since * 4.5f);
        _pose.Place(foot.In(), forward.In(), t, dive.Weight, dive.Lean, dive.Wind, dive.Hangs, _pull, fold, _bob, hit);
        Vector3 hand = _pose.Pose[Joint.FingersR].Out();
        if (_below[0].Visible && _below[0].Cut is { } cut)
            _field.Unwound(_below[0].Transform * cut, t, see * Ramp((left - 115f) / 125f));
        _field.Draw(dive, at, down, (axes.Transposed() * (hand - foot)), 1f - fold);
        // Early on the eye looks out. As the three become distinct it comes directly over the shoulder.
        float tilt = 23f + MathF.Sin(t * 0.14f) * 12f + 10f * fast;
        float pitch = Mathf.Lerp(86f, Mathf.Lerp(tilt, 74f, Ramp((1190f - left) / 477f)), opening);
        pitch = Mathf.DegToRad(Mathf.Lerp(pitch, Onlooker.Approach, landing));
        float far = Mathf.Lerp(Mathf.Lerp(32f + 32f * fast, 5.7f + 0.57f * fast + 0.41f * MathF.Sin(t * 0.42f), opening), Onlooker.High, landing);
        float fov = Mathf.Lerp(56f + opening * (2f + 10f * fast), Onlooker.Wide, landing);
        float bias = Mathf.DegToRad(6f) * opening * (1f - landing);
        Vector3 centre = foot + Vector3.Up * Mathf.Lerp(1.02f, 1.25f, fold);
        Vector3 eye = centre + (Vector3.Up * Mathf.Sin(pitch - bias) - forward * Mathf.Cos(pitch - bias)) * far;
        Vector3 look = forward * Mathf.Cos(pitch) - Vector3.Up * Mathf.Sin(pitch);
        _camera.Fov = fov;
        _camera.LookAtFromPosition(eye, eye + look * far + axes.X * (hit * shake * 0.19f * MathF.Sin(52f * dive.Since)));
        _figure.Show(_pose.Pose, foot, dive.Weight, dive.Lean.Out() * 0.25f, 0.8f * hit + 0.18f * _pull);
        // The bob swells once as the thread catches. No permanent sign over the land.
        float caught = dive.Caught ? MathF.Exp(-0.031f * (Dive.Catch - left)) : 0f;
        _tether.Show(_pose.Cord.At, _pose.Drop, _pose.Pose[Joint.HipR], _pose.Bob, (0.055f + caught * 0.052f) * (1f - fold), dive.Weight, foot, eye);
        _veil.Show(Cloud * (1f - Ramp(t / 0.95f)) + 0.51f * Ramp(1f - Math.Abs(left - 110f) / 39f));
    }
}
