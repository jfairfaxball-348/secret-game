namespace SecretGame.Core.Flow;

/// <summary>What comes down all the time from somewhere above this land. Position and radius in metres from the middle.
/// Units of fluid and of silt in every <see cref="Turn"/> steps, so that a drip is counted as exactly as a flood.</summary>
/// <param name="Sings">Whether something lives in it.</param>
public readonly record struct Fall(float X, float Y, float Radius, long Units, long Silt = 0, bool Sings = false)
{
    public const int Turn = 300;
    /// <summary>It has come a long way, so it is no faster than this any more, in m/s. From how far above the ground it is real, in metres.</summary>
    public const float Fast = 13f, High = 30f;

    /// <summary>What is due in one step. Whole units, and after a turn all of them have come.</summary>
    internal static long Part(long all, long step)
    {
        long k = step % Turn;
        return (k + 1) * all / Turn - k * all / Turn;
    }
}
