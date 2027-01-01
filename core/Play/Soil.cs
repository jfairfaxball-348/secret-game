using System.Numerics;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// What the ground of a land is like. That decides what becomes of it, whoever lives there. Where little comes down the ground is firm. Where a lot comes down all the time it never is, and then it matters
/// whether that stays there or runs through.
/// </summary>
/// <param name="Falls">How much comes down there, in m³/s.</param>
/// <param name="Still">How much of the land lies under fluid that stands still, 0 to 1.</param>
public readonly record struct Soil(float Falls, float Still)
{
    /// <summary>Up to how much coming down on a land its ground stays firm, from how much on it is soaked, and from how much on it is worth going after, in m³/s.</summary>
    private const float Little = 2.5f, Much = 3.5f, Rushing = 6f;
    /// <summary>What is slower than this stands still, in m/s. Where that covers so much of a land, it stays there. Otherwise it runs through.</summary>
    private const float Slow = 0.3f, Mostly = 0.13f;

    /// <summary>How firm it is, 0 to 1.</summary>
    public float Firm => 1f - Math.Clamp((Falls - Little) / (Much - Little), 0f, 1f);
    public bool Holds => Firm >= 0.5f;
    /// <summary>It is soaked, and what comes down there stays.</summary>
    public bool Stands => !Holds && Still >= Mostly;
    /// <summary>A lot comes down there, and runs through.</summary>
    public bool Runs => Falls >= Rushing && Still < Mostly;

    /// <summary>How much comes down on a land.</summary>
    private static float Coming(Land land)
    {
        float falls = 0f;
        foreach (Fall f in land.Falls) falls += f.Units / (float)land.Grid.UnitsOf(1) / (Fall.Turn * land.Grid.Settings.StepSeconds);
        return falls;
    }

    /// <summary>How firm the ground of a land is, if nobody needs to know the rest.</summary>
    public static float Firmness(Land land) => new Soil(Coming(land), 1f).Firm;

    public static Soil Of(Land land)
    {
        float falls = Coming(land);
        // How much stands on firm ground is never asked for.
        if (falls <= Little) return new(falls, 1f);
        int all = 0, still = 0;
        for (float z = -48f; z <= 48f; z += 3f)
            for (float x = -48f; x <= 48f; x += 3f)
            {
                if (!land.Has(x, z)) continue;
                all++;
                if (land.DepthAt(x, z) > 0.05f && Groundwork.Flow(land, new Vector2(x, z)).LengthSquared() < Slow * Slow) still++;
            }
        return new(falls, still / MathF.Max(all, 1f));
    }
}
