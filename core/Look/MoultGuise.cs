using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// What was left hanging when somebody was gone: the shape of a figure like ours, upside down, by one foot, on a thread that goes up out of sight. The other leg is crossed behind the first, and
/// ends too soon. One can see through it in places. Empty it swings like something in a wind. Once it has weight in it, it walks on its hands.
/// </summary>
public sealed class MoultGuise : Guise
{
    private static readonly Build Make = Build.Default;
    private static readonly Pose Upright = Make.Rest();
    /// <summary>From the tip of a foot to the top of the ring.</summary>
    private static readonly float Tall = Upright[Joint.Crown].Y;
    public static readonly Mould Cast = new(Turned(), Build.Pairs, Made, -0.18f, 1.85f, Tall - Upright[Joint.ShoulderL].Y, (int)Bone.ArmL, (int)Bone.HandR, 0.62f, new Vector3(16f, 8f, 42f));

    private readonly Moult _moult;
    private readonly Sole[] _soles = new Sole[2];
    private readonly Trailing[] _hands = new Trailing[2];
    private Trailing _hangs, _above;
    private Spring _open, _bends;
    private float _yaw, _down;
    private bool _stood;

    public MoultGuise(Moult moult) : base(moult, Cast) => _moult = moult;

    // ---- its shape -------------------------------------------------------------------------------------

    /// <summary>Half a turn about z: what was up is down, and it still looks to the front.</summary>
    private static Vector3 Over(Vector3 v) => new(-v.X, Tall - v.Y, v.Z);

    private static Pose Turned()
    {
        var pose = new Pose();
        for (int i = 0; i < Build.Joints; i++) pose.Joints[i] = Over(Upright.Joints[i]);
        Array.Fill(pose.Fronts, Vector3.UnitZ);
        return pose;
    }

    private static Solid.Mesh Made()
    {
        Vector3 J(Joint j) => Upright.Joints[(int)j];
        Solid solid = Idol.Shape(Make);
        // Right through, for from where one looks on only the outline tells.
        void Hole(Vector3 at, float wide, Vector3 way) => solid.Bore(at - way * 0.4f, at + way * 0.4f, wide, wide * 1.15f, 0.012f);
        Vector3 waist = J(Joint.Waist), neck = J(Joint.Neck);
        Hole(Vector3.Lerp(waist, neck, 0.42f) + new Vector3(0.035f, 0f, 0f), 0.062f, new Vector3(0.10f, 0.12f, 1f));
        Hole(Vector3.Lerp(J(Joint.Pelvis), waist, 0.2f) + new Vector3(-0.055f, 0f, 0f), 0.036f, new Vector3(-0.3f, 0.1f, 1f));
        Hole(Vector3.Lerp(J(Joint.HipR), J(Joint.KneeR), 0.62f), 0.024f, new Vector3(0.2f, 0f, 1f));
        Hole(Vector3.Lerp(J(Joint.ShoulderL), J(Joint.ElbowL), 0.55f) + new Vector3(0.02f, 0f, 0f), 0.022f, new Vector3(0f, 0.1f, 1f));
        // The left leg ends above the ankle, and one shoulder is chipped.
        Vector3 ankle = J(Joint.AnkleL);
        solid.Ball(0, ankle + new Vector3(0.01f, -0.06f, 0.05f), new Vector3(0.12f, 0.20f, 0.20f), 0.008f, 0.35f, carves: true);
        solid.Ball(0, J(Joint.ShoulderR) + new Vector3(-0.045f, 0.045f, -0.02f), new Vector3(0.055f, 0.05f, 0.08f), 0.01f, carves: true);
        Solid.Mesh made = solid.Triangles(0.0125f, 0.018f);
        var corners = new Vector3[made.Corners.Length];
        var facing = new Vector3[made.Facing.Length];
        for (int i = 0; i < corners.Length; i++) (corners[i], facing[i]) = (Over(made.Corners[i]), new Vector3(-made.Facing[i].X, -made.Facing[i].Y, made.Facing[i].Z));
        return made with { Corners = corners, Facing = facing };
    }

    // ---- how it carries itself -------------------------------------------------------------------------

