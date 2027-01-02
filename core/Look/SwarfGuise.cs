using System.Numerics;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// Curled shavings of iron, each on its own, and all of them after the first. On their way they swim along like one thing. Before they cut, every one of them turns its edge to the middle.
/// Afterwards they lie there as what they are.
/// </summary>
public sealed class SwarfGuise : Guise
{
    private const int Many = Swarf.Many;
    /// <summary>In the ground at rest each lies a little higher than the last, so that one after the other fills.</summary>
    private const float Each = 0.055f;

    private static readonly float[] Long = [.. Enumerable.Range(0, Many).Select(i => 0.68f + 0.60f * Odd(i, 1))];
    public static readonly Mould Cast = new(Mould.Still(Resting(), Many), [.. Enumerable.Range(0, Many).Select(i => (2 * i, 2 * i + 1))], Made, -0.10f, Many * Each + 1.0f, 9f, 0, -1, 0f, new Vector3(10f, 6f, 8f));

    private readonly Swarf _swarf;
    private readonly Trailing[] _at = new Trailing[Many];
    private readonly Vector3[] _to = new Vector3[Many], _way = new Vector3[Many];
    private float _edge;

    public SwarfGuise(Swarf swarf) : base(swarf, Cast) => _swarf = swarf;

    public override bool Shades => _swarf.Mood is not (Mood.Seeks or Mood.Gathers or Mood.Strikes) && !_swarf.Sticks;

    /// <summary>The same number between 0 and 1 for the same blade every time.</summary>
    private static float Odd(int i, int which)
    {
        float x = MathF.Sin(i * 12.9898f + which * 78.233f) * 43758.547f;
        return x - MathF.Floor(x);
    }

    private static Vector3[] Resting()
    {
        var j = new Vector3[2 * Many];
        for (int i = 0; i < Many; i++)
        {
            j[2 * i] = new Vector3(0.9f * (Odd(i, 2) - 0.5f), i * Each, 0.9f * (Odd(i, 3) - 0.5f));
            j[2 * i + 1] = j[2 * i] + new Vector3(0f, Long[i], 0f);
        }
        return j;
    }

