using System.Numerics;
using SecretGame.Core.Util;

namespace SecretGame.Core.Figure;

/// <summary>
/// From where the player looks on. It never has to be aimed: it follows as if on a string, and what it cares for besides is that the shape
/// of the land can be read. So it looks down more where the land falls away, and lower where it rises. It climbs over whatever would hide the body,
/// before it does. It goes round to where there is more room. When nobody moves for a while, it wanders to where the light comes from the side.
///
/// Steps with the body, 120 times a second.
/// </summary>
public sealed partial class Onlooker
{
    private const float Dt = Body.StepSeconds;
    private const float Degree = MathF.PI / 180f;

    /// <summary>How far away it stays, how steeply it looks down on level land, and how wide it sees. Metres and degrees.</summary>
    public const float Usual = 16.5f, Slant = 26f, Wide = 42f;
    /// <summary>It looks at a place this high above the feet.</summary>
    private const float Chest = 1.25f;
    private const float Lowest = 11f, Steepest = 72f;
    /// <summary>If it had to look down more steeply than this, it goes round to another side.</summary>
    private const float Blind = 64f;
    private static readonly float[] Shares = [1f, 0.78f, 0.6f, 0.45f];

    /// <summary>Where the light comes from, seen from above.</summary>
    private readonly Vector2 _sun;
    private Vector3 _focus, _focusSpeed;
    private Vector2 _lead;
    private float _yaw, _pitch = Slant, _distance = Usual, _turn, _still, _shake, _shakeTime, _raised, _fov = Wide;
    /// <summary>Where it goes round to because from here it cannot see the body at all, and for how much longer it keeps to that.</summary>
    private float _side, _sides, _unseen;
    private bool _over;

    /// <summary>Where the eye is, what it looks at, and how wide it sees from top to bottom, in degrees.</summary>
    public Vector3 Eye { get; private set; }
    public Vector3 Target { get; private set; }
    public float Fov => _fov;
    /// <summary>The direction it looks in, seen from above, and what is to the right of that. Moving is meant this way round.</summary>
    public Vector2 Ahead => new(MathF.Sin(_yaw), MathF.Cos(_yaw));
    public Vector2 Right => new(-MathF.Cos(_yaw), MathF.Sin(_yaw));
    public float Pitch => _pitch;
    public float Yaw => _yaw;
    public float Distance => _distance;
    /// <summary>From the body to the place where its hands are at work, along x and z, or nothing if they are not. It looks there as well, and a little from the side: from right behind, whatever flies there would hide where it comes down.</summary>
    public Vector2 Heeds { get; set; }
    /// <summary>What it looks at there is somebody whom they have turned to, and it goes round until both are in the picture.</summary>
    public bool Holds { get; set; }
    /// <summary>How much goes on round about, 0 to 1. The more, the further away it stays, and the more it looks down on it.</summary>
    public float Throng { get; set; }
    /// <summary>Height above the usual aim for a tall subject. Supplied each step.</summary>
    public float Raise { get; set; }
    private float _throng;
    /// <summary>How much of the shaking the player wants, 0 to 1.</summary>
    public float ShakeShare { get; set; } = 1f;

    /// <param name="sun">Towards the light.</param>
    public Onlooker(Vector3 sun) => _sun = Vector2.Normalize(new Vector2(sun.X, sun.Z));

    /// <summary>The direction on the land that is meant by left and right, up and down on a stick or on keys.</summary>
    public Vector2 Meant(Vector2 stick) => stick == default ? default : Right * stick.X + Ahead * stick.Y;

