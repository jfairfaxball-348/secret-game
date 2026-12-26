using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>
/// What the coming and going of somebody looks and feels like: prints and cracks, dust, droplets, and how much of it is felt
/// in the hands and in the picture. Whoever is light leaves next to nothing. What it does to the land itself is up to <see cref="Somebody"/>.
/// </summary>
public sealed partial class Traces : Node3D
{
    private readonly Heavens _heavens;
    private readonly Somebody _who;
    private readonly Controls _controls;
    private readonly Onlooker _eye;
    private readonly Marks _prints, _breaks;
    private readonly Puffs _puffs;
    private readonly Clods _clods;
    private readonly Likeness _likeness;
    private float _trail;

    public Traces(LandView view, Heavens heavens, Controls controls, Somebody who, Onlooker eye, Likeness likeness)
    {
        (_heavens, _controls, _who, _eye, _likeness) = (heavens, controls, who, eye, likeness);
        ShaderMaterial Look(string name, int order)
        {
            var look = new ShaderMaterial { Shader = Shaders.Load($"res://shaders/{name}.gdshader"), RenderPriority = order };
            heavens.Dress(look);
            view.Dress(look);
            return look;
        }
        // On the ground, and so under the fluid. Dust hangs over both.
        ShaderMaterial marks = Look("mark", -1);
        AddChild(_prints = new Marks(marks, 200, 3));
        AddChild(_breaks = new Marks(marks, 14, 26));
        AddChild(_puffs = new Puffs(Look("puff", 1)));
        AddChild(_clods = new Clods(view.Seen, Look("clod", 0)));
    }

    /// <summary>Call after every step of theirs.</summary>
    public void Step()
    {
        Body body = _who.Body;
        Bearing bearing = _who.Bearing;
        float w = body.Weight, now = _heavens.Now;
        if (bearing.Stepped >= 0) Tread(bearing.SteppedAt.Out(), bearing.SteppedHard, w, body.Speed.Out(), now);
        Tidings news = body.Tidings;
        if (news != Tidings.None)
        {
            Vector3 at = body.At.Out(), speed = body.Speed.Out();
            if ((news & Tidings.Slammed) != 0) Slam(at, body.Impact, w, now);
            else if ((news & Tidings.Landed) != 0) Lands(at, body.Impact, w, now);
            if ((news & Tidings.Stamped) != 0) Stamp(at, w, now);
            if ((news & Tidings.Jumped) != 0) Push(at, speed, w, now);
            if ((news & Tidings.Slipped) != 0 && body.OnGround) Push(at, speed * 1.4f, w, now);
        }
        bool slides = body.Stance == Stance.Glide || body.Stance == Stance.Stand && body.Losing && !body.Scrambling;
        if (!slides) { _trail = 0f; return; }
        float fast = body.Speed.Length();
        _trail += fast * Body.StepSeconds;
        if (_trail < 0.75f) return;
        _trail = 0f;
        Vector3 here = body.At.Out(), along = body.Speed.Out();
        if (Wet(here)) { Splash(here, 0.35f, 1.2f + 0.16f * fast, 2 + (int)(fast * 0.35f)); _who.Exchange.Press(Flat(here), 0.8f, 0.05f + 0.012f * fast, 1); }
        else
        {
            if (Bare) _prints.Leave(here.X, here.Z, 0.22f + 0.30f * w, 0.05f + 0.05f * w, Silver(w) * 0.7f, 0.3f + 0.7f * w, 4f + 12f * w, now);
            if (fast > 5f) _puffs.Raise(here + Vector3.Up * 0.08f, along * 0.25f + Vector3.Up * (0.5f + 0.05f * fast), 0.30f + 0.02f * fast, 0.20f + 0.25f * w, 0.9f, now);
        }
    }

    /// <summary>Call once a frame.</summary>
    public void Send()
    {
        _prints.Send();
        _breaks.Send();
        _puffs.Send();
        _clods.Send();
    }