    protected override void Move(bool first)
    {
        Bulk bulk = Foe.Bulk;
        float w = Foe.Weight, t = Foe.Tell;
        Mood mood = Foe.Mood;
        Vector3 at = Foe.At;
        bool sunk = mood == Mood.Sleeps, stands = _moult.Down && bulk.OnGround && !sunk && mood != Mood.Rises;
        float off = MathF.IEEERemainder(bulk.Facing - _yaw, MathF.Tau);
        _yaw = first ? bulk.Facing : MathF.IEEERemainder(_yaw + off * Share(0.05f), MathF.Tau);
        Vector3 ahead = new(MathF.Sin(_yaw), 0f, MathF.Cos(_yaw)), left = new(ahead.Z, 0f, -ahead.X);
        _down = first ? stands ? 1f : 0f : _down + ((stands ? 1f : 0f) - _down) * Share(0.12f);

        // The ring is the lowest of it, but for its hands, and what holds its foot swings after that like a weight on a line, only the other way up.
        const float body = 0.845f, leg = 1.07f;
        Vector3 crown = at + new Vector3(0f, Mix(0.42f, 0.20f, _down), 0f);
        if (sunk || mood == Mood.Rises)
        {
            float up = sunk ? 0f : Smooth(0.1f, 0.8f, Foe.Up);
            crown = Vector3.Lerp(at + ahead * 0.95f + new Vector3(0f, 0.03f, 0f), crown, up);
        }
        Vector3 to = crown + new Vector3(0f, body + leg, 0f);
        switch (mood)
        {
            case Mood.Sleeps: to = at - ahead * 0.95f + new Vector3(0f, 0.10f, 0f); break;
            // It draws back before it comes, and then the arms come first.
            case Mood.Gathers when !stands: to += ahead * (1.35f * Smooth(0f, 0.75f, t)) + left * (0.05f * MathF.Sin(Time * 55f) * Smooth(0.7f, 1f, t)); break;
            case Mood.Strikes when !stands: to -= Unit(bulk.Speed, ahead) * 1.25f; break;
            case Mood.Gathers: to -= ahead * (0.45f * Smooth(0f, 0.8f, t)); break;
            case Mood.Strikes: to += ahead * 0.55f; break;
            case Mood.Reels or Mood.Open: to += ahead * (0.5f * MathF.Sin(Time * 6f)) + left * (0.4f * MathF.Cos(Time * 7f)); break;
            default: to -= new Vector3(bulk.Speed.X, 0f, bulk.Speed.Z) * 0.13f; break;
        }
        if (first) _hangs.Set(to);
        else _hangs.Step(to, sunk ? 1.2f : mood == Mood.Strikes ? 3.2f : mood == Mood.Gathers ? 2.4f : Mix(1.25f, 2.4f, _down), 0.42f, bulk.Speed);
        // As long as it is, and never lower than its head.
        Vector3 way = _hangs.At - crown;
        if (!sunk && mood != Mood.Rises && way.Y < 0.35f) way.Y = 0.35f;
        way = Unit(way, Vector3.UnitY);
        if (sunk || mood == Mood.Rises) way.Y = MathF.Max(way.Y, 0.01f);
        Vector3 down = -Unit(way, Vector3.UnitY);
        _hangs.At = crown - down * (body + leg);
        Trunk(crown, down, ahead, left, out Vector3 neck, out Vector3 pelvis, out Vector3 front, out Vector3 side);

        // ---- its legs
        _bends.Step(Mix(0f, 1f, _down) * (0.75f + 0.25f * MathF.Sin(Time * 2.2f)), 1.8f, 0.4f);
        float thigh = Make.Thigh, shin = Make.Shin;
        Vector3 hipR = pelvis - side * Make.Hips - down * 0.03f, hipL = pelvis + side * Make.Hips - down * 0.03f;
        float folds = Math.Clamp(_bends.At, -0.1f, 1.2f);
        Vector3 ankleR = hipR - down * ((thigh + shin) * Mix(0.995f, 0.80f, folds)) - front * (0.34f * folds) - new Vector3(0f, 0.18f * folds, 0f);
        Vector3 kneeR = Bent(hipR, ref ankleR, thigh, shin, front + side * -0.15f, out Vector3 hingeR), toeR = ankleR + Unit(Unit(ankleR - kneeR, -down) + front * 0.22f, -down) * Make.Foot;
        // Crossed behind the other one, as it was tied up, and thrown about when it is.
        float kicks = mood is Mood.Strikes or Mood.Reels ? 0.55f : mood == Mood.Gathers ? 0.75f * Smooth(0f, 0.6f, t) : 0f;
        Vector3 crossed = Vector3.Lerp(hipR, kneeR, 0.80f) - front * 0.13f + side * 0.06f, thrown = hipL - down * 0.55f + side * 0.35f - front * 0.45f;
        Vector3 ankleL = Vector3.Lerp(crossed, thrown, MathF.Max(kicks, 0.65f * folds)), kneeL = Bent(hipL, ref ankleL, thigh, shin, side + front * 0.25f - down * 0.2f, out Vector3 hingeL);
        Vector3 toeL = ankleL + Unit(ankleL - kneeL, -down) * Make.Foot;
        Leg(1, hipR, kneeR, ankleR, toeR, hingeR);
        Leg(0, hipL, kneeL, ankleL, toeL, hingeL);
        Arms(first, stands, sunk, at, neck, down, front, side, ahead, left, bulk, mood, t, w);
        Thread(first, toeR, at, mood);
        Swash(0f, 0f);
    }

