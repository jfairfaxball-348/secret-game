using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Core.Look;

/// <summary>
/// The shape of a <see cref="Sinker"/>: a blunt cone of fired clay with a hole through it near the top, like the weights that keep the threads of a loom taut.
/// The line went through the hole. Somebody pressed it into shape by hand, and one side has the mark of a thumb.
/// </summary>
public static class LoomWeight
{
    /// <summary>How high it is, if its foot has a radius of one. Real ones are stretched a little to their own measure.</summary>
    public const float Tall = 1.37f;
    /// <summary>How high the middle of the hole is, as a share of all of it, and how wide, as a share of the radius of the foot.</summary>
    public const float Hole = 0.76f, Wide = 0.17f;
    /// <summary>Where the mark of the thumb is, as a share of the height. It is on the side of z.</summary>
    public const float Thumb = 0.40f;
    /// <summary>How many there are that differ in where they are chipped.</summary>
    public const int Kinds = 3;
    public const float Cell = 0.05f;

    public static Solid Shape(int kind)
    {
        Rng rng = Rng.For((ulong)kind + 1, "loom-weight");
        var solid = new Solid().Drum(0, Vector3.Zero, Tall, 1f, Sinker.Narrow, 0.10f);
        // The hole goes from side to side, so that the thumb is not in it.
        float high = Hole * Tall;
        solid.Bore(new Vector3(-1.2f, high, 0f), new Vector3(1.2f, high, 0f), Wide, Wide, 0.07f);
        // The line has worn a groove on its way up from there.
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f]) solid.Bore(new Vector3(side * 0.79f, high, 0f), new Vector3(side * 0.70f, Tall + 0.10f, 0f), 0.055f, 0.075f, 0.06f);
        // The top is a shallow dish.
        solid.Ball(0, new Vector3(0f, Tall + 0.02f, 0f), new Vector3(0.52f, 0.085f, 0.52f), 0.05f, carves: true);
        solid.Ball(0, new Vector3(0f, Thumb * Tall, 0.955f), new Vector3(0.23f, 0.31f, 0.085f), 0.05f, -0.2f, carves: true);
        for (int i = 0; i < 6; i++)
        {
            bool top = i < 2;
            var (sin, cos) = MathF.SinCos(rng.Range(0f, MathF.Tau));
            float far = top ? Sinker.Narrow + 0.03f : 1.03f, size = rng.Range(0.07f, top ? 0.13f : 0.20f);
            solid.Ball(0, new Vector3(cos * far, top ? Tall : 0f, sin * far), new Vector3(size, size * rng.Range(0.6f, 1.2f), size), 0.02f, carves: true);
        }
        return solid;
    }
}
