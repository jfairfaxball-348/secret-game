using System;
using Godot;
using SecretGame.Core.Play;

namespace SecretGame.Game.Play;

/// <summary>
/// Those who are one. No two of the others are alike, and no two of these differ. A thread leads from every head to a knot above their pool, and where they can be heard pins stand in the
/// fluid. All of it turns together, and stops together. Where somebody has just come down hard the knot falls, and they stand about like things that were put down.
/// </summary>
public sealed partial class SiltView
{
    private const int Pins = 640;

    /// <summary>What the eye needs to know of a bank from picture to picture. Nothing depends on it.</summary>
    private struct Risen
    {
        public House? Owner;
        public float Up;
        public Vector3 Knot;
    }

    private readonly Risen[] _risen = new Risen[Silts.Most];
    private double _clock;
    private int _nods, _shakes, _ticks;
    private float _right, _wrong;
    private Gesture _does;
    private bool _one;
    /// <summary>How far the gesture is, how far it reaches, and what it does to everybody: how high they go, how low they bow, and how tall the pins stand.</summary>
    private float _phase, _reach, _hop, _bend, _tall, _turned, _breath, _waits;
    private Vector3 _feet, _crown;

    private static float Ease(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Once a picture, before anybody is drawn.</summary>
    private void Attend(Silts all, float share)
    {
        Choir choir = all.Choir;
        double now = (all.Ticks + share) / 120.0;
        float dt = (float)Math.Clamp(now - _clock, 0, 0.1);
        bool other = now < _clock || now > _clock + 1;
        _clock = now;
        _right = MathF.Max(0f, _right - dt * 1.1f);
        _wrong = MathF.Max(0f, _wrong - dt * 1.3f);
        if (!other && choir.Nods > _nods) _right = 1f;
        if (!other && choir.Shakes > _shakes) _wrong = 1f;
        (_nods, _shakes, _ticks) = (choir.Nods, choir.Shakes, all.Ticks);
        _turned = Choir.Turned(all.Ticks, share);
        _breath = MathF.Exp(-(all.Ticks % Choir.Beat + share) / 34f);
        _does = choir.Does;
        _phase = _does == Gesture.None ? 0f : Math.Clamp((choir.Since + share) / Choir.Shows, 0f, 1f);
        _waits = _does == Gesture.None || _one ? 0f : Ease(Choir.Shows, Choir.Shows + 30, choir.Since + share);
        _reach = MathF.Sin(MathF.PI * _phase);
        // Up, and then down harder than anything falls.
        float falls = Ease(0.42f, 0.5f, _phase), back = Ease(0.72f, 1f, _phase);
        (_hop, _bend, _tall) = _does switch
        {
            Gesture.Leap => (1.15f * _reach * (2f - _reach), 0f, 1f + 0.9f * _reach),
            Gesture.Stamp => (0.55f * Ease(0.1f, 0.36f, _phase) * (1f - falls), 1.5f * falls * (1f - back), 1f - 0.86f * falls * (1f - back)),
            Gesture.Pour => (0f, 0.55f * _reach, 1f - 0.25f * _reach),
            Gesture.Draw => (0f, 1.15f * _reach, 1f + 0.3f * _reach),
            _ => (0f, 0f, 1f - 0.22f * _breath),
        };
        for (int i = 0; i < _risen.Length; i++)
        {
            House? b = i < all.Banks.Count ? all.Banks[i] : null;
            ref Risen r = ref _risen[i];
            if (r.Owner != b || other) r = new Risen { Owner = b, Up = b is { Sings: true, Sung: > 480, Hushed: false } ? 1f : 0f };
            if (b == null) continue;
            r.Up = Math.Clamp(r.Up + (b.Hushed ? -dt / 0.7f : b.Sings ? dt / 4f : -dt / 1.6f), 0f, 1f);
            var middle = System.Numerics.Vector2.Lerp(b.Home, b.Pool, 0.5f);
            float stamps = 2.1f * falls * (1f - back);
            float high = 0.2f + Ease(0f, 1f, r.Up) * (4.5f + (_does == Gesture.Stamp ? 1.3f * _hop - stamps : 1.2f * _hop) + 0.12f * _breath);
            r.Knot = Foot(middle.X, middle.Y) + Up * high;
            if (_wrong > 0f) r.Knot += Vector3.Right * (MathF.Sin((float)(now * 71.0)) * 0.22f * _wrong * _wrong);
        }
    }

    /// <summary>A thread is never thinner than what can be seen from there. Below the best quality the picture has fewer pixels, and whatever is thinner than one of them comes out as a row of dots.</summary>
    private float Thin(Vector3 at, Vector3 eye, float least, float share) => MathF.Max(least, MathF.Max(share, 0.6f * _grain) * at.DistanceTo(eye));

    /// <summary>How large a pixel of the picture is, one metre away.</summary>
    private float _grain;

    private void Thread(Vector3 from, Vector3 to, Vector3 eye, float sags, int parts, float seam)
    {
        Vector3 last = from;
        for (int k = 1; k <= parts; k++)
        {
            float t = k / (float)parts;
            Vector3 next = from.Lerp(to, t) - Up * (sags * 4f * t * (1f - t));
            Stem(last, next, Thin(next, eye, 0.006f, 0.00062f), 1f, 0.96f, seam);
            last = next;
        }
    }

    private void Sing(in Silt a, House b, int i, float blend, Vector3 eye, in Risen r)
    {
        var p = System.Numerics.Vector2.Lerp(a.Was, a.At, blend);
        float time = a.Age + blend, s = 1.14f * Math.Clamp(time * 0.098f, 0.04f, 1f);
        bool digs = i >= 20 && b.Digs != null, alone = b.Hushed;
        float hop = _hop, bend = _bend;
        if (alone) (hop, bend) = (0f, 0.75f);
        // The blow falls with the beat.
        else if (digs && _does == Gesture.None)
        {
            float q = (_ticks % Choir.Beat) / (float)Choir.Beat;
            (hop, bend) = (0.16f * Ease(0.72f, 0.96f, q), q < 0.2f ? 1.4f * (1f - q * 5f) : 0f);
        }
        var at = new Vector3(p.X, Mathf.Lerp(a.Before, a.Height, blend) + hop, p.Y);
        var front = Along(digs || alone ? a.Facing : _turned);
        // They wait, and all of them look the same way.
        if (_waits > 0f && !digs && !alone)
        {
            var to = new Vector3(_feet.X - at.X, 0f, _feet.Z - at.Z);
            if (to.LengthSquared() > 0.04f) front = front.Slerp(to.Normalized(), _waits).Normalized();
        }
        if (_wrong > 0f) at += Vector3.Right * (MathF.Sin(time * 3.1f) * 0.05f * _wrong);
        var waist = at + Up * (0.16f * s);
        var chest = waist + (Up * (0.16f - 0.09f * bend) + front * (0.12f * bend)) * s;
        var head = chest + (Up * 0.062f + front * (0.03f * bend)) * s;
        float distance = at.DistanceSquaredTo(eye);
        if (distance > 31 * 31)
        {
            Pot(at, 0.058f * s, 0.32f * s, 0.7f, 0.95f);
            Pot(head - Up * (0.04f * s), 0.05f * s, 0.1f * s, 0.8f, 0.97f);
        }
        else
        {
            var right = Up.Cross(front);
            Stem(at, waist, 0.044f * s, 1.15f, 0.93f);
            Stem(waist, chest, 0.056f * s, 0.7f, 0.95f);
            Pot(head - Up * (0.036f * s), 0.046f * s, 0.096f * s, 0.78f, 0.98f);
            float lift = alone ? 0f : _does switch
            {
                Gesture.Pour => 0.24f * _reach, Gesture.Draw => 0.1f + 0.12f * _reach - 0.2f * _phase,
                Gesture.Leap => 0.3f * _reach, Gesture.Stamp => 0.28f * (1f - Ease(0.42f, 0.5f, _phase)), _ => 0f
            };
            for (int side = -1; side <= 1; side += 2)
            {
                if (_does == Gesture.Pour && side < 0 && !alone) lift = 0f;
                var shoulder = chest + right * (0.05f * s * side);
                var hand = shoulder + (Up * (lift - 0.12f) + front * (0.75f * MathF.Abs(lift)) + right * (side * 0.02f)) * s;
                Stem(shoulder, hand, 0.016f * s, 0.8f, 0.94f);
                if (_does == Gesture.Pour && !alone) lift = 0.24f * _reach;
            }
        }
        if (r.Up > 0.02f) Thread(head + Up * (0.05f * s), r.Knot, eye, 0.028f * head.DistanceTo(r.Knot), distance < 24 * 24 ? 4 : 2, 0.05f + 0.5f * _right);
    }

    /// <summary>The knot says it as well, and can be seen from farther away.</summary>
    private void Knot(House b, in Risen r, Choir choir, Vector3 eye)
    {
        float up = Ease(0f, 1f, r.Up);
        int lit = _one ? Choir.Asks : choir.Answers;
        for (int k = 0; k < 3; k++)
        {
            float wide = (0.3f + 0.17f * k) * up;
            Vector3 axis = Along(_turned + k * 2.094f), side = Up.Cross(axis);
            Vector3 across = (axis * 0.94f + Up * 0.34f) * wide, tall = (Up * 0.94f - axis * 0.34f).Lerp(side, 0.82f).Normalized() * wide;
            Hoop(r.Knot, across, tall, Thin(r.Knot, eye, 0.021f, 0.0008f), 0.94f, k < lit ? 0.85f + 0.7f * _right : 0.02f);
        }
        Pot(r.Knot - Up * (0.15f * up), 0.1f * up, 0.3f * up, 0.45f, 0.03f, 0.25f + 0.5f * _breath);
        if (r.Up < 0.98f || _does is not (Gesture.Pour or Gesture.Draw)) return;
        // What it pours and draws is light, and not weight.
        var pool = Foot(b.Pool.X, b.Pool.Y);
        float first = Ease(0.04f, 0.4f, _phase), last = Ease(0.6f, 0.98f, _phase);
        if (_one) (first, last) = (1f, 0f);
        bool pours = _does == Gesture.Pour;
        Vector3 from = pours ? r.Knot : pool, to = pours ? pool : r.Knot;
        if (first > last) Stem(from.Lerp(to, last), from.Lerp(to, first), 0.085f, pours ? 0.55f : 1.6f, 0.6f, 0.9f);
        Vector3 ring = pool + Up * 0.06f;
        float wave = pours ? Ease(0.35f, 1f, _phase) : 1f - Ease(0f, 0.6f, _phase);
        if (wave is > 0.02f and < 0.98f) Hoop(ring, Vector3.Right * (0.3f + 1.9f * wave), Vector3.Back * (0.3f + 1.9f * wave), 0.03f, 0.9f, 0.7f * (1f - wave));
    }

    /// <summary>How far they can be heard. Everything that is not in the fluid sways. These do not.</summary>
    private void Listen(Choir choir, Vector3 eye)
    {
        ReadOnlySpan<byte> voice = choir.Voice;
        if (voice.Length == 0 || !choir.Any) return;
        int many = 0;
        const int half = Choir.Side / 2;
        int i0 = Math.Max(0, (int)((eye.X - 52f) / Choir.Spacing) + half), i1 = Math.Min(Choir.Side - 1, (int)((eye.X + 52f) / Choir.Spacing) + half);
        int j0 = Math.Max(0, (int)((eye.Z - 52f) / Choir.Spacing) + half), j1 = Math.Min(Choir.Side - 1, (int)((eye.Z + 52f) / Choir.Spacing) + half);
        Vector3 lean = Along(_turned) * 0.3f;
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                byte loud = voice[j * Choir.Side + i];
                if (loud < 12) continue;
                uint hash = (uint)(i * 374761393 + j * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177;
                float x = (i - half + ((hash & 255) / 255f - 0.5f) * 0.8f) * Choir.Spacing, z = (j - half + ((hash >> 8 & 255) / 255f - 0.5f) * 0.8f) * Choir.Spacing;
                if (!_land.Has(x, z) || _land.DepthAt(x, z) < 0.05f) continue;
                if (many++ == Pins) return;
                float tall = (0.1f + 0.42f * loud / 250f) * (0.75f + (hash >> 16 & 255) / 510f) * MathF.Max(_tall, 0.1f);
                var foot = Foot(x, z) - Up * 0.04f;
                var tip = foot + (Up + lean).Normalized() * tall;
                Stem(foot, tip, Thin(foot, eye, 0.013f, 0.0009f), 0.35f, 0.92f, 0.03f + 0.35f * _right);
            }
    }

    /// <summary>Whoever is one of them has a thread as well. Where there is no knot it stands in the air.</summary>
    private void Joined(Vector3 eye)
    {
        float least = 46f * 46f;
        Vector3? knot = null;
        foreach (Risen r in _risen)
            if (r.Up > 0.5f && r.Knot.DistanceSquaredTo(_crown) is var d && d < least) (least, knot) = (d, r.Knot);
        if (knot is { } to)
        {
            Thread(_crown, to, eye, 0.03f * MathF.Sqrt(least), 10, 0.35f);
            return;
        }
        Vector3 last = _crown, way = Up;
        for (int k = 0; k < 7; k++)
        {
            way = (way + Along(_turned + k * 0.7f) * 0.17f).Normalized();
            Vector3 next = last + way * 0.27f;
            Stem(last, next, Thin(next, eye, 0.006f, 0.0008f), 0.9f, 0.96f, 0.35f);
            last = next;
        }
        Hoop(last, Along(_turned) * 0.07f, Up * 0.07f, 0.008f, 0.95f, 0.8f);
    }
}
