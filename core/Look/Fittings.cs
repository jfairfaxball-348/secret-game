using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Look;

/// <summary>Thrown shapes, cut apart and tied back together. Each has a root and
/// two later growths. The same shape hangs loose in the air before it is taken.</summary>
public static class Fittings
{
    public static Vector3 Centre(Pose rest, Slot slot) => slot switch
    {
        Slot.Hand => rest[Joint.WristR] + new Vector3(-0.072f, 0.028f, 0f),
        Slot.Back => rest[Joint.Neck] + new Vector3(0, -0.29f, -0.36f),
        _ => rest[Joint.HipL] + new Vector3(0.13f, -0.09f, -0.13f)
    };

    internal static void Sew(Pose rest, Action<int, Bone, int, int, Func<float, float, Vector3>> strip)
    {
        foreach (Piece piece in Enum.GetValues<Piece>().Skip(1))
        {
            Slot slot = Patina.Place(piece);
            Vector3 centre = Centre(rest, slot);
            Bone bone = slot switch { Slot.Hand => Bone.ForearmR, Slot.Back => Bone.Chest, _ => Bone.Pelvis };
            float size = piece switch
            {
                Piece.Spring => 0.33f, Piece.Yoke => 0.36f,
                _ => slot == Slot.Back ? 0.42f : slot == Slot.Line ? 0.16f : 0.155f
            };
            for (int i = 0; i <= 2; i++)
            {
                int cut = 6 + (int)piece + i * 16;
                float r = 1f + 0.18f * i;
                void Rib(int n, float width, Func<float, Vector3> line, float taper = 0f)
                {
                    strip(cut, bone, n, 6, (t, u) =>
                    {
                        Vector3 at = line(t), way = Vector3.Normalize(line(t + 0.001f) - at);
                        Vector3 side = Vector3.Normalize(Vector3.Cross(way, Math.Abs(way.Z) < 0.95f ? Vector3.UnitZ : Vector3.UnitY));
                        var (s, c) = MathF.SinCos(u * MathF.Tau);
                        return centre + size * (at + width * (1 - taper * t) * (side * c + Vector3.Cross(way, side) * s));
                    });
                }
                static Vector3 Arc(float a) => new(MathF.Cos(a), MathF.Sin(a), 0);
                if (i == 0)
                {
                    // Clasp to the arm, shoulders or the strand at the hip.
                    if (slot == Slot.Hand)
                        Rib(14, 0.14f, t => new(0.48f + 0.49f * MathF.Cos(6.28f * t), 0.20f - 0.16f * MathF.Cos(6.28f * t), 0.44f * MathF.Sin(6.28f * t)));
                    if (slot == Slot.Back)
                        Rib(8, 0.069f, t => new(0, t * 0.67f, t * t * 0.84f));
                    if (slot == Slot.Line)
                        Rib(6, 0.09f, t => new(-t * 0.97f, 0.58f * t, t * t * 0.79f));
                }
                switch (piece)
                {
                    case Piece.Fork:
                        foreach (int d in new[] { -1, 1 })
                            Rib(8, 0.155f, t => new(-0.75f * t + 0.35f, r * (t * 1.94f - 0.70f), d * (0.12f + 0.62f * t * t) - i * 0.26f), 0.74f);
                        break;
                    case Piece.Spout:
                        Rib(16, 0.17f, t => new(0.18f + 0.49f * r * MathF.Cos(t * MathF.Tau), -0.6f * i, 0.49f * r * MathF.Sin(t * MathF.Tau)));
                        if (i == 0) Rib(5, 0.37f, t => new(0.18f, 0.22f - 1.36f * t, 0), 0.55f);
                        break;
                    case Piece.Wick:
                        Rib(16, 0.15f, t => new(-r * MathF.Sin(3f * t) + 0.43f - i * 0.21f, r * (0.76f - 1.9f * t), 0.33f * MathF.Sin(5f * t)), 0.63f);
                        break;
                    case Piece.Auger:
                        Rib(28, 0.13f, t => new(0.14f + r * 0.76f * MathF.Cos(t * 13f + i * 2) * (1 - t), 0.74f - 1.96f * t, r * 0.76f * MathF.Sin(t * 13f + i * 2) * (1 - t)), 0.4f);
                        break;
                    case Piece.Sail:
                        foreach (int d in new[] { -1, 1 })
                            strip(cut, bone, 10, 5, (t, u) => centre + size * new Vector3(d * t * (1.28f + 0.21f * i),
                                t * t * (0.45f + 0.41f * i) - 0.39f * u * MathF.Sin(t * 3.1f) - 0.20f * t, -t * (0.22f + 0.11f * MathF.Sin(u * 3.14f)) + 0.12f * i));
                        break;
                    case Piece.Keel:
                        strip(cut, bone, 11, 5, (t, u) => centre + size * new Vector3((i == 0 ? 0 : i == 1 ? -1 : 1) * (0.04f + u * 0.36f) * t + 0.07f * MathF.Sin(u * 3.14f),
                            0.43f - t * (1.84f - 0.20f * i), -0.22f * t - MathF.Sin(3.14f * t) * u * 0.51f));
                        break;
                    case Piece.Spring:
                        foreach (int d in new[] { -1, 1 })
                            Rib(20, 0.061f, t =>
                            {
                                var (s, c) = MathF.SinCos(t * 7.2f);
                                return new(d * (0.45f - c * 0.44f * (1 - 0.65f * t)) * r, s * 0.53f * (1 - 0.64f * t) - i * 0.22f, -0.3f * t - i * 0.09f);
                            }, 0.51f);
                        break;
                    case Piece.Yoke:
                        Rib(18, 0.085f, t => new Vector3(1.03f * r * MathF.Sin((t - 0.5f) * 4), 0.30f - 0.48f * MathF.Cos((t - 0.5f) * 4) - i * 0.24f, -0.08f * i));
                        break;
                    case Piece.Fan:
                        for (int k = -2; k <= 2; k++)
                        {
                            var ray = Arc(k * 0.53f - 1.92f);
                            Rib(4, 0.103f, t => ray * (r * t) - Vector3.UnitZ * (0.26f * i * t), 0.5f);
                        }
                        break;
                    case Piece.Well:
                        Rib(16, 0.13f, t => new(r * 0.74f * MathF.Cos(t * MathF.Tau), -0.32f * i, r * 0.64f * MathF.Sin(t * MathF.Tau) - 0.2f));
                        if (i == 0) Rib(5, 0.55f, t => new(0, -t, -0.2f), 0.96f);
                        break;
                    case Piece.Hook:
                        Rib(19, 0.14f, t => new Vector3(0.1f, -0.42f, -0.18f * i) + Arc(1.73f + t * 4.97f) * new Vector3(0.71f, 0.96f, 1) * r, 0.67f);
                        break;
                    case Piece.Knot:
                        Rib(30, 0.11f, t => new(-0.1f + 0.66f * r * MathF.Cos(6.28f * t), 0.88f * r * MathF.Sin(12.56f * t), -0.24f * i + 0.24f * MathF.Sin(6.28f * t)));
                        break;
                }
            }
        }
    }
}
