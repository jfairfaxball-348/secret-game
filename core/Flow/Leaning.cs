using System.Numerics;

namespace SecretGame.Core.Flow;

/// <summary>
/// How weight leans towards weight, for everything that is not the fluid itself (see FlowGrid.Lean.cs for that). Two things near each other are drawn together, and the lighter one comes.
/// </summary>
public static class Leaning
{
    /// <summary>How hard the heaviest draws the lightest when they touch, in m/s².</summary>
    public const float Strong = 15f;
    /// <summary>What anybody counts who has nothing in them, in m³.</summary>
    public const float Empty = 4f;
    /// <summary>How much more one's own weight counts than that of the other. The full are to stand firm, and not only firmer.</summary>
    private const float Firm = 2.5f;
    /// <summary>With less than this in it nothing draws anything.</summary>
    public const float Least = 2f;

    /// <summary>How far something with so much in it reaches, in m³ and metres.</summary>
    public static float Reaches(float much) => 6.5f + 0.1f * much;

    /// <summary>How hard something is drawn, in m/s².</summary>
    /// <param name="own">What is in it, in m³.</param>
    /// <param name="other">What is in the other.</param>
    /// <param name="away">How far that is, from side to side.</param>
    public static float Force(float own, float other, float away)
    {
        float far = Reaches(other);
        if (other <= Least || away >= far) return 0f;
        float near = 1f - MathF.Max(away, 0f) / far;
        return Strong * near * near * (other - Least) / (Firm * own + other + 2f * Empty);
    }

    /// <summary>The same with a way: full for whoever is coming, about half for whoever is leaving, and nothing for whoever is as fast as that already. So it pays to fly past.</summary>
    /// <param name="to">From the middle of the one to that of the other.</param>
    /// <param name="wide">How far both reach to their sides, together.</param>
    public static Vector3 Draws(Vector3 to, Vector3 speed, float own, float other, float wide)
    {
        float far = to.Length();
        if (far < 0.05f) return Vector3.Zero;
        float force = Force(own, other, far - wide);
        if (force <= 0f) return Vector3.Zero;
        Vector3 way = to / far;
        float closing = Vector3.Dot(speed, way);
        force *= closing < 0f ? Leaving : Math.Clamp((Quick - closing) / (0.4f * Quick), 0f, 1f);
        // Nobody is pressed into what they already touch.
        return way * (force * Math.Clamp((far - wide) / 0.6f + 0.25f, 0f, 1f));
    }

    private const float Leaving = 0.55f, Quick = 15f;

    /// <summary>
    /// By how much something that flies has to be drawn aside all the way, in m/s², so that it comes down there and not where it was thrown. Never more than it can be.
    /// </summary>
    public static Vector2 Bend(Vector2 off, float seconds)
    {
        if (seconds < 0.05f) return Vector2.Zero;
        Vector2 bend = off * (2f / (seconds * seconds));
        float hard = bend.Length();
        return hard > Most ? bend * (Most / hard) : bend;
    }

    public const float Most = 26f;
}
