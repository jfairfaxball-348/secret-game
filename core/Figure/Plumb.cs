using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>
/// A plumb bob on a line at the left hip. On the ground it dangles. In the air it runs out straight down to the ground, faster than anybody falls, and
/// shows where that is and how far.
/// </summary>
public sealed partial class Plumb
{
    private const float Dt = Body.StepSeconds, Short = 0.27f, Longest = 90f;

    private Vector3 _speed;

    /// <summary>Where the line is fastened, and where the bob is.</summary>
    public Vector3 From { get; private set; }
    public Vector3 At { get; private set; }
    /// <summary>How long the line is now.</summary>
    public float Out { get; private set; } = Short;
    /// <summary>It touches the ground.</summary>
    public bool Touches { get; private set; }

    public void Begin(Body body, Pose pose)
    {
        From = Fastened(pose);
        At = From - Vector3.UnitY * Short;
        (_speed, Out, Touches) = (Vector3.Zero, Short, false);
    }

    /// <summary>It was somewhere else, and comes home from there.</summary>
    public void Take(Vector3 at, Vector3 speed)
    {
        (At, _speed) = (at, speed);
        Out = MathF.Max((at - From).Length(), Short);
    }

    private static Vector3 Fastened(Pose pose)
    {
        Vector3 left = pose[Joint.HipL] - pose[Joint.HipR];
        return pose[Joint.Pelvis] + Vector3.Normalize(left) * 0.095f + new Vector3(0f, 0.05f, 0f);
    }

    public void Step(Body body, Pose pose, IGround ground)
    {
        Vector3 from = Fastened(pose), carried = (from - From) / Dt;
        From = from;
        Touches = false;
        bool runs = !body.OnGround && body.Since > 0.10f && ground.Has(from.X, from.Z);
        float under = runs ? from.Y - body.Carries(ground, from.X, from.Z) - 0.05f : Short;
        if (runs && under > Short * 1.5f)
        {
            // Straight down, whatever the body does: that is what it is for.
            float pace = 34f + MathF.Max(-body.Speed.Y, 0f) * 1.4f, to = MathF.Min(under, Longest);
            Out = Out < to ? MathF.Min(Out + pace * Dt, to) : to;
            Touches = Out >= under - 0.01f;
            Vector3 down = from - new Vector3(0f, Out, 0f);
            At = new Vector3(At.X + (down.X - At.X) * 0.5f, down.Y, At.Z + (down.Z - At.Z) * 0.5f);
            _speed = carried;
            return;
        }
        Out = MathF.Max(Out - 60f * Dt, Short);
        _speed.Y -= 14f * Dt;
        // Where weight leans, this is the first to know.
        if (body.Draws != Vector3.Zero) _speed += body.Draws * (1.5f * Dt);
        _speed += (carried * 0.85f - _speed) * (1f - MathF.Exp(-2.4f * Dt));
        Vector3 at = At + _speed * Dt, line = at - from;
        float long_ = line.Length();
        if (long_ > Out)
        {
            at = from + line * (Out / long_);
            Vector3 way = line / long_;
            float outwards = Vector3.Dot(_speed - carried, way);
            if (outwards > 0f) _speed -= way * outwards;
        }
        // Not through the thigh.
        Vector3 a = pose[Joint.HipL], b = pose[Joint.KneeL], along = b - a;
        float t = Math.Clamp(Vector3.Dot(at - a, along) / MathF.Max(along.LengthSquared(), 1e-6f), 0f, 1f);
        Vector3 off = at - a - along * t;
        const float thick = 0.095f;
        if (off.LengthSquared() < thick * thick && off.LengthSquared() > 1e-8f) at += off * (thick / off.Length() - 1f);
        At = at;
    }
}