    private static System.Numerics.Vector2 Flat(Vector3 at) => new(at.X, at.Z);
    private bool Wet(Vector3 at) => _who.Wet(at.In());
    /// <summary>Whether it is the ground that they stand on. Only that keeps marks.</summary>
    private bool Bare => _who.Rides < 0;
    private void Splash(Vector3 at, float radius, float hard, int many) => _who.Exchange.Splash(Flat(at), radius, hard, many);
    /// <summary>Only whoever is more than half full leaks.</summary>
    private static float Silver(float weight) => Mathf.SmoothStep(0.42f, 1f, weight);

    private void Tread(Vector3 at, float hard, float w, Vector3 speed, float now)
    {
        if (Wet(at))
        {
            _likeness.Tread(at.X, at.Z, 0.16f + 0.30f * hard, now);
            Splash(at, 0.10f, 1.3f + 2.4f * hard, 2 + (int)(9f * hard));
        }
        else
        {
            if (Bare) _prints.Leave(at.X, at.Z, 0.13f + 0.62f * w * w + 0.12f * hard, 0.022f + 0.040f * w, Silver(w), 0.15f + 0.85f * w, 3f + 24f * w, now);
            if (hard > 0.25f) _puffs.Raise(at + Vector3.Up * 0.05f, new Vector3(-speed.X, 0f, -speed.Z) * 0.10f + Vector3.Up * (0.35f + 0.5f * hard), 0.20f + 0.30f * hard, 0.12f + 0.30f * hard, 0.7f + 0.5f * hard, now);
        }
        if (w > 0.6f)
        {
            _eye.Shake(0.22f * Mathf.SmoothStep(0.6f, 1f, w) * hard);
            _controls.Rumble(0f, 0.22f * (w - 0.5f) * hard, 0.05f);
        }
    }

    private void Lands(Vector3 at, float impact, float w, float now)
    {
        // From a full jump it is about ten, and three times that is far.
        float force = Somebody.Landing(impact, w), hard = Somebody.Landing(impact, 1f);
        if (hard <= 0f) return;
        if (Wet(at))
        {
            _likeness.Tread(at.X, at.Z, 0.45f + 0.4f * force, now);
            Splash(at, 0.45f, 2.2f + 6f * force, 10 + (int)(70f * force));
        }
        else
        {
            if (force > 0.12f && Bare) _breaks.Leave(at.X, at.Z, 0.45f + 2.0f * force, 0.05f + 0.13f * force, Silver(w), 0.25f + 0.75f * force, 6f + 24f * w, now);
            _puffs.Ring(at, 4 + (int)(7f * force), 1.2f + 3.2f * force, 0.32f + 0.45f * force, 0.16f + 0.34f * force, 0.9f + 0.6f * force, now);
            if (Bare && force > 0.15f) _clods.Throw(at, 0.3f + 0.6f * force, (int)(26f * force), 3f + 5f * force, 0.05f + 0.10f * force, 0.4f * Silver(w), now);
        }
        _eye.Shake(0.15f + 0.55f * force);
        _controls.Rumble(0.25f * hard, 0.15f + 0.6f * force, 0.08f + 0.10f * force);
    }

    private void Slam(Vector3 at, float impact, float w, float now)
    {
        float force = Somebody.Slam(impact, w);
        if (Wet(at)) Splash(at, 0.8f + force, 4f + 7.5f * force, 50 + (int)(190f * force));
        else
        {
            if (Bare) _breaks.Leave(at.X, at.Z, 1.2f + 3.0f * force, 0.09f + 0.22f * force, Silver(w), 1f, 12f + 30f * w, now);
            _puffs.Ring(at, 9 + (int)(9f * force), 3.0f + 8f * force, 0.5f + 0.9f * force, 0.36f + 0.40f * force, 1.3f + 0.7f * force, now);
            // What rises over it stays longer than what runs away along the ground.
            _puffs.Ring(at, 3 + (int)(4f * force), 0.8f + 1.4f * force, 0.7f + 0.9f * force, 0.30f + 0.30f * force, 1.8f + 1.2f * force, now);
            if (Bare) _clods.Throw(at, 0.5f + 1.2f * force, 10 + (int)(50f * force), 5.5f + 8f * force, 0.09f + 0.19f * force, 0.25f * Silver(w), now);
        }
        _eye.Shake(0.45f + 0.55f * force);
        _controls.Rumble(0.4f, 0.5f + 0.5f * force, 0.16f + 0.18f * force);
    }