    /// <summary>Begins anew, looking in this direction, in radians from z towards x.</summary>
    public void Begin(Body body, float yaw, bool fromDive = false)
    {
        (_yaw, _pitch, _distance, _turn, _still, _shake, _raised, _fov, _sides, _unseen) = (yaw, Slant, Usual, 0f, 0f, 0f, 0f, Wide, 0f, 0f);
        (_focus, _focusSpeed, _lead) = (body.At + new Vector3(0f, Chest, 0f), Vector3.Zero, Vector2.Zero);
        if (fromDive)
        {
            (_pitch, _distance) = (Approach, High);
            _focusSpeed = body.Speed;
        }
        Place();
    }

    public const float Approach = 62f, High = Usual + 9f;

    /// <summary>Something heavy has come down: 0.1 is a step, 1 the hardest slam there is.</summary>
    public void Shake(float strength) => _shake = MathF.Min(1f, MathF.Max(_shake, strength));

    /// <param name="nudge">From the player, if they care: right and up, -1 to 1.</param>
    public void Step(Body body, IGround ground, Vector2 nudge = default, Vector2? bank = null)
    {
        if (body.Stance == Stance.Cast) { LookUp(body, ground); return; }
        if (body.Lost > 0f) { LookAfter(body, ground); return; }
        Vector2 level = body.Level;
        float speed = level.Length();
        bool rests = speed < 0.4f && body.OnGround && body.Wanted == Vector2.Zero && nudge == Vector2.Zero
            && Throng < 0.05f && Heeds.LengthSquared() < 0.25f;
        _still = rests ? _still + Dt : 0f;

        // What it looks at runs ahead of the body a little. Towards the eye even more, for that way the least can be seen.
        Vector2 ahead = Ahead;
        // Give a quiet shore time to come into view. Keep the existing
        // bearing if the people are behind us. A nudge always takes over.
        Vector2 shore = bank.GetValueOrDefault();
        float watch = bank.HasValue && rests && Vector2.Dot(shore, ahead) >= -0.1f
            ? Smooth(_still - 1.2f, 3.3f) * (1 - Smooth(shore.Length() - 4.2f, 2.5f)) : 0f;
        float towards = MathF.Max(-Vector2.Dot(level, ahead), 0f);
        Vector2 lead = level * 0.30f - ahead * (towards * 0.22f);
        lead += Heeds * 0.28f;
        lead += shore * (watch * 0.38f);
        if (lead.Length() > 4.5f) lead *= 4.5f / lead.Length();
        // Settle when the feet do. Otherwise a short run to a bank sends the eye out over it.
        _lead += (lead - _lead) * Share(body.OnGround && speed < 0.6f ? 0.22f : 0.55f);
        // Of somebody who walks along the bottom one sees the place above them.
        float height = body.At.Y + Chest + Raise - watch * 0.32f;
        if (body.OnGround) height = MathF.Max(height, body.At.Y + body.Submerged + 0.5f);
        // A jump does not move the picture until it gets high, or everything would nod with every hop.
        bool flies = body.Stance is Stance.Air or Stance.Slam;
        float slack = flies ? 1.6f : 0f, off = height - _focus.Y;
        height = _focus.Y + MathF.Sign(off) * MathF.Max(MathF.Abs(off) - slack, 0f);
        var aim = new Vector3(body.At.X + _lead.X, height, body.At.Z + _lead.Y);
        _focus.X = Spring(_focus.X, aim.X, ref _focusSpeed.X, 0.085f);
        _focus.Z = Spring(_focus.Z, aim.Z, ref _focusSpeed.Z, 0.085f);
        _focus.Y = Spring(_focus.Y, aim.Y, ref _focusSpeed.Y, flies && body.Speed.Y < -9f ? 0.09f : 0.2f);

        // As on a string: whoever goes sideways pulls it round behind them, whoever comes towards it pushes it back.
        float aside = Vector2.Dot(level, Right), pull = -0.8f * aside / _distance;
        float above = body.At.Y - Under(ground, body.At.X, body.At.Z);
        Vector2 soon = level * 0.45f;
        var next = new Vector3(_focus.X + soon.X, MathF.Max(_focus.Y, Under(ground, _focus.X + soon.X, _focus.Z + soon.Y) + Chest * 0.6f), _focus.Z + soon.Y);
        // Where there is less in the way.
        float here = Need(ground, next, _yaw, _distance), left = Need(ground, next, _yaw - 0.42f, _distance), right = Need(ground, next, _yaw + 0.42f, _distance);
        float room = here > 38f ? Math.Clamp((left - right) / 30f, -1f, 1f) * Math.Clamp((here - 38f) / 16f, 0f, 1f) * 0.75f : 0f;
        // Nobody has done anything for a while. The light looks best from the side.
        float drift = 0f;
        if (_still > 2.5f)
        {
            float off_ = MathF.Atan2(Cross(ahead, _sun), Vector2.Dot(ahead, _sun)), best = off_ >= 0f ? 1.45f : -1.45f, lacking = off_ - best;
            drift = Math.Clamp(-lacking * 1.2f, -1f, 1f) * 0.10f * MathF.Min((_still - 2.5f) / 3f, 1f);
        }
        if (watch > 0 && shore.LengthSquared() > 0.12f)
        {
            float a = MathF.Atan2(Cross(ahead, shore), Vector2.Dot(ahead, shore));
            float best = a >= 0 ? 0.93f : -0.93f;
            drift += (Math.Clamp(best - a, -0.38f, 0.38f) - drift) * watch;
        }
        if (Heeds.LengthSquared() > 2.25f)
        {
            float a = MathF.Atan2(Cross(ahead, Heeds), Vector2.Dot(ahead, Heeds)), best = a >= 0f ? 0.42f : -0.42f;
            if (MathF.Abs(a) < 0.42f) drift = (best - a) * 1.8f * (1f - Smooth(speed, 4f));
            else if (Holds && MathF.Abs(a) > 0.6f) drift = -(a - MathF.Sign(a) * 0.6f) * 2f;
        }
        // Right under a wall it is no better a little further round, on neither side. So it looks all round for the nearest place from which there is a view.
        // What counts is whether the body itself is seen, for what the eye looks at may be further out, where there is a better view.
        Vector3 chest = body.At + new Vector3(0f, Chest, 0f);
        _unseen = Clear(ground, Eye, chest) ? 0f : _unseen + Dt;
        if ((here > Blind || _unseen > 0.12f) && _sides <= 0f) (_side, _sides) = (Best(ground, next, chest), 0.5f);
        if (_sides > 0f)
        {
            _sides -= Dt;
            (room, drift) = (Math.Clamp(MathF.IEEERemainder(_side - _yaw, MathF.Tau) * 3f, -2f, 2f), 0f);
        }
        // Whoever turns to somebody wants to see them now.
        float nudged = -nudge.X * 1.9f, most = Holds ? 2.1f : _sides > 0f ? 1.6f : 1.1f;
        _turn += (Math.Clamp(pull + room + drift, -most, most) + nudged - _turn) * Share(nudge.X != 0f ? 0.10f : 0.22f);
        _yaw = MathF.IEEERemainder(_yaw + _turn * Dt, MathF.Tau);

        // How far the land ahead falls away or rises.
        const float look = 13f;
        float fallen = Under(ground, _focus.X, _focus.Z) - Under(ground, _focus.X + ahead.X * look, _focus.Z + ahead.Y * look);
        float tilt = MathF.Atan(Math.Clamp(fallen, -16f, 16f) / look) / Degree;
        float slant = Slant + tilt * (tilt > 0f ? 0.60f : 0.42f);
        // From high up one wants to see where one will come down.
        slant += Math.Clamp((above - 3f) * 1.5f, 0f, 30f) + MathF.Min(towards, 8f) * 0.9f;
        if (nudge.Y != 0f) _raised = Math.Clamp(_raised - nudge.Y * 60f * Dt, -18f, 34f);
        else _raised += -_raised * Share(1.6f) * MathF.Min(speed / 4f, 1f);
        _throng += (Throng - _throng) * Share(0.9f);
        slant = Math.Clamp(slant + 9f * _throng + _raised, Lowest, 58f);
        slant += (18f - slant) * watch;

        // As far away as there is a clear view from.
        // Close enough to read both hands when there is one thing in reach.
        // A crowd, a long pour or a run still needs the wider view.
        float reach = Heeds.Length();
        float close = Smooth(reach, 1.5f) * (1f - Smooth(reach - 5f, 5f)) *
            (1f - Smooth(speed - 2f, 5f)) * (1f - Smooth(_throng - 0.58f, 0.38f));
        float far = Usual + 3.5f * _throng + Raise - 4.2f * close + Math.Clamp((speed - 8f) * 0.35f, 0f, 4f) +
            Math.Clamp((above - 4f) * 0.35f, 0f, 9f) + 2.5f * Smooth(_still - 3f, 5f), least = Steepest;
        far += (6.6f + 0.64f * shore.Length() - far) * watch;
        foreach (float share in Shares)
        {
            least = MathF.Max(Need(ground, chest, _yaw, far * share), MathF.Max(Need(ground, _focus, _yaw, far * share), Need(ground, next, _yaw, far * share)));
            if (least < 54f || share == Shares[^1]) { far *= share; break; }
        }
        _distance += (far - _distance) * Share(far < _distance ? (far < 12f ? 0.28f : 0.52f) : 0.9f);
        slant = MathF.Min(MathF.Max(slant, least), Steepest);
        _pitch += (slant - _pitch) * Share(slant > _pitch ? (least > _pitch ? 0.13f : 0.45f) : 0.75f);
        _fov += (Wide + Math.Clamp((speed - 9f) * 0.7f, 0f, 7f) - _fov) * Share(0.4f);

        _shake = MathF.Max(0f, _shake - 2.6f * Dt * (0.35f + _shake));
        _shakeTime += Dt;
        Place();
        // Whatever else it does, it never goes into the ground.
        float under = Under(ground, Eye.X, Eye.Z) + 0.7f;
        if (Eye.Y < under) Eye = Eye with { Y = under };
    }

