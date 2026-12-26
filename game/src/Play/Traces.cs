using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>
/// What somebody does to everything around them as they come and go: prints and cracks, dust, droplets, a push on the fluid, and how much of it is felt
/// in the hands and in the picture. Whoever is light leaves next to nothing.
/// </summary>
public sealed partial class Traces : Node3D
{
    private readonly LandView _view;
    private readonly Heavens _heavens;
    private readonly Exchange _exchange;
    private readonly Controls _controls;
    private readonly Onlooker _eye;
    private readonly Marks _prints, _breaks;
    private readonly Puffs _puffs;
    private readonly Likeness _likeness;
    private float _trail;

    public Traces(LandView view, Heavens heavens, Controls controls, Exchange exchange, Onlooker eye, Likeness likeness)
    {
        (_view, _heavens, _controls, _exchange, _eye, _likeness) = (view, heavens, controls, exchange, eye, likeness);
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
    }

    /// <summary>Call after every step of the body.</summary>
    public void Step(Body body, Bearing bearing)
    {
        float w = body.Weight, now = _heavens.Now;
        if (bearing.Stepped >= 0) Tread(bearing.SteppedAt.Out(), bearing.SteppedHard, w, body.Speed.Out(), now);
        Tidings news = body.Tidings;
        if (news != Tidings.None)
        {
            Vector3 at = body.At.Out(), speed = body.Speed.Out();
            if ((news & Tidings.Slammed) != 0) Slam(at, body.Impact, w, now);
            else if ((news & Tidings.Landed) != 0) Land(at, body.Impact, w, now);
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
        if (Wet(here)) { _exchange.Splash(Flat(here), 0.35f, 1.2f + 0.16f * fast, 2 + (int)(fast * 0.35f)); _exchange.Press(Flat(here), 0.8f, 0.05f + 0.012f * fast, 1); }
        else
        {
            _prints.Leave(here.X, here.Z, 0.22f + 0.30f * w, 0.05f + 0.05f * w, Silver(w) * 0.7f, 0.3f + 0.7f * w, 4f + 12f * w, now);
            if (fast > 5f) _puffs.Raise(here + Vector3.Up * 0.08f, along * 0.25f + Vector3.Up * (0.5f + 0.05f * fast), 0.30f + 0.02f * fast, 0.20f + 0.25f * w, 0.9f, now);
        }
    }

    /// <summary>Call once a frame.</summary>
    public void Send()
    {
        _prints.Send();
        _breaks.Send();
        _puffs.Send();
    }

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
    private bool Wet(Vector3 at) => _view.Seen.Has(at.X, at.Z) && _view.Seen.DepthAt(at.X, at.Z) > 0.035f;
    /// <summary>Only whoever is more than half full leaks.</summary>
    private static float Silver(float weight) => Mathf.SmoothStep(0.42f, 1f, weight);

    private void Tread(Vector3 at, float hard, float w, Vector3 speed, float now)
    {
        if (Wet(at))
        {
            _likeness.Tread(at.X, at.Z, 0.16f + 0.30f * hard, now);
            _exchange.Splash(Flat(at), 0.10f, 1.3f + 2.4f * hard, 2 + (int)(9f * hard));
            _exchange.Press(Flat(at), 0.55f, 0.04f + 0.30f * hard * (0.3f + w), 2);
        }
        else
        {
            _prints.Leave(at.X, at.Z, 0.13f + 0.62f * w * w + 0.12f * hard, 0.022f + 0.040f * w, Silver(w), 0.15f + 0.85f * w, 3f + 24f * w, now);
            if (hard > 0.25f) _puffs.Raise(at + Vector3.Up * 0.05f, new Vector3(-speed.X, 0f, -speed.Z) * 0.10f + Vector3.Up * (0.35f + 0.5f * hard), 0.20f + 0.30f * hard, 0.12f + 0.30f * hard, 0.7f + 0.5f * hard, now);
        }
        if (w > 0.6f)
        {
            _eye.Shake(0.22f * Mathf.SmoothStep(0.6f, 1f, w) * hard);
            _controls.Rumble(0f, 0.22f * (w - 0.5f) * hard, 0.05f);
        }
    }

    private void Land(Vector3 at, float impact, float w, float now)
    {
        // A step down is nothing. From a full jump it is about ten, and three times that is far.
        float hard = Mathf.Clamp((impact - 4f) / 26f, 0f, 1f);
        if (hard <= 0f) return;
        float force = hard * (0.30f + 0.70f * w);
        if (Wet(at))
        {
            _likeness.Tread(at.X, at.Z, 0.45f + 0.4f * force, now);
            _exchange.Splash(Flat(at), 0.45f, 2.2f + 6f * force, 10 + (int)(70f * force));
            _exchange.Press(Flat(at), 0.8f + 1.1f * force, 0.3f + 3.2f * force, 3);
        }
        else
        {
            if (force > 0.12f) _breaks.Leave(at.X, at.Z, 0.45f + 2.0f * force, 0.05f + 0.13f * force, Silver(w), 0.25f + 0.75f * force, 6f + 24f * w, now);
            _puffs.Ring(at, 4 + (int)(7f * force), 1.2f + 3.2f * force, 0.32f + 0.45f * force, 0.16f + 0.34f * force, 0.9f + 0.6f * force, now);
        }
        _eye.Shake(0.15f + 0.55f * force);
        _controls.Rumble(0.25f * hard, 0.15f + 0.6f * force, 0.08f + 0.10f * force);
    }

    private void Slam(Vector3 at, float impact, float w, float now)
    {
        float force = Mathf.Clamp(impact / 57f, 0.3f, 1f) * (0.40f + 0.60f * w);
        if (Wet(at)) _exchange.Splash(Flat(at), 0.8f + force, 4f + 7.5f * force, 50 + (int)(190f * force));
        else
        {
            _breaks.Leave(at.X, at.Z, 1.2f + 3.0f * force, 0.09f + 0.22f * force, Silver(w), 1f, 12f + 30f * w, now);
            _puffs.Ring(at, 9 + (int)(9f * force), 2.6f + 6.5f * force, 0.5f + 0.8f * force, 0.28f + 0.35f * force, 1.3f + 0.7f * force, now);
        }
        // Fluid that stands near by is thrown back too, even if the place itself is dry.
        _exchange.Press(Flat(at), 1.5f + 2.6f * force, 1.6f + 9f * force, 5);
        _eye.Shake(0.45f + 0.55f * force);
        _controls.Rumble(0.4f, 0.5f + 0.5f * force, 0.16f + 0.18f * force);
    }

    /// <summary>With one foot, from where it stands.</summary>
    private void Stamp(Vector3 at, float w, float now)
    {
        if (Wet(at)) _exchange.Splash(Flat(at), 0.4f, 2.2f + 3f * w, 12 + (int)(26f * w));
        else
        {
            _breaks.Leave(at.X, at.Z, 0.5f + 1.1f * w, 0.05f + 0.06f * w, Silver(w), 0.4f + 0.6f * w, 6f + 20f * w, now);
            _puffs.Ring(at, 4 + (int)(4f * w), 1.3f + 2.2f * w, 0.30f + 0.25f * w, 0.16f + 0.22f * w, 0.9f, now);
        }
        _exchange.Press(Flat(at), 0.9f + 1.1f * w, 0.6f + 3f * w, 3);
        _eye.Shake(0.15f + 0.35f * w);
        _controls.Rumble(0.2f, 0.2f + 0.5f * w, 0.09f);
    }

    /// <summary>It pushes itself off and away.</summary>
    private void Push(Vector3 at, Vector3 speed, float w, float now)
    {
        Vector3 back = new Vector3(-speed.X, 0f, -speed.Z) * 0.16f;
        if (Wet(at))
        {
            _exchange.Splash(Flat(at), 0.25f, 2f + 2f * w, 8 + (int)(14f * w));
            _exchange.Press(Flat(at), 0.7f, 0.25f + 0.6f * w, 2);
        }
        else for (int i = 0; i < 3; i++) _puffs.Raise(at + Vector3.Up * 0.05f, back * (0.5f + 0.4f * i) + Vector3.Up * (0.3f + 0.25f * i), 0.26f + 0.12f * w, 0.14f + 0.14f * w, 0.7f + 0.15f * i, now);
    }
}
