using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>
/// How a body carries itself: from what it does, 120 times a second, to where each of its joints is. There are no recorded movements. A posture is a few dozen
/// numbers that springs pull towards whatever the body is doing, light ones quick and loose, heavy ones slow and sure. Feet that stand on the ground
/// stay where they are until it is their turn, and the legs are bent to reach them.
///
/// It only looks. Nothing here changes where the body goes.
/// </summary>
public sealed partial class Bearing
{
    private const float Dt = Body.StepSeconds;

    /// <summary>What a posture is made of. Angles in radians, lengths as shares of a leg or an arm.</summary>
    private enum Of
    {
        /// <summary>How high the hips are over the ground, as a share of standing straight.</summary>
        High,
        /// <summary>Of the trunk: leaning forward, leaning to its left, the hips turned to the left, the back bent, the shoulders turned against the hips.</summary>
        Pitch, Roll, Turn, Bend, Twist,
        /// <summary>Of the head: down, and to its left.</summary>
        Nod, Gaze,
        /// <summary>The wrists as seen from the shoulders: outwards, up, forward.</summary>
        HandL, HandLY, HandLZ, HandR, HandRY, HandRZ,
        /// <summary>The ankles as seen from the hips, when the feet are not on the ground, and how far the feet are bent up from pointing.</summary>
        FootL, FootLY, FootLZ, BentL, FootR, FootRY, FootRZ, BentR,
        /// <summary>Longer than usual, or shorter.</summary>
        Drawn,
        Count,
    }

    private struct Sole
    {
        /// <summary>Where the tip of the foot is or was last on the ground, and whether it stands there now.</summary>
        public Vector3 At;
        public bool Stands;
        /// <summary>Where it was picked up from, and how far on its way it is.</summary>
        public Vector3 From;
        public float Way;
        /// <summary>How much the hips have to come down for it, 0 to 1: they begin before it touches.</summary>
        public float Counts;
        /// <summary>Where the ankle is meant to be, as seen from the body, and where it is. Whenever the first jumps, the second keeps the difference and lets it fade.</summary>
        public Vector3 Meant, Slack, Ankle;
        /// <summary>Where it was drawn last, as seen from the body.</summary>
        public Vector3 Drawn;
        /// <summary>Which way the ankle lies from the tip.</summary>
        public Vector3 Heel;
    }

    private Build _build;
    private readonly float[] _is = new float[(int)Of.Count], _speed = new float[(int)Of.Count], _to = new float[(int)Of.Count];
    private readonly Sole[] _soles = new Sole[2];
    private float _rate = 4f, _phase, _squash, _squashSpeed, _time, _gone, _hangs;
    private Vector2 _before, _pull;
    private Vector3 _dropSpeed;
    private Vector2 _sloshSpeed;
    private bool _walks, _wasOnFeet, _begun;
    private int _lead;

    /// <summary>Which way it is drawn turned. The body itself may turn from one step to the next, a figure may not.</summary>
    private float _yaw;
    private Vector2 Ahead => new(MathF.Sin(_yaw), MathF.Cos(_yaw));

    public Pose Pose { get; } = new();
    public Build Build => _build;
    internal void Fit(Imprint imprint) => _build = imprint.Measures;
    /// <summary>A foot has come down in this step: which one, or -1, where, and how hard, 0 to 1.</summary>
    public int Stepped { get; private set; }
    public Vector3 SteppedAt { get; private set; }
    public float SteppedHard { get; private set; }
    /// <summary>Whether that foot stands on the ground now.</summary>
    public bool Stands(int foot) => _soles[foot].Stands;
    public Vector3 Tip(int foot) => Pose[Joint.ToeL + foot];
    /// <summary>Where the drop is that floats in the ring. It lags behind.</summary>
    public Vector3 Drop { get; private set; }
    /// <summary>How the level of what is in it slopes, to its left and to the front, as seen by somebody who stands upright in it.</summary>
    public Vector2 Slosh { get; private set; }
    /// <summary>What an arm is asked to do instead of swinging along: where the wrist should be in the world, and how much it matters.</summary>
    public (Vector3 At, float Share)[] Reaching { get; } = new (Vector3, float)[2];

    /// <summary>How far it bends down to the ground while it stands or runs, 0 to 1.</summary>
    public float Stooping { get; set; }

    /// <summary>
    /// What its trunk does with something that it swings: how far the shoulders are turned to the left, how far it bows forward, both in radians, how far the knees give way, as a share of a
    /// leg, and how much all of that matters, 0 to 1.
    /// </summary>
    public (float Twist, float Bow, float Sink, float Share) Wields { get; set; }

    /// <summary>How much it has lost its footing from a blow, 0 to 1.</summary>
    public float Reeling { get; set; }

    public Bearing(Build? build = null) => _build = build ?? Build.Default;

    /// <summary>Forgets whatever it was doing, for instance when the body has been put somewhere else.</summary>
    public void Begin(Body body, IGround ground)
    {
        _begun = _walks = _wasOnFeet = false;
        (_squash, _squashSpeed, _before, _pull, _yaw) = (0f, 0f, body.Level, Vector2.Zero, body.Facing);
        Step(body, ground);
        _to.CopyTo(_is, 0);
        Array.Clear(_speed);
        _soles[0].Slack = _soles[1].Slack = Vector3.Zero;
        Place(body, ground, true);
        (Drop, _dropSpeed, Slosh, _sloshSpeed) = (Middle(), Vector3.Zero, Vector2.Zero, Vector2.Zero);
    }

    /// <summary>It takes no step, and no foot of it comes down.</summary>
    public void Quiet() => Stepped = -1;

    /// <summary>Something heavy that it swings has come down, and its knees give way.</summary>
    public void Give(float hard) => _squashSpeed += hard;

    /// <summary>Something has struck it and throws it that way. The trunk goes first, and the limbs come after.</summary>
    public void Flinch(Vector3 thrown)
    {
        float hard = thrown.Length();
        if (hard < 0.5f) return;
        Vector2 way = new Vector2(thrown.X, thrown.Z) / hard, ahead = Ahead, left = new(ahead.Y, -ahead.X);
        float much = MathF.Min(hard, 14f), onward = Vector2.Dot(way, ahead), aside = Vector2.Dot(way, left);
        _speed[(int)Of.Pitch] += onward * much * 1.6f;
        _speed[(int)Of.Roll] += aside * much * 1.6f;
        _speed[(int)Of.Nod] += onward * much * -1.2f;
        _speed[(int)Of.Twist] += aside * much * 0.8f;
        _squashSpeed += 0.10f * much;
        for (int side = 0; side < 2; side++)
        {
            int at = (int)Of.HandL + 3 * side;
            _speed[at] += much * 0.9f;
            _speed[at + 1] += much * 1.1f;
            _speed[at + 2] -= onward * much * 1.4f;
        }
    }

