using System.Numerics;
using SecretGame.Core.Sound;

namespace SecretGame.Tests;

public class AirTests
{
    [Fact]
    public void Four_minutes_through_every_octave_without_a_gap_or_clipping()
    {
        var air = new Air(17);
        Span<Vector2> samples = stackalloc Vector2[Air.Block];
        float peak = 0;
        double least = 1;
        for (int k = 0; k < 240 * Air.Rate / Air.Block; k++)
        {
            if (k % 1357 == 0) air.Blow(1f);
            double previous = air.Octaves;
            air.Write(samples, 60f, 9f * MathF.Sin(k * 0.01f), k % 500 < 100 ? 1f : 0f);
            Assert.True(air.Octaves > previous);
            double power = 0;
            foreach (var s in samples)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(s.X), Math.Abs(s.Y)));
                power += s.LengthSquared();
            }
            if (k > 250) least = Math.Min(least, power / (2 * Air.Block));
        }
        Assert.InRange(air.Octaves, 18, 19);
        Assert.InRange(peak, 0.12f, 0.65f);
        Assert.True(least > 1e-6);
    }

    [Fact]
    public void The_same_air_gets_louder_with_speed_and_leans_with_the_wind()
    {
        static Vector2 Power(float speed, float side)
        {
            var air = new Air(2);
            Span<Vector2> samples = stackalloc Vector2[Air.Block];
            Vector2 sum = default;
            for (int k = 0; k < 1000; k++)
            {
                air.Write(samples, speed, side, 0);
                if (k >= 500) foreach (var sample in samples) sum += sample * sample;
            }
            return sum / (500 * Air.Block);
        }
        Vector2 rests = Power(0f, 0f), light = Power(12f, 0f), heavy = Power(60f, 0f);
        Assert.InRange(rests.X, 0.000001f, 0.00005f);
        Assert.True(light.X > rests.X * 2f && heavy.X > light.X * 4f);
        Vector2 left = Power(50f, -9f), right = Power(50f, 9f);
        Assert.True(left.X > left.Y * 2 && right.Y > right.X * 2);
    }

    [Fact]
    public void The_floor_contains_a_tone_that_really_descends()
    {
        // Measure the strongest voice, passing through 160 Hz, with the air quietly moving around it.
        var air = new Air(3);
        var samples = new Vector2[Air.Rate];
        double Peak()
        {
            for (int k = 0; k < Air.Rate; k += Air.Block) air.Write(samples.AsSpan(k, Air.Block), 0, 0, 0);
            double best = 0, frequency = 0;
            for (int hz = 120; hz < 175; hz++)
            {
                double sin = 0, cos = 0;
                for (int i = 0; i < samples.Length; i++)
                {
                    double phase = Math.Tau * i * hz / Air.Rate;
                    sin += samples[i].X * Math.Sin(phase);
                    cos += samples[i].X * Math.Cos(phase);
                }
                if (sin * sin + cos * cos > best) (best, frequency) = (sin * sin + cos * cos, hz);
            }
            return frequency;
        }
        Assert.InRange(Peak(), 157, 160);
        for (int i = 0; i < 8; i++)
            for (int k = 0; k < Air.Rate; k += Air.Block) air.Write(samples.AsSpan(k, Air.Block), 0, 0, 0);
        Assert.InRange(Peak(), 135, 140);
    }
}
