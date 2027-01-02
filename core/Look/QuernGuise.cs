using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// Two round stones, each as wide as somebody is tall. It walks as one walks a full barrel, on its edge, first to one side and then to the other. On top it is open, and there one sees what it
/// has in it. Before it grinds the upper stone lifts itself out, turning, and there is light in the gap.
/// </summary>
public sealed class QuernGuise : Guise
{
    private const int Bed = 0, Runner = 1, Peg = 2, Bones = 3;
    /// <summary>How tall the lower stone is and the upper one, without what one fills it through.</summary>
    private const float Low = 0.62f, High = 0.58f, Radius = 1.34f;
    private const float Mouth = High + 0.30f;

    private static readonly Vector3[] AtRest = [Vector3.Zero, new(0f, Low, 0f), new(0f, Low, 0f), new(0f, Low + High, 0f), new(0f, Low + High - 0.06f, 1.06f), new(0f, Low + High + 0.66f, 1.20f)];
    public static readonly Mould Cast = new(Mould.Still(AtRest, Bones), [(0, 1), (2, 3), (4, 5)], Made, -0.10f, Low + Mouth + 0.12f, 9f, 0, -1, 0f, new Vector3(4f, 4f, 5f));

    private readonly Quern _quern;
    private Spring _gap, _high;
    private Trailing _tilt, _askew;
    private float _walks;

    public QuernGuise(Quern quern) : base(quern, Cast) => _quern = quern;

    private static Solid.Mesh Made()
    {
        var all = new Turnings();
        // Hewn, and then worn by more years than anybody has used it.
        static float Hewn(float a, float high) => 1f + 0.014f * MathF.Cos(3f * a + 4f * high) + 0.010f * MathF.Cos(7f * a - 9f * high) + 0.006f * MathF.Cos(17f * a + 21f * high);
        all.Wheel(Bed, 110, Vector3.Zero, [(0f, 0f), (0f, 0.55f), (0.01f, 1.04f), (0.05f, 1.17f), (0.13f, 1.255f), (0.27f, 1.315f), (0.42f, Radius), (0.52f, 1.335f), (0.575f, 1.30f), (0.60f, 1.24f), (0.605f, 1.10f), (0.63f, 0.60f), (0.65f, 0.20f), (0.65f, 0f)], Hewn);
        // Below it has furrows that go from the middle outwards, all bent the same way, and round its side they can still be seen.
        Vector3 foot = new(0f, Low, 0f);
        all.Wheel(Runner, 168, foot, [(0.06f, 0f), (0.05f, 0.25f), (0.02f, 0.75f), (0.005f, 1.18f), (0.02f, 1.30f), (0.07f, 1.385f), (0.16f, 1.425f), (0.29f, 1.41f), (0.39f, 1.35f), (0.47f, 1.22f), (0.52f, 1.02f), (0.555f, 0.80f), (0.575f, 0.62f), (0.62f, 0.535f), (0.72f, 0.515f), (0.82f, 0.56f), (0.875f, 0.60f), (0.895f, 0.575f), (0.87f, 0.52f), (0.76f, 0.43f), (0.60f, 0.345f), (0.46f, 0.30f), (0.40f, 0.20f), (0.39f, 0f)],
            (a, high) => Hewn(a + 1f, high) * (1f + 0.030f * MathF.Cos(14f * a + 5.5f * high) * Smooth(0.50f, 0.20f, high)));
        // What somebody held it by. It was put in askew, and that has never been put right.
        Vector3 a = AtRest[4], b = AtRest[5];
        all.Rod(Peg, 26, 16, a, b, (t, r) => 0.085f - 0.025f * t + 0.055f * MathF.Exp(-(t - 0.90f) * (t - 0.90f) * 130f) + 0.004f * MathF.Cos(3f * r + 9f * t));
        return all.Mesh;
    }

