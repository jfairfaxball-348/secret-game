using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Look;
using SecretGame.Core.Play;
using SecretGame.Game.World;
using Num3 = System.Numerics.Vector3;

namespace SecretGame.Game.Play;

/// <summary>
/// What the coming and going of somebody looks and feels like: prints and cracks, dust, droplets, and how much of it is felt
/// in the hands and in the picture. Whoever is light leaves next to nothing. What it does to the land itself is up to <see cref="Somebody"/>. The same for the others, and for every blow
/// between any of them.
/// </summary>
public sealed partial class Traces : Node3D
{
    private readonly Heavens _heavens;
    private readonly Fray _fray;
    private readonly FoeView _foes;
    private readonly Somebody _who;
    private readonly Controls _controls;
    private readonly Onlooker _eye;
    private readonly Marks _prints, _breaks;
    private readonly Puffs _puffs;
    private readonly Clods _clods;
    private readonly Drops _drops;
    private readonly Likeness _likeness;
    private readonly Num3[] _dragged;
    private float _trail;
    private bool _brim;
    private int _sprays;

    /// <summary>How much what is in whoever is played stirs, 0 to 1: a blow has just found them, or one more would be too much.</summary>
    public float Stirs { get; private set; }

    public Traces(LandView view, Heavens heavens, Controls controls, Fray fray, FoeView foes, Onlooker eye, Likeness likeness)
    {
        (_heavens, _controls, _fray, _foes, _who, _eye, _likeness) = (heavens, controls, fray, foes, fray.Who, eye, likeness);
        _dragged = new Num3[Fray.Most];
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
        ShaderMaterial clod = Look("clod", 0);
        AddChild(_drops = new Drops(view.Seen, clod));
        AddChild(_clods = new Clods(view.Seen, _drops, clod));
    }

    /// <summary>They are on another land, and nobody has left anything on it yet.</summary>
    public void Forget()
    {
        foreach (Swarm all in (System.ReadOnlySpan<Swarm>)[_prints, _breaks, _puffs, _clods, _drops]) all.Forget();
        System.Array.Clear(_dragged);
        (_trail, Stirs, _brim) = (0f, 0f, false);
    }

