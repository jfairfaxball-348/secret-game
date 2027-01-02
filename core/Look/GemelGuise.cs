using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// Two hoops of twisted iron and a string of beads between them, that stands in an arch over nothing. One hoop is dark and wet, and the other one is dry. When it goes, something thick runs
/// along the string.
/// </summary>
public sealed class GemelGuise : Guise
{
    private const int Beads = 7, FirstBead = 2, Bones = FirstBead + Beads;
    /// <summary>How wide a hoop is and how thick, and where each part is at rest: the beads at the bottom, for they fill first, then the hoop that is full, and the other one out of reach.</summary>
    private const float Wide_ = 0.70f, Thick = 0.155f, Full = 0.45f, Dry = 2.60f;
    private const float Tall = 2f * (Wide_ + Thick);

    private static readonly Vector3[] AtRest = Resting();
    public static readonly Mould Cast = new(Mould.Still(AtRest, Bones), [.. Enumerable.Range(0, Bones).Select(i => (2 * i, 2 * i + 1))], Made, -0.12f, Full + Tall + 0.10f, 9f, 0, -1, 2.3f, new Vector3(11f, 7f, 8f));

    private readonly Gemel _gemel;
    private readonly Trailing[] _hoops = new Trailing[2];
    private readonly Vector3[] _goals = new Vector3[2];
    private readonly Vector3[] _up = [Vector3.UnitY, Vector3.UnitY], _ahead = [Vector3.UnitZ, Vector3.UnitZ], _along = new Vector3[24];
    /// <summary>To which side of each hoop the string is tied.</summary>
    private readonly Vector3[] _tied = new Vector3[2];
    /// <summary>Which of the two has the weight.</summary>
    private int _full;
    private float _arch, _swells, _shows;
    private bool _flew;

    public GemelGuise(Gemel gemel) : base(gemel, Cast) => _gemel = gemel;

    /// <summary>While it runs across, both hoops are dry, and only the string is not.</summary>
    public override float Fullness => _shows;

    private static Vector3[] Resting()
    {
        var j = new Vector3[2 * Bones];
        (j[0], j[1]) = (new Vector3(0f, Full, 0f), new Vector3(0f, Full + Tall, 0f));
        (j[2], j[3]) = (new Vector3(0f, Dry, 0f), new Vector3(0f, Dry + Tall, 0f));
        for (int i = 0; i < Beads; i++) (j[4 + 2 * i], j[5 + 2 * i]) = (new Vector3(0.4f * (i - 3), 0.02f, 0f), new Vector3(0.4f * (i - 3), 0.30f, 0f));
        return j;
    }

    private static Solid.Mesh Made()
    {
        var all = new Turnings();
        for (int hoop = 0; hoop < 2; hoop++)
        {
            Vector3 middle = new(0f, (hoop == 0 ? Full : Dry) + 0.5f * Tall, 0f);
            all.Surface(hoop, 96, 18, (t, a) =>
            {
                // Three strands twisted into one, with a gap at the back where they were cut, as neck rings have it.
                float round = MathF.Tau * (0.015f + 0.97f * t), ends = MathF.Min(t, 1f - t) * 97f, thick = Thick * (1f + 0.17f * MathF.Cos(3f * (a + 4.5f * round))) * MathF.Sqrt(Math.Clamp(ends / 1.6f, 0f, 1f)) * (1f + 0.22f * MathF.Exp(-(ends - 3f) * (ends - 3f) / 3f));
                var (sin, cos) = MathF.SinCos(round);
                var (s, c) = MathF.SinCos(a);
                Vector3 out_ = new(-sin, -cos, 0f);
                return middle + out_ * (Wide_ + thick * c) + Vector3.UnitZ * (thick * s);
            });
        }
        for (int i = 0; i < Beads; i++)
        {
            float big = 1f - 0.13f * MathF.Abs(i - 3);
            all.Wheel(FirstBead + i, 18, AtRest[4 + 2 * i], [(0f, 0.03f), (0.02f, 0.085f * big), (0.08f, 0.15f * big), (0.14f, 0.185f * big), (0.20f, 0.15f * big), (0.26f, 0.085f * big), (0.28f, 0.03f)], (a, _) => 1f + 0.06f * MathF.Cos(5f * a + i));
        }
        return all.Mesh;
    }

