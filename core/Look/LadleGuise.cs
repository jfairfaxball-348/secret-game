using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// A branch that was worn smooth, lying in a ring on three legs as thin as canes. At its front it ends in a bowl, and at its back a stone keeps it level. It kneels to fetch something. To throw
/// it swings the bowl all the way round itself, over everybody's head, and the stone goes round on the other side.
/// </summary>
public sealed class LadleGuise : Guise
{
    private const int Pieces = 4, Legs = 3;
    private const int BowlBone = 0, PoleBone = 1, TailBone = PoleBone + Pieces, StoneBone = TailBone + 1, HubBone = StoneBone + 1, LegBone = HubBone + 1, Bones = LegBone + 2 * Legs;
    private const int Pole = 2, Hub = Pole + Pieces, Tail = Hub + 1, Stone = Tail + 1, Ring = Stone + 2, Leg = Ring + 2;
    /// <summary>From where it lies in the ring to the middle of the bowl, to its other end, and the two parts of a leg.</summary>
    private const float Long = 2.60f, Back = 1.05f, Thigh = 1.24f, Shin = 1.30f;
    /// <summary>The bowl: how deep it is, and how far from its middle the pole begins.</summary>
    private const float Deep = 0.50f, Edge = 0.47f;

    private static readonly Vector3[] AtRest = Resting();
    public static readonly Mould Cast = new(Mould.Still(AtRest, Bones), Joined(), Made, -0.12f, 4.80f, 3.0f, LegBone, LegBone + 2 * Legs - 1, 0f, new Vector3(7f, 6f, 8f));

    private readonly Ladle _ladle;
    private readonly Sole[] _soles = new Sole[Legs];
    private readonly Trailing[] _toes = new Trailing[Legs];
    private Trailing _bends, _stone, _hub;
    private Vector3 _planted, _way, _up = Vector3.UnitY;
    private float _round, _spins, _reach, _high;
    private bool _stood, _vaults;

    public LadleGuise(Ladle ladle) : base(ladle, Cast) => _ladle = ladle;

    /// <summary>Which way a leg goes, in radians from the front to its left.</summary>
    private static float Side(int leg) => leg switch { 0 => 0.72f, 1 => -0.72f, _ => MathF.PI };

    /// <summary>The bowl lies lowest, for it fills first, then comes the pole, the stone, and the legs at the very end.</summary>
    private static Vector3[] Resting()
    {
        var j = new Vector3[Leg + 3 * Legs];
        (j[0], j[1]) = (Vector3.Zero, new Vector3(0f, Deep, 0f));
        for (int i = 0; i <= Pieces; i++) j[Pole + i] = new Vector3(0f, 0.36f + (3f - 0.36f) * i / Pieces, -Edge);
        j[Tail] = new Vector3(0f, 3f + Back, -Edge);
        (j[Stone], j[Stone + 1]) = (j[Tail], j[Tail] + new Vector3(0f, 0.64f, 0f));
        (j[Ring], j[Ring + 1]) = (new Vector3(0f, 2.9f, -Edge), new Vector3(0f, 3.1f, -Edge));
        for (int leg = 0; leg < Legs; leg++)
        {
            var (x, z) = MathF.SinCos(Side(leg));
            j[Leg + 3 * leg] = new Vector3(x * 0.19f, 3.0f, z * 0.19f - Edge);
            j[Leg + 3 * leg + 1] = new Vector3(x * 0.72f, 1.88f, z * 0.72f - Edge);
            j[Leg + 3 * leg + 2] = new Vector3(x * 0.95f, 0.60f, z * 0.95f - Edge);
        }
        return j;
    }

    private static (int, int)[] Joined()
    {
        var bones = new (int, int)[Bones];
        bones[BowlBone] = (0, 1);
        for (int i = 0; i < Pieces; i++) bones[PoleBone + i] = (Pole + i, Pole + i + 1);
        (bones[TailBone], bones[StoneBone], bones[HubBone]) = ((Hub, Tail), (Stone, Stone + 1), (Ring, Ring + 1));
        for (int leg = 0; leg < Legs; leg++) (bones[LegBone + 2 * leg], bones[LegBone + 2 * leg + 1]) = ((Leg + 3 * leg, Leg + 3 * leg + 1), (Leg + 3 * leg + 1, Leg + 3 * leg + 2));
        return bones;
    }

