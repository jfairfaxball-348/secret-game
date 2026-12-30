using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>
/// A figure as a few straight, round limbs: rough, but enough for whatever only mirrors it or shows it dimly. Each limb is two times four numbers: where it begins and how
/// thick it is, then where it ends and how full. Fullness goes from 0, pale, to 1, dark, and 2 is the bright stuff itself.
/// </summary>
public static class Outline
{
    /// <summary>The bones without the head, four sides of the ring, the cord, and a pour.</summary>
    public const int OfBones = Build.Bones - 1, OfRing = 4, OfCord = 5, OfPour = 6, Parts = OfBones + OfRing + OfCord + OfPour;

    private static readonly float[] Thick = [0.088f, 0.110f, 0.040f, 0f, 0.040f, 0.040f, 0.027f, 0.027f, 0.014f, 0.014f, 0.049f, 0.049f, 0.036f, 0.036f, 0.016f, 0.016f];

    /// <summary>Writes the figure and its cord. Whatever is not there has no thickness.</summary>
    /// <param name="rest">The same figure at rest: how high something is there decides whether it is full.</param>
    /// <param name="level">Up to which height of the figure at rest it is full.</param>
    public static void Write(Pose pose, Pose rest, float level, ReadOnlySpan<Vector3> cord, Span<Vector4> to)
    {
        float shoulders = rest[Joint.ShoulderL].Y;
        float Full(float height, bool arm)
        {
            float t = Math.Clamp((level - (arm ? shoulders + (shoulders - height) * 0.40f : height) + 0.13f) / 0.20f, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
        int n = 0;
        for (int b = 0; b < Build.Bones; b++)
        {
            if (b == (int)Bone.Head) continue;
            var (from, end) = Build.Between[b];
            bool arm = b is >= (int)Bone.ArmL and <= (int)Bone.HandR;
            Put(to, ref n, pose[from], pose[end], Thick[b], Full((rest[from].Y + rest[end].Y) * 0.5f, arm));
        }
        Vector3 head = pose[Joint.Head], crown = pose[Joint.Crown], tall = crown - head, middle = (head + crown) * 0.5f;
        Vector3 side = Vector3.Cross(tall, pose.Fronts[(int)Bone.Head]);
        side *= 0.098f / MathF.Max(side.Length(), 1e-4f);
        head += tall * 0.12f;
        crown -= tall * 0.12f;
        float top = Full((rest[Joint.Head].Y + rest[Joint.Crown].Y) * 0.5f, false);
        Put(to, ref n, head, middle + side, 0.026f, top);
        Put(to, ref n, middle + side, crown, 0.026f, top);
        Put(to, ref n, crown, middle - side, 0.026f, top);
        Put(to, ref n, middle - side, head, 0.026f, top);
        for (int i = 0; i < OfCord; i++)
        {
            int a = Cord.Wound - 1 + i * Cord.Free / OfCord, b = Cord.Wound - 1 + (i + 1) * Cord.Free / OfCord;
            Put(to, ref n, cord[a], cord[b], 0.016f, 0.25f);
        }
    }

    /// <summary>A pour, from where it leaves a hand to where it lands. Nothing if there is none.</summary>
    /// <param name="thick">At its beginning. It gets thinner as it gets faster.</param>
    public static void WritePour(Vector3 from, Vector3 speed, float gravity, float lands, float thick, Span<Vector4> to, Vector3 split = default)
    {
        int n = OfBones + OfRing + OfCord;
        if (split == default) Arc(from, speed, gravity, lands, thick, to, n, OfPour);
        else
        {
            float half = thick * MathF.Sqrt(0.5f);
            Arc(from, speed + split, gravity, lands, half, to, n, OfPour / 2);
            Arc(from, speed - split, gravity, lands, half, to, n + OfPour / 2, OfPour / 2);
        }
    }

    private static void Arc(Vector3 from, Vector3 speed, float gravity, float lands, float thick, Span<Vector4> to, int n, int parts)
    {
        float up = MathF.Sqrt(MathF.Max(speed.Y * speed.Y + 2f * gravity * (from.Y - lands), 0f)), all = (speed.Y + up) / gravity;
        Vector3 At(float t) => from + speed * t - new Vector3(0f, 0.5f * gravity * t * t, 0f);
        for (int i = 0; i < parts; i++)
        {
            float t = all * i / parts, next = all * (i + 1) / parts, fast = (speed - new Vector3(0f, gravity * t, 0f)).Length();
            Put(to, ref n, At(t), At(next), thick * MathF.Sqrt(MathF.Max(speed.Length(), 1f) / MathF.Max(fast, 1f)), 2f);
        }
    }

    private static void Put(Span<Vector4> to, ref int n, Vector3 from, Vector3 end, float thick, float full)
    {
        to[2 * n] = new Vector4(from, thick);
        to[2 * n + 1] = new Vector4(end, full);
        n++;
    }
}