    private static Solid.Mesh Made()
    {
        Vector3[] rest = Resting();
        var all = new Turnings();
        for (int i = 0; i < Many; i++)
        {
            Vector3 foot = rest[2 * i];
            float tall = Long[i], round = 0.10f + 0.15f * Odd(i, 4), turns = MathF.Tau * (0.55f + 0.75f * Odd(i, 5)), wide = 0.10f + 0.085f * Odd(i, 6), begins = MathF.Tau * Odd(i, 7);
            all.Surface(i, 18, 8, (t, a) =>
            {
                // A ribbon that was peeled off something round: broad in the middle, pointed at both ends, and sharp along one side.
                float turned = begins + turns * t, body = MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * (0.03f + 0.94f * t)), 0f), 0.62f), out_ = round * (1.15f - 0.55f * t);
                var (sin, cos) = MathF.SinCos(turned);
                var (up, thick) = MathF.SinCos(-a);
                float edge = thick * (0.027f - 0.014f * up) * body;
                return foot + new Vector3(sin * (out_ + edge), tall * t + up * wide * body * (1f - 0.35f * t), cos * (out_ + edge)) - new Vector3(round * MathF.Sin(begins + 0.5f * turns), 0f, round * MathF.Cos(begins + 0.5f * turns)) * 0.55f;
            });
        }
        return all.Mesh;
    }

    protected override void Move(bool first)
    {
        Mood mood = Foe.Mood;
        float w = Foe.Weight, t = Foe.Tell, ring = _swarf.Ring, side = _swarf.Side;
        bool air = mood is Mood.Seeks or Mood.Gathers or Mood.Strikes, sunk = mood == Mood.Sleeps, hangs = mood is Mood.Adrift or Mood.Cast, sticks = _swarf.Sticks;
        float edge = mood == Mood.Strikes ? 1f : mood == Mood.Gathers ? Smooth(0.25f, 0.85f, t) : 0f;
        _edge = first ? edge : _edge + (edge - _edge) * Share(0.05f);
        Vector3 at = Foe.At, round = _swarf.Round;
        for (int i = 0; i < Many; i++)
        {
            float k = (i + 0.5f) / Many, a = Odd(i, 8), b = Odd(i, 9), c = Odd(i, 10), sway = MathF.Sin(Time * (1.5f + b) + 9f * c);
            Vector3 to, way;
            float often = 6f;
            if (air)
            {
                // All round whoever it is about, and close together as long as they are on their way.
                float turn = _swarf.Turn - side * (k * 5.9f + 0.10f * sway), far = ring * (1f + 0.16f * (a - 0.5f) * (1f - _edge)) + 0.10f * sway;
                var (sin, cos) = MathF.SinCos(turn);
                Vector3 out_ = new(sin, 0f, cos), along = new Vector3(cos, 0f, -sin) * side;
                to = round + out_ * far;
                float high = Mix(0.28f + 1.15f * b, 0.72f + 0.30f * (b - 0.5f), _edge) * (1f - 0.72f * w * w) + 0.07f * sway;
                to.Y = Floor(to) + high;
                way = along * (1f - _edge) - out_ * (1.3f * _edge) + Vector3.UnitY * (0.30f * (a - 0.5f) + 0.12f * sway) * (1f - _edge);
                often = mood == Mood.Strikes ? 16f : mood == Mood.Gathers ? 9f : 5.5f;
            }
            else if (sticks)
            {
                // Like filings: every one of them points to the middle, and trembles.
                float turn = _swarf.Turn + 2.1f * (k - 0.5f) * 2f;
                var (sin, cos) = MathF.SinCos(turn);
                Vector3 out_ = new(sin, 0f, cos);
                to = new Vector3(round.X, at.Y, round.Z) + out_ * (ring + 0.05f) + new Vector3(0f, 0.25f + 1.15f * b, 0f);
                way = -out_ + new Vector3(0f, 0.5f * (a - 0.5f), 0f) + new Vector3(0.05f * MathF.Sin(Time * 47f + i), 0.04f * MathF.Sin(Time * 53f + 2f * i), 0f);
                often = 14f;
            }
            else
            {
                var (sin, cos) = MathF.SinCos(i * 2.39996f);
                Vector3 out_ = new(sin, 0f, cos);
                float far = 0.16f + 0.72f * MathF.Sqrt(k);
                to = at + out_ * far;
                if (sunk || mood == Mood.Rises)
                {
                    // Only their points stick out of the ground, and look like grass that has dried up.
                    float up = sunk ? 0f : Smooth(0.15f + 0.5f * k, 0.5f + 0.5f * k, Foe.Up);
                    to = at + out_ * (1.5f * far);
                    to.Y = Floor(to) - 0.34f * Long[i] + up * (0.5f + 0.6f * b);
                    way = new Vector3(0.45f * sin, 1f, 0.45f * cos) * (1f - up) + new Vector3(cos, 0.2f, -sin) * (up * side);
                    often = sunk ? 2f : 5f;
                }
                else if (hangs)
                {
                    to = at + out_ * (1.5f * far) + new Vector3(0f, 0.15f + 1.5f * b + 0.1f * sway, 0f);
                    way = new Vector3(sin + 0.4f * sway, 0.9f * (a - 0.5f), cos);
                    often = 1.3f;
                }
                else
                {
                    bool thrown = mood == Mood.Reels;
                    to.Y = Floor(to) + 0.07f + 0.40f * (1f - far) * b + (thrown ? 0.5f * b : 0f);
                    way = new Vector3(sin * (a - 0.2f) + cos * 0.6f, 0.45f * (c - 0.35f), cos * (a - 0.2f) - sin * 0.6f);
                    often = thrown ? 3f : 4.5f;
                }
            }
            ref Trailing blade = ref _at[i];
            way = Unit(way, Vector3.UnitY);
            if (first) { blade.Set(to); _way[i] = way; }
            else
            {
                Vector3 along = (to - _to[i]) / Dt;
                if (along.Length() is var fast && fast > 26f) along *= 26f / fast;
                Vector3 was = blade.At;
                blade.Step(to, often, 0.75f, along);
                // None of them is ever further away than it could have got.
                Vector3 off = blade.At - to;
                if (off.Length() is var lost && lost > 2.6f) blade.At = to + off * (2.6f / lost);
                Vector3 moved = blade.At - was;
                if (moved.Length() is var far && far > 0.45f) blade.At = was + moved * (0.45f / far);
                _way[i] = Turned(_way[i], way, (air || sticks ? 17f : 9f) * Dt);
            }
            _to[i] = to;
            Vector3 half = _way[i] * (0.5f * Long[i]), flat = Unit(Vector3.Cross(_way[i], MathF.Abs(_way[i].Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX), Vector3.UnitX);
            (Pose.Joints[2 * i], Pose.Joints[2 * i + 1]) = (blade.At - half, blade.At + half);
            // They roll as they fly, and lie still when they lie.
            float rolls = air ? Time * (2f + 5f * c) * (1f - 0.9f * _edge) + 6f * a : 6f * a;
            var (s, d) = MathF.SinCos(rolls);
            Pose.Fronts[i] = flat * d + Vector3.Cross(_way[i], flat) * s;
        }
        Swash(0f, 0f);
    }
}
