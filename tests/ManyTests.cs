using System.Numerics;
using SecretGame.Core.Play;
using SecretGame.Core.Sound;

namespace SecretGame.Tests;

public class ManyTests(ITestOutputHelper output)
{
    private const int Beat = Air.Rate * 156 / 120 / Air.Block;

    /// <summary>So many blocks, with somebody who says before each what there is to be heard.</summary>
    private static Vector2[] Hear(Air air, int blocks, Action<int, Many>? says)
    {
        var all = new Vector2[blocks * Air.Block];
        for (int k = 0; k < blocks; k++)
        {
            says?.Invoke(k, air.Many);
            air.Write(all.AsSpan(k * Air.Block, Air.Block), 0f, 0f, 0f);
        }
        return all;
    }

    private static Action<int, Many> Hums(float near, Gesture does = Gesture.None, float phase = 0f, int answers = 0, bool one = false, int shakes = 0) =>
        (k, many) => many.Listen(near, 0f, k % Beat / (float)Beat, does, phase, answers, 0, shakes, one);

    private static float Loud(ReadOnlySpan<Vector2> of)
    {
        float sum = 0f;
        foreach (Vector2 v in of) sum += v.LengthSquared();
        return MathF.Sqrt(sum / (2 * of.Length));
    }

    /// <summary>The pitch at which it repeats itself best, in Hz.</summary>
    private static float Pitch(ReadOnlySpan<Vector2> of)
    {
        float best = 0f, at = 0f;
        for (int lag = Air.Rate / 220; lag <= Air.Rate / 38; lag++)
        {
            float with = 0f, self = 0f, other = 0f;
            for (int i = 0; i + lag < of.Length; i++)
            {
                with += of[i].X * of[i + lag].X;
                self += of[i].X * of[i].X;
                other += of[i + lag].X * of[i + lag].X;
            }
            // The first that is nearly as good as any counts. All its multiples are as good.
            if (with / MathF.Sqrt(self * other) is var good && good > best + 0.03f) (best, at) = (good, lag);
        }
        return Air.Rate / at;
    }

    [Fact]
    public void Where_nobody_sings_every_sample_is_as_it_was()
    {
        Assert.Equal(Hear(new Air(5), 400, null), Hear(new Air(5), 400, Hums(0f)));
    }

    [Fact]
    public void They_swell_on_the_beat_and_stay_within_bounds()
    {
        foreach (float near in (float[])[1f, 0.1f])
        {
            var all = Hear(new Air(5), 14 * Beat, Hums(near, one: near == 1f));
            float first = 0f, last = 0f, peak = 0f, jump = 0f;
            for (int b = 4; b < 14; b++)
            {
                first += Loud(all.AsSpan((int)((b + 0.1f) * Beat) * Air.Block, Beat / 4 * Air.Block));
                last += Loud(all.AsSpan((int)((b + 0.7f) * Beat) * Air.Block, Beat / 4 * Air.Block));
            }
            for (int i = 1; i < all.Length; i++) (peak, jump) = (MathF.Max(peak, all[i].Length()), MathF.Max(jump, (all[i] - all[i - 1]).Length()));
            output.WriteLine($"near {near}: {first / 10:F4} and {last / 10:F4}, peak {peak:F3}, largest step {jump:F3}");
            Assert.True(first > (near == 1f ? 1.15f : 1.3f) * last);
            Assert.InRange(peak, 0.005f, 0.4f);
            Assert.InRange(jump, 0f, 0.1f);
        }
        float still = Loud(Hear(new Air(5), 4 * Beat, null).AsSpan(2 * Beat * Air.Block)), far = Loud(Hear(new Air(5), 4 * Beat, Hums(0.1f)).AsSpan(2 * Beat * Air.Block)),
            close = Loud(Hear(new Air(5), 4 * Beat, Hums(1f)).AsSpan(2 * Beat * Air.Block));
        output.WriteLine($"nobody {still:F4}, far {far:F4}, close {close:F4}");
        Assert.True(close > 3f * far && far > 1.2f * still);
    }

    [Fact]
    public void What_they_do_can_be_told_with_closed_eyes()
    {
        float At(Gesture does, float phase) => Pitch(Hear(new Air(5), 4 * Beat, Hums(1f, does, phase)).AsSpan(3 * Beat * Air.Block, Air.Rate / 4));
        float rests = At(Gesture.None, 0f), leaps = At(Gesture.Leap, 0.5f), stamps = At(Gesture.Stamp, 0.6f), pours = At(Gesture.Pour, 0.5f), draws = At(Gesture.Draw, 0.5f);
        output.WriteLine($"rests {rests:F1}, leaps {leaps:F1}, stamps {stamps:F1}, pours {pours:F1}, draws {draws:F1}");
        Assert.InRange(rests, 84f, 120f);
        Assert.InRange(leaps / rests, 1.42f, 1.56f);
        Assert.InRange(draws / rests, 1.2f, 1.32f);
        Assert.InRange(pours / rests, 0.71f, 0.79f);
        Assert.InRange(stamps / rests, 0.44f, 0.56f);
    }

    [Fact]
    public void A_wrong_answer_silences_them_for_a_moment()
    {
        var air = new Air(5);
        Hear(air, 3 * Beat, Hums(1f, one: true));
        float before = Loud(Hear(air, Beat / 2, Hums(1f, one: true)));
        Hear(air, Beat / 3, Hums(1f, one: true, shakes: 1));
        float after = Loud(Hear(air, Beat / 8, Hums(1f, one: true, shakes: 1)));
        Hear(air, 2 * Beat, Hums(1f, one: true, shakes: 1));
        float again = Loud(Hear(air, Beat / 2, Hums(1f, one: true, shakes: 1)));
        output.WriteLine($"{before:F4}, {after:F4}, {again:F4}");
        Assert.True(after < 0.4f * before && again > 0.7f * before);
    }
}