    protected override void Move(bool first)
    {
        Bulk bulk = Foe.Bulk;
        float w = Foe.Weight, t = Foe.Tell, runs = _gemel.Runs;
        Mood mood = Foe.Mood;
        bool hangs = mood is Mood.Adrift or Mood.Cast, sunk = mood == Mood.Sleeps, going = runs >= 0f;
        // Half way over the other hoop is the full one. Nobody can see that, for at that moment neither is.
        if (going && runs >= 0.5f != _flew) { _flew = runs >= 0.5f; if (_flew) { _full ^= 1; Anew = true; } }
        if (!going) _flew = false;
        Vector3 heavy = !going ? Foe.At : runs < 0.5f ? _gemel.Left : _gemel.Goes, light = !going ? _gemel.End : runs < 0.5f ? _gemel.Goes : _gemel.Left;
        if (mood == Mood.Strikes && !Foe.Other) heavy = Foe.Tip;
        Hoop(first, _full, heavy, true, mood, t, w, hangs, sunk);
        Hoop(first, _full ^ 1, light, false, mood, t, w, hangs, sunk);

        int f = _full, d = f ^ 1;
        Set(0, f);
        Set(1, d);
        String(first, _hoops[f].At, _hoops[d].At, _up[f], _up[d], going, runs, mood, t, hangs, sunk);
        // What is in it is in one hoop, in the string, or in the other.
        float least = 0.24f, all = w < 0.015f ? 0f : least + (1f - least) * w, shows = going ? MathF.Min(all, least + (all - least) * MathF.Pow(MathF.Abs(1f - 2f * runs), 0.7f)) : all;
        _shows = first ? shows : _shows + (shows - _shows) * Share(0.03f);
        Swash(0f, 0f);
    }

    private void Hoop(bool first, int which, Vector3 at, bool heavy, Mood mood, float t, float w, bool hangs, bool sunk)
    {
        Vector3 up = Vector3.UnitY, ahead = new(Foe.Bulk.Ahead.X, 0f, Foe.Bulk.Ahead.Y), left = new(ahead.Z, 0f, -ahead.X), to = at + new Vector3(0f, Thick, 0f);
        float often = 9f, turns = 12f;
        if (sunk || mood == Mood.Rises)
        {
            // Two rings in the ground, and nothing else to be seen.
            to.Y = Floor(at) + Mix(-0.06f, Thick, mood == Mood.Rises ? Smooth(0.1f, 0.6f, Foe.Up) : 0f);
            if (mood == Mood.Rises) up = Unit(up + left * (0.35f * MathF.Sin(Time * 21f) * Foe.Up * (1f - Foe.Up) * 4f), up);
        }
        else if (hangs)
        {
            to += new Vector3(0f, heavy ? 0.1f : 0.6f, 0f);
            up = Unit(new Vector3(0.6f * MathF.Sin(Time * 0.8f + which * 2f), 0.7f, 0.6f * MathF.Cos(Time * 0.7f + which)), up);
            (often, turns) = (1.4f, 2f);
        }
        else if (!heavy && _gemel.Throwing)
        {
            // It turns over once as it flies, like anything that was thrown by its edge.
            Vector3 way = Unit((_gemel.Goes - Foe.At) * new Vector3(1f, 0f, 1f), ahead);
            Vector3 off = _gemel.End - _gemel.Goes;
            float gone = Math.Clamp(1f - new Vector2(off.X, off.Z).Length() / 5.5f, 0f, 1f);
            var (s, c) = MathF.SinCos(MathF.Tau * gone);
            up = new Vector3(0f, c, 0f) + way * s;
            (often, turns) = (13f, 40f);
        }
        else if (heavy && mood == Mood.Gathers && Foe.Other)
        {
            // It rocks, and then it crouches.
            up = Unit(up - ahead * (0.42f * Smooth(0f, 0.6f, t)) + left * (0.10f * MathF.Sin(Time * 50f) * t), up);
            to.Y += 0.16f * t;
        }
        else if (heavy && mood == Mood.Strikes) (up, often) = (Unit(up + ahead * 0.25f, up), 13f);
        else if (mood is Mood.Reels or Mood.Open)
        {
            up = Unit(up + left * (0.55f * MathF.Sin(Time * 6f + which * 3f)) + ahead * (0.35f * MathF.Cos(Time * 7f)), up);
            if (!_gemel.Caught || heavy) to.Y += 0.22f;
            else { up = Vector3.UnitY; to.Y += 0.75f; }
            often = 7f;
        }
        if (first) { _goals[which] = to; _hoops[which].Set(to); (_up[which], _ahead[which]) = (up, ahead); }
        else
        {
            // What has somewhere to go is taken along, and does not lag behind.
            Vector3 along = (to - _goals[which]) / Dt;
            _hoops[which].Step(to, often, 0.8f, along.Length() is var fast && fast > 30f ? default : along);
            if ((_hoops[which].At - to).Length() is var off && off > 3f) _hoops[which].At = to + (_hoops[which].At - to) * (3f / off);
            _goals[which] = to;
            Vector3 before = _up[which];
            _up[which] = Turned(before, up, turns * Dt);
            _ahead[which] = Unit(_ahead[which] - _up[which] * Vector3.Dot(_ahead[which], _up[which]), Unit(Vector3.Cross(_up[which], Vector3.UnitX), Vector3.UnitZ));
        }
    }

