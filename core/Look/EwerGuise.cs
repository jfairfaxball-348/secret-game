using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// The jug hangs between four long legs like something in a cradle, and sways when they go. What it drinks with grows out of its mouth and is as long as the rest of it is tall: a neck
/// with nothing at the end of it.
/// </summary>
public sealed class EwerGuise : Guise
{
    private const int Foot = 0, Top = 1, Neck = 2, Pieces = 8, Legs = Neck + Pieces + 1, Many = 4;
    private const int Jug = 0, NeckBone = 1, LegBone = NeckBone + Pieces;
    /// <summary>How tall the jug is, how long the neck, and the two parts of a leg.</summary>
    private const float Tall = 0.88f, Long = 2.2f, Thigh = 0.83f, Shin = 1.63f;
    /// <summary>Where the hips are on the jug: from its middle, and how high up.</summary>
    private const float Hips = 0.33f, HipsUp = 0.50f;

    private static readonly Vector3[] AtRest = Resting();
    public static readonly Mould Cast = new(Mould.Still(AtRest, LegBone + 2 * Many), Bones(), Made, -0.16f, 1.72f, 0.80f, LegBone, LegBone + 2 * Many - 1, 0f, new Vector3(6f, 7f, 6f));

    private readonly Ewer _ewer;
    private readonly Sole[] _soles = new Sole[Many];
    private readonly Trailing[] _toes = new Trailing[Many];
    private readonly Vector3[] _curve = new Vector3[25];
    private Spring _high, _pitch, _roll, _on;
    private Vector3 _points;
    private Vector2 _pull, _level;
    private float _gulp;
    private bool _stood;

    public EwerGuise(Ewer ewer) : base(ewer, Cast) => _ewer = ewer;

    // ---- its shape -------------------------------------------------------------------------------------

    /// <summary>Which way a leg goes, in radians from the front to its left.</summary>
    private static float Side(int leg) => leg switch { 0 => 0.72f, 1 => -0.72f, 2 => MathF.PI - 0.80f, _ => -MathF.PI + 0.80f };

    private static Vector3[] Resting()
    {
        var j = new Vector3[Legs + 3 * Many];
        (j[Foot], j[Top]) = (Vector3.Zero, new Vector3(0f, Tall, 0f));
        // The neck goes up first and then on ahead, rising all the way, for in this order it fills.
        ReadOnlySpan<Vector3> neck = [new(0f, Tall, 0f), new(0f, 1.14f, 0.01f), new(0f, 1.34f, 0.17f), new(0f, 1.41f, 0.44f), new(0f, 1.46f, 0.72f), new(0f, 1.51f, 1.00f), new(0f, 1.56f, 1.28f), new(0f, 1.61f, 1.56f), new(0f, 1.66f, 1.84f)];
        neck.CopyTo(j.AsSpan(Neck));
        for (int leg = 0; leg < Many; leg++)
        {
            var (x, z) = MathF.SinCos(Side(leg));
            j[Legs + 3 * leg] = new Vector3(x * Hips, HipsUp, z * Hips);
            j[Legs + 3 * leg + 1] = new Vector3(x * 0.80f, 1.19f, z * 0.80f);
            j[Legs + 3 * leg + 2] = new Vector3(x * 0.99f, -0.43f, z * 0.99f);
        }
        return j;
    }

    private static (int, int)[] Bones()
    {
        var bones = new (int, int)[LegBone + 2 * Many];
        bones[Jug] = (Foot, Top);
        for (int i = 0; i < Pieces; i++) bones[NeckBone + i] = (Neck + i, Neck + i + 1);
        for (int leg = 0; leg < Many; leg++) (bones[LegBone + 2 * leg], bones[LegBone + 2 * leg + 1]) = ((Legs + 3 * leg, Legs + 3 * leg + 1), (Legs + 3 * leg + 1, Legs + 3 * leg + 2));
        return bones;
    }