    /// <summary>A sinker has come down, or run into another.</summary>
    public void Knocked(in Knock k)
    {
        Vector3 at = k.At.Out();
        float now = _heavens.Now, near = 1f / (1f + 0.012f * (at - _who.Body.At.Out()).LengthSquared());
        if (k.Together)
        {
            _puffs.Ring(at, 3, 0.8f + 0.2f * k.Hard, 0.22f, 0.22f, 0.6f, now);
            _eye.Shake(0.22f * near * Mathf.Min(k.Hard / 6f, 1f));
            return;
        }
        float force = Mathf.Min(k.Hard / 24f, 1.4f) * (0.35f + 0.65f * k.Full) * (k.Radius / 1.6f);
        if (!k.Wet)
        {
            _breaks.Leave(at.X, at.Z, k.Radius * (1.35f + 1.3f * force), k.Radius * 0.85f, Silver(k.Spilled > 0 ? 1f : 0f), Mathf.Min(0.3f + force, 1f), 14f + 26f * force, now);
            _puffs.Ring(at, 8 + (int)(10f * Mathf.Min(force, 1f)), k.Radius * 1.4f + 5f * force, 0.45f * k.Radius + 0.6f * force, 0.24f + 0.3f * Mathf.Min(force, 1f), 1.2f + 0.6f * force, now);
            if (force > 0.08f) _clods.Throw(at, k.Radius, 6 + (int)(46f * Mathf.Min(force, 1.2f)), 3f + 7f * force, 0.06f + 0.16f * Mathf.Min(force, 1f), k.Spilled > 0 ? 0.4f : 0f, now);
        }
        _eye.Shake((0.18f + 0.75f * force) * near);
        _controls.Rumble(0.3f * force * near, 0.8f * force * near, 0.10f + 0.16f * force);
    }

    /// <summary>With one foot, from where it stands.</summary>
    private void Stamp(Vector3 at, float w, float now)
    {
        if (Wet(at)) Splash(at, 0.4f, 2.2f + 3f * w, 12 + (int)(26f * w));
        else
        {
            if (Bare) _breaks.Leave(at.X, at.Z, 0.5f + 1.1f * w, 0.05f + 0.06f * w, Silver(w), 0.4f + 0.6f * w, 6f + 20f * w, now);
            _puffs.Ring(at, 4 + (int)(4f * w), 1.3f + 2.2f * w, 0.30f + 0.25f * w, 0.16f + 0.22f * w, 0.9f, now);
            if (Bare && w > 0.3f) _clods.Throw(at, 0.35f, (int)(14f * w), 2.5f + 3f * w, 0.04f + 0.06f * w, 0.3f * Silver(w), now);
        }
        _eye.Shake(0.15f + 0.35f * w);
        _controls.Rumble(0.2f, 0.2f + 0.5f * w, 0.09f);
    }

    /// <summary>It pushes itself off and away.</summary>
    private void Push(Vector3 at, Vector3 speed, float w, float now)
    {
        Vector3 back = new Vector3(-speed.X, 0f, -speed.Z) * 0.16f;
        if (Wet(at)) Splash(at, 0.25f, 2f + 2f * w, 8 + (int)(14f * w));
        else for (int i = 0; i < 3; i++) _puffs.Raise(at + Vector3.Up * 0.05f, back * (0.5f + 0.4f * i) + Vector3.Up * (0.3f + 0.25f * i), 0.26f + 0.12f * w, 0.14f + 0.14f * w, 0.7f + 0.15f * i, now);
    }
}
