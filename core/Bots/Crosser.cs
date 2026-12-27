using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Util;

namespace SecretGame.Core.Bots;

/// <summary>
/// Goes from where it is to a place, as somebody would who has never been here: straight on, looking only a few steps ahead, jumping at what is
/// too high, and trying another way when it gets nowhere. When nothing helps for a long time it lets go of some of its weight, because whoever is lighter
/// gets higher. It has the same buttons as a person and is as slow to react, and it knows no paths.
/// So if it ever cannot get out of somewhere, neither could a person who does not think long about it. Only on lands with bays and holes it is given a <see cref="Guide"/>.
/// </summary>
public sealed class Crosser
{
    /// <summary>It looks up and changes its mind so many steps apart: a tenth of a second.</summary>
    private const int Reaction = 12;

    private readonly Rng _start;
    private Rng _rng;
    private Wish _wish;
    private Vector2 _detour;
    private int _steps, _detourFor, _jumpFor, _restFor, _tries, _noNearer, _pourFor;
    private float _nearest, _before;

    public Vector2 Goal { get; set; }
    /// <summary>Who tells it which way to go, if anybody does.</summary>
    public Guide? Guide { get; private set; }
    /// <summary>How often it got nowhere for a while and had to try something else.</summary>
    public int Detours { get; private set; }
    /// <summary>How often it saw no other way than to let go of some weight.</summary>
    public int Pours { get; private set; }

    public Crosser(ulong seed) => _rng = _start = Rng.For(seed, "crosser");

    public void Begin(Vector2 goal, Guide? guide = null)
    {
        (Goal, Guide) = (goal, guide);
        (_steps, _detourFor, _jumpFor, _restFor, _tries, Detours) = (0, 0, 0, 0, 0, 0);
        (_noNearer, _pourFor, _nearest, Pours) = (0, 0, float.MaxValue, 0);
        _wish = default;
    }

    public Wish Decide(Body body, IGround ground)
    {
        var at = new Vector2(body.At.X, body.At.Z);
        bool looks = _steps++ % Reaction == 0;
        if (!looks) return _wish = _wish.Again;

        Vector2 to = Goal - at;
        float far = to.Length();
        bool leaps = false;
        if (Guide != null && far > 1.5f && Guide.Far(at) is var left && left < 1e6f) (to, far) = (Guide.Toward(at, out leaps), MathF.Max(left, far));
        Vector2 way = to.LengthSquared() > 1e-6f ? Vector2.Normalize(to) : Vector2.UnitY;
        if (_steps == 1) _before = far;
        // For a quarter of a minute it has been no nearer than before.
        if (far < _nearest - 1f) (_nearest, _noNearer) = (far, 0);
        else if (++_noNearer > 150 && body.Weight > 0.05f)
        {
            (_noNearer, _pourFor) = (60, 9);
            Pours++;
        }
        if (_pourFor > 0) _pourFor--;
        // Every second and a half: has it come any nearer than a step or two?
        if (_steps % (15 * Reaction) == 1 && _steps > 1)
        {
            if (_before - far < 1.2f && far > 2f)
            {
                Detours++;
                _tries++;
                float turn = _rng.Range(0.5f, 1.2f + 0.25f * Math.Min(_tries, 6)) * (_rng.Chance(0.5f) ? 1f : -1f);
                var (sin, cos) = MathF.SinCos(turn);
                _detour = new Vector2(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos);
                _detourFor = 6 + _rng.Next(6 + 3 * Math.Min(_tries, 6));
            }
            else _tries = 0;
            _before = far;
        }
        if (_detourFor > 0) { _detourFor--; way = _detour; }

        // What is in front: how much higher the ground is one, two and four steps on.
        float Up(float metres)
        {
            Vector2 there = at + way * metres;
            return ground.Has(there.X, there.Y) ? ground.GroundAt(there.X, there.Y) - body.At.Y : -99f;
        }
        float near = MathF.Max(Up(0.8f), Up(1.6f)), grip = body.Tuning.Grip.At(body.Weight);
        // It does not walk off the edge of the land.
        if (Up(2.5f) < -90f) way = ground.Inwards(at.X + 2.5f * way.X, at.Y + 2.5f * way.Y);

        var held = Deeds.None;
        var pressed = Deeds.None;
        if (_restFor > 0) _restFor--;
        if (_jumpFor > 0) { _jumpFor--; held |= Deeds.Jump; }
        else if (_restFor == 0 && body.OnGround && (leaps || near > 1.6f * MathF.Min(grip, 1.8f) * 0.8f || body.Losing || _detourFor > 0 && _rng.Chance(0.4f)))
        {
            pressed |= Deeds.Jump;
            held |= Deeds.Jump;
            _jumpFor = 5 + _rng.Next(6);
            _restFor = _jumpFor + 2;
        }
        // The light ones let themselves be carried over whatever lies below.
        if (body.Hanging && far > 6f && Up(3f) > -8f && Up(3f) < 1f) held |= Deeds.Jump;
        return _wish = new Wish(way * (far < 1.5f ? MathF.Max(far / 1.5f, 0.35f) : 1f), held, pressed, _pourFor > 0 ? 1f : 0f);
    }

    /// <summary>Starts again with the same luck.</summary>
    public void Reset() => _rng = _start;
}
