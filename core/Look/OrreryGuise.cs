using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// Three hoops such as hold a barrel together, one in another, and a long iron through all of them. The barrel is gone, and what was in it is still there. They turn about it, each as it likes. For
/// whatever it is about to do they come to lie in one plane: flat for a ring that flies apart, upright along the way of a throw, and on edge for a wheel. From it a thread runs to everything that
/// goes round it, and when that goes round somebody else the thread is theirs.
/// </summary>
public sealed class OrreryGuise : Guise
{
    /// <summary>So many drops run along each thread.</summary>
    internal const int Drops = 4;
    private const int Hoops = 3, Iron = 3, Bones = 4;
    private const float Half = 0.15f, Long = 1.95f;
    private static readonly float[] Far = [1.50f, 1.19f, 0.90f];

    private static readonly Vector3[] AtRest = Resting();
    public static readonly Mould Cast = new(Mould.Still(AtRest, Bones), [(0, 1), (2, 3), (4, 5), (6, 7)], Made, -0.06f, 1.42f, 9f, 0, -1, 0f, new Vector3(3.4f, 3f, 5f));

    private readonly Orrery _orrery;
    private readonly Vector3[] _axes = new Vector3[Bones], _fronts = new Vector3[Bones];
    private readonly float[] _spins = new float[Bones], _high = new float[Bones], _falls = new float[Bones], _reach = new float[Orrery.Many], _runs = new float[Orrery.Many];
    private readonly Bound[] _had = new Bound[Orrery.Many];
    private Trailing _middle;
    private Spring _gasp;
    private float _sun, _flat = 1f, _trod, _circles;

    public OrreryGuise(Orrery orrery) : base(orrery, Cast) => _orrery = orrery;

    public override bool Shades => Foe.Mood != Mood.Gone;
    /// <summary>What ran out at the end has run over them, and they stay dark with it.</summary>
    public override float Fullness => _orrery.Lies ? 1f : Foe.Weight;

    private static Vector3[] Resting()
    {
        // The innermost lowest, for what little there is at the end is in there. The iron stays dry.
        float[] high = [1.10f, 0.62f, 0.15f];
        var j = new Vector3[2 * Bones];
        for (int i = 0; i < Hoops; i++) (j[2 * i], j[2 * i + 1]) = (new Vector3(0f, high[i] - Half, 0f), new Vector3(0f, high[i] + Half, 0f));
        (j[6], j[7]) = (new Vector3(-Half, 3f, 0f), new Vector3(Half, 3f, 0f));
        return j;
    }

    private static Solid.Mesh Made()
    {
        static float Square(float v) => MathF.Sign(v) * MathF.Pow(MathF.Abs(v), 0.42f);
        var all = new Turnings();
        for (int hoop = 0; hoop < Hoops; hoop++)
        {
            float far = Far[hoop], wide = 0.118f - 0.016f * hoop, own = 2.1f * hoop;
            Vector3 middle = 0.5f * (AtRest[2 * hoop] + AtRest[2 * hoop + 1]);
            all.Surface(hoop, 150, 16, (t, a) =>
            {
                // A flat strip, a little wider at one edge than at the other, as the belly of a barrel needs it. Where its ends lie over each other two rivets hold them.
                float round = MathF.Tau * t, seam = MathF.IEEERemainder(round, MathF.Tau) * far, over = Smooth(0.27f, 0.21f, MathF.Abs(seam));
                var (sin, cos) = MathF.SinCos(round);
                var (s, c) = MathF.SinCos(a);
                float thin = 0.019f + 0.017f * over, up = wide * (1f - 0.10f * MathF.Exp(-Squared((round - 2f - own) * 3f)) - 0.13f * MathF.Exp(-Squared((round - 4.4f + own * 0.3f) * 5f))) * Square(s), out_ = thin * Square(c);
                float rivets = c <= 0f ? 0f : 0.030f * (Knob(seam - 0.12f, up - 0.02f) + Knob(seam + 0.12f, up + 0.02f));
                float r = far * (1f + 0.007f * MathF.Cos(2f * round + own) + 0.004f * MathF.Cos(5f * round - own)) + out_ + rivets + 0.13f * up + 0.017f * over;
                return middle + new Vector3(cos * r, up + 0.006f * MathF.Sin(3f * round + own), sin * r);
            });
        }
        // Somebody has stirred a fire with it. One end is beaten into an eye, the other into a point, and it has been bent and straightened more than once.
        all.Surface(Iron, 90, 12, (t, a) =>
        {
            float s = 0.5f - 0.5f * MathF.Cos(MathF.PI * t), x = (2f * s - 1f) * Long;
            float thick = 0.036f + 0.004f * MathF.Cos(9f * x) + 0.055f * MathF.Exp(-Squared((x - Long + 0.11f) * 11f)) + 0.018f * (MathF.Exp(-Squared((x - 1.03f) * 24f)) + MathF.Exp(-Squared((x + 1.03f) * 24f)));
            thick *= Smooth(0f, 0.16f, s * 2f * Long) * MathF.Sqrt(Math.Clamp((1f - s) * 2f * Long / 0.06f, 0f, 1f));
            var (sin, cos) = MathF.SinCos(a);
            return AtRest[6] + new Vector3(Half + x, 0.030f * MathF.Sin(2.3f * x + 0.5f) + thick * cos, 0.022f * MathF.Cos(3.1f * x) + thick * sin);
        });
        return all.Mesh;
    }