    protected override void Move(bool first)
    {
        Bulk bulk = Foe.Bulk;
        float w = Foe.Weight, t = Foe.Tell, fast = bulk.Level.Length();
        Mood mood = Foe.Mood;
        Vector3 at = Foe.At, ahead = new(bulk.Ahead.X, 0f, bulk.Ahead.Y), left = new(ahead.Z, 0f, -ahead.X);
        bool hangs = mood is Mood.Adrift or Mood.Cast;

        // Its weight goes from edge to edge. One turn of that brings it on by about half its width.
        Vector3 tilt = default;
        float high = 0f, gap = 0.02f;
        if (bulk.OnGround && fast > 0.15f && !hangs)
        {
            float before = _walks;
            _walks += fast * Dt * 2.3f;
            var (sin, cos) = MathF.SinCos(_walks);
            tilt = (left * sin + ahead * (0.35f * cos)) * (0.16f * MathF.Min(fast / 2f, 1.2f));
            // It comes down on one side and then on the other.
            if (MathF.Floor(before / MathF.PI) != MathF.Floor(_walks / MathF.PI) && Foe.Mood != Mood.Sleeps) Trod.Add((at - left * (MathF.Sign(MathF.Cos(_walks)) * Radius * 0.8f), 0.30f + 0.5f * w));
        }
        switch (mood)
        {
            // Only the upper stone is out of the ground, like one that has always lain there.
            case Mood.Sleeps: (high, tilt, gap) = (-0.92f, left * 0.06f, 0f); break;
            case Mood.Rises:
                float up = Smooth(0.1f, 0.8f, Foe.Up);
                (high, tilt) = (Mix(-0.92f, 0f, up), left * (0.06f + 0.05f * MathF.Sin(Time * 30f) * (1f - up)));
                break;
            case Mood.Gathers: gap = 0.05f + 0.50f * Smooth(0f, 0.55f, t) + 0.02f * MathF.Sin(Time * 40f) * t; break;
            case Mood.Strikes: gap = Foe.Since < 0.14f ? 0.60f * (1f - Smooth(0.03f, 0.14f, Foe.Since)) : 0f; break;
            case Mood.Reels: tilt = left * (0.16f * MathF.Sin(Time * 9f)); break;
            case Mood.Open: gap = _quern.Jammed ? 0.24f : 0.10f; break;
            case Mood.Adrift or Mood.Cast: (gap, tilt) = (0.45f + 0.1f * MathF.Sin(Time * 0.8f), left * (0.3f * MathF.Sin(Time * 0.6f)) + ahead * (0.2f * MathF.Cos(Time * 0.5f))); break;
        }
        if (first) { _gap.Set(gap); _high.Set(high); _tilt.Set(tilt); _askew.Set(default); }
        else
        {
            _gap.Step(gap, mood == Mood.Strikes ? 13f : hangs ? 1f : 6f, mood == Mood.Strikes ? 0.8f : 0.6f);
            _high.Step(high, mood == Mood.Rises ? 6f : 4f, 0.9f);
            _tilt.Step(tilt, hangs ? 0.8f : 5f, 0.5f);
            // With something in between the upper one lies askew.
            _askew.Step(_quern.Jammed ? ahead * 0.20f + left * 0.08f : mood == Mood.Reels ? left * (0.10f * MathF.Sin(Time * 14f)) : default, 5f, 0.45f);
        }
        float between = MathF.Max(_gap.At, 0f);
        Vector3 stands = Unit(Vector3.UnitY + _tilt.At, Vector3.UnitY), lies = Unit(stands + _askew.At, stands);
        // On its edge its middle is higher.
        Vector3 foot = at + new Vector3(0f, _high.At + 0.9f * Radius * new Vector2(stands.X, stands.Z).Length(), 0f);
        (Pose.Joints[0], Pose.Joints[1]) = (foot, foot + stands * Low);
        Pose.Fronts[Bed] = Unit(ahead - stands * Vector3.Dot(ahead, stands), ahead);
        Vector3 on = foot + stands * (Low + between) + lies * (0.6f * _askew.At.Length() * Radius);
        var (s, c) = MathF.SinCos(_quern.Turn);
        Vector3 x = Unit(left - lies * Vector3.Dot(left, lies), left), z = Vector3.Cross(x, lies), front = z * c + x * s;
        (Pose.Joints[2], Pose.Joints[3], Pose.Fronts[Runner]) = (on, on + lies * High, front);
        Vector3 peg = on + lies * (High - 0.06f) + front * 1.06f;
        (Pose.Joints[4], Pose.Joints[5], Pose.Fronts[Peg]) = (peg, peg + lies * 0.72f + front * 0.14f, front);

        // In the mouth on top, as high as it stands in it. It goes round as well.
        Swash(0f, 0f);
        float shows = Smooth(0.02f, 0.95f, w), level = Mix(0.42f, 0.83f, shows), wide = level < 0.60f ? Mix(0.22f, 0.345f, (level - 0.42f) / 0.18f) : Mix(0.345f, 0.53f, (level - 0.60f) / 0.25f);
        Gleams[0] = w < 0.02f ? default : new Gleam(on + lies * level, lies * 0.14f, wide);
        // And in the gap, while there is one.
        Gleams[1] = between < 0.06f || w < 0.02f || hangs ? default : new Gleam(foot + stands * (Low + 0.5f * between), stands * (0.55f * between), 1.02f);
    }
}