    /// <summary>The middle of the ring.</summary>
    private Vector3 Middle() => (Pose[Joint.Head] + Pose[Joint.Crown]) * 0.5f;

    public void Step(Body body, IGround ground)
    {
        _time += Dt;
        Stepped = -1;
        const float quickest = 24f * Dt;
        _yaw += Math.Clamp(MathF.IEEERemainder(body.Facing - _yaw, MathF.Tau) * (1f - MathF.Exp(-Dt / 0.03f)), -quickest, quickest);
        // Whatever carries it takes its feet along.
        if (body.Carried is var along && along != Vector3.Zero) for (int side = 0; side < 2; side++) (_soles[side].At, _soles[side].From) = (_soles[side].At + along * Dt, _soles[side].From + along * Dt);
        float weight = body.Weight;
        Vector2 level = body.Level, change = (level - _before) / Dt;
        _before = level;
        if (Landed(body)) change = Vector2.Zero;
        _pull += (change - _pull) * (1f - MathF.Exp(-Dt / 0.07f));

        // Knees give way when it lands, the more the harder it was.
        if (Landed(body) && body.Stance != Stance.Slam) _squashSpeed += MathF.Min(body.Impact * 0.20f, 4.6f);
        float stiff = MathF.Tau * new ByWeight(3.6f, 3.0f, 2.3f).At(weight);
        _squashSpeed += (-stiff * stiff * _squash - 2f * 0.8f * stiff * _squashSpeed) * Dt;
        _squash = Math.Clamp(_squash + _squashSpeed * Dt, -0.05f, 0.52f);

        Choose(body, ground);
        if (Wields.Share > 0f) Wield();
        if (Reeling > 0f) Reel();
        float rate = MathF.Tau * _rate, loose = new ByWeight(0.62f, 0.78f, 0.95f).At(weight);
        for (int i = 0; i < _is.Length; i++)
        {
            _speed[i] += (rate * rate * (_to[i] - _is[i]) - 2f * loose * rate * _speed[i]) * Dt;
            _is[i] += _speed[i] * Dt;
        }
        Place(body, ground, false);
        Float(body);
    }

    /// <summary>What is loose in it: the drop in the ring, and the level of what it carries.</summary>
    private void Float(Body body)
    {
        const float stiff = MathF.Tau * 3.2f, slow = MathF.Tau * 1.9f;
        Vector3 middle = Middle(), off = Drop - middle;
        _dropSpeed += (off * -(stiff * stiff) - (_dropSpeed - body.Speed) * (2f * 0.45f * stiff)) * Dt;
        off = Drop + _dropSpeed * Dt - middle;
        float far = off.Length();
        if (far > 0.045f) { off *= 0.045f / far; _dropSpeed = body.Speed + (_dropSpeed - body.Speed) * 0.9f; }
        Drop = middle + off;

        Vector2 ahead = Ahead, left = new(ahead.Y, -ahead.X);
        // Level in the world, so it slopes in a body that leans, and it is left behind by a body that is pulled.
        var level = new Vector2(this[Of.Roll] - Vector2.Dot(_pull, left) * 0.014f, this[Of.Pitch] + this[Of.Bend] * 0.5f - Vector2.Dot(_pull, ahead) * 0.014f);
        _sloshSpeed += ((level - Slosh) * (slow * slow) - _sloshSpeed * (2f * 0.16f * slow)) * Dt;
        if (Landed(body)) _sloshSpeed += new Vector2(0.4f, 0.7f) * MathF.Min(body.Impact * 0.35f, 6f);
        Slosh = Vector2.Clamp(Slosh + _sloshSpeed * Dt, new Vector2(-1f), new Vector2(1f));
    }

    private static bool Landed(Body body) => (body.Tidings & Tidings.Landed) != 0;

    private float this[Of part] { get => _is[(int)part]; set => _to[(int)part] = value; }

    private void Hand(int side, float outwards, float up, float forward)
    {
        int first = (int)Of.HandL + 3 * side;
        (_to[first], _to[first + 1], _to[first + 2]) = (outwards, up, forward);
    }

    private void Foot(int side, float outwards, float up, float forward, float bent)
    {
        int first = (int)Of.FootL + 4 * side;
        (_to[first], _to[first + 1], _to[first + 2], _to[first + 3]) = (outwards, up, forward, bent);
    }

    private static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Mix(float a, float b, float share) => a + (b - a) * share;

    // ---- what posture ----------------------------------------------------------------------------------

    private void Choose(Body body, IGround ground)
    {
        float w = body.Weight, speed = body.Own.Length(), run = Math.Clamp(speed / body.Tuning.Run.At(w), 0f, 1.6f);
        Vector2 ahead = Ahead, left = new(ahead.Y, -ahead.X);
        float onward = Vector2.Dot(_pull, ahead), aside = Vector2.Dot(_pull, left);
        _rate = new ByWeight(5.2f, 4.2f, 3.0f).At(w);
        this[Of.Drawn] = 0f;
        this[Of.Gaze] = 0f;

        switch (body.Stance)
        {
            case Stance.Stand when body.Down > 0f && !body.Scrambling: Nailed(body); break;
            case Stance.Stand when body.Swept: Glide(body, aside); break;
            case Stance.Stand when body.Losing && !body.Scrambling: Skid(body, aside); break;
            case Stance.Stand: Run(body, run, onward, aside); break;
            case Stance.Glide: Glide(body, aside); break;
            case Stance.Slip when body.OnGround: Slide(body); break;
            case Stance.Slip: Dart(); break;
            case Stance.Slam: Plumb(body); break;
            case Stance.Cast: Loosed(); break;
            default: Fly(body, ground, onward, aside); break;
        }
    }