    /// <summary>Call after every step of theirs.</summary>
    public void Step()
    {
        Body body = _who.Body;
        Bearing bearing = _who.Bearing;
        float w = body.Weight, now = _heavens.Now;
        Stirs = Mathf.Max(Stirs - Body.StepSeconds / 0.18f, 0.45f * Mathf.SmoothStep(0.86f, 0.93f, w) * (0.75f + 0.25f * Mathf.Sin(now * 11f)));
        // Trying to draw when full squeezes the silver up through the clay once.
        bool full = _who.Drawing > 0f && _who.Pouring == 0f && _who.Exchange.Weight >= 1f;
        if (full && !_brim)
        {
            Stirs = 1f;
            _controls.Rumble(0.05f, 0.28f, 0.11f);
        }
        _brim = full;
        foreach (Tale tale in _fray.News) Told(tale, now);
        foreach (Gout gout in _who.Exchange.Gouts) _drops.Fly(gout, now);
        foreach (Foe foe in _fray.Foes) if (foe.Mood != Mood.Gone || foe.Exchange.Gouts.Count > 0 || foe is Orrery) Others(foe, _foes[foe.Which], now);
        if (_who.Halts <= 0f) Swings(_who.Swing, now);
        if (bearing.Stepped >= 0) Tread(bearing.SteppedAt.Out(), bearing.SteppedHard, w, body.Speed.Out(), now);
        Tidings news = body.Tidings;
        if (news != Tidings.None)
        {
            Vector3 at = body.At.Out(), speed = body.Speed.Out();
            if ((news & Tidings.Slammed) != 0) Slam(at, body.Impact, w, now);
            else if ((news & Tidings.Landed) != 0) Lands(at, body.Impact, w, now);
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
        _drops.Send();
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
        Falls(at, Somebody.Slam(impact, w), w, Bare, now);
        float force = Somebody.Slam(impact, w);
        _eye.Shake(0.45f + 0.55f * force);
        _controls.Rumble(0.4f, 0.5f + 0.5f * force, 0.16f + 0.18f * force);
    }

    /// <summary>What it looks like when something as heavy as that comes down.</summary>
    /// <param name="bare">On the ground itself, and not on something that stands there.</param>
    private void Falls(Vector3 at, float force, float w, bool bare, float now)
    {
        if (Wet(at)) Splash(at, 0.8f + force, 4f + 7.5f * force, 50 + (int)(190f * force));
        else
        {
            if (bare) _breaks.Leave(at.X, at.Z, 1.2f + 3.0f * force, 0.09f + 0.22f * force, Silver(w), 1f, 12f + 30f * w, now);
            _puffs.Ring(at, 9 + (int)(9f * force), 3.0f + 8f * force, 0.5f + 0.9f * force, 0.36f + 0.40f * force, 1.3f + 0.7f * force, now);
            // What rises over it stays longer than what runs away along the ground.
            _puffs.Ring(at, 3 + (int)(4f * force), 0.8f + 1.4f * force, 0.7f + 0.9f * force, 0.30f + 0.30f * force, 1.8f + 1.2f * force, now);
            if (bare) _clods.Throw(at, 0.5f + 1.2f * force, 10 + (int)(50f * force), 5.5f + 8f * force, 0.09f + 0.19f * force, 0.25f * Silver(w), now);
        }
    }

    // ---- between them ----------------------------------------------------------------------------------

    /// <summary>What they swing comes down, or goes through fluid.</summary>
    private void Swings(Swing swing, float now)
    {
        if (!swing.Busy) return;
        Vector3 at = swing.Bob.Out();
        float w = swing.Weight;
        if (swing.Fell && swing.Now == Sweep.Over) Crack(at, w, now);
        if (swing.Stage != Stage.Flies || !Wet(at) || ++_sprays % 3 != 0 || at.Y - _who.Ground.GroundAt(at.X, at.Z) - _who.Ground.DepthAt(at.X, at.Z) > 1.1f) return;
        Splash(at, 0.15f + swing.Size, 2f + 3.5f * w, 2 + (int)(6f * w));
    }

    private float Near(Vector3 at) => 1f / (1f + 0.012f * (at - _who.Body.At.Out()).LengthSquared());

    private void Told(in Tale t, float now)
    {
        Vector3 at = t.At.Out(), way = t.Way.Out();
        bool mine = t.Who == Fray.Player;
        float near = Near(at), hard = t.Hard;
        Foe? foe = t.Who >= 0 ? _fray.Foes[t.Who] : null;
        Guise? guise = foe == null ? null : _foes[foe.Which];
        if (mine) Stirs = 1f;
        switch (t.What)
        {
            case What.Struck or What.Robbed:
                guise?.Flash(0.6f + 0.4f * hard);
                _clods.Chip(at, way, 0.15f, 0.15f, 3 + (int)(10f * hard), 4f + 5f * hard, 0.05f + 0.07f * hard, now);
                _puffs.Raise(at, way * 2.5f, 0.30f + 0.5f * hard, 0.22f + 0.2f * hard, 0.5f, now);
                _eye.Shake(mine ? 0.42f + 0.5f * hard : (0.16f + 0.42f * hard) * near);
                if (mine) _controls.Rumble(0.5f + 0.4f * hard, 0.5f + 0.5f * hard, 0.16f + 0.12f * hard);
                else if (t.By == Fray.Player) _controls.Rumble(0.25f + 0.4f * hard, 0.2f + 0.6f * hard, 0.06f + 0.07f * hard);
                break;
            case What.Given or What.Caught:
                // All of it has come over them, and a good part has gone in.
                guise?.Flash(0.8f);
                _drops.Burst(at, 0.35f, 22 + (int)(20f * hard), 5f, 0.10f, now);
                _puffs.Ring(at, 5, 2f, 0.25f, 0.24f, 0.5f, now);
                _eye.Shake(t.What == What.Caught ? 0.14f : 0.30f * near);
                if (mine) _controls.Rumble(0.2f, t.What == What.Caught ? 0.35f : 0.75f, 0.18f);
                break;
            case What.Rang:
                // Nothing went in, and a little of the clay flies back.
                guise?.Flash(0.25f);
                _clods.Chip(at, -way, 0.1f, 0.1f, 5, 5f, 0.045f, now);
                _puffs.Ring(at, 4, 1.8f, 0.20f, 0.22f, 0.4f, now);
                _eye.Shake(0.24f * near);
                if (t.By == Fray.Player) _controls.Rumble(0.6f, 0f, 0.05f);
                break;
            case What.Cheated:
                guise?.Flash(0.5f);
                _drops.Burst(at, 0.2f, 18, 5f, 0.07f, now);
                _eye.Shake(0.25f * near);
                _controls.Rumble(0.35f, 0.1f, 0.10f);
                break;
            case What.Wafted:
                for (int i = 0; i < 3; i++) _puffs.Raise(at + way * (0.2f * i), way * (3f + i), 0.35f, 0.16f, 0.55f, now);
                break;
            case What.CastOff:
                guise?.Flash(1f);
                _drops.Burst(at, 0.2f, 14, 6f, 0.08f, now);
                _clods.Chip(at, way, 0.2f, 0.3f, 12, 7f, 0.08f, now);
                _puffs.Ring(foe?.At.Out() ?? _who.Body.At.Out(), 9, 3.6f, 0.45f, 0.30f, 0.9f, now);
                _eye.Shake(mine ? 0.9f : 0.62f * near);
                _controls.Rumble(0.6f, mine ? 1f : 0.6f, mine ? 0.4f : 0.2f);
                break;
            case What.Broke:
                float wide = foe?.Wide ?? Somebody.Wide, tall = foe?.Tuning.Tall ?? Somebody.Tall;
                // Of somebody else nothing stays whole.
                _clods.Chip(at, Vector3.Zero, wide, 0.45f * tall, foe == null ? 14 : 50, 9f, 0.10f + 0.10f * wide, now);
                _drops.Burst(at, 0.6f * wide, 34, 10f, 0.10f + 0.06f * wide, now);
                _puffs.Ring(at, 10, 4.5f, 0.6f, 0.34f, 1.1f, now);
                _eye.Shake(mine ? 1f : 0.95f * near);
                _controls.Rumble(0.9f, 0.9f, 0.30f);
                break;
            case What.Woke:
                _breaks.Leave(at.X, at.Z, 1.9f, 0.55f, 0f, 0.8f, 24f, now);
                _puffs.Ring(at, 8, 1.7f, 0.5f, 0.30f, 1.4f, now);
                _clods.Throw(at, 0.6f, 24, 5f, 0.13f, 0f, now);
                _eye.Shake(0.30f * near);
                _controls.Rumble(0.1f * near, 0.35f * near, 0.25f);
                break;
            case What.Batted:
                // It was light, and it goes. A little of it stays here.
                _clods.Chip(at, way, 0.25f, 0.25f, 7, 7f, 0.06f, now);
                _puffs.Raise(at, way * 3f, 0.4f, 0.24f, 0.5f, now);
                _eye.Shake((0.18f + 0.25f * hard) * near);
                if (t.By == Fray.Player) _controls.Rumble(0.35f + 0.2f * hard, 0.3f, 0.08f);
                break;
            case What.Turned:
                // The thread has torn, and what was in it falls down.
                _drops.Burst(at, 0.35f, 9, 3.2f, 0.06f, now);
                if (mine) _controls.Rumble(0.18f, 0f, 0.05f);
                break;
            case What.Fell:
                Falls(at, 0.75f * hard, foe?.Weight ?? 0f, true, now);
                _eye.Shake((0.3f + 0.6f * hard) * near);
                _controls.Rumble(0.4f * near, hard * near, 0.2f);
                break;
        }
    }

    /// <summary>What one of the others leaves behind.</summary>
    private void Others(Foe foe, Guise guise, float now)
    {
        foreach (Gout gout in foe.Exchange.Gouts) _drops.Fly(gout, now);
        if (!foe.There && guise.Trod.Count == 0 || foe.Mood == Mood.Sleeps) return;
        float w = foe.Weight, near = Near(foe.At.Out());
        foreach (var (place, hard) in guise.Trod)
        {
            Vector3 at = place.Out();
            if (Wet(at)) { Splash(at, 0.10f + 0.15f * hard, 1.3f + 2.6f * hard, 2 + (int)(9f * hard)); continue; }
            _prints.Leave(at.X, at.Z, 0.16f + 0.75f * hard, 0.03f + 0.10f * hard, Silver(w) * 0.6f, 0.2f + 0.8f * hard, 5f + 18f * hard, now);
            if (hard > 0.15f) _puffs.Raise(at + Vector3.Up * 0.05f, Vector3.Up * (0.3f + 0.6f * hard), 0.18f + 0.45f * hard, 0.12f + 0.28f * hard, 0.6f + 0.6f * hard, now);
            if (hard > 0.55f) { _eye.Shake(0.30f * hard * near); _controls.Rumble(0f, 0.25f * hard * near, 0.06f); }
        }
        if (foe.Bulk.Impact > 3f && !Wet(foe.At.Out())) _puffs.Ring(foe.At.Out(), 5, 1.4f + 0.2f * foe.Bulk.Impact, 0.35f, 0.24f, 0.8f, now);
        if (foe is Sounder g && g.Cut == Cut.Score && g.Mood is Mood.Gathers or Mood.Strikes)
        {
            Num3 along = g.Mood == Mood.Strikes ? g.Tip : g.SweepAt(g.Tell);
            if (Num3.Distance(along, _dragged[g.Which]) > 0.62f)
            {
                _dragged[g.Which] = along;
                if (Wet(along.Out())) Splash(along.Out(), 0.4f, 1.4f, 5);
                else _puffs.Raise(along.Out(), Vector3.Up * 0.6f, 0.46f, 0.3f, 0.56f, now);
            }
            return;
        }
        if (foe.Kind != Kind.Toller || foe.Mood is Mood.Gathers or Mood.Strikes or Mood.Adrift) return;
        // Its head ploughs along behind it.
        Num3 tip = foe.Tip;
        if (Num3.Distance(tip, _dragged[foe.Which]) < 0.55f) return;
        _dragged[foe.Which] = tip;
        if (Wet(tip.Out())) { Splash(tip.Out(), 0.3f, 2f, 4); return; }
        _prints.Leave(tip.X, tip.Z, 0.55f, 0.16f, 0f, 0.35f, 16f, now);
        _puffs.Raise(tip.Out() + Vector3.Down * 0.25f, Vector3.Up * 0.4f, 0.32f, 0.18f, 0.9f, now);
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

    /// <summary>What was swung over the head comes down.</summary>
    private void Crack(Vector3 at, float w, float now)
    {
        if (Wet(at)) Splash(at, 0.4f + 0.3f * w, 2.6f + 4.5f * w, 14 + (int)(60f * w));
        else if (_who.Ground.Has(at.X, at.Z) && at.Y - _who.Ground.GroundAt(at.X, at.Z) < 1.2f)
        {
            _breaks.Leave(at.X, at.Z, 0.7f + 1.7f * w, 0.06f + 0.13f * w, Silver(w), 0.5f + 0.5f * w, 6f + 20f * w, now);
            _puffs.Ring(at, 5 + (int)(5f * w), 1.8f + 3.4f * w, 0.32f + 0.34f * w, 0.18f + 0.26f * w, 0.9f + 0.4f * w, now);
            _clods.Throw(at, 0.25f + 0.3f * w, 5 + (int)(26f * w), 3.2f + 5f * w, 0.05f + 0.10f * w, 0.3f * Silver(w), now);
        }
        else return;
        _eye.Shake(0.20f + 0.45f * w);
        _controls.Rumble(0.25f, 0.25f + 0.6f * w, 0.09f + 0.08f * w);
    }

    /// <summary>It pushes itself off and away.</summary>
    private void Push(Vector3 at, Vector3 speed, float w, float now)
    {
        Vector3 back = new Vector3(-speed.X, 0f, -speed.Z) * 0.16f;
        if (Wet(at)) Splash(at, 0.25f, 2f + 2f * w, 8 + (int)(14f * w));
        else for (int i = 0; i < 3; i++) _puffs.Raise(at + Vector3.Up * 0.05f, back * (0.5f + 0.4f * i) + Vector3.Up * (0.3f + 0.25f * i), 0.26f + 0.12f * w, 0.14f + 0.14f * w, 0.7f + 0.15f * i, now);
    }
}