    private static Solid.Mesh Made()
    {
        Vector3[] j = AtRest;
        var all = new Turnings();
        // Thin walls, a lip to one side as if it had been pressed out with a thumb, and a foot that it could stand on.
        all.Wheel(BowlBone, 60, Vector3.Zero, [(-0.05f, 0f), (-0.05f, 0.15f), (-0.02f, 0.19f), (0.03f, 0.20f), (0.07f, 0.29f), (0.16f, 0.415f), (0.29f, 0.495f), (0.43f, 0.525f), (0.49f, 0.545f), (0.515f, 0.530f), (0.50f, 0.495f), (0.38f, 0.470f), (0.25f, 0.405f), (0.15f, 0.300f), (0.09f, 0.15f), (0.08f, 0f)],
            (a, high) => 1f + 0.16f * Smooth(0.20f, 0.5f, high) * MathF.Exp(-Squared(MathF.IEEERemainder(a, MathF.Tau)) / 0.10f) + 0.012f * MathF.Cos(5f * a + 9f * high));
        for (int i = 0; i < Pieces; i++)
        {
            float from = i / (float)Pieces, piece = 1f / Pieces;
            // It was a branch once. Where others grew from it there are knots.
            all.Rod(PoleBone + i, 16, 12, j[Pole + i] - new Vector3(0f, 0.06f, 0f), j[Pole + i + 1] + new Vector3(0f, 0.06f, 0f), (t, a) =>
                Mix(0.058f, 0.104f, from + piece * t) * (1f + 0.07f * MathF.Cos(2f * a + 7f * (from + piece * t)) + 0.24f * MathF.Exp(-Squared((t - 0.42f - 0.2f * (i % 2)) * 11f)) * (0.55f + 0.45f * MathF.Cos(a + 2.4f * i))));
        }
        all.Rod(TailBone, 16, 12, j[Hub] - new Vector3(0f, 0.08f, 0f), j[Tail] + new Vector3(0f, 0.10f, 0f), (t, a) => Mix(0.106f, 0.088f, t) * (1f + 0.35f * MathF.Exp(-Squared((t - 0.93f) * 9f)) + 0.05f * MathF.Cos(3f * a)));
        // A river stone. Nobody has shaped it.
        all.Wheel(StoneBone, 40, j[Stone], [(0.02f, 0f), (0.03f, 0.07f), (0.07f, 0.15f), (0.15f, 0.235f), (0.26f, 0.290f), (0.38f, 0.305f), (0.49f, 0.275f), (0.58f, 0.205f), (0.635f, 0.11f), (0.65f, 0f)],
            (a, high) => 1f + 0.13f * MathF.Cos(a + 0.6f) + 0.08f * MathF.Cos(2f * a + 5f * high) + 0.04f * MathF.Cos(3f * a - 8f * high));
        all.Band(StoneBone, 26, 10, j[Stone] + new Vector3(0f, 0.02f, 0f), Vector3.UnitY, 0.115f, (_, _) => 0.030f);
        all.Band(HubBone, 40, 14, j[Hub], Vector3.UnitY, 0.185f, (t, a) => 0.062f * (1f + 0.10f * MathF.Cos(3f * t)));
        for (int leg = 0; leg < Legs; leg++)
        {
            Vector3 hip = j[Leg + 3 * leg], knee = j[Leg + 3 * leg + 1], toe = j[Leg + 3 * leg + 2];
            all.Rod(LegBone + 2 * leg, 18, 12, hip, knee, (t, _) => Mix(0.066f, 0.040f, t) + 0.030f * MathF.Exp(-Squared((t - 0.96f) * 13f)));
            all.Rod(LegBone + 2 * leg + 1, 20, 12, knee, toe, (t, _) => Mix(0.046f, 0.024f, t) + 0.028f * MathF.Exp(-Squared((t - 0.03f) * 14f)) + 0.022f * MathF.Exp(-Squared((t - 0.97f) * 16f)));
        }
        return all.Mesh;
    }

