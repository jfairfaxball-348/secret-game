using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>The places where a figure bends or ends. Left comes first, right follows it.</summary>
public enum Joint
{
    Pelvis, Waist, Neck, Head, Crown,
    ShoulderL, ShoulderR, ElbowL, ElbowR, WristL, WristR, FingersL, FingersR,
    HipL, HipR, KneeL, KneeR, AnkleL, AnkleR, ToeL, ToeR,
}

/// <summary>What moves stiffly between two joints.</summary>
public enum Bone { Pelvis, Chest, Neck, Head, ArmL, ArmR, ForearmL, ForearmR, HandL, HandR, ThighL, ThighR, ShinL, ShinR, FootL, FootR }

/// <summary>
/// How long and how wide a figure is, in metres. Everything else follows from it: its shape (see Figurine) and the way it moves (see
/// <see cref="Bearing"/>). It stands on the tips of its feet, which point down, like the idols that were made to lie or to fall and never to stand.
/// </summary>
public sealed record Build
{
    public float Thigh { get; init; } = 0.45f;
    public float Shin { get; init; } = 0.45f;
    public float Foot { get; init; } = 0.18f;
    public float Hips { get; init; } = 0.066f;
    public float Belly { get; init; } = 0.15f;
    public float Chest { get; init; } = 0.34f;
    public float Neck { get; init; } = 0.085f;
    public float Head { get; init; } = 0.27f;
    public float Shoulders { get; init; } = 0.178f;
    public float Arm { get; init; } = 0.30f;
    public float Forearm { get; init; } = 0.28f;
    public float Hand { get; init; } = 0.17f;
    /// <summary>How stout its limbs and its trunk are, as a share of the usual.</summary>
    public float Stout { get; init; } = 1f;

    /// <summary>How high the pelvis is when it stands with its legs almost straight.</summary>
    public float Leg => 0.985f * (Thigh + Shin) + 0.80f * Foot;
    /// <summary>The same with straight legs and on the very tips of its feet. It cannot be higher without leaving the ground.</summary>
    public float Tallest => Thigh + Shin + Foot + 0.03f;

    public static readonly Build Default = new();

    public const int Joints = 21, Bones = 16;

    /// <summary>The two joints of each bone.</summary>
    public static readonly (Joint From, Joint To)[] Between =
    [
        (Joint.Pelvis, Joint.Waist), (Joint.Waist, Joint.Neck), (Joint.Neck, Joint.Head), (Joint.Head, Joint.Crown),
        (Joint.ShoulderL, Joint.ElbowL), (Joint.ShoulderR, Joint.ElbowR), (Joint.ElbowL, Joint.WristL), (Joint.ElbowR, Joint.WristR),
        (Joint.WristL, Joint.FingersL), (Joint.WristR, Joint.FingersR),
        (Joint.HipL, Joint.KneeL), (Joint.HipR, Joint.KneeR), (Joint.KneeL, Joint.AnkleL), (Joint.KneeR, Joint.AnkleR),
        (Joint.AnkleL, Joint.ToeL), (Joint.AnkleR, Joint.ToeR),
    ];

    /// <summary>The same as numbers, for whatever knows other makes than this one too.</summary>
    public static readonly (int From, int To)[] Pairs = [.. Between.Select(b => ((int)b.From, (int)b.To))];

    /// <summary>The pose that its shape is made in: upright, facing z, arms a little away from the body. x is its left.</summary>
    public Pose Rest()
    {
        var pose = new Pose();
        Vector3[] j = pose.Joints;
        float hip = Leg;
        j[(int)Joint.Pelvis] = new(0f, hip, 0f);
        j[(int)Joint.Waist] = new(0f, hip + Belly, 0f);
        j[(int)Joint.Neck] = new(0f, hip + Belly + Chest, -0.01f);
        j[(int)Joint.Head] = j[(int)Joint.Neck] + new Vector3(0f, Neck, 0.012f);
        j[(int)Joint.Crown] = j[(int)Joint.Head] + new Vector3(0f, Head, -0.035f);
        for (int side = 0; side < 2; side++)
        {
            float s = side == 0 ? 1f : -1f;
            Vector3 out_ = Vector3.Normalize(new Vector3(0.40f * s, -1f, 0f));
            j[(int)Joint.ShoulderL + side] = new(s * Shoulders, hip + Belly + Chest - 0.055f, -0.01f);
            j[(int)Joint.ElbowL + side] = j[(int)Joint.ShoulderL + side] + out_ * Arm;
            j[(int)Joint.WristL + side] = j[(int)Joint.ElbowL + side] + out_ * Forearm;
            j[(int)Joint.FingersL + side] = j[(int)Joint.WristL + side] + out_ * Hand;
            j[(int)Joint.HipL + side] = new(s * Hips, hip - 0.03f, 0f);
            j[(int)Joint.KneeL + side] = j[(int)Joint.HipL + side] + new Vector3(0f, -Thigh, 0f);
            j[(int)Joint.AnkleL + side] = j[(int)Joint.KneeL + side] + new Vector3(0f, -Shin, 0f);
            j[(int)Joint.ToeL + side] = j[(int)Joint.AnkleL + side] + Vector3.Normalize(new Vector3(0f, -0.86f, 0.5f)) * Foot;
        }
        for (int b = 0; b < Bones; b++) pose.Fronts[b] = Vector3.UnitZ;
        return pose;
    }
}