    private static float Squared(float v) => v * v;
    private static float Knob(float x, float y) => MathF.Exp(-(x * x + y * y) / 0.0011f);

    protected override void Move(bool first)
    {
        Bulk bulk = Foe.Bulk;
        float w = Foe.Weight, t = Foe.Tell;
        Mood mood = Foe.Mood;
        Round round = _orrery.Round;
        Vector3 ahead = new(bulk.Ahead.X, 0f, bulk.Ahead.Y), left = new(ahead.Z, 0f, -ahead.X), up = Vector3.UnitY;
        if (mood == Mood.Gone) { Lies(first); return; }
        bool acts = mood is Mood.Gathers or Mood.Strikes, rolls = _orrery.Rolls, over = mood == Mood.Open && round == Round.Rolls, sleeps = mood == Mood.Sleeps, stuck = mood == Mood.Open && !over;
        float wakes = mood == Mood.Rises ? Smooth(0.05f, 0.9f, Foe.Up) : sleeps ? 0f : 1f;

        // Where the middle of it is. In the ground only the top of it looks out.
        float far = Far[0], high = Mix(-0.34f, 1.45f, wakes), gasp = 1f;
        if (over) high = Mix(1.5f, 0.10f, Smooth(0.15f, 1.15f, Foe.Since));
        if (stuck) high = 1.15f + 0.05f * MathF.Sin(Time * 23f) * MathF.Exp(-3f * Foe.Since);
        if (acts && round == Round.Bursts) gasp = mood == Mood.Gathers ? 1f - 0.10f * Smooth(0.2f, 1f, t) : 1.12f;
        if (acts && round == Round.Shuts) gasp = mood == Mood.Gathers ? 1f + 0.14f * Smooth(0f, 0.7f, t) : Mix(1.14f, 0.92f, Smooth(0.3f, 0.6f, Foe.Since));
        Vector3 to = Foe.At + new Vector3(0f, high, 0f);
        if (first) { _middle.Set(to, bulk.Speed); _gasp.Set(gasp); _circles = 0f; }
        else { _middle.Step(to, over ? 9f : 4.5f, 0.75f, bulk.Speed); _gasp.Step(gasp, 7f, 0.45f); }
        Vector3 middle = _middle.At;

        // And how each of them lies. Left alone they turn as they like.
        Vector3 sling = default;
        if (acts && round == Round.Slings && _orrery.Slings >= 0)
        {
            // In the plane of the throw, from where that hangs to where it goes.
            Vector3 there = Foe.Tip - middle, goes = Foe.Aimed - middle;
            sling = Unit(Vector3.Cross(there, goes), left);
        }
        if (over) _circles += Dt * (3f + 17f * Smooth(0.2f, 1.2f, Foe.Since));
        for (int i = 0; i < Bones; i++)
        {
            float clock = Time * (0.37f + 0.19f * i) * (i % 2 == 0 ? 1f : -1f) + 2.1f * i, lean = i switch { 0 => 0.42f, 1 => 1.25f, 2 => 2.6f, _ => 0.30f };
            Vector3 axis = Unit(up + new Vector3(MathF.Cos(clock), 0f, MathF.Sin(clock)) * lean, up);
            float spin = (i % 2 == 0 ? 1f : -1f) * (0.7f + 0.5f * i), quick = 2.2f;
            if (sleeps) (axis, spin, quick) = (Unit(up + new Vector3(MathF.Cos(2.1f * i), 0f, MathF.Sin(2.1f * i)) * (0.05f + 0.05f * (i % 2)), up), 0f, 3f);
            else if (mood == Mood.Rises) (spin, quick) = (spin * (1f + 3f * wakes), 3f * wakes);
            else if (sling != default) (axis, spin, quick) = (Unit(sling + left * (0.10f * (i - 1)), sling), mood == Mood.Gathers ? 2f + 9f * t * t : 17f, 9f);
            else if (acts && round == Round.Bursts) (axis, spin, quick) = (Unit(up + ahead * (0.05f * (i - 1)), up), mood == Mood.Gathers ? 3f + 10f * t : 15f, 8f);
            else if (acts && round == Round.Shuts) (axis, spin, quick) = (i switch { 0 => up, 1 => left, 2 => ahead, _ => Unit(up + left + ahead, up) }, mood == Mood.Gathers ? 3f * (1f - t) : 14f, 7f);
            else if (rolls) (axis, spin, quick) = (left, mood == Mood.Gathers ? 15f * Smooth(0.1f, 0.9f, t) : bulk.Level.Length() / far, 9f);
            else if (over)
            {
                // As a coin does it: the flatter it lies the faster it goes round.
                float falls = 1.45f * (1f - Smooth(0.05f, 1.2f - 0.07f * i, Foe.Since)) + 0.02f;
                axis = up * MathF.Cos(falls) + (left * MathF.Cos(_circles + 0.2f * i) + ahead * MathF.Sin(_circles + 0.2f * i)) * MathF.Sin(falls);
                (spin, quick) = (4f * MathF.Exp(-2f * Foe.Since), 30f);
            }
            else if (stuck) (axis, spin, quick) = (Unit(_axes[i] + left * (0.05f * MathF.Sin(Time * 31f + i * 2f)), up), 0f, 2f);
            // An iron has no plane. Along the axle of the others it belongs, and not straight up in the middle of a ring that flies apart.
            if (i == Iron && over) axis = Unit(axis * 0.25f + ahead, ahead);
            if (i == Iron && sleeps) axis = Unit(ahead * 0.9f + left * 0.4f + up * 0.12f, ahead);
            Turn(first, i, axis, spin, quick);
            _high[i] = sleeps || mood == Mood.Rises ? (1f - wakes) * (0.40f + (i == Iron ? 0.20f : 0.05f * (Hoops - i))) : 0f;
            float grows = i == Iron ? 1f : _gasp.At;
            Wide[i] = grows;
            Set(i, middle + new Vector3(0f, _high[i], 0f) + (stuck ? left * (0.04f * MathF.Sin(Time * 37f + i) * MathF.Exp(-2f * Foe.Since)) : default));
        }
        if (rolls && mood == Mood.Strikes || over && Foe.Since is > 0.2f and < 1.2f)
        {
            _trod += Dt;
            if (_trod > (over ? 0.16f : 0.09f)) { _trod = 0f; Trod.Add((over ? middle + left * (1.3f * MathF.Cos(_circles)) + ahead * (1.3f * MathF.Sin(_circles)) : Foe.At, over ? 0.35f : 0.5f)); }
        }
        Swash(0f, 0f);
        Shine(first, middle, w, left, rolls || over, sleeps);
    }