    private static float Squared(float x) => x * x;

    protected override void Move(bool first)
    {
        Bulk bulk = Foe.Bulk;
        float w = Foe.Weight, t = Foe.Tell;
        Mood mood = Foe.Mood;
        Vector3 at = Foe.At, ahead = new(bulk.Ahead.X, 0f, bulk.Ahead.Y), left = new(ahead.Z, 0f, -ahead.X);
        bool hangs = mood is Mood.Adrift or Mood.Cast;

        float high = Ladle.Pivot + 0.04f * MathF.Sin(Time * 2.1f), often = 3.4f - 1.2f * w;
        Vector3 leans = default, bowl = Foe.Tip;
        switch (mood)
        {
            case Mood.Sleeps: high = 0.20f; break;
            case Mood.Rises: high = Mix(0.20f, Ladle.Pivot, Smooth(0.1f, 0.9f, Foe.Up)); break;
            // It goes down on its knees.
            case Mood.Drinks: (high, leans) = (1.30f, ahead * 0.35f); break;
            case Mood.Gathers: (high, leans, often) = (Ladle.Pivot - 0.28f * Smooth(0f, 0.3f, t) + 0.40f * Smooth(0.35f, 1f, t), -Flat(bowl - at) * (0.30f * t), 5f); break;
            case Mood.Strikes: (high, leans) = (Ladle.Pivot + 0.05f, ahead * 0.2f); break;
            case Mood.Reels: (high, leans, often) = (1.70f, left * (0.25f * MathF.Sin(Time * 11f)), 5f); break;
            case Mood.Open: (high, leans) = (1.05f, ahead * 0.3f); break;
            case Mood.Adrift or Mood.Cast: (high, often) = (1.5f, 0.9f); break;
        }
        _high = first ? high : _high + (high - _high) * Share(mood is Mood.Gathers or Mood.Strikes ? 0.04f : hangs ? 0.5f : 0.10f);
        Vector3 hub = at + leans + new Vector3(0f, _high, 0f);
        if (first) _hub.Set(hub);
        else _hub.Step(hub, often, 0.7f, bulk.Speed);
        Keep(ref _hub, hub, 0.8f);
        hub = _hub.At;

        // Once it has let go the bowl goes on round, until it has lost what drove it.
        if (mood == Mood.Gathers) _round = Ladle.Round(t);
        else if (mood == Mood.Strikes) _round = Ladle.Round(1f) + 1.9f * (1f - MathF.Exp(-6.5f * Foe.Since));
        if (mood == Mood.Strikes)
        {
            var (sin, cos) = MathF.SinCos(_round);
            bowl = hub + (ahead * cos + left * sin) * Long + new Vector3(0f, 0.25f * MathF.Exp(-2f * Foe.Since), 0f);
        }
        // Over its own pole: that stays where it was put, until there is no more of it.
        if (_ladle.Vaults && !_vaults) _planted = at + ahead * 2.3f;
        _vaults = _ladle.Vaults;
        if (_vaults && (_planted - hub).Length() < Long * 1.3f) bowl = _planted with { Y = Floor(_planted) + 0.1f };
        // It goes there round the ring it lies in, and never through that.
        Vector3 reach = bowl - hub, way = reach.Length() > 0.9f ? Unit(reach, ahead) : Unit(ahead + 0.1f * reach, ahead), before = _way;
        bool swings = mood is Mood.Gathers or Mood.Strikes;
        float off = first ? 0f : MathF.Acos(Math.Clamp(Vector3.Dot(_way, way), -1f, 1f));
        way = _way = first ? way : Turned(_way, way, off * Share(swings ? 0.012f : hangs ? 0.5f : 0.05f) is var turns && turns > (swings ? 24f : 10f) * Dt ? (swings ? 24f : 10f) * Dt : turns);
        float far = Math.Clamp(reach.Length(), 2.25f, 3.2f);
        _reach = first ? far : _reach + (far - _reach) * Share(0.05f);
        bowl = hub + way * _reach;

        // It is open to where up is, and when it goes round so fast that nothing falls out, to the middle.
        float spins = mood == Mood.Gathers ? Smooth(0.3f, 0.9f, t) : mood == Mood.Strikes ? MathF.Exp(-5f * Foe.Since) : 0f;
        _spins = first ? spins : _spins + (spins - _spins) * Share(0.05f);
        Vector3 up = Unit(Vector3.UnitY - way * Vector3.Dot(Vector3.UnitY, way), ahead);
        up = Unit(up - way * (0.9f * _spins), up);
        if (mood == Mood.Open) up = Unit(up * 0.3f + way * 0.9f, up);
        _up = first ? up : Turned(_up, up, 14f * Dt);
        Vector3 away = Unit(way - _up * Vector3.Dot(way, _up), ahead), foot = bowl - _up * (0.5f * Deep);
        (Pose.Joints[0], Pose.Joints[1], Pose.Fronts[BowlBone]) = (foot, foot + _up * Deep, away);

        // The pole bends when it is swung, and the more there is at its end.
        Vector3 from = foot + _up * 0.36f - away * Edge, sags = new Vector3(0f, hangs ? 0f : -0.08f - 0.12f * w, 0f) - (first ? default : (way - before) * (0.011f * _reach / Dt));
        if (first) _bends.Set(sags);
        else _bends.Step(sags, 6f - 2f * w, 0.30f);
        Keep(ref _bends, default, 0.36f);
        Vector3 bends = 0.5f * (from + hub) + 2f * _bends.At;
        for (int i = 0; i <= Pieces; i++)
        {
            float s = i / (float)Pieces;
            Pose.Joints[Pole + i] = from * ((1f - s) * (1f - s)) + bends * (2f * s * (1f - s)) + hub * (s * s);
            if (i > 0) Pose.Fronts[PoleBone + i - 1] = Across(Pose.Joints[Pole + i] - Pose.Joints[Pole + i - 1]);
        }
        Vector3 tail = hub + Unit(hub - bends, -way) * Back;
        Pose.Joints[Tail] = tail;
        Pose.Fronts[TailBone] = Across(tail - hub);

        // The stone hangs down, or flies out on the other side.
        Vector3 hung = tail + new Vector3(0f, -0.64f, 0f) + Unit(tail - hub, -ahead) * (1.5f * _spins);
        if (first) _stone.Set(hung);
        else _stone.Step(hung, 1.9f + 3f * _spins, 0.22f, bulk.Speed);
        Vector3 drop = Unit(_stone.At - tail, -Vector3.UnitY);
        _stone.At = tail + drop * Math.Clamp((_stone.At - tail).Length(), 0.64f, 0.70f);
        (Pose.Joints[Stone], Pose.Joints[Stone + 1], Pose.Fronts[StoneBone]) = (tail, tail + drop * 0.64f, Across(drop));

        // The ring stands across the pole.
        Vector3 along = Unit(hub - Pose.Joints[Pole + Pieces - 1] + tail - hub, way);
        (Pose.Joints[Ring], Pose.Joints[Ring + 1], Pose.Fronts[HubBone]) = (hub - along * 0.1f, hub + along * 0.1f, Across(along));

        Walks(first, hangs, at, hub, bulk, w, mood);
        Swash(0f, 0f);

        // What is in the bowl, or what has left it.
        if (_ladle.Slung)
        {
            Vector3 speed = _ladle.Goes;
            Gleams[0] = new Gleam(_ladle.Shot, Unit(speed, ahead) * (1f + 0.030f * speed.Length()), 0.16f + 0.115f * MathF.Cbrt(_ladle.Load) * 1.15f);
        }
        else
        {
            float shows = mood == Mood.Strikes ? 0.25f * w : Smooth(0f, 0.75f, w), level = 0.11f + 0.34f * shows;
            Gleams[0] = w < 0.02f || mood is Mood.Open or Mood.Sleeps ? default : new Gleam(foot + _up * level, _up * 0.16f, Mix(0.20f, 0.475f, MathF.Sqrt(shows)));
        }
    }