    private void Run(Body body, float run, float onward, float aside)
    {
        float w = body.Weight, still = 1f - Smooth(0.03f, 0.30f, run), fast = Smooth(0.35f, 1f, run);
        // Where the left leg is: 1 foremost, -1 rearmost.
        float swing = MathF.Cos(MathF.Tau * (_phase - 0.93f)) * MathF.Min(run * 1.6f, 1f);
        float breath = MathF.Sin(_time * new ByWeight(1.5f, 1.9f, 1.3f).At(w)), sway = MathF.Sin(_time * 0.83f + 1f);

        this[Of.High] = new ByWeight(0.995f, 0.968f, 0.915f).At(w) - 0.03f * fast + 0.004f * breath * still - 0.24f * body.Crouching * w - (body.Scrambling ? 0.16f : 0f) - 0.10f * MathF.Min(MathF.Abs(onward) / 60f, 1f) - 0.20f * Stooping;
        // Whoever faces somebody goes sideways and backwards too, and leans that way.
        Vector2 own = new(body.Own.X, body.Own.Z);
        float quick = own.Length();
        bool faces = body.Faces != null && quick > 0.5f;
        float on = faces ? Vector2.Dot(own, Ahead) / quick : 1f, off = faces ? Vector2.Dot(own, new Vector2(Ahead.Y, -Ahead.X)) / quick : 0f;
        float lean = new ByWeight(-0.03f, 0.03f, 0.13f).At(w) + run * on * new ByWeight(0.20f, 0.23f, 0.17f).At(w) + Math.Clamp(onward / 62f, -0.42f, 0.38f);
        if (body.Scrambling) lean += 0.34f;
        // Uphill it leans into the slope, and downhill back from it.
        lean += Math.Clamp(Vector2.Dot(body.Slope, Ahead), -0.8f, 1.2f) * 0.20f;
        lean += 0.50f * Stooping;
        this[Of.Pitch] = lean;
        this[Of.Bend] = new ByWeight(-0.06f, 0.03f, 0.17f).At(w) + 0.06f * fast + 0.02f * breath * still + 0.45f * Stooping;
        this[Of.Roll] = Math.Clamp(aside / 90f, -0.35f, 0.35f) + 0.14f * MathF.Min(run, 1f) * off + 0.03f * sway * still * (1f - w);
        this[Of.Turn] = -swing * 0.16f * new ByWeight(0.8f, 1f, 1.2f).At(w);
        this[Of.Twist] = swing * new ByWeight(0.30f, 0.42f, 0.34f).At(w);
        this[Of.Nod] = -0.62f * (lean + 0.05f) + new ByWeight(-0.10f, -0.02f, 0.10f).At(w) * (1f - 0.5f * fast);

        for (int side = 0; side < 2; side++)
        {
            float forward = side == 0 ? -swing : swing, u = 0.5f + 0.5f * forward;
            // At rest they hang. The light ones' arms float a little off, the heavy ones' pull at the shoulders.
            var rest = new Vector3(new ByWeight(0.42f, 0.17f, 0.13f).At(w), new ByWeight(-0.87f, -0.96f, -0.975f).At(w) + 0.01f * breath, new ByWeight(0.06f, 0.10f, 0.14f).At(w));
            // Running, the elbow goes back and the hand no further than the hip.
            var front = new Vector3(new ByWeight(0.26f, 0.02f, 0.10f).At(w), new ByWeight(-0.22f, -0.30f, -0.66f).At(w), new ByWeight(0.66f, 0.56f, 0.42f).At(w));
            var back = new Vector3(new ByWeight(0.50f, 0.24f, 0.24f).At(w), new ByWeight(-0.70f, -0.70f, -0.90f).At(w), new ByWeight(-0.22f, -0.14f, -0.12f).At(w));
            Vector3 hand = Vector3.Lerp(rest, Vector3.Lerp(back, front, u), MathF.Min(run * 1.25f, 1f));
            // Landing throws them down and out.
            hand += new Vector3(0.9f, -0.2f, 0.2f) * MathF.Max(_squash, 0f);
            if (body.Scrambling) hand = Vector3.Lerp(new Vector3(0.18f, -0.10f, 0.55f), new Vector3(0.14f, 0.62f, 0.62f), u);
            Hand(side, hand.X, hand.Y, hand.Z);
        }
    }

    private void Fly(Body body, IGround ground, float onward, float aside)
    {
        float w = body.Weight, up = body.Speed.Y, rises = Smooth(-3.5f, 3.5f, up);
        _hangs += ((body.Hanging ? 1f : 0f) - _hangs) * (1f - MathF.Exp(-Dt / 0.09f));
        float hangs = _hangs * (1f - 0.75f * w);
        float under = ground.Has(body.At.X, body.At.Z) ? body.At.Y - body.Carries(ground, body.At.X, body.At.Z) : 99f;
        // It stretches its legs for ground that comes soon.
        float soon = up < -1f ? 1f - Smooth(0.10f, 0.32f, under / -up) : 0f;
        float along = Vector2.Dot(body.Level, Ahead) / 10f, sway = MathF.Sin(_time * 1.9f);

        this[Of.High] = 0.95f;
        // Whoever hangs is held by the head, and the rest of them trails.
        this[Of.Pitch] = Mix(Mix(0.10f, 0.22f, rises) + 0.10f * along, 0.20f * along + 0.04f * sway, hangs) + Math.Clamp(onward / 160f, -0.2f, 0.2f);
        this[Of.Roll] = Math.Clamp(aside / 110f, -0.3f, 0.3f);
        this[Of.Bend] = Mix(Mix(0.10f, -0.14f, rises), -0.08f, hangs);
        this[Of.Turn] = 0f;
        this[Of.Twist] = (_lead == 0 ? 0.30f : -0.30f) * rises * (1f - hangs);
        this[Of.Nod] = Mix(Mix(0.22f, -0.22f, rises), 0.05f, hangs);
        this[Of.Drawn] = MathF.Min(MathF.Abs(up) * 0.0032f, 0.10f);
        for (int side = 0; side < 2; side++)
        {
            bool leads = side == _lead;
            var rising = leads ? new Vector3(0.10f, -0.52f, 0.44f) : new Vector3(0.05f, -0.90f, -0.36f);
            var falling = leads ? new Vector3(0.14f, -0.74f, 0.32f) : new Vector3(0.13f, -0.86f, -0.20f);
            var hanging = leads ? new Vector3(0.015f, -0.985f, -0.03f) : new Vector3(0.03f, -0.95f, -0.12f);
            Vector3 foot = Vector3.Lerp(Vector3.Lerp(falling, rising, rises), hanging, hangs);
            foot = Vector3.Lerp(foot, new Vector3(0.10f, -0.95f, leads ? 0.12f : -0.03f), soon);
            Foot(side, foot.X, foot.Y, foot.Z, Mix(0.12f, 0.5f, soon));

            var risingHand = leads ? new Vector3(0.36f, -0.42f, -0.46f) : new Vector3(0.22f, 0.40f, 0.76f);
            var fallingHand = new Vector3(new ByWeight(0.72f, 0.74f, 0.60f).At(w), new ByWeight(0.56f, 0.30f, -0.08f).At(w), leads ? -0.05f : 0.22f);
            var hangingHand = new Vector3(0.74f, -0.60f + 0.05f * sway, 0.06f);
            Vector3 hand = Vector3.Lerp(Vector3.Lerp(fallingHand, risingHand, rises), hangingHand, hangs);
            Hand(side, hand.X, hand.Y, hand.Z);
        }
    }

