using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// All shoulders, and nothing on them but an eye that a rope goes through. Its head is at the other end of that. It walks bowed under what it drags, both fists go to the rope
/// when it hauls, and whenever the bell goes round, all of it goes round after it.
/// </summary>
public sealed class TollerGuise : Guise
{
    private const int Pelvis = 0, Waist = 1, Neck = 2, Eye = 3, Shoulder = 4, Elbow = 6, Fist = 8, Hip = 10, Knee = 12, Sole_ = 14, BellTop = 16, BellFoot = 17, Joints = 18;
    private const int PelvisBone = 0, Chest = 1, EyeBone = 2, Arm = 3, Forearm = 5, ThighBone = 7, ShinBone = 9, Bell = 11, Bones = 12;
    private const float Belly = 0.36f, Back = 0.82f, Upper = 0.74f, Lower = 0.82f, Thigh = 0.56f, Shin = 0.58f, Wideness = 0.62f, Stance = 0.33f;
    /// <summary>Half of how long the bell is, and where the eye is, as seen from the top of its chest.</summary>
    private const float Half = 0.55f, EyeUp = 0.17f, EyeOn = 0.20f;

    private static readonly Vector3[] AtRest = Resting();
    public static readonly Mould Cast = new(Mould.Still(AtRest, Bones),
    [
        (Pelvis, Waist), (Waist, Neck), (Neck, Eye), (Shoulder, Elbow), (Shoulder + 1, Elbow + 1), (Elbow, Fist), (Elbow + 1, Fist + 1),
        (Hip, Knee), (Hip + 1, Knee + 1), (Knee, Sole_), (Knee + 1, Sole_ + 1), (BellTop, BellFoot),
    ], Made, -0.15f, 2.70f, 2.12f, Arm, Forearm + 1, 4.6f, new Vector3(7f, 8f, 8f));

    private readonly Toller _toller;
    private readonly Sole[] _soles = new Sole[2];
    private readonly Trailing[] _hands = new Trailing[2], _feet = new Trailing[2];
    private Spring _high, _bow, _roll, _on, _twist, _aside;
    private Vector3 _hung = Vector3.UnitY, _face = Vector3.UnitZ;
    private float _yaw, _haul;
    private bool _stood;

    public TollerGuise(Toller toller) : base(toller, Cast) => _toller = toller;

    // ---- its shape -------------------------------------------------------------------------------------