    private void Set(int bone, int hoop)
    {
        Vector3 along = _ahead[hoop] * (0.5f * Tall);
        (Pose.Joints[2 * bone], Pose.Joints[2 * bone + 1], Pose.Fronts[bone]) = (_hoops[hoop].At - along, _hoops[hoop].At + along, _up[hoop]);
    }

    /// <summary>What is tied to a hoop slips along it, and does not leap to its other side when it turns over.</summary>
    private Vector3 Tied(int hoop, Vector3 to) => _tied[hoop] = _tied[hoop] == default ? to : Turned(_tied[hoop], to, 13f * Dt);

    /// <summary>From the edge of the one to the edge of the other. It stands in an arch, and what runs along it makes it thick where that is.</summary>
    private void String(bool first, Vector3 a, Vector3 b, Vector3 upA, Vector3 upB, bool going, float runs, Mood mood, float t, bool hangs, bool sunk)
    {
        Vector3 off = b - a, level = new(off.X, 0f, off.Z), way = Unit(level, new Vector3(Foe.Bulk.Ahead.X, 0f, Foe.Bulk.Ahead.Y));
        float far = level.Length(), high = sunk ? -0.35f : hangs ? 0.2f : mood is Mood.Open or Mood.Reels ? 0.15f : 0.55f + 0.9f * Smooth(5f, 1.5f, far);
        if (mood == Mood.Rises) high = Mix(-0.35f, high, Foe.Up);
        _arch = first ? high : _arch + (high - _arch) * Share(0.08f);
        // From inside of a hoop, so it cannot be seen to end.
        Vector3 from = a + Tied(_full, Unit(way - upA * Vector3.Dot(way, upA), way)) * (Wide_ * 0.98f), to = b + Tied(_full ^ 1, -Unit(way - upB * Vector3.Dot(way, upB), way)) * (Wide_ * 0.98f);
        for (int i = 0; i < _along.Length; i++)
        {
            float s = i / (_along.Length - 1f);
            _along[i] = Vector3.Lerp(from, to, s) + new Vector3(0f, _arch * 4f * s * (1f - s), 0f);
        }
        Lay(_along, Line);
        Span<Vector3> beads = stackalloc Vector3[Beads + 2];
        Lay(_along, beads);
        // What runs there shines through between the beads.
        float gone = Math.Clamp(runs, 0f, 1f), on = (runs < 0.5f ? gone : 1f - gone) * (_along.Length - 1f);
        int here = Math.Clamp((int)on, 0, _along.Length - 2);
        Gleams[0] = !going || Foe.Weight < 0.02f ? default
            : new Gleam(Vector3.Lerp(_along[here], _along[here + 1], on - here), Unit(_along[here + 1] - _along[here], way) * 2.1f, 0.10f + 0.15f * MathF.Cbrt(Foe.Weight));
        // The weight runs from the one that had it. That is the full one before the middle and the other after it.
        float there = !going ? -9f : runs < 0.5f ? runs : 1f - runs;
        _swells += ((going ? 1f : 0f) - _swells) * Share(0.03f);
        for (int i = 0; i < Beads; i++)
        {
            Vector3 along = Unit(beads[i + 2] - beads[i], way), at = beads[i + 1];
            float off_ = ((i + 1f) / (Beads + 1f) - there) * 5.5f, near = going ? MathF.Exp(-off_ * off_) : 0f;
            (Pose.Joints[4 + 2 * i], Pose.Joints[5 + 2 * i]) = (at - along * 0.14f, at + along * 0.14f);
            Pose.Fronts[FirstBead + i] = Unit(Vector3.Cross(along, Vector3.Cross(Vector3.UnitY, along)), Vector3.UnitY);
            float wide = 1f + 1.35f * near * _swells * (0.45f + 0.55f * Foe.Weight);
            Wide[FirstBead + i] = first ? wide : Wide[FirstBead + i] + (wide - Wide[FirstBead + i]) * Share(0.02f);
        }
    }

}