    /// <summary>Straight as something that hangs from a line, arms folded. First it draws itself together.</summary>
    private void Plumb(Body body)
    {
        bool gathers = !body.Plunging;
        _rate = gathers ? 9f : 15f;
        this[Of.High] = 0.97f;
        this[Of.Pitch] = gathers ? 0.25f : 0f;
        this[Of.Bend] = gathers ? 0.55f : 0f;
        this[Of.Nod] = gathers ? 0.4f : 0f;
        this[Of.Roll] = this[Of.Turn] = this[Of.Twist] = 0f;
        this[Of.Drawn] = gathers ? -0.05f : 0.14f;
        for (int side = 0; side < 2; side++)
        {
            Foot(side, gathers ? 0.06f : -0.03f, gathers ? -0.42f : -1f, gathers ? 0.44f : side == 0 ? 0.015f : -0.015f, gathers ? 0.3f : 0f);
            Folded(side);
        }
    }

    private void Folded(int side) => Hand(side, -0.34f, side == 0 ? -0.42f : -0.54f, 0.36f);

    /// <summary>It sticks in the ground like a nail, and works itself free.</summary>
    private void Nailed(Body body)
    {
        float free = 1f - Smooth(0f, 0.55f, body.Down);
        _rate = 12f;
        this[Of.High] = 0.97f - body.Weight * 0.36f * Smooth(0f, 0.75f, body.Down);
        this[Of.Pitch] = 0.12f * free;
        this[Of.Bend] = 0.10f * free;
        this[Of.Nod] = 0f;
        this[Of.Roll] = this[Of.Turn] = this[Of.Twist] = 0f;
        for (int side = 0; side < 2; side++)
        {
            Foot(side, Mix(-0.03f, 0.08f, free), Mix(-1f, -0.96f, free), 0f, 0f);
            Folded(side);
            if (free > 0f) Hand(side, Mix(-0.34f, 0.5f, free), Mix(-0.48f, -0.70f, free), Mix(0.36f, 0.2f, free));
        }
    }

    /// <summary>Feet first and low, one hand behind.</summary>
    private void Slide(Body body)
    {
        _rate = 9f;
        float w = body.Weight;
        this[Of.High] = Mix(0.40f, 0.52f, w);
        this[Of.Pitch] = Mix(-0.80f, -0.40f, w);
        this[Of.Bend] = 0.42f;
        this[Of.Nod] = 0.10f;
        this[Of.Roll] = _lead == 0 ? 0.16f : -0.16f;
        this[Of.Turn] = 0f;
        this[Of.Twist] = _lead == 0 ? -0.4f : 0.4f;
        for (int side = 0; side < 2; side++)
        {
            bool leads = side == _lead;
            if (leads) { Foot(side, 0.06f, -0.34f, 0.92f, 0.9f); Hand(side, 0.42f, -0.10f, 0.62f); }
            else { Foot(side, 0.16f, -0.30f, 0.30f, 0.8f); Hand(side, 0.55f, -0.62f, -0.42f); }
        }
    }

    /// <summary>The same in the air: long and level, head first.</summary>
    private void Dart()
    {
        _rate = 9f;
        this[Of.High] = 0.8f;
        this[Of.Pitch] = 1.12f;
        this[Of.Bend] = 0.12f;
        this[Of.Nod] = -0.55f;
        this[Of.Drawn] = 0.10f;
        this[Of.Roll] = this[Of.Turn] = this[Of.Twist] = 0f;
        for (int side = 0; side < 2; side++)
        {
            Foot(side, 0.02f, -0.36f, side == _lead ? -0.92f : -0.84f, 0f);
            Hand(side, side == _lead ? 0.16f : 0.60f, side == _lead ? 0.95f : -0.35f, side == _lead ? 0.16f : -0.2f);
        }
    }

    /// <summary>Sideways to where it goes, low, and leaning into every curve.</summary>
    private void Glide(Body body, float aside)
    {
        _rate = new ByWeight(4.6f, 4.0f, 3.2f).At(body.Weight);
        float fast = Smooth(4f, 22f, body.Speed.Length());
        this[Of.High] = Mix(0.74f, 0.60f, fast);
        this[Of.Turn] = _lead == 0 ? -1.05f : 1.05f;
        // Seen from where it goes: into the curve is to its front or its back, for it stands across.
        this[Of.Pitch] = 0.16f + (_lead == 0 ? -1f : 1f) * Math.Clamp(aside / 34f, -0.6f, 0.6f);
        this[Of.Roll] = 0f;
        this[Of.Bend] = 0.22f + 0.12f * fast;
        this[Of.Twist] = _lead == 0 ? 0.35f : -0.35f;
        this[Of.Nod] = -0.10f;
        this[Of.Gaze] = _lead == 0 ? 0.7f : -0.7f;
        Hand(_lead, 0.86f, -0.14f, 0.16f);
        Hand(1 - _lead, 0.72f, 0.34f + 0.1f * fast, -0.10f);
    }