    /// <summary>It does not fall with whoever falls off the land. It leans out over the rim and looks down after them.</summary>
    private void LookAfter(Body body, IGround ground)
    {
        Vector2 ahead = Ahead;
        Vector3 chest = body.At + new Vector3(0f, Chest, 0f);
        // A narrow crack may hide the entire departure. Come over the gap and stay there.
        if (body.Lost <= Dt) _over = false;
        _over |= !Clear(ground, Eye, chest);
        float back = _over ? 0f : 1.1f;
        var over = new Vector3(body.At.X - ahead.X * back, body.Rim + 11f, body.At.Z - ahead.Y * back);
        Vector3 step = (over - Eye) * Share(_over ? 0.060f : 0.26f);
        Eye += step / MathF.Max(1f, step.Length() / (56f * Dt));
        if (_over && Vector3.DistanceSquared(Eye, over) < 0.01f) Eye = over;
        _fov += (Wide + 14f - _fov) * Share(0.5f);
        Target += (chest - Target) * Share(0.09f);
    }

    /// <summary>Nor does it rise with whoever falls upwards. It stays below, and looks up after them.</summary>
    private void LookUp(Body body, IGround ground)
    {
        // Let the clay and the one rising out of it part in the picture before looking up.
        Vector2 ahead = Ahead;
        float rise = Math.Clamp((body.Since - 0.38f) / 0.70f, 0f, 1f);
        rise = rise * rise * (3f - 2f * rise);
        Eye += new Vector3(-ahead.X, -0.5f, -ahead.Y) * (1.6f * Dt);
        if (ground.Has(Eye.X, Eye.Z)) Eye = Eye with { Y = MathF.Max(Eye.Y, Under(ground, Eye.X, Eye.Z) + 0.55f) };
        _fov += (Wide + 10f - _fov) * Share(0.7f);
        Vector3 look = body.At + new Vector3(0f, Chest, 0f);
        Target += (Vector3.Lerp(_focus, look, 0.28f + 0.72f * rise) - Target) * Share(0.16f);
    }

