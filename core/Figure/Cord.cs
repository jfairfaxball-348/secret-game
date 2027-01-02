using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>
/// The cord that goes through the ring, and ends in the air. It was cut. With little weight it still stands, as if somebody held it; with much it lies
/// limp on the back. Whoever hangs in the air hangs from it.
///
/// A row of points that keep their distances, moved 120 times a second. The first ones are wound round the ring and do not move by themselves.
/// </summary>
public sealed partial class Cord
{
    public const int Wound = 13, Free = 18, Points = Wound + Free;
    /// <summary>How far apart the free points are, in metres.</summary>
    public const float Apart = 0.095f;
    private const float Dt = Body.StepSeconds, Band = 0.036f;

    private readonly Vector3[] _before = new Vector3[Points];
    private float _time, _taut, _hum;
    /// <summary>Where it left the ring a step ago.</summary>
    private Vector3 _left;

    public Vector3[] At { get; } = new Vector3[Points];
    /// <summary>0: loose. 1: something hangs from it.</summary>
    public float Taut => _taut;

    /// <summary>Puts it where it would come to rest, more or less.</summary>
    public void Begin(Body body, Pose pose)
    {
        Wind(pose, out Vector3 leaves, out Vector3 away);
        Vector3 on = body.Weight < 0.4f ? Vector3.UnitY : away * 0.3f - Vector3.UnitY;
        for (int i = 0; i < Free; i++) At[Wound + i] = leaves + (away * 0.05f + on * (i + 1)) * Apart;
        At.CopyTo(_before, 0);
        (_taut, _hum, _left) = (0f, 0f, leaves);
    }

    /// <summary>Twice round the top of the ring.</summary>
    internal void Wind(Pose pose, out Vector3 leaves, out Vector3 away)
    {
        Vector3 head = pose[Joint.Head], crown = pose[Joint.Crown], up = Vector3.Normalize(crown - head), front = pose.Fronts[(int)Bone.Head];
        front = Vector3.Normalize(front - up * Vector3.Dot(front, up));
        Vector3 side = Vector3.Cross(up, front), middle = crown - up * 0.026f;
        for (int i = 0; i < Wound; i++)
        {
            // From the front over the top and round, and off at the back.
            float turn = MathF.Tau * (0.10f + 1.75f * i / (Wound - 1));
            var (sin, cos) = MathF.SinCos(turn);
            At[i] = middle + (front * cos + up * sin) * Band + side * (0.030f * (i / (Wound - 1f) - 0.5f));
        }
        away = -front;
        leaves = At[Wound - 1];
    }