    /// <summary>What is in it, and the threads from there.</summary>
    private void Shine(bool first, Vector3 middle, float w, Vector3 axle, bool wheel, bool sleeps)
    {
        float big = w < 0.005f ? 0f : MathF.Min(0.22f + 0.66f * MathF.Cbrt(w), 0.84f);
        _sun = first ? big : _sun + (big - _sun) * Share(0.08f);
        // In a wheel it is flung outwards, and fills that from rim to rim.
        _flat = first ? 1f : _flat + ((wheel ? 0.34f : 1f) - _flat) * Share(0.12f);
        float beats = 1f + 0.03f * MathF.Sin(Time * 2.3f) + 0.05f * Stirs * MathF.Sin(Time * 27f);
        Vector3 along = wheel || _flat < 0.97f ? _axes[0] : Vector3.UnitY;
        Gleams[0] = _sun < 0.03f ? default : new Gleam(middle + new Vector3(0f, sleeps ? -0.10f : 0f, 0f), along * (_flat * beats), _sun * MathF.Min(1f / MathF.Sqrt(_flat), 1.35f));
        Gleams.AsSpan(1).Clear();
        for (int i = 0; i < Orrery.Many; i++)
        {
            if (i >= _orrery.Moons.Length) continue;
            Orrery.Moon m = _orrery.Moons[i];
            Bound bound = m.Bound == Bound.Slung ? Bound.Its : m.Bound;
            if (bound != _had[i]) (_had[i], _reach[i]) = (bound, 0f);
            if (bound is not (Bound.Its or Bound.Yours)) continue;
            _reach[i] = MathF.Min(_reach[i] + Dt / 0.22f, 1f);
            SeenSinker s = Foe.Ground.Land.SinkerAt(m.Which);
            if (s.Gone) continue;
            Vector3 there = s.At + new Vector3(0f, 0.55f * s.Tall, 0f), from = bound == Bound.Its ? middle : _orrery.Yours, way = there - from;
            float far = way.Length();
            if (far < 0.5f) continue;
            way /= far;
            // It gets thin before it tears, and then little runs along it. What does goes to whoever holds on to it.
            float firm = bound == Bound.Its ? _orrery.Grip : 1f, wide = 0.007f + 0.008f * firm, starts = bound == Bound.Its ? 0.7f * _sun : 0.25f, half = 0.5f * (far - starts) * _reach[i];
            int at = 1 + i * (1 + Drops);
            Gleams[at] = new Gleam(from + way * (starts + half), way * (half / wide), wide);
            _runs[i] = (_runs[i] + Dt * (0.12f + 0.75f * firm)) % 1f;
            for (int k = 0; k < Drops; k++)
            {
                float gone = (_runs[i] + (float)k / Drops + 0.13f * i) % 1f;
                // No two of them are alike, and the larger ones are drawn out further.
                float heavy = 0.45f + 0.55f * MathF.Abs(MathF.Sin(2.7f * k + 1.9f * i + 0.6f));
                Gleams[at + 1 + k] = new Gleam(from + way * (starts + 2f * half * (1f - gone)), way * (1.5f + 1.3f * heavy), (0.022f + 0.036f * firm) * heavy * MathF.Sqrt(MathF.Sin(MathF.PI * gone)) + 0.004f);
            }
        }
    }