    private void Place()
    {
        var (sin, cos) = MathF.SinCos(_pitch * Degree);
        Vector2 ahead = Ahead;
        var from = new Vector3(-ahead.X * cos, sin, -ahead.Y * cos);
        Vector3 shaken = Vector3.Zero;
        if (_shake > 0f)
        {
            float strength = _shake * _shake * 0.42f * ShakeShare, t = _shakeTime * 13f;
            shaken = new Vector3(Noise.Gradient(t, 0.3f, 11u), Noise.Gradient(t, 7.7f, 12u), Noise.Gradient(t, 3.1f, 13u)) * strength;
        }
        Target = _focus + shaken;
        Eye = _focus + from * _distance + shaken * 0.6f;
    }

    /// <summary>The nearest direction to look in, from which it need not look down too steeply. It rather goes on the way it is going already.</summary>
    private float Best(IGround ground, Vector3 focus, Vector3 chest)
    {
        float best = _yaw, least = float.MaxValue;
        for (int i = -8; i <= 8; i++)
        {
            float off = i * MathF.PI / 8f, cost = MathF.Max(MathF.Max(Need(ground, focus, _yaw + off, _distance), Need(ground, chest, _yaw + off, _distance)), 46f) + 7f * MathF.Abs(off) + (_turn * off < -0.1f ? 8f : 0f);
            if (cost < least) (least, best) = (cost, _yaw + off);
        }
        return best;
    }