    /// <param name="hoisted">How hard they are pulled up by it, 0 to 1, for some other reason than that they hang.</param>
    public void Step(Body body, Pose pose, IGround ground, float hoisted = 0f)
    {
        _time += Dt;
        float w = body.Weight, hangs = MathF.Max(body.Hanging ? 1f - 0.6f * w : 0f, hoisted), was = _taut;
        _taut += (hangs - _taut) * (1f - MathF.Exp(-Dt / (hangs > _taut ? 0.05f : 0.16f)));
        if (hangs > 0.3f && was < 0.05f) _hum = 1f;
        _hum *= 1f - Dt / 0.5f;
        Wind(pose, out Vector3 leaves, out Vector3 away);

        // Whoever carries less than a third of what they could has a line that stands over them, as if somebody still held it. Whatever holds it goes along,
        // so it hardly leans. It must never stream behind like a scarf. Every stride throws the ring up and down, and it has to be held more strongly than
        // that, or it folds. With more weight it gives up and hangs, and then lies on the back.
        float stands = Math.Clamp((0.46f - w) / 0.20f, 0f, 1f);
        stands *= stands * (3f - 2f * stands);
        float limp = new ByWeight(-3f, -5f, -15f).At(w), rises = (limp + (46f - limp) * stands) * (1f - _taut) + 130f * _taut, held = 70f * stands;
        Vector3 goes = (leaves - _left) / Dt;
        _left = leaves;
        if (goes.LengthSquared() > 90f * 90f) goes = body.Speed;
        Vector3 air = goes * MathF.Max(_taut, 0.78f + 0.17f * stands);
        float slow = new ByWeight(2.6f, 2.6f, 1.6f).At(w);
        float holds = 1f - MathF.Exp(-Dt * ((slow + (17f - slow) * stands) * (1f - _taut) + 16f * _taut));
        for (int i = Wound; i < Points; i++)
        {
            float along = (i - Wound) / (Free - 1f);
            Vector3 speed = (At[i] - _before[i]) / Dt;
            _before[i] = At[i];
            // The air is never quite still, and moves neighbours alike.
            var stir = new Vector3(MathF.Sin(_time * 1.7f + along * 4.2f) + 0.5f * MathF.Sin(_time * 3.9f - along * 7f), 0f, MathF.Cos(_time * 1.3f + along * 3.6f) + 0.5f * MathF.Sin(_time * 3.1f + along * 6f));
            speed += (air + stir * (0.55f * (1f - _taut) * (1f - 0.7f * w)) - speed) * holds;
            speed += new Vector3((leaves.X - At[i].X) * held, rises, (leaves.Z - At[i].Z) * held) * Dt;
            if (body.Draws != Vector3.Zero) speed += new Vector3(body.Draws.X, 0f, body.Draws.Z) * ((0.5f + 2.5f * stands) * along * Dt);
            if (_hum > 0.02f) speed += pose.Fronts[(int)Bone.Chest] * (_hum * _taut * 60f * MathF.Sin(MathF.PI * along) * MathF.Sin(_time * 150f) * Dt);
            float fast = speed.Length();
            if (fast > 90f) speed *= 90f / fast;
            At[i] += speed * Dt;
        }

        Vector3 hips = pose[Joint.Pelvis], neck = pose[Joint.Neck], head = pose[Joint.Head], crown = pose[Joint.Crown];
        for (int turn = 0; turn < 5; turn++)
        {
            Vector3 last = leaves;
            for (int i = Wound; i < Points; i++)
            {
                ref Vector3 p = ref At[i];
                Vector3 to = p - last;
                float far = MathF.Max(to.Length(), 1e-4f);
                // The one nearer to the ring gives way less, and the first not at all.
                float off = (far - Apart) / far, share = i == Wound ? 1f : 0.62f;
                p -= to * (off * share);
                if (i > Wound) At[i - 1] += to * (off * (1f - share));
                last = p;
            }
        }
        for (int i = Wound; i < Points; i++)
        {
            ref Vector3 p = ref At[i];
            if (Off(ref p, hips, neck, 0.125f) | (i > Wound + 1 && Off(ref p, neck, crown, 0.055f))) _before[i] += (p - _before[i]) * 0.12f;
            if (p.Y < body.At.Y + 1.2f && ground.Has(p.X, p.Z))
            {
                float floor = body.Carries(ground, p.X, p.Z) + 0.02f;
                if (p.Y < floor) { p.Y = floor; _before[i] += (p - _before[i]) * 0.25f; }
            }
        }
        // It leaves the ring in the direction in which it was wound, not at a corner.
        At[Wound] += (leaves + Vector3.Normalize(At[Wound] - leaves + away * 0.03f) * Apart - At[Wound]) * 0.5f;
    }

    /// <summary>Out of what lies between two joints.</summary>
    private static bool Off(ref Vector3 p, Vector3 a, Vector3 b, float radius)
    {
        Vector3 along = b - a;
        float t = Math.Clamp(Vector3.Dot(p - a, along) / MathF.Max(along.LengthSquared(), 1e-6f), 0f, 1f);
        Vector3 from = p - a - along * t;
        float far = from.LengthSquared();
        if (far >= radius * radius || far < 1e-10f) return false;
        p += from * (radius / MathF.Sqrt(far) - 1f);
        return true;
    }

    public void CopyTo(Vector3[] other) => At.CopyTo(other, 0);
}
