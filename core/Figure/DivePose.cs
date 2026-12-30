using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>Opens across the wind when light. Folds up around the falling line when heavy.</summary>
public sealed class DivePose
{
    public Build Measures { get; set; } = Build.Default;
    public Pose Pose { get; } = new();
    public Cord Cord { get; } = new();
    public Vector3 Bob { get; private set; }
    public Vector3 Drop => 0.5f * (Pose[Joint.Head] + Pose[Joint.Crown]);

    public void Place(Vector3 foot, Vector3 forward, float time, float weight, Vector2 lean, Vector2 wind, float hanging, float hand, float land, Vector2 below, float struck)
    {
        Build b = Measures;
        float free = 1f - land, turn = time * 2.65f, floaty = 1f - weight + weight * hanging * 0.55f;
        float spread = (0.09f + 0.91f * floaty) * free;
        float roll = free * (0.47f * lean.X + 0.012f * wind.X + 0.07f * MathF.Sin(turn) + struck * 0.94f);
        float dip = free * (0.34f + 0.75f * floaty + 0.27f * lean.Y - 0.42f * hanging + 0.06f * MathF.Sin(turn * 1.3f));
        var (sin, cos) = MathF.SinCos(dip);
        Vector3 y = Vector3.UnitY, right = Vector3.Cross(forward, y), spine = y * cos + forward * sin, face = forward * cos - y * sin;
        Vector3 left = -right * MathF.Cos(roll) - face * MathF.Sin(roll);
        face = Vector3.Cross(left, spine);
        Array.Fill(Pose.Fronts, face);
        Pose[Joint.Pelvis] = foot + y * b.Leg;
        Pose[Joint.Waist] = Pose[Joint.Pelvis] + b.Belly * spine;
        Pose[Joint.Neck] = Pose[Joint.Waist] + b.Chest * spine;
        Vector3 head = Vector3.Normalize(spine + face * free * (0.44f - 0.65f * floaty));
        Pose[Joint.Head] = Pose[Joint.Neck] + b.Neck * head;
        Pose[Joint.Crown] = Pose[Joint.Head] + b.Head * head;
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1f : -1f, beat = MathF.Sin(turn + s * 1.4f);
            Vector3 side = left * s;
            Vector3 arm = Vector3.Normalize((0.16f + 1.3f * spread) * side + spine * (spread - 0.95f + 0.18f * beat * free)
                - face * free * (0.18f - hand * 0.92f + 0.18f * lean.X * s));
            Vector3 fore = Vector3.Normalize(arm + face * (0.32f + hand * 0.62f) - spine * free * (0.38f + 0.16f * beat));
            Pose[Joint.ShoulderL + i] = Pose[Joint.Neck] - spine * 0.055f + side * b.Shoulders;
            Pose[Joint.ElbowL + i] = Pose[Joint.ShoulderL + i] + b.Arm * arm;
            Pose[Joint.WristL + i] = Pose[Joint.ElbowL + i] + b.Forearm * fore;
            Pose[Joint.FingersL + i] = Pose[Joint.WristL + i] + b.Hand * Vector3.Normalize(fore - face * free * 0.25f);
            Vector3 thigh = Vector3.Normalize(-spine + side * (0.035f + 0.29f * spread) + free * face * (0.09f + 0.14f * beat));
            Vector3 shin = Vector3.Normalize(thigh - face * (0.10f + spread * (0.36f + 0.27f * beat)));
            Pose[Joint.HipL + i] = Pose[Joint.Pelvis] + side * b.Hips - spine * 0.03f;
            Pose[Joint.KneeL + i] = Pose[Joint.HipL + i] + b.Thigh * thigh;
            Pose[Joint.AnkleL + i] = Pose[Joint.KneeL + i] + b.Shin * shin;
            Pose[Joint.ToeL + i] = Pose[Joint.AnkleL + i] + b.Foot * Vector3.Normalize(shin + face * 0.25f);
        }

        Cord.Wind(Pose, out Vector3 at, out _);
        for (int i = 0; i < Cord.Free; i++)
        {
            float t = (i + 1f) / Cord.Free;
            float flutter = t * (1f - 0.75f * hanging) * (0.28f + weight * 0.17f);
            var (across, along) = MathF.SinCos(turn * 3.4f - t * 7.2f);
            Vector3 direction = y + right * (0.044f * wind.X - 0.56f * lean.X + flutter * across) +
                forward * (0.04f * wind.Y - 0.54f * lean.Y - 0.27f + flutter * along);
            at += Vector3.Normalize(direction) * Figure.Cord.Apart;
            Cord.At[Figure.Cord.Wound + i] = at;
        }
        Bob = Pose[Joint.HipR] + Vector3.Normalize(-y + right * (below.X + 0.08f) + forward * (below.Y + 0.09f)) * (2.85f + land * 5f);
    }
}