    private static Vector3[] Resting()
    {
        var j = new Vector3[Joints];
        (j[Pelvis], j[Waist], j[Neck], j[Eye]) = (new(0f, 1.08f, 0f), new(0f, 1.44f, 0.02f), new(0f, 2.24f, 0.16f), new(0f, 2.41f, 0.36f));
        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? 1f : -1f;
            (j[Shoulder + side], j[Elbow + side], j[Fist + side]) = (new(x * Wideness, 2.08f, 0.04f), new(x * 0.88f, 1.39f, 0.02f), new(x * 0.94f, 0.58f, 0.18f));
            (j[Hip + side], j[Knee + side], j[Sole_ + side]) = (new(x * 0.26f, 1.04f, 0f), new(x * 0.31f, 0.50f, 0.07f), new(x * Stance, -0.05f, 0f));
        }
        // Behind it, and not touching it anywhere, or the two would grow together. It fills as its belly does.
        (j[BellTop], j[BellFoot]) = (new(0f, 1.00f + 2f * Half, -2.0f), new(0f, 1.00f, -2.0f));
        return j;
    }

    private static Solid.Mesh Made()
    {
        Vector3[] j = AtRest;
        var solid = new Solid();
        for (int side = 0; side < 2; side++)
        {
            solid.Cone(ThighBone + side, j[Hip + side], j[Knee + side], 0.235f, 0.180f, side == 0 ? 0f : 0.03f);
            solid.Cone(ShinBone + side, j[Knee + side], j[Sole_ + side] + new Vector3(0f, 0.17f, 0f), 0.185f, 0.205f, 0.05f);
            solid.Ball(ShinBone + side, j[Sole_ + side] + new Vector3(0f, 0.12f, 0.05f), new Vector3(0.25f, 0.16f, 0.30f), 0.08f);
        }
        solid.Apart(ThighBone, ThighBone + 1, PelvisBone);
        solid.Cone(PelvisBone, j[Pelvis] - new Vector3(0f, 0.06f, 0f), j[Waist], 0.30f, 0.37f, 0.16f, new Vector3(1.22f, 1f, 0.95f));
        solid.Ball(Chest, new Vector3(0f, 1.76f, 0.03f), new Vector3(0.60f, 0.52f, 0.46f), 0.20f);
        solid.Ball(Chest, new Vector3(0f, 2.12f, -0.09f), new Vector3(0.62f, 0.37f, 0.45f), 0.16f);
        for (int side = 0; side < 2; side++) solid.Ball(Chest, j[Shoulder + side] + new Vector3(side == 0 ? -0.05f : 0.05f, 0f, 0f), new Vector3(0.28f, 0.26f, 0.28f), 0.14f);
        // The eye.
        solid.Cone(EyeBone, j[Neck] - new Vector3(0f, 0.02f, 0.02f), j[Neck] + new Vector3(0f, 0.07f, 0.09f), 0.17f, 0.12f, 0.12f);
        solid.Ring(EyeBone, j[Eye] + new Vector3(0f, 0.02f, 0.02f), 0.165f, 0.185f, 0.062f, 1.1f, 0.05f, 0.6f);
        for (int side = 0; side < 2; side++)
        {
            solid.Cone(Arm + side, j[Shoulder + side], j[Elbow + side], 0.190f, 0.135f, 0.09f);
            solid.Cone(Forearm + side, j[Elbow + side], j[Fist + side], 0.140f, 0.175f, 0.05f);
            solid.Ball(Forearm + side, j[Fist + side] - new Vector3(0f, 0.06f, 0f), new Vector3(0.19f, 0.21f, 0.20f), 0.06f);
        }
        // The head: long, with a flat face and a nose, as they were made to lie on their backs. A rope goes through the top of it.
        var middle = new Vector3(0f, 1.00f + Half, -2.0f);
        solid.Ball(Bell, middle + new Vector3(0f, 0.06f, -0.02f), new Vector3(0.40f, 0.50f, 0.36f), 0f);
        solid.Cone(Bell, middle + new Vector3(0f, -0.10f, 0.02f), middle + new Vector3(0f, -0.42f, 0.07f), 0.27f, 0.13f, 0.16f, new Vector3(1.1f, 1f, 0.9f));
        solid.Cone(Bell, middle + new Vector3(0f, 0.20f, 0.30f), middle + new Vector3(0f, -0.08f, 0.40f), 0.045f, 0.085f, 0.07f);
        solid.Ball(Bell, middle + new Vector3(0f, 0.03f, 0.98f), new Vector3(0.75f, 0.90f, 0.60f), 0.05f, carves: true);
        solid.Cone(Bell, middle + new Vector3(0f, 0.18f, 0.29f), middle + new Vector3(0f, -0.10f, 0.40f), 0.045f, 0.085f, 0.06f);
        solid.Ring(Bell, middle + new Vector3(0f, 0.58f, -0.04f), 0.115f, 0.125f, 0.055f, 1.1f, 0.05f);
        return solid.Triangles(0.030f, 0.07f);
    }

    // ---- how it carries itself -------------------------------------------------------------------------

    protected override void Move(bool first)
    {
        Bulk bulk = Foe.Bulk;
        float w = Foe.Weight, t = Foe.Tell, share = Foe.Mood == Mood.Rests ? Math.Clamp(Foe.Since / Foe.Tuning.Rests.At(w), 0f, 1f) : 0f;
        Mood mood = Foe.Mood;
        Vector3 at = Foe.At, tip = Foe.Tip;
        bool hangs = mood is Mood.Adrift or Mood.Cast, round = Foe.Other && mood is Mood.Gathers or Mood.Strikes, sunk = mood == Mood.Sleeps;

        // Whenever the bell goes round, it goes round with it.
        Vector3 out_ = tip - at;
        float turned = round && mood == Mood.Strikes ? MathF.Atan2(out_.X, out_.Z) - 0.25f : bulk.Facing, off = MathF.IEEERemainder(turned - _yaw, MathF.Tau), most = 26f * Dt;
        _yaw = first ? bulk.Facing : MathF.IEEERemainder(_yaw + Math.Clamp(off * Share(round ? 0.03f : 0.06f), -most, most), MathF.Tau);
        Vector3 ahead = new(MathF.Sin(_yaw), 0f, MathF.Cos(_yaw)), left = new(ahead.Z, 0f, -ahead.X);

        float high = 1.08f - 0.07f * w, bow = 0.20f + 0.16f * w, roll = 0f, on = 0f, twist = 0f, often = 2.4f - 1.0f * w, pace = bulk.Level.Length(), haul = 0f;
        switch (mood)
        {
            case Mood.Sleeps: (high, bow) = (-0.72f, 0.45f); break;
            case Mood.Rises:
                float up = Smooth(0.1f, 0.9f, Foe.Up);
                (high, bow, often) = (Mix(-0.72f, high, up), Mix(0.75f, bow, up), 4f);
                break;
            case Mood.Gathers when round: (high, bow, twist, haul) = (high - 0.24f * t, 0.42f, -0.85f * Smooth(0f, 0.8f, t), 1f); often = 3f; break;
            case Mood.Strikes when round: (high, bow, roll, haul, often) = (high - 0.14f, 0.16f, 0f, 1f, 5f); break;
            case Mood.Gathers:
                // First it bows under the rope and pulls, and then it leans back under what hangs over it.
                float pulls = Smooth(0f, 0.22f, t) * (1f - Smooth(0.35f, 0.75f, t));
                (high, bow, on, haul, often) = (high - 0.16f * pulls + 0.05f * t, Mix(0.30f, -0.34f, Smooth(0.35f, 0.85f, t)) + 0.62f * pulls, 0.10f * pulls - 0.14f * Smooth(0.5f, 1f, t), 1f, 3.6f);
                break;
            case Mood.Strikes: (high, bow, on, haul, often) = (high - 0.20f, 1.05f, 0.26f, 1f, 8f); break;
            case Mood.Rests when !Foe.Other:
                float back = Smooth(0.5f, 1f, share);
                (high, bow, on, haul, often) = (high - 0.22f * (1f - back), Mix(0.98f, bow, back), Mix(0.24f, 0f, back), 1f - back, 3f);
                break;
            case Mood.Rests: (bow, roll, haul) = (0.42f, 0.20f * MathF.Sin(Foe.Since * 6f) * (1f - share), 0.4f * (1f - share)); break;
            case Mood.Reels: (high, bow, roll, on, often) = (high - 0.12f, -0.30f, 0.22f * MathF.Sin(Time * 9f), -0.10f, 4f); break;
            case Mood.Open: (high, bow, roll, often) = (high - 0.20f, 0.80f, 0.18f * MathF.Sin(Time * 4f), 3f); break;
            case Mood.Adrift or Mood.Cast: (high, bow, roll, often) = (1.12f, 0.10f + 0.16f * MathF.Sin(Time * 0.9f), 0.18f * MathF.Sin(Time * 0.7f), 0.9f); break;
            default:
                // Walking it throws itself from one side to the other.
                bow += 0.10f * MathF.Min(pace, 1.5f);
                break;
        }
        if (Foe.Pinned > 0f) (high, bow, often) = (0.62f, 0.85f, 6f);
        float trembles = mood == Mood.Gathers ? 0.018f * Smooth(0.7f, 1f, t) * MathF.Sin(Time * 60f) : 0f;

        // Over the foot that stands.
        float over = _soles[0].Goes ? -1f : _soles[1].Goes ? 1f : 0f, lifts = over == 0f ? 0f : MathF.Sin(MathF.PI * (_soles[0].Goes ? _soles[0].Way : _soles[1].Way));
        if (first) { _high.Set(high); _bow.Set(bow); _roll.Set(roll); _on.Set(on); _twist.Set(twist); _aside.Set(0f); _haul = haul; }
        else
        {
            _high.Step(high - 0.05f * lifts, often, 0.8f);
            _bow.Step(bow + trembles, often, 0.7f);
            _roll.Step(roll + 0.13f * over * lifts, hangs ? 0.8f : 1.5f, 0.55f);
            _on.Step(on, often, 0.8f);
            _twist.Step(twist, often, 0.7f);
            _aside.Step(0.15f * over * lifts, 1.6f, 0.8f);
            _haul += (haul - _haul) * Share(0.09f);
        }

        Vector3 pelvis = at + new Vector3(0f, _high.At, 0f) + ahead * (_on.At - 0.10f * MathF.Sin(_bow.At)) + left * _aside.At;
        Bearing.Frame(_yaw + 0.35f * _twist.At, 0.35f * _bow.At, 0.5f * _roll.At, out Vector3 pf, out Vector3 pl, out Vector3 pu);
        Bearing.Frame(_yaw + _twist.At, _bow.At, _roll.At, out Vector3 cf, out Vector3 cl, out Vector3 cu);
        // At rest its back is bent already.
        Vector3 waist = pelvis + pu * Belly, neck = waist + Unit(cu * 0.98f + cf * 0.17f, cu) * Back, eye = neck + cu * EyeUp + cf * EyeOn;
        (Pose.Joints[Pelvis], Pose.Joints[Waist], Pose.Joints[Neck], Pose.Joints[Eye]) = (pelvis, waist, neck, eye);
        (Pose.Fronts[PelvisBone], Pose.Fronts[Chest], Pose.Fronts[EyeBone]) = (pf, cf, cf);

        Legs(first, hangs, sunk, at, pelvis, bulk, w, pl, pf, pu, ahead, left);
        Vector3 rope = eye + cu * 0.02f + cf * 0.02f, over_ = neck - cf * 0.22f + cu * 0.32f;
        Hands(first, hangs, neck, cl, cf, cu, tip, rope, w, mood);
        Rope(first, rope, over_, cl, cf, cu, tip, hangs, neck);
        Swash(_roll.At, _bow.At);
    }

    private void Legs(bool first, bool hangs, bool sunk, Vector3 at, Vector3 pelvis, Bulk bulk, float w, Vector3 side, Vector3 front, Vector3 rises, Vector3 ahead, Vector3 left)
    {
        bool stands = bulk.OnGround && !hangs && !sunk && Foe.Up > 0.45f;
        for (int leg = 0; leg < 2; leg++)
        {
            ref Sole sole = ref _soles[leg];
            float x = leg == 0 ? 1f : -1f, wide = Stance + (_haul > 0.3f ? 0.14f : 0f);
            Vector3 hip = pelvis + side * (x * 0.26f) - rises * 0.04f;
            if (stands)
            {
                // Hauling it stands with one foot ahead.
                Vector3 home = at + left * (x * wide) + ahead * (x * 0.16f * _haul);
                if (!_stood || first) (sole.Goes, sole.From, sole.Way) = (!first, _feet[leg].At, 0f);
                if (first) { sole.At = home with { Y = Floor(home) }; sole.Goes = false; }
                Tread(ref sole, home, 0.34f, !_soles[leg ^ 1].Goes, Mix(0.26f, 0.44f, w), 0.17f, 0.40f + 0.60f * w);
                _feet[leg].Set(sole.At);
            }
            else
            {
                Vector3 to = hip + side * (x * 0.08f) + front * (0.05f * MathF.Sin(Time * 1.1f + 2f * leg)) - new Vector3(0f, 1.06f, 0f);
                if (first) _feet[leg].Set(to);
                _feet[leg].Step(to, 1.7f, 0.5f, bulk.Speed);
                Vector3 off = _feet[leg].At - hip;
                if (off.Length() > 1.25f) _feet[leg].At = hip + off * (1.25f / off.Length());
                (sole.At, sole.Goes) = (_feet[leg].At, false);
            }
            // The sole is a little lower than its joint.
            Vector3 foot = _feet[leg].At - new Vector3(0f, 0.02f, 0f), knee = Bent(hip, ref foot, Thigh, Shin, front + side * (x * 0.25f), out Vector3 hinge);
            Limb(Hip + leg, Knee + leg, Sole_ + leg, ThighBone + leg, ShinBone + leg, hip, knee, foot, hinge);
        }
        _stood = stands;
    }

    private void Hands(bool first, bool hangs, Vector3 neck, Vector3 side, Vector3 front, Vector3 rises, Vector3 tip, Vector3 rope, float w, Mood mood)
    {
        for (int hand = 0; hand < 2; hand++)
        {
            float x = hand == 0 ? 1f : -1f;
            Vector3 shoulder = neck + side * (x * Wideness) - rises * 0.13f - front * 0.10f, to;
            // Walking, the right one holds the rope at its shoulder, and the left one nearly drags along the ground.
            float swings = _soles[0].Goes ? _soles[0].Way - 0.5f : _soles[1].Goes ? 0.5f - _soles[1].Way : 0f;
            if (hand == 1) to = shoulder + front * 0.52f - rises * 0.16f + side * 0.20f;
            else to = shoulder + side * 0.20f - Vector3.UnitY * 1.36f + front * (0.26f - 0.4f * swings);
            float quick = 3f - 1.2f * w;
            switch (mood)
            {
                case Mood.Sleeps or Mood.Rises: to = shoulder + side * (x * 0.45f) + front * 0.45f - Vector3.UnitY * (mood == Mood.Sleeps ? 0.4f : 1.2f); break;
                case Mood.Reels: (to, quick) = (shoulder + side * (x * 0.95f) + Vector3.UnitY * (0.45f + 0.3f * MathF.Sin(Time * 15f + 2f * hand)), 4f); break;
                case Mood.Open: to = shoulder + side * (x * 0.30f) - Vector3.UnitY * 1.38f + front * 0.3f; break;
                case Mood.Adrift or Mood.Cast: (to, quick) = (shoulder + side * (x * 0.55f) - Vector3.UnitY * (1.05f + 0.15f * MathF.Sin(Time * 1.2f + hand)) + front * 0.25f, 1.1f); break;
            }
            if (_haul > 0.01f)
            {
                // Both on the rope, one behind the other, as far out as they get without letting go of what is over them.
                Vector3 along = Unit(tip - rope, rises);
                float far = (tip - rope).Length(), holds = MathF.Min(hand == 1 ? 1.15f : 0.68f, 0.72f * far);
                to = Vector3.Lerp(to, rope + along * holds, _haul);
                quick = Mix(quick, 11f, _haul);
            }
            if (first) _hands[hand].Set(to);
            else _hands[hand].Step(to, quick, 0.75f, Foe.Bulk.Speed);
            Vector3 off = _hands[hand].At - shoulder;
            if (off.Length() > 1.72f) _hands[hand].At = shoulder + off * (1.72f / off.Length());
            if (!hangs && mood != Mood.Sleeps && Foe.Ground.Has(_hands[hand].At.X, _hands[hand].At.Z)) _hands[hand].At.Y = MathF.Max(_hands[hand].At.Y, Foe.Ground.GroundAt(_hands[hand].At.X, _hands[hand].At.Z) + 0.16f);
            Vector3 fist = _hands[hand].At, elbow = Bent(shoulder, ref fist, Upper, Lower, side * x - front * 0.45f - rises * 0.35f, out Vector3 hinge);
            Limb(Shoulder + hand, Elbow + hand, Fist + hand, Arm + hand, Forearm + hand, shoulder, elbow, fist, hinge);
        }
    }

    /// <summary>From the eye through its fists, or over its shoulder, to the bell, and through that. Its end hangs out.</summary>
    private void Rope(bool first, Vector3 rope, Vector3 over, Vector3 side, Vector3 front, Vector3 rises, Vector3 tip, bool hangs, Vector3 neck)
    {
        Vector3 behind = Unit(tip - neck, rises), right = Pose.Joints[Fist + 1], left = Pose.Joints[Fist];
        // Whatever is behind it has to go over its back, and not through it.
        float back = Smooth(0.1f, 0.7f, -Vector3.Dot(behind, front)) * Smooth(0.8f, 0.2f, Vector3.Dot(behind, rises)), taut = Smooth(0.25f, 0.75f, _haul);
        Vector3 shoulder = neck - side * 0.36f + rises * (0.10f + 0.12f * back) - front * 0.12f, spine = Vector3.Lerp(shoulder, neck - front * 0.60f - rises * 0.10f - side * 0.22f, back);
        Vector3 hung = Unit(Vector3.Lerp(spine, right, taut) - tip, Vector3.UnitY);
        _hung = first ? hung : Turned(_hung, Unit(_hung + (hung - _hung) * Share(0.05f), hung), 0.4f);
        // Its face goes on looking where it looked, more or less, and turns upwards when it lies there.
        Vector3 looks = Unit(_face - _hung * Vector3.Dot(_face, _hung), front), wants = MathF.Abs(_hung.Y) < 0.75f ? Vector3.UnitY : front;
        wants = Unit(wants - _hung * Vector3.Dot(wants, _hung), looks);
        _face = first ? wants : Unit(looks + (wants - looks) * Share(0.25f), wants);
        Vector3 top = tip + _hung * Half, eye = top + _hung * 0.04f;
        (Pose.Joints[BellTop], Pose.Joints[BellFoot], Pose.Fronts[Bell]) = (top, tip - _hung * Half, _face);

        Wind(rope - rises * 0.17f + front * 0.02f, side, rises, 0.085f, 0.13f, 1.6f);
        const int fast = 25;
        Vector3 begins = Line[Wound - 1];
        Span<Vector3> pulled = stackalloc Vector3[fast - Wound + 1], slack = stackalloc Vector3[fast - Wound + 1];
        Lay([begins, left, right, eye], pulled);
        // Slack, it goes over its shoulder and sags between its back and the ground.
        Lay([begins, right, shoulder, spine, Vector3.Lerp(spine, eye, 0.55f) - new Vector3(0f, hangs ? 0f : 0.16f * MathF.Min((spine - eye).Length(), 2f), 0f), eye], slack);
        for (int i = 0; i < slack.Length; i++) Line[Wound + i] = Vector3.Lerp(slack[i], pulled[i], taut);
        // What is left over behind the knot.
        Vector3 falls = Unit(-_hung * 0.35f + _face * 0.5f - Vector3.UnitY * 0.8f, -Vector3.UnitY);
        for (int i = fast + 1; i < Line.Length; i++)
        {
            Vector3 to = eye + falls * (0.11f * (i - fast)) + _face * 0.10f;
            float floor = Foe.Ground.Has(to.X, to.Z) ? Foe.Ground.GroundAt(to.X, to.Z) + 0.05f : -99f;
            to.Y = MathF.Max(to.Y, floor);
            Line[i] = first ? to : Line[i] + (to - Line[i]) * Share(0.03f + 0.012f * (i - fast));
        }
    }
}