    /// <summary>How steeply it has to look down from this side and this far away, in degrees, so that nothing is in between.</summary>
    private float Need(IGround ground, Vector3 focus, float yaw, float distance)
    {
        var back = new Vector2(-MathF.Sin(yaw), -MathF.Cos(yaw));
        float most = -9f, reach = distance * MathF.Cos(MathF.Min(_pitch, 60f) * Degree) + 1f;
        for (float away = 0.8f; away < reach; away += 0.55f + away * 0.07f)
        {
            float over = Under(ground, focus.X + back.X * away, focus.Z + back.Y * away) + 0.25f + 0.07f * away - focus.Y;
            most = MathF.Max(most, over / away);
        }
        return MathF.Atan(most) / Degree;
    }

    /// <summary>Whether nothing of the land is in between.</summary>
    private static bool Clear(IGround ground, Vector3 from, Vector3 to)
    {
        // Nothing is ever in the way right before the eye, or right at the body.
        const int parts = 24;
        for (int i = 1; i < parts; i++)
        {
            Vector3 at = Vector3.Lerp(from, to, i / (float)parts);
            if (ground.Has(at.X, at.Z) && ground.GroundAt(at.X, at.Z) > at.Y) return false;
        }
        return true;
    }

    /// <summary>How high the land stands at a place, with the fluid on it. Far below where there is none.</summary>
    private static float Under(IGround ground, float x, float z) => ground.Has(x, z) ? ground.GroundAt(x, z) + ground.DepthAt(x, z) : -30f;

    private static float Share(float seconds) => 1f - MathF.Exp(-Dt / seconds);

    private static float Smooth(float t, float over)
    {
        t = Math.Clamp(t / over, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    /// <summary>Follows without ever swinging beyond. "seconds" is about half of the time it takes.</summary>
    private static float Spring(float at, float to, ref float speed, float seconds)
    {
        float rate = 1f / seconds, gone = MathF.Exp(-rate * Dt), away = at - to, both = speed + rate * away;
        speed = (speed - rate * both * Dt) * gone;
        return to + (away + both * Dt) * gone;
    }
}