    private void Skid(Body body, float aside)
    {
        _rate = 5f;
        this[Of.High] = 0.78f;
        // Towards the slope above it.
        this[Of.Pitch] = Math.Clamp(Vector2.Dot(body.Slope, Ahead), -1.4f, 1.4f) * 0.30f;
        this[Of.Roll] = Math.Clamp(Vector2.Dot(body.Slope, new Vector2(Ahead.Y, -Ahead.X)), -1.4f, 1.4f) * 0.26f + Math.Clamp(aside / 90f, -0.2f, 0.2f);
        this[Of.Bend] = 0.2f;
        this[Of.Twist] = this[Of.Turn] = 0f;
        this[Of.Nod] = 0f;
        Hand(0, 0.80f, 0.18f + 0.12f * MathF.Sin(_time * 9f), 0.15f);
        Hand(1, 0.80f, 0.18f - 0.12f * MathF.Sin(_time * 9f), 0.15f);
    }

    private void Wield()
    {
        var (twist, bow, sink, share) = Wields;
        _rate = MathF.Max(_rate, 9f * share);
        this[Of.Twist] = Mix(_to[(int)Of.Twist], twist, share);
        this[Of.Turn] = Mix(_to[(int)Of.Turn], 0.35f * twist, share);
        this[Of.Pitch] = _to[(int)Of.Pitch] + 0.6f * bow * share;
        this[Of.Bend] = _to[(int)Of.Bend] + 0.6f * bow * share;
        this[Of.High] = _to[(int)Of.High] - sink * share;
    }

    /// <summary>Arms anywhere, and no knees to speak of.</summary>
    private void Reel()
    {
        this[Of.High] = _to[(int)Of.High] - 0.10f * Reeling;
        this[Of.Bend] = Mix(_to[(int)Of.Bend], -0.10f, Reeling);
        for (int side = 0; side < 2; side++) Hand(side, 0.78f, 0.30f + 0.2f * MathF.Sin(_time * 17f + 2f * side), 0.35f);
    }

    /// <summary>Held by the head alone, it looks at the ground that goes away below it, and reaches for that.</summary>
    private void Loosed()
    {
        _rate = 2.4f;
        this[Of.High] = 0.95f;
        this[Of.Pitch] = 0.10f + 0.12f * MathF.Sin(_time * 1.7f);
        this[Of.Roll] = 0.10f * MathF.Sin(_time * 1.1f + 1f);
        this[Of.Bend] = 0.10f;
        this[Of.Turn] = 0f;
        this[Of.Twist] = 0.2f * MathF.Sin(_time * 1.3f);
        this[Of.Nod] = 0.85f;
        this[Of.Drawn] = 0.14f;
        for (int side = 0; side < 2; side++)
        {
            Foot(side, 0.05f, -0.95f, side == _lead ? -0.26f : -0.06f, 0f);
            Hand(side, 0.16f + 0.1f * MathF.Sin(_time * 2.3f + 2f * side), -0.86f, 0.50f);
        }
    }

    // ---- where the joints are --------------------------------------------------------------------------

    /// <summary>Forward, to its left and up, for something turned by "yaw", then leaning forward, then leaning to its left.</summary>
    internal static void Frame(float yaw, float pitch, float roll, out Vector3 front, out Vector3 left, out Vector3 up)
    {
        var (sy, cy) = MathF.SinCos(yaw);
        var (sp, cp) = MathF.SinCos(pitch);
        var (sr, cr) = MathF.SinCos(roll);
        Vector3 f0 = new(sy, 0f, cy), l0 = new(cy, 0f, -sy);
        front = f0 * cp - Vector3.UnitY * sp;
        Vector3 u1 = Vector3.UnitY * cp + f0 * sp;
        up = u1 * cr + l0 * sr;
        left = l0 * cr - u1 * sr;
    }

