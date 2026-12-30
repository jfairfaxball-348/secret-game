using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

public sealed partial class Origin
{
    // The last of the hollow things in the air leaks. Part falls directly below
    // it and part follows the end of the line across the ground. The two hands
    // work it loose. The very same weight can pass through both more than once.
    private long _full, _left, _called;
    private float _before, _swell;
    private Vector2 _bank;
    private int _showers, _alone;
    public bool Quiet => _full > 0 && Turn == 0;
    private const int AloneSteps = 120 * 8;
    public bool Alone => Quiet || _alone > 0;
    public bool Revealing => _alone > AloneSteps - 150;
    public bool Rose => Turn > 0 && _alone <= AloneSteps - 116;
    public int Turn { get; private set; }
    public int Steps { get; private set; }
    public Vector2 High { get; private set; }
    public Vector2 Trickle { get; private set; }
    public float Left => _full > 0 ? (float)_left / _full : 0f;
    public float Swell => _swell;
    public float Time => Steps * Body.StepSeconds;
    public float Beat => _showers * Body.StepSeconds;
    public bool MovingOn { get; private set; }
    public bool Poured { get; private set; }
    public bool Drew { get; private set; }
    public Vector2? WakesAt { get; private set; }

    public void Bank(Land land, Vector2 bank, float facing, Vector2 high, float weight)
    {
        (_bank, High, _before) = (bank, high, weight);
        Trickle = bank + new Vector2(MathF.Sin(facing), MathF.Cos(facing)) * 9.5f;
        if (!land.Has(Trickle.X, Trickle.Y)) Trickle = Vector2.Lerp(bank, Trickle, 0.36f);
        _left = _full = land.Grid.UnitsOf(375);
    }

    internal void Leave()
    {
        _left = _full = _called = _alone = 0;
        WakesAt = null;
    }

    // HandOver is between steps. No one on the worker reads the origin. Count only
    // what the actual ground took. Water that reaches a rim is ordinary spill.
    internal void Rain(Land land)
    {
        if (!Quiet || Steps == 0 || _left == 0) return;
        float near = Math.Clamp(1f - Vector2.DistanceSquared(_bank, High) / 196f, 0f, 1f);
        float pulse = Beat is > 0.7f and < 3.2f ? 1.18f : 0.28f;
        long baseRate = land.PerStep(pulse + 0.26f * near);
        long extra = Math.Min(_called, land.PerStep(2.8f));
        _called -= extra;
        long units = Math.Min(_left, baseRate + extra);
        long top = units / 4;
        long Pour(Vector2 p, long n) => land.Grid.Pour(land.CellX(p.X), land.CellY(p.Y), 0.82f / land.Grid.Settings.CellSize, n);
        long added = Pour(High, top) + Pour(Trickle, units - top);
        _left -= added;
        land.SprungUnits += added;
    }