    private void Trunk(Vector3 crown, Vector3 down, Vector3 ahead, Vector3 left, out Vector3 neck, out Vector3 pelvis, out Vector3 front, out Vector3 side)
    {
        front = Unit(ahead - down * Vector3.Dot(ahead, down), Vector3.Cross(left, down));
        side = Vector3.Cross(down, front);
        // Its back is a little hollow, as of something that hangs.
        float nods = 0.10f * MathF.Sin(Time * 1.3f);
        Vector3 upper = Unit(down + front * 0.10f, down), head = crown - Unit(upper + front * (0.18f + nods), down) * Make.Head;
        neck = head - Unit(upper + down, down) * Make.Neck;
        Vector3 waist = neck - upper * Make.Chest;
        pelvis = waist - Unit(down - front * 0.06f, down) * Make.Belly;
        Pose p = Pose;
        (p[Joint.Crown], p[Joint.Head], p[Joint.Neck], p[Joint.Waist], p[Joint.Pelvis]) = (crown, head, neck, waist, pelvis);
        for (int b = 0; b < 4; b++) p.Fronts[b] = front;
    }

    private void Leg(int side, Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 toe, Vector3 hinge)
    {
        Limb((int)Joint.HipL + side, (int)Joint.KneeL + side, (int)Joint.AnkleL + side, (int)Bone.ThighL + side, (int)Bone.ShinL + side, hip, knee, ankle, hinge);
        Pose[Joint.ToeL + side] = toe;
        Pose.Fronts[(int)Bone.FootL + side] = Vector3.Cross(toe - ankle, hinge);
    }