    private void Place(Body body, IGround ground, bool first)
    {
        Pose p = Pose;
        float w = body.Weight, yaw = _yaw, drawn = 1f + this[Of.Drawn], pitch = this[Of.Pitch], roll = this[Of.Roll];
        bool onFeet = body.Stance == Stance.Stand && body.Down <= 0f && !body.Swept && !(body.Losing && !body.Scrambling);
        bool glides = body.Stance == Stance.Glide || body.Swept;
        bool skates = body.Stance == Stance.Glide || body.Stance == Stance.Stand && !onFeet && body.Down <= 0f;
        Vector2 way = Ahead;
        var ahead = new Vector3(way.X, 0f, way.Y);
        var beside = new Vector3(way.Y, 0f, -way.X);

        // The feet first, for the hips must not be higher than the legs can reach.
        if (onFeet && !_wasOnFeet) Plant(body, ground, first);
        if (onFeet) Tread(body, ground);

        // It leans from its feet and not from its hips, so the hips go a little the other way.
        float hips = _build.Tallest * this[Of.High] - MathF.Max(_squash, 0f) * 0.95f + (onFeet ? Bob(body) : 0f);
        Vector3 pelvis = body.At + new Vector3(0f, hips, 0f) + ahead * (onFeet || skates ? -0.10f * MathF.Sin(pitch) : 0f);
        Frame(yaw + this[Of.Turn], pitch * 0.45f, roll * 0.6f, out Vector3 pf, out Vector3 pl, out Vector3 pu);

        for (int side = 0; side < 2; side++)
        {
            ref Sole sole = ref _soles[side];
            float x = side == 0 ? 1f : -1f;
            int at = (int)Of.FootL + 4 * side;
            Vector3 hip = pelvis + pl * (x * _build.Hips) - pu * 0.03f, ankle, heel;
            if (onFeet) (ankle, heel) = (sole.At + sole.Heel * _build.Foot, sole.Heel);
            else if (skates)
            {
                // Both on the ground, one ahead of the other.
                float on = (side == _lead ? 0.34f : -0.36f) * (glides ? 1f : 0.6f);
                Vector3 tip = body.At + ahead * on + beside * (x * (glides ? 0.02f : 0.14f));
                tip.Y = ground.Has(tip.X, tip.Z) ? body.Carries(ground, tip.X, tip.Z) : body.At.Y;
                heel = Vector3.Normalize(Vector3.UnitY - ahead * MathF.Sign(on) * 0.5f);
                ankle = tip + heel * _build.Foot;
            }
            else
            {
                float long_ = (_build.Thigh + _build.Shin) * drawn;
                Frame(yaw + this[Of.Turn] * 0.5f, body.Stance is Stance.Slip or Stance.Slam ? 0f : pitch * 0.5f, roll, out Vector3 lf, out Vector3 ll, out Vector3 lu);
                ankle = hip + (ll * (x * _is[at]) + lu * _is[at + 1] + lf * _is[at + 2]) * long_;
                // The foot goes on from the shin, more or less bent.
                Vector3 down = Vector3.Normalize(ankle - hip);
                var (sin, cos) = MathF.SinCos(_is[at + 3]);
                Vector3 toes = Vector3.Normalize(down * cos + Vector3.Normalize(lf - down * Vector3.Dot(lf, down) + lf * 1e-3f) * sin);
                heel = first || !_begun ? -toes : Vector3.Normalize(sole.Heel - (sole.Heel + toes) * 0.22f + new Vector3(0f, 1e-4f, 0f));
                toes = -heel;
                if (body.Down <= 0f || w < 0.05f)
                {
                    // Not through the ground.
                    Vector3 tip = ankle + toes * _build.Foot;
                    if (ground.Has(tip.X, tip.Z) && body.Carries(ground, tip.X, tip.Z) is var floor && tip.Y < floor) ankle.Y += floor - tip.Y;
                }
            }
            // Whenever the place that is meant for it jumps, or moves faster than any leg, it follows as fast as it can.
            Vector3 meant = ankle - body.At;
            if (first || !_begun) sole.Slack = Vector3.Zero;
            else
            {
                // Leave room for the knee to bend as the foot catches up after a sudden stop.
                const float farthest = 0.110f;
                Vector3 was = sole.Meant + sole.Slack, goes = meant + sole.Slack * (1f - Dt / 0.045f) - was;
                float far = goes.Length();
                if (far > farthest) goes *= farthest / far;
                sole.Slack = was + goes - meant;
            }
            sole.Meant = meant;
            sole.Heel = heel;
            sole.Ankle = ankle + sole.Slack;
        }
        _wasOnFeet = onFeet;

        // Hips come down as far as the longer leg asks for, but never at a jolt.
        float most = (_build.Thigh + _build.Shin) * drawn * 0.997f, lower = 0f;
        if (onFeet || skates)
            for (int side = 0; side < 2; side++)
            {
                ref Sole sole = ref _soles[side];
                Vector3 hip = pelvis + pl * ((side == 0 ? 1f : -1f) * _build.Hips) - pu * 0.03f, to = hip - sole.Ankle;
                float across = new Vector2(to.X, to.Z).Length(), can = MathF.Sqrt(MathF.Max(most * most - across * across, 0.04f));
                lower = MathF.Max(lower, (to.Y - can) * (onFeet ? sole.Counts : 1f));
            }
        lower = MathF.Min(lower, 0.45f);
        _gone = first ? lower : lower > _gone ? MathF.Min(lower, _gone + 6f * Dt) : _gone + (lower - _gone) * 0.10f;
        pelvis.Y -= _gone;

        p[Joint.Pelvis] = pelvis;
        for (int side = 0; side < 2; side++)
        {
            ref Sole sole = ref _soles[side];
            float x = side == 0 ? 1f : -1f;
            Vector3 hip = pelvis + pl * (x * _build.Hips) - pu * 0.03f;
            if (onFeet && !sole.Stands)
            {
                // A knee knows no way to bend for a foot beside the hip or above it.
                float aside = Vector3.Dot(sole.Ankle - hip, pl);
                sole.Ankle += pl * (Math.Clamp(aside, -0.36f, 0.36f) - aside);
                sole.Ankle.Y = MathF.Min(sole.Ankle.Y, hip.Y - 0.28f);
            }
            Vector3 moves = sole.Ankle - body.At - sole.Drawn;
            const float mostEver = 0.14f;
            if (!first && _begun && moves.Length() is var long_ && long_ > mostEver) sole.Ankle = body.At + sole.Drawn + moves * (mostEver / long_);
            sole.Drawn = sole.Ankle - body.At;
            Vector3 hinge = Vector3.Normalize(pl - pf * (x * 0.16f));
            Reach(hip, sole.Ankle, _build.Thigh * drawn, _build.Shin * drawn, Vector3.Cross(Vector3.Normalize(sole.Ankle - hip), hinge), pf, 1f, out Vector3 knee, out Vector3 ankle, out hinge);
            Vector3 toe = ankle - sole.Heel * _build.Foot;
            p[Joint.HipL + side] = hip;
            p[Joint.KneeL + side] = knee;
            p[Joint.AnkleL + side] = ankle;
            p[Joint.ToeL + side] = toe;
            p.Fronts[(int)Bone.ThighL + side] = Vector3.Cross(knee - hip, hinge);
            p.Fronts[(int)Bone.ShinL + side] = Vector3.Cross(ankle - knee, hinge);
            p.Fronts[(int)Bone.FootL + side] = Vector3.Cross(toe - ankle, hinge);
        }

        _begun = true;

        // The trunk bends evenly from the hips up.
        float chestYaw = yaw + this[Of.Turn] + this[Of.Twist];
        Frame(yaw + this[Of.Turn] + this[Of.Twist] * 0.4f, pitch * 0.8f + this[Of.Bend] * 0.35f, roll * 0.8f, out _, out _, out Vector3 bu);
        Frame(chestYaw, pitch + this[Of.Bend], roll, out Vector3 cf, out Vector3 cl, out Vector3 cu);
        Vector3 waist = pelvis + bu * (_build.Belly * drawn), neck = waist + Vector3.Normalize(cu + bu * 0.4f) * (_build.Chest * drawn);
        Frame(yaw + this[Of.Gaze] + this[Of.Turn] * 0.35f, (pitch + this[Of.Bend]) * 0.75f + this[Of.Nod], roll * 0.5f, out Vector3 hf, out _, out Vector3 hu);
        Vector3 head = neck + Vector3.Normalize(cu + hu) * _build.Neck;
        (p[Joint.Waist], p[Joint.Neck], p[Joint.Head]) = (waist, neck, head);
        p[Joint.Crown] = head + Vector3.Normalize(hu * _build.Head - hf * 0.035f) * _build.Head;
        (p.Fronts[(int)Bone.Pelvis], p.Fronts[(int)Bone.Chest], p.Fronts[(int)Bone.Neck], p.Fronts[(int)Bone.Head]) = (pf, cf, Vector3.Normalize(cf + hf), hf);

        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? 1f : -1f, reach = _build.Arm + _build.Forearm;
            int at = (int)Of.HandL + 3 * side;
            Vector3 shoulder = neck - cu * 0.055f + cl * (x * _build.Shoulders);
            Vector3 to = shoulder + (cl * (x * _is[at]) + cu * _is[at + 1] + cf * _is[at + 2]) * reach;
            if (Reaching[side].Share > 0f) to = Vector3.Lerp(to, Reaching[side].At, Reaching[side].Share);
            Vector3 out_ = Vector3.Normalize(cl * (x * 0.42f) - cu * 0.42f - cf * 0.80f);
            Reach(shoulder, to, _build.Arm, _build.Forearm, out_, -cu, -1f, out Vector3 elbow, out Vector3 wrist, out Vector3 hinge);
            Vector3 fingers = wrist + Vector3.Normalize(Vector3.Normalize(wrist - elbow) - Vector3.UnitY * 0.12f) * _build.Hand;
            p[Joint.ShoulderL + side] = shoulder;
            p[Joint.ElbowL + side] = elbow;
            p[Joint.WristL + side] = wrist;
            p[Joint.FingersL + side] = fingers;
            p.Fronts[(int)Bone.ArmL + side] = Vector3.Cross(elbow - shoulder, hinge);
            p.Fronts[(int)Bone.ForearmL + side] = Vector3.Cross(wrist - elbow, hinge);
            p.Fronts[(int)Bone.HandL + side] = Vector3.Cross(fingers - wrist, hinge);
        }
    }

    /// <summary>Two bones from a place towards another, with the joint between them out to the side that is asked for.</summary>
    /// <param name="otherwise">The side that counts if the first lies along the way.</param>
    /// <param name="turns">1 for a joint in front of the limb, as knees are, -1 for one behind it.</param>
    /// <param name="hinge">What the joint turns about: it points to the left when the limb hangs down.</param>
    private static void Reach(Vector3 from, Vector3 to, float upper, float lower, Vector3 bends, Vector3 otherwise, float turns, out Vector3 middle, out Vector3 end, out Vector3 hinge)
    {
        Vector3 way = to - from;
        float far = way.Length();
        way = far > 1e-4f ? way / far : -Vector3.UnitY;
        far = Math.Clamp(far, MathF.Abs(upper - lower) + 0.03f, (upper + lower) * 0.999f);
        float along = (far * far + upper * upper - lower * lower) / (2f * far), off = MathF.Sqrt(MathF.Max(upper * upper - along * along, 0f));
        Vector3 side = bends - way * Vector3.Dot(bends, way);
        float clear = Smooth(0.05f, 0.35f, side.Length());
        if (clear < 1f) side = side * clear + (otherwise - way * Vector3.Dot(otherwise, way)) * (1f - clear);
        side = side.LengthSquared() > 1e-6f ? Vector3.Normalize(side) : Vector3.Normalize(Vector3.Cross(way, MathF.Abs(way.X) < 0.8f ? Vector3.UnitX : Vector3.UnitZ));
        hinge = Vector3.Cross(side, way) * turns;
        middle = from + way * along + side * off;
        end = from + way * far;
    }

    // ---- on its feet -----------------------------------------------------------------------------------

    /// <summary>For how much of the time a foot stands, and how far it goes from one time it comes down to the next.</summary>
    private static (float Stands, float Stride) Gait(float weight, float speed) =>
        (Mix(0.62f, new ByWeight(0.15f, 0.195f, 0.29f).At(weight), Smooth(0.8f, 6f, speed)), (0.9f + 0.42f * speed) * new ByWeight(1.25f, 1f, 1.04f).At(weight));

    private float Spread(float weight, float speed) => Mix(new ByWeight(0.060f, 0.115f, 0.175f).At(weight), new ByWeight(0.03f, 0.05f, 0.11f).At(weight), Smooth(0.5f, 5f, speed));

    private static Vector3 OnGround(Body body, IGround ground, float x, float z) =>
        new(x, ground.Has(x, z) ? body.Carries(ground, x, z) : body.At.Y, z);

    /// <summary>The same, or nearer to the body if the ground there is far below or above it: a place that a foot can be set down on.</summary>
    private static Vector3 Foothold(Body body, IGround ground, float x, float z)
    {
        Vector3 at = OnGround(body, ground, x, z);
        for (int i = 0; i < 2; i++)
        {
            float off = at.Y - body.At.Y, may = off < 0f ? 0.30f : 0.42f;
            if (MathF.Abs(off) <= may) break;
            float share = may / MathF.Abs(off);
            at = OnGround(body, ground, body.At.X + (at.X - body.At.X) * share, body.At.Z + (at.Z - body.At.Z) * share);
        }
        return at;
    }

    /// <summary>Both feet come down where they are, or at least near enough to stand on.</summary>
    private void Plant(Body body, IGround ground, bool first)
    {
        Vector2 ahead = Ahead;
        for (int side = 0; side < 2; side++)
        {
            ref Sole sole = ref _soles[side];
            float x = side == 0 ? 1f : -1f, apart = Spread(body.Weight, 0f) * x;
            var home = new Vector2(body.At.X + ahead.Y * apart, body.At.Z - ahead.X * apart);
            Vector3 tip = sole.Ankle - sole.Heel * _build.Foot;
            var off = new Vector2(tip.X - home.X, tip.Z - home.Y);
            if (first || !_begun) off = Vector2.Zero;
            else if (off.Length() > 0.30f) off *= 0.30f / off.Length();
            sole.At = Foothold(body, ground, home.X + off.X, home.Y + off.Y);
            sole.Heel = Heel(0f);
            (sole.Stands, sole.Way, sole.Counts) = (true, 0f, 1f);
        }
        _walks = false;
        if (!first)
        {
            Stepped = _lead;
            SteppedAt = _soles[_lead].At;
            SteppedHard = MathF.Min(body.Impact / 20f + 0.2f * body.Weight, 1f);
        }
    }

    /// <summary>The way from the tip of a foot to its ankle: upright, or tipped forward by so many radians.</summary>
    private Vector3 Heel(float tipped)
    {
        var (sin, cos) = MathF.SinCos(tipped);
        Vector2 ahead = Ahead;
        return new Vector3(ahead.X * sin, cos, ahead.Y * sin);
    }

    private void Tread(Body body, IGround ground)
    {
        // Its own steps: what carries it has nothing to do with them.
        Vector2 level = new(body.Own.X, body.Own.Z), ahead = Ahead;
        float speed = body.Own.Length(), flat = level.Length(), w = body.Weight, apart = Spread(w, speed);
        Vector2 way = flat > 0.05f ? level / flat : ahead;
        var (stands, stride) = Gait(w, speed);
        bool walks = flat > (_walks ? 0.25f : 0.45f);
        if (walks && !_walks)
        {
            // The foot that is further behind goes first.
            float back(int side) => Vector2.Dot(new Vector2(_soles[side].At.X - body.At.X, _soles[side].At.Z - body.At.Z), way);
            int goes = back(0) < back(1) ? 0 : 1;
            _phase = goes == 0 ? stands : stands + 0.5f;
            if (_phase >= 1f) _phase -= 1f;
        }
        _walks = walks;
        if (walks) _phase = (_phase + speed * Dt / stride) % 1f;

        for (int side = 0; side < 2; side++)
        {
            ref Sole sole = ref _soles[side];
            float x = side == 0 ? 1f : -1f;
            var home = new Vector2(body.At.X + ahead.Y * apart * x, body.At.Z - ahead.X * apart * x);
            float tipped;
            if (walks)
            {
                float p = side == 0 ? _phase : (_phase + 0.5f) % 1f;
                bool goes = p >= stands;
                if (goes)
                {
                    if (sole.Stands) (sole.Stands, sole.From) = (false, sole.At);
                    sole.Counts = Smooth(0.55f, 1f, (p - stands) / (1f - stands));
                    float t = (p - stands) / (1f - stands), left = (1f - p) * stride / MathF.Max(speed, 0.3f);
                    // A runner comes down almost under the hips and pushes off far behind them.
                    Vector2 to = home + level * left + way * ((stride * stands * 0.5f - 0.09f * Smooth(1f, 6f, speed)) * flat / MathF.Max(speed, 0.3f));
                    float share = t * t * (3f - 2f * t);
                    // Lifted high behind, then swung low to the front.
                    float arc = (0.10f + 0.050f * speed) * new ByWeight(1.0f, 1f, 0.55f).At(w) * MathF.Sin(MathF.PI * MathF.Pow(t, 0.62f)) * (1f - 0.6f * Smooth(0.35f, 0.85f, t));
                    Vector3 lands = Foothold(body, ground, to.X, to.Y), over = Vector3.Lerp(sole.From, lands, share);
                    // While it picks up speed the place to land is still far off.
                    var reach = new Vector2(over.X - home.X, over.Z - home.Y);
                    float most = _build.Tallest * 0.56f, far = reach.Length();
                    if (far > most) (over.X, over.Z) = (home.X + reach.X * most / far, home.Y + reach.Y * most / far);
                    float floor = OnGround(body, ground, over.X, over.Z).Y;
                    over.Y = MathF.Max(over.Y, floor) + arc;
                    sole.At = over;
                    // It trails behind the shin at first, and reaches out at the end.
                    tipped = Mix(Mix(0.65f, 1.45f, Smooth(0f, 0.35f, t)), -0.30f, Smooth(0.40f, 0.95f, t));
                    if (speed < 2.5f) tipped *= speed / 2.5f;
                }
                else
                {
                    if (!sole.Stands)
                    {
                        (sole.Stands, sole.Counts) = (true, 1f);
                        sole.At = Foothold(body, ground, sole.At.X, sole.At.Z);
                        Stepped = side;
                        SteppedAt = sole.At;
                        SteppedHard = MathF.Min(0.12f + 0.75f * w * Smooth(0.5f, 5f, speed) + 0.1f * w, 1f);
                        _lead = 1 - side;
                    }
                    tipped = Mix(-0.30f, 0.65f, p / stands) * MathF.Min(speed / 2.5f, 1f);
                    // Fluid rises and falls under it, and ground is washed away.
                    sole.At.Y = OnGround(body, ground, sole.At.X, sole.At.Z).Y;
                    // Nobody's leg is longer than a leg.
                    var off = new Vector2(sole.At.X - body.At.X, sole.At.Z - body.At.Z);
                    if (off.Length() > 0.80f) { off *= 0.80f / off.Length(); sole.At = OnGround(body, ground, body.At.X + off.X, body.At.Z + off.Y); }
                }
                sole.Way = 0f;
            }
            else
            {
                // Standing about. A foot that has got too far from where it belongs is put there, one after the other.
                float off = (new Vector2(sole.At.X, sole.At.Z) - home).Length();
                bool other = _soles[1 - side].Stands;
                if (sole.Stands && off > 0.12f && other) (sole.Stands, sole.From, sole.Way) = (false, sole.At, 0f);
                if (!sole.Stands)
                {
                    if (sole.Way == 0f) sole.From = sole.At;
                    sole.Way = MathF.Min(sole.Way + Dt / 0.20f, 1f);
                    sole.Counts = Smooth(0.5f, 1f, sole.Way);
                    float share = sole.Way * sole.Way * (3f - 2f * sole.Way);
                    Vector3 lands = Foothold(body, ground, home.X, home.Y), over = Vector3.Lerp(sole.From, lands, share);
                    over.Y = MathF.Max(over.Y, OnGround(body, ground, over.X, over.Z).Y) + 0.07f * MathF.Sin(MathF.PI * sole.Way) * (1f - share * 0.3f);
                    sole.At = over;
                    if (sole.Way >= 1f)
                    {
                        (sole.Stands, sole.Way, sole.At) = (true, 0f, lands);
                        (Stepped, SteppedAt, SteppedHard) = (side, lands, 0.08f + 0.15f * w);
                    }
                }
                else sole.At.Y = OnGround(body, ground, sole.At.X, sole.At.Z).Y;
                tipped = 0f;
            }
            Vector3 heel = Heel(tipped);
            sole.Heel = Vector3.Normalize(sole.Heel + (heel - sole.Heel) * (walks && speed > 2f ? 0.55f : 0.16f));
        }
    }

    /// <summary>Hips are lowest while a foot stands under them, and highest between two steps.</summary>
    private float Bob(Body body)
    {
        if (!_walks) return 0f;
        float speed = body.Own.Length(), w = body.Weight;
        var (stands, _) = Gait(w, speed);
        float high = new ByWeight(0.012f, 0.0065f, 0.007f).At(w) * MathF.Min(speed, 11f);
        return -high * MathF.Cos(2f * MathF.Tau * (_phase - stands * 0.5f));
    }
}
