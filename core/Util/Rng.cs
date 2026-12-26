namespace SecretGame.Core.Util;

/// <summary>
/// Small, fast, seeded random source (SplitMix64). Integer-only state, so it gives the same
/// sequence on every machine and can be saved as one number. Never use System.Random for
/// anything that must be repeatable: its algorithm is not guaranteed between runtimes.
/// </summary>
public struct Rng
{
    private const ulong Golden = 0x9E3779B97F4A7C15UL;

    public ulong State;

    public Rng(ulong seed) => State = seed;

    /// <summary>An independent stream for a named purpose, so adding a consumer never shifts another.</summary>
    public static Rng For(ulong seed, string purpose)
    {
        ulong h = 0xCBF29CE484222325UL;
        foreach (char c in purpose) h = (h ^ c) * 0x100000001B3UL;
        return new Rng(Mix(seed ^ h));
    }

    public static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public ulong NextULong() => Mix(State += Golden);

    /// <summary>Uniform in [0, 1), always a multiple of 2^-24.</summary>
    public float NextFloat() => (NextULong() >> 40) * (1f / (1 << 24));

    public float Range(float min, float max) => min + (max - min) * NextFloat();

    /// <summary>Uniform in [0, count).</summary>
    public int Next(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        return (int)(((NextULong() >> 32) * (ulong)count) >> 32);
    }

    public bool Chance(float probability) => NextFloat() < probability;
}