    private void Arms(bool first, bool stands, bool sunk, Vector3 at, Vector3 neck, Vector3 down, Vector3 front, Vector3 side, Vector3 ahead, Vector3 left, Bulk bulk, Mood mood, float t, float w)
    {
        float opens = mood == Mood.Gathers ? Smooth(0f, 0.7f, t) : mood == Mood.Strikes ? 1f - Smooth(0.35f, 1f, Foe.Since / Foe.Tuning.Flies) : mood is Mood.Reels or Mood.Open ? 0.7f : 0f;
        _open.Step(opens, mood == Mood.Strikes ? 8f : 3f, 0.6f);
        for (int hand = 0; hand < 2; hand++)
        {
            ref Sole sole = ref _soles[hand];
            // Upside down its left is on the other side, but its hands are still its own.
            float x = hand == 0 ? 1f : -1f;
            Vector3 shoulder = neck - down * 0.055f + side * (x * Make.Shoulders), out_ = side * x;
            bool walks = stands && !(mood is Mood.Gathers or Mood.Strikes && hand == 0);
            if (walks)
            {
                Vector3 home = at + out_ * new Vector3(1f, 0f, 1f) * 0.25f + ahead * 0.05f;
                if (!_stood || first) (sole.Goes, sole.From, sole.Way) = (!first, _hands[hand].At, 0f);
                if (first) { sole.At = home with { Y = Floor(home) }; sole.Goes = false; }
                Tread(ref sole, home, 0.24f, !_soles[hand ^ 1].Goes, 0.20f + 0.10f * w, 0.14f, 0.12f + 0.25f * w);
                _hands[hand].Set(sole.At);
            }
            else
            {
                float open = Math.Clamp(_open.At, 0f, 1.1f);
                // They hang, and open like a door, and close.
                Vector3 rests = shoulder + new Vector3(0f, -0.70f, 0f) + out_ * (0.05f + 0.03f * MathF.Sin(Time * 1.6f + 2f * hand)) + front * (0.06f * MathF.Sin(Time * 1.1f + hand));
                Vector3 wide = shoulder + out_ * 0.72f + front * 0.10f - new Vector3(0f, 0.10f, 0f), holds = shoulder + front * 0.62f - out_ * 0.08f - new Vector3(0f, 0.22f, 0f);
                Vector3 to = Vector3.Lerp(mood == Mood.Strikes ? holds : rests, wide, open);
                if (sunk) to = shoulder + down * 0.45f + out_ * 0.45f;
                if (stands) to = shoulder + front * (0.55f + 0.1f * t) + out_ * 0.25f - new Vector3(0f, 0.05f, 0f);
                if (first) _hands[hand].Set(to);
                else _hands[hand].Step(to, mood is Mood.Gathers or Mood.Strikes ? 5f : 1.5f, 0.42f, bulk.Speed);
                Vector3 off = _hands[hand].At - shoulder;
                if (off.Length() > 0.80f) _hands[hand].At = shoulder + off * (0.80f / off.Length());
                if (Foe.Ground.Has(_hands[hand].At.X, _hands[hand].At.Z)) _hands[hand].At.Y = MathF.Max(_hands[hand].At.Y, Foe.Ground.GroundAt(_hands[hand].At.X, _hands[hand].At.Z) + 0.02f);
                (sole.At, sole.Goes) = (_hands[hand].At, false);
            }
            // The hand goes on from the wrist, and is flat on the ground where it stands.
            Vector3 tips = _hands[hand].At, reach = Unit(tips - shoulder, down), palm = walks ? Unit(reach + ahead * 0.35f, reach) : reach, wrist = tips - palm * Make.Hand;
            Vector3 elbow = Bent(shoulder, ref wrist, Make.Arm, Make.Forearm, out_ * 0.6f - front * 0.8f + down * 0.2f, out Vector3 hinge);
            Limb((int)Joint.ShoulderL + hand, (int)Joint.ElbowL + hand, (int)Joint.WristL + hand, (int)Bone.ArmL + hand, (int)Bone.ForearmL + hand, shoulder, elbow, wrist, hinge);
            Pose[Joint.FingersL + hand] = wrist + palm * Make.Hand;
            Pose.Fronts[(int)Bone.HandL + hand] = Vector3.Cross(palm, hinge);
        }
        _stood = stands;
    }

    /// <summary>What it hangs from goes up out of sight, and comes along above it, only later.</summary>
    private void Thread(bool first, Vector3 foot, Vector3 at, Mood mood)
    {
        const float high = 34f;
        Vector3 to = at with { Y = at.Y + high };
        if (first) _above.Set(to);
        else _above.Step(to, 0.35f, 0.9f);
        // However far it is thrown, what holds it is never far off to the side.
        var late = new Vector2(_above.At.X - to.X, _above.At.Z - to.Z);
        if (late.Length() is var far && far > 9f) (_above.At.X, _above.At.Z) = (to.X + late.X * 9f / far, to.Z + late.Y * 9f / far);
        _above.At.Y = Math.Clamp(_above.At.Y, to.Y - 6f, to.Y + 6f);
        Wind(foot, Unit(Pose[Joint.AnkleR] - foot, Vector3.UnitY), Vector3.UnitX, 0.024f, 0.05f, 3.2f);
        Vector3 begins = Line[Wound - 1], up = _above.At - begins;
        // Slack as soon as it no longer hangs from it.
        float slack = 0.55f * _down + (mood == Mood.Sleeps ? 0.25f : 0f);
        for (int i = Wound; i < Line.Length; i++)
        {
            float s = (i - Wound + 1f) / (Line.Length - Wound), near = s * s;
            float sway = MathF.Exp(-6f * s) * MathF.Min(18f * s, 1f);
            Line[i] = begins + up * Mix(near, s, 0.25f) + new Vector3(MathF.Sin(Time * 0.8f + 9f * s), 0f, MathF.Cos(Time * 0.6f + 7f * s)) * (slack * sway);
        }
    }
}