    /// <summary>It is over. Nothing holds them up, and they come down one after the other and stay there. Iron floats on weight, so they lie on top of whatever ran out of them.</summary>
    private void Lies(bool first)
    {
        Array.Clear(Gleams);
        float floor = Swims(Foe.Home) ?? Foe.At.Y;
        for (int i = 0; i < Bones; i++)
        {
            Vector3 middle = 0.5f * (Pose.Joints[2 * i] + Pose.Joints[2 * i + 1]);
            float rests = i == Iron ? 0.23f : 0.06f + 0.03f * (Hoops - i), turned = 2.1f * i + 0.7f;
            Vector3 lies = i == Iron ? Unit(new Vector3(MathF.Cos(turned), 0.06f, MathF.Sin(turned)), Vector3.UnitX) : Unit(Vector3.UnitY + new Vector3(MathF.Cos(turned), 0f, MathF.Sin(turned)) * (0.07f + 0.05f * (i % 2)), Vector3.UnitY);
            if (first)
            {
                (_falls[i], _spins[i]) = (0f, 0f);
                Turn(true, i, lies, 0f, 0f);
                Set(i, new Vector3(Foe.Home.X, floor + rests, Foe.Home.Z));
                continue;
            }
            floor = Swims(middle) ?? floor;
            float above = middle.Y - floor - rests;
            _falls[i] += 17f * Dt;
            middle.Y -= _falls[i] * Dt;
            if (middle.Y <= floor + rests)
            {
                // Iron rings when it falls, and does not lie still at once.
                if (_falls[i] > 1.2f) { Trod.Add((middle, MathF.Min(_falls[i] / 8f, 1f))); _circles = 0f; }
                (middle.Y, _falls[i]) = (floor + rests, _falls[i] > 1.2f ? -0.30f * _falls[i] : 0f);
            }
            float off = Math.Clamp(above, 0f, 1f);
            Turn(false, i, lies, _spins[i] * (above > 0.05f ? 1f : 0.9f), 1.5f + 7f * (1f - off));
            Set(i, middle);
        }
    }

    private float? Swims(Vector3 at)
    {
        SeenLand seen = Foe.Ground.Land;
        return seen.Has(at.X, at.Z) ? seen.GroundAt(at.X, at.Z) + 0.9f * seen.DepthAt(at.X, at.Z) : null;
    }

    private void Turn(bool first, int i, Vector3 axis, float spin, float quick)
    {
        // A hoop has no upper side. It goes the shorter way.
        if (!first && Vector3.Dot(axis, _axes[i]) < 0f) (axis, spin) = (-axis, -spin);
        _axes[i] = first ? axis : Turned(_axes[i], axis, quick * Dt);
        _spins[i] = first ? spin : _spins[i] + (spin - _spins[i]) * Share(0.10f);
        Vector3 n = _axes[i], front = Unit(_fronts[i] - n * Vector3.Dot(_fronts[i], n), Unit(Vector3.Cross(n, MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX), Vector3.UnitZ));
        var (sin, cos) = MathF.SinCos(_spins[i] * Dt);
        _fronts[i] = Unit(front * cos + Vector3.Cross(n, front) * sin, front);
    }

    private void Set(int i, Vector3 middle)
    {
        (Pose.Joints[2 * i], Pose.Joints[2 * i + 1], Pose.Fronts[i]) = (middle - _axes[i] * Half, middle + _axes[i] * Half, _fronts[i]);
    }
}