/// <summary>Where every joint is at one moment, and which way the front of every bone is turned. Without numbers it is one of a <see cref="Build"/>.</summary>
public sealed class Pose(int joints = Build.Joints, int bones = Build.Bones)
{
    public readonly Vector3[] Joints = new Vector3[joints];
    public readonly Vector3[] Fronts = new Vector3[bones];

    public ref Vector3 this[Joint joint] => ref Joints[(int)joint];

    public void CopyTo(Pose other)
    {
        Joints.CopyTo(other.Joints, 0);
        Fronts.CopyTo(other.Fronts, 0);
    }

    /// <summary>Becomes what lies between two others.</summary>
    public void Between(Pose a, Pose b, float share)
    {
        for (int i = 0; i < Joints.Length; i++) Joints[i] = Vector3.Lerp(a.Joints[i], b.Joints[i], share);
        for (int i = 0; i < Fronts.Length; i++) Fronts[i] = Vector3.Lerp(a.Fronts[i], b.Fronts[i], share);
    }

    /// <summary>
    /// For each bone the three rows of what turns a place of the figure at rest into where that place is now. A bone that is longer now than
    /// it was at rest draws out what belongs to it.
    /// </summary>
    public void Write(Pose rest, Span<Vector4> rows) => Write(rest, Build.Pairs, default, rows);

    /// <summary>The same for something of another make.</summary>
    /// <param name="between">The two joints of each bone.</param>
    /// <param name="wide">How many times as wide as usual each bone is now, or nothing if none is.</param>
    public void Write(Pose rest, ReadOnlySpan<(int From, int To)> between, ReadOnlySpan<float> wide, Span<Vector4> rows)
    {
        for (int b = 0; b < between.Length; b++)
        {
            var (from, to) = between[b];
            Frame(rest.Joints[from], rest.Joints[to], rest.Fronts[b], out Vector3 up0, out Vector3 side0, out Vector3 front0, out float long0);
            Frame(Joints[from], Joints[to], Fronts[b], out Vector3 up, out Vector3 side, out Vector3 front, out float long_);
            float drawn = long_ / MathF.Max(long0, 1e-4f), thin = 1f / MathF.Sqrt(MathF.Max(drawn, 0.2f));
            if (!wide.IsEmpty) thin *= wide[b];
            Vector3 a = rest.Joints[from], at = Joints[from];
            // Out of the frame at rest and into the one now.
            Vector3 x = side * (side0.X * thin) + up * (up0.X * drawn) + front * (front0.X * thin);
            Vector3 y = side * (side0.Y * thin) + up * (up0.Y * drawn) + front * (front0.Y * thin);
            Vector3 z = side * (side0.Z * thin) + up * (up0.Z * drawn) + front * (front0.Z * thin);
            Vector3 move = at - (x * a.X + y * a.Y + z * a.Z);
            rows[3 * b] = new Vector4(x.X, y.X, z.X, move.X);
            rows[3 * b + 1] = new Vector4(x.Y, y.Y, z.Y, move.Y);
            rows[3 * b + 2] = new Vector4(x.Z, y.Z, z.Z, move.Z);
        }
    }

    private static void Frame(Vector3 from, Vector3 to, Vector3 facing, out Vector3 up, out Vector3 side, out Vector3 front, out float length)
    {
        up = to - from;
        length = up.Length();
        up = length > 1e-5f ? up / length : Vector3.UnitY;
        side = Vector3.Cross(up, facing);
        float wide = side.Length();
        side = wide > 1e-4f ? side / wide : Vector3.Normalize(Vector3.Cross(up, MathF.Abs(up.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        front = Vector3.Cross(side, up);
    }
}