    private static Solid.Mesh Made()
    {
        Vector3[] j = AtRest;
        var solid = new Solid();
        // Narrow at the foot, widest above the middle, and a collar where the neck begins.
        solid.Ball(Jug, new Vector3(0f, 0.46f, 0f), new Vector3(0.37f, 0.40f, 0.37f), 0f);
        solid.Cone(Jug, new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.16f, 0f), 0.135f, 0.17f, 0.10f);
        solid.Cone(Jug, new Vector3(0f, 0.74f, 0f), new Vector3(0f, Tall, 0f), 0.17f, 0.115f, 0.14f);
        solid.Ring(Jug, new Vector3(0f, Tall + 0.015f, 0f), 0.135f, 0.135f, 0.036f, 1f, 0.03f, 0.5f * MathF.PI);
        // The handle, by which it once was carried.
        ReadOnlySpan<Vector3> handle = [new(0f, 0.80f, -0.10f), new(0f, 0.87f, -0.34f), new(0f, 0.80f, -0.54f), new(0f, 0.60f, -0.62f), new(0f, 0.38f, -0.53f), new(0f, 0.28f, -0.32f)];
        for (int i = 0; i + 1 < handle.Length; i++) solid.Cone(Jug, handle[i], handle[i + 1], 0.046f, 0.046f, 0.04f);
        for (int i = 0; i < Pieces; i++)
        {
            float a = i / (float)Pieces, b = (i + 1f) / Pieces;
            solid.Cone(NeckBone + i, j[Neck + i], j[Neck + i + 1], 0.098f - 0.040f * a, 0.098f - 0.040f * b, i == 0 ? 0.06f : 0.03f);
        }
        // It ends in a lip, open like that of a jug, and that is all.
        Vector3 lip = j[Neck + Pieces], along = Vector3.Normalize(lip - j[Neck + Pieces - 1]);
        solid.Cone(NeckBone + Pieces - 1, lip - 0.13f * along, lip - 0.01f * along, 0.055f, 0.135f, 0.05f);
        solid.Bore(lip + 0.10f * along, lip - 0.20f * along, 0.135f, 0.020f, 0.015f);
        for (int leg = 0; leg < Many; leg++)
        {
            Vector3 hip = j[Legs + 3 * leg], knee = j[Legs + 3 * leg + 1], toe = j[Legs + 3 * leg + 2];
            solid.Cone(LegBone + 2 * leg, hip, knee, 0.092f, 0.058f, 0.09f);
            solid.Ball(LegBone + 2 * leg, knee, new Vector3(0.080f), 0.03f);
            solid.Cone(LegBone + 2 * leg + 1, knee, toe, 0.062f, 0.013f, 0.02f);
        }
        return solid.Triangles(0.0215f, 0.05f);
    }

    // ---- how it carries itself -------------------------------------------------------------------------

    protected override void Move(bool first)
    {
        Bulk bulk = Foe.Bulk;
        float w = Foe.Weight, t = Foe.Tell;
        Vector3 at = Foe.At, ahead = new(bulk.Ahead.X, 0f, bulk.Ahead.Y), left = new(ahead.Z, 0f, -ahead.X);
        Mood mood = Foe.Mood;
        bool hangs = mood is Mood.Adrift or Mood.Cast;

        // What hangs between the legs swings after them.
        Vector2 pull = (bulk.Level - _level) / Dt;
        _level = bulk.Level;
        if (first || pull.Length() > 120f) pull = Vector2.Zero;
        _pull += (pull - _pull) * Share(0.10f);
        float onward = Vector2.Dot(_pull, bulk.Ahead), aside = Vector2.Dot(_pull, new Vector2(left.X, left.Z));

        // Its middle: how high, how far ahead, and how it leans.
        float high = _ewer.Back - Tall, on = 0f, pitch = 0.05f, roll = 0f, often = 3.2f - 1.4f * w;
        switch (mood)
        {
            case Mood.Sleeps: (high, on, pitch, roll) = (-0.66f, 0f, 0.62f, 0.35f); break;
            case Mood.Rises:
                float up = Smooth(0.15f, 0.85f, Foe.Up);
                (high, pitch, roll) = (Mix(-0.66f, high, up), Mix(0.62f, 0.05f, up), Mix(0.35f, 0f, up) + 0.05f * MathF.Sin(Time * 31f) * (1f - up));
                break;
            case Mood.Drinks: (high, on, pitch) = (high - 0.10f, 0.12f, 0.24f); break;
            case Mood.Gathers: (high, on, pitch, often) = (high + 0.10f * t, -0.32f * t, -0.05f - 0.42f * t, 4.5f); break;
            case Mood.Strikes: (high, on, pitch, often) = (high - 0.05f, 0.55f, 0.50f, 9f); break;
            case Mood.Rests when Foe.Since < 0.45f * Foe.Tuning.Rests.At(w): (high, on, pitch, often) = (high - 0.12f, 0.48f, 0.42f, 5f); break;
            case Mood.Reels: (high, pitch, roll, often) = (high - 0.08f, -0.38f, 0.30f * MathF.Sin(Time * 13f), 5f); break;
            case Mood.Open: (high, on, pitch, roll, often) = (high - 0.30f, 0.10f, 0.55f, 0.16f * MathF.Sin(Time * 5f), 4f); break;
            case Mood.Adrift or Mood.Cast: (high, pitch, roll, often) = (0.52f, 0.30f * MathF.Sin(Time * 0.9f), 0.25f * MathF.Sin(Time * 0.7f + 1f), 0.9f); break;
        }
        if (Foe.Pinned > 0f) (high, pitch) = (0.02f, 0.2f);
        if (!hangs) (pitch, roll) = (pitch - Math.Clamp(onward / 38f, -0.35f, 0.35f), roll - Math.Clamp(aside / 38f, -0.35f, 0.35f));
        if (first) { _high.Set(high); _pitch.Set(pitch); _roll.Set(roll); _on.Set(on); }
        else { _high.Step(high, often, 0.75f); _pitch.Step(pitch, hangs ? 0.8f : 1.9f + 0.4f * often, 0.42f); _roll.Step(roll, hangs ? 0.8f : 1.9f, 0.30f); _on.Step(on, often, 0.8f); }
        Bearing.Frame(bulk.Facing, _pitch.At, _roll.At, out Vector3 front, out Vector3 side, out Vector3 rises);
        // It hangs from its hips, so it turns about them.
        Vector3 hung = at + new Vector3(0f, _high.At + HipsUp, 0f) + ahead * _on.At, foot = hung - rises * HipsUp, top = foot + rises * Tall;
        (Pose.Joints[Foot], Pose.Joints[Top], Pose.Fronts[Jug]) = (foot, top, front);

        Walks(first, hangs, at, hung, bulk, w, front, side, rises);
        Bends(first, top, rises, front, ahead, mood, w);
        Swash(_roll.At, _pitch.At);
    }

    private void Walks(bool first, bool hangs, Vector3 at, Vector3 hung, Bulk bulk, float w, Vector3 front, Vector3 side, Vector3 rises)
    {
        bool stands = bulk.OnGround && !hangs, sunk = Foe.Mood == Mood.Sleeps;
        // Asleep they lie about it, and stick out of the ground like dry sticks. Open, they slide from under it.
        float wide = sunk ? 1.75f : Foe.Mood == Mood.Open ? 1.30f : Foe.Mood == Mood.Reels ? 1.12f : 0.97f + 0.06f * w;
        for (int leg = 0; leg < Many; leg++)
        {
            ref Sole sole = ref _soles[leg];
            float turned = Side(leg);
            var (x, z) = MathF.SinCos(turned);
            var (wx, wz) = MathF.SinCos(bulk.Facing + turned);
            Vector3 out_ = new(wx, 0f, wz), hip = hung + side * (x * Hips) + front * (z * Hips);
            if (stands)
            {
                Vector3 home = at + out_ * wide;
                if (!_stood || first) (sole.Goes, sole.From, sole.Way) = (!first, _toes[leg].At, 0f);
                if (first) { sole.At = home with { Y = Floor(home) }; sole.Goes = false; }
                // Those that stand across from each other go together.
                bool may = !_soles[leg ^ 1].Goes && !_soles[leg ^ 2].Goes;
                Tread(ref sole, home, 0.36f, may, Mix(0.15f, 0.30f, w) * (sunk ? 3f : 1f), sunk ? 0.05f : 0.30f, 0.16f + 0.34f * w);
                _toes[leg].Set(sole.At, default);
            }
            else
            {
                Vector3 to = hip + out_ * (0.26f + 0.05f * MathF.Sin(Time * 1.3f + leg)) - new Vector3(0f, 1.62f, 0f);
                _toes[leg].Step(to, 1.5f, 0.45f, bulk.Speed);
                Vector3 off = _toes[leg].At - hip;
                if (off.Length() > 2.6f) _toes[leg].At = hip + off * (2.6f / off.Length());
                if (Foe.Mood != Mood.Cast && Foe.Ground.Has(_toes[leg].At.X, _toes[leg].At.Z)) _toes[leg].At.Y = MathF.Max(_toes[leg].At.Y, Foe.Ground.GroundAt(_toes[leg].At.X, _toes[leg].At.Z));
                (sole.At, sole.Goes) = (_toes[leg].At, false);
            }
            Vector3 toe = _toes[leg].At, knee = Bent(hip, ref toe, Thigh, Shin, out_ * 0.8f + rises * 1.5f, out Vector3 hinge);
            Limb(Legs + 3 * leg, Legs + 3 * leg + 1, Legs + 3 * leg + 2, LegBone + 2 * leg, LegBone + 2 * leg + 1, hip, knee, toe, hinge);
        }
        _stood = stands;
    }

    /// <summary>The neck: a curve that leaves the jug upwards, comes to where the mouth is, and is always as long, unless that is too far away. Then it is drawn out.</summary>
    private void Bends(bool first, Vector3 from, Vector3 leaves, Vector3 front, Vector3 ahead, Mood mood, float w)
    {
        Vector3 tip = Foe.Tip, down = -Vector3.UnitY, points = mood switch
        {
            Mood.Drinks => down + 0.15f * ahead,
            Mood.Gathers => ahead - 0.25f * Vector3.UnitY,
            Mood.Strikes => Unit(tip - Foe.Before, ahead),
            Mood.Rests => Unit(tip - from, ahead) + 0.8f * down,
            Mood.Adrift or Mood.Cast or Mood.Open => down + 0.2f * ahead,
            Mood.Sleeps or Mood.Rises => ahead + 0.3f * down,
            _ => ahead + 0.9f * down,
        };
        points = Unit(points, ahead);
        _points = first ? points : Unit(_points + (points - _points) * Share(mood == Mood.Strikes ? 0.02f : 0.07f), points);
        // The lip itself is what it drinks with, and what it strikes with is all of the last piece.
        float far = (tip - from).Length(), low = 0.05f, high = 9f;
        if (far < Long)
            for (int i = 0; i < 12; i++)
            {
                float middle = 0.5f * (low + high);
                if (Curve(from, leaves * (middle * 0.8f), tip, _points * middle) < Long) low = middle; else high = middle;
            }
        else low = MathF.Max(0.05f, 0.5f * Long / far);
        Curve(from, leaves * (low * 0.8f), tip, _points * low);

        Lay(_curve, Pose.Joints.AsSpan(Neck, Pieces + 1));
        // Each piece is turned as the one before it, and no further than it has to be.
        Vector3 faces = front;
        _gulp = Foe.Drinking > 0f ? _gulp + Dt * 1.5f : MathF.Max(MathF.Floor(_gulp), _gulp - Dt);
        for (int i = 0; i < Pieces; i++)
        {
            Vector3 way = Unit(Pose.Joints[Neck + i + 1] - Pose.Joints[Neck + i], leaves);
            faces = Unit(faces - way * Vector3.Dot(faces, way), Unit(Vector3.Cross(way, new Vector3(0.3f, 0.2f, 0.9f)), Vector3.UnitX));
            Pose.Fronts[NeckBone + i] = faces;
            // What it swallows can be seen going down.
            float swallows = Foe.Drinking > 0f ? MathF.Pow(MathF.Max(0f, MathF.Sin(MathF.PI * (_gulp * 2f + i * 0.45f))), 3f) : 0f, to = 1f + 0.55f * swallows + 0.25f * w * (1f - i / (float)Pieces);
            Wide[NeckBone + i] += (to - Wide[NeckBone + i]) * Share(0.04f);
        }
        Wide[Jug] += (0.94f + 0.12f * w - Wide[Jug]) * Share(0.2f);
    }

    /// <summary>Fills in the curve, and returns how long it is.</summary>
    private float Curve(Vector3 a, Vector3 leaves, Vector3 b, Vector3 arrives)
    {
        float all = 0f;
        for (int i = 0; i < _curve.Length; i++)
        {
            float s = i / (_curve.Length - 1f), s2 = s * s, s3 = s2 * s;
            _curve[i] = a * (2f * s3 - 3f * s2 + 1f) + leaves * (s3 - 2f * s2 + s) + b * (3f * s2 - 2f * s3) + arrives * (s3 - s2);
            if (i > 0) all += (_curve[i] - _curve[i - 1]).Length();
        }
        return all;
    }
}
