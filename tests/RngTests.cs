using SecretGame.Core.Util;

namespace SecretGame.Tests;

public class RngTests
{
    /// <summary>Written down once. If this fails, every saved seed in the world has changed meaning.</summary>
    [Fact]
    public void Sequence_is_fixed_for_ever()
    {
        var rng = new Rng(20261226);
        ulong[] got = [rng.NextULong(), rng.NextULong(), rng.NextULong()];
        Assert.Equal(Golden, got);
    }

    private static readonly ulong[] Golden = SplitMixReference(20261226, 3);

    /// <summary>The published SplitMix64 algorithm, written separately from the code under test.</summary>
    private static ulong[] SplitMixReference(ulong state, int count)
    {
        var result = new ulong[count];
        for (int i = 0; i < count; i++)
        {
            state = unchecked(state + 11400714819323198485UL);
            ulong z = state;
            z ^= z >> 30; z = unchecked(z * 13787848793156543929UL);
            z ^= z >> 27; z = unchecked(z * 10723151780598845931UL);
            z ^= z >> 31;
            result[i] = z;
        }
        return result;
    }

    [Fact]
    public void Floats_and_ranges_stay_in_bounds_and_spread_evenly()
    {
        var rng = new Rng(7);
        var buckets = new int[10];
        for (int i = 0; i < 100_000; i++)
        {
            float f = rng.NextFloat();
            Assert.InRange(f, 0f, 0.99999997f);
            buckets[rng.Next(10)]++;
        }
        Assert.All(buckets, b => Assert.InRange(b, 9_500, 10_500));
    }

    [Fact]
    public void Named_streams_do_not_overlap()
    {
        var a = Rng.For(1, "land");
        var b = Rng.For(1, "things");
        var again = Rng.For(1, "land");
        Assert.NotEqual(a.NextULong(), b.NextULong());
        a = Rng.For(1, "land");
        Assert.Equal(a.NextULong(), again.NextULong());
    }

    [Fact]
    public void Noise_is_bounded_smooth_and_repeatable()
    {
        float low = 1f, high = -1f;
        for (int i = 0; i < 40_000; i++)
        {
            float x = i * 0.0371f, y = i * 0.0113f;
            float n = Noise.Gradient(x, y, 99);
            low = MathF.Min(low, n);
            high = MathF.Max(high, n);
            Assert.True(MathF.Abs(Noise.Gradient(x + 0.001f, y, 99) - n) < 0.01f);
            Assert.Equal(n, Noise.Gradient(x, y, 99));
        }
        Assert.InRange(low, -1.05f, -0.5f);
        Assert.InRange(high, 0.5f, 1.05f);
    }
}