    private static Vector3 Flat(Vector3 v) => Unit(v with { Y = 0f }, Vector3.UnitZ);

    /// <summary>A direction across that one, and the same for nearly the same.</summary>
    private static Vector3 Across(Vector3 along) => Unit(Vector3.UnitY - along * (Vector3.Dot(Vector3.UnitY, along) / MathF.Max(along.LengthSquared(), 1e-6f)), Vector3.UnitZ);

    /// <summary>Nothing of it is ever further from where it belongs than that.</summary>
    private static void Keep(ref Trailing thing, Vector3 to, float most)
    {
        Vector3 off = thing.At - to;
        if (off.Length() is var far && far > most) thing.At = to + off * (most / far);
    }

    private void Walks(bool first, bool hangs, Vector3 at, Vector3 hub, Bulk bulk, float w, Mood mood)
    {
        bool stands = bulk.OnGround && !hangs, sunk = mood == Mood.Sleeps;
        float wide = sunk ? 1.9f : mood switch { Mood.Drinks or Mood.Open => 1.45f, Mood.Gathers => 1.28f, Mood.Strikes => 1.2f, Mood.Reels => 1.2f, _ => 0.98f };
        for (int leg = 0; leg < Legs; leg++)
        {
            ref Sole sole = ref _soles[leg];
            var (x, z) = MathF.SinCos(bulk.Facing + Side(leg));
            Vector3 out_ = new(x, 0f, z), hip = hub + out_ * 0.19f;
            if (stands)
            {
                Vector3 home = at + out_ * wide;
                if (!_stood || first) (sole.Goes, sole.From, sole.Way) = (!first, _toes[leg].At, 0f);
                if (first) { sole.At = home with { Y = Floor(home) }; sole.Goes = false; }
                // One after the other, for with two of three in the air it would fall over.
                bool may = !_soles[(leg + 1) % Legs].Goes && !_soles[(leg + 2) % Legs].Goes;
                Tread(ref sole, home, 0.42f, may, Mix(0.13f, 0.26f, w) * (sunk ? 3f : 1f), sunk ? 0.05f : 0.42f, 0.12f + 0.24f * w);
                _toes[leg].Set(sole.At);
            }
            else
            {
                Vector3 to = hip + out_ * (0.45f + 0.1f * MathF.Sin(Time * 1.3f + 2f * leg)) - new Vector3(0f, _vaults ? 1.5f : 1.9f, 0f) - new Vector3(bulk.Level.X, 0f, bulk.Level.Y) * 0.05f;
                _toes[leg].Step(to, 2.2f, 0.5f, bulk.Speed);
                Vector3 off = _toes[leg].At - hip;
                if (off.Length() > 2.5f) _toes[leg].At = hip + off * (2.5f / off.Length());
                if (mood != Mood.Cast && Foe.Ground.Has(_toes[leg].At.X, _toes[leg].At.Z)) _toes[leg].At.Y = MathF.Max(_toes[leg].At.Y, Foe.Ground.GroundAt(_toes[leg].At.X, _toes[leg].At.Z));
                (sole.At, sole.Goes) = (_toes[leg].At, false);
            }
            Vector3 toe = _toes[leg].At, knee = Bent(hip, ref toe, Thigh, Shin, out_ + Vector3.UnitY * 0.5f, out Vector3 hinge);
            Limb(Leg + 3 * leg, Leg + 3 * leg + 1, Leg + 3 * leg + 2, LegBone + 2 * leg, LegBone + 2 * leg + 1, hip, knee, toe, hinge);
        }
        _stood = stands;
    }
}