    internal void Stir(Fray fray, SeenLand seen, Onlooker? eye)
    {
        if (_alone > 0) _alone--;
        if (!Quiet || Aloft) return;
        var who = fray.Who;
        Body body = who.Body;
        if (Steps == 0 && !body.OnGround) return;
        Steps++;
        Vector2 here = new(body.At.X, body.At.Z);
        float change = who.Exchange.Weight - _before;
        _before = who.Exchange.Weight;
        _swell *= 0.991f;
        if (change < 0 && who.Pouring > 0 || change > 0 && who.Drawing > 0)
        {
            _swell = 1f;
            _called += (long)(who.Exchange.Capacity * 0.12 * Math.Abs(change));
            if (change < 0) Poured = true;
            else Drew = true;
        }
        if (!MovingOn && Vector2.DistanceSquared(here, _bank) > 14f) MovingOn = true;
        // The first trickle is beyond the hanging pot, exactly where a walker goes.
        // Later, stay at each place for a whole pulse. A successful pour finds
        // the next one. Otherwise the drops reach back towards their source.
        if (++_showers >= 120 * 10 || Vector2.DistanceSquared(here, Trickle) > 16f * 16f)
        {
            _showers = 0;
            Vector2 to = High - here;
            if (to.LengthSquared() < 16f) to = body.Ahead;
            Vector2 wanted = here + Vector2.Normalize(to) * 5.7f;
            if (who.Pouring > 0) wanted = new(who.Aim.Place.X, who.Aim.Place.Z);
            for (int i = 0; i < 6 && !seen.Has(wanted.X, wanted.Y); i++)
                wanted = Vector2.Lerp(here, wanted, 0.63f);
            if (seen.Has(wanted.X, wanted.Y)) Trickle = wanted;
        }
        if (MovingOn) _bank = here;
        if (_left != 0 || !body.OnGround || body.Losing || body.Lost > 0f || fray.Foes.Count == 0) return;
        // What rises takes the first sleeper's actual vessel. Favour wet ground
        // in front, where the invitation to use the hands has just been.
        // Near a cliff, the way the body faces need not be the way we are
        // looking. Require a second clear path, from the actual eye.
        Vector2 ahead = eye?.Ahead ?? body.Ahead;
        Vector2 right = new(-ahead.Y, ahead.X);
        float best = float.NegativeInfinity;
        for (int i = 0; i < 64; i++)
        {
            float d = 4.3f + 0.95f * (i % 4);
            float a = (i / 4) * MathF.Tau / 16;
            Vector2 way = ahead * MathF.Cos(a) + right * MathF.Sin(a);
            Vector2 p = here + d * way;
            if (!seen.Has(p.X, p.Y) || !seen.Has(p.X + way.X, p.Y + way.Y)) continue;
            float h = seen.GroundAt(p.X, p.Y), wet = seen.DepthAt(p.X, p.Y);
            if (Math.Abs(h - body.At.Y) > 2.4f || wet > 0.4f) continue;
            var (x, z) = seen.SlopeAt(p.X, p.Y);
            if (x * x + z * z > 0.52f) continue;
            float score = 2f * Math.Min(0.3f, wet) - 0.08f * Vector2.Distance(p, Trickle) - 0.1f * Math.Abs(6f - d);
            score += 0.48f * Vector2.Dot(way, body.Ahead) + 0.36f * Vector2.Dot(way, ahead)
                + 0.65f * Math.Abs(Vector2.Dot(way, right)) - 0.15f * Math.Abs(body.At.Y - h);
            if (score <= best) continue;
            if (eye != null)
            {
                Vector3 middle = new(p.X, h + 0.65f, p.Y);
                Vector3 aim = Vector3.Normalize(eye.Target - eye.Eye);
                Vector3 off = middle - eye.Eye;
                float depth = Vector3.Dot(aim, off);
                Vector3 side = new(right.X, 0f, right.Y);
                if (depth < 4 || Math.Abs(Vector3.Dot(off, side)) > depth * 0.46f ||
                    Math.Abs(Vector3.Dot(off, Vector3.Cross(side, aim))) > depth * 0.3f ||
                    !seen.ClearTo(eye.Eye, middle)) continue;
            }
            bool clear = true;
            for (int j = 0; j < seen.Sinkers; j++)
            {
                var one = seen.SinkerAt(j);
                if (!one.Gone && Vector2.Distance(p, new(one.At.X, one.At.Z)) < one.Radius + 1.45f) clear = false;
            }
            for (int j = 1; j < 6; j++)
            {
                Vector2 part = Vector2.Lerp(here, p, j / 6f);
                if (seen.GroundAt(part.X, part.Y) > Math.Max(body.At.Y, h) + 0.6f) clear = false;
            }
            if (clear) (best, WakesAt) = (score, p);
        }
        if (WakesAt is not { } at) return;
        Turn = Steps;
        _alone = AloneSteps;
        Foe first = fray.Foes[0];
        first.Emerge(fray, at, MathF.Atan2(here.X - at.X, here.Y - at.Y));
    }

    private void KeepRain(Fields s)
    {
        _full = s.Value(_full); _left = s.Value(_left); _called = s.Value(_called);
        _before = s.Value(_before); _swell = s.Value(_swell); _bank = s.Value(_bank);
        _showers = s.Value(_showers); _alone = s.Value(_alone);
        Turn = s.Value(Turn); Steps = s.Value(Steps); High = s.Value(High); Trickle = s.Value(Trickle);
        MovingOn = s.Value(MovingOn); Poured = s.Value(Poured); Drew = s.Value(Drew);
        WakesAt = s.Value(WakesAt);
        if (_left < 0 || _left > _full || _called < 0 || Steps < 0 || Turn < 0)
            throw new InvalidDataException("Bad first spring.");
    }
}
