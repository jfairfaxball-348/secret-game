using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Core.Bots;

public enum HabitAtWater { Fill, Skim, Empty, Stir }

/// <summary>Same dry hollow, starting load and direction. Change only the hands.</summary>
public sealed class BankHand(HabitAtWater habit)
{
    public const float Start = -5.92f;
    private int _tick;

    public Wish Decide()
    {
        int t = _tick++;
        if (t < 60) return default;
        int length = habit switch { HabitAtWater.Skim => 198, HabitAtWater.Fill => 820, _ => 570 };
        if (t < 60 + length) return new(default, Pour: 0.5f);
        if (t < 14 * 120) return default;
        return habit switch
        {
            HabitAtWater.Empty when t < 25 * 120 => new(default, Draw: 1),
            HabitAtWater.Stir => t % 360 < 108 ? new(default, Draw: 1) : new(default, Pour: 0.5f),
            _ => default,
        };
    }

    public static Land Court(ulong seed, int size = 64)
    {
        FlowGrid g = new(size, size);
        float cell = g.Settings.CellSize;
        g.SetGround((i, j) =>
        {
            float x = (i + 0.5f - size / 2) * cell, z = (j + 0.5f - size / 2) * cell;
            float r = MathF.Sqrt(x * x + z * z);
            float folds = Noise.Fractal(x * 0.5f, z * 0.5f, (uint)seed, 3);
            return 10 + 1.65f * TestLand.Smooth(2.4f, 4.4f, r) +
                folds * (0.11f + 2f * TestLand.Smooth(6.8f, 15, r));
        });
        return new(g);
    }

    /// <summary>Two hollows in one trough, and a ridge between them. What is poured into one of them stays there until somebody opens the ridge.</summary>
    public static Land Trough(float ridge = 1.1f, int width = 96, int height = 64)
    {
        var g = new FlowGrid(width, height);
        float cell = g.Settings.CellSize;
        g.SetGround((i, j) =>
        {
            float x = (i + 0.5f - width / 2) * cell, z = (j + 0.5f - height / 2) * cell;
            float side = TestLand.Smooth(3.4f, 4.6f, MathF.Abs(z)), end = TestLand.Smooth(8.6f, 10f, MathF.Abs(x));
            float off = MathF.Sqrt((MathF.Abs(x) - 5f) * (MathF.Abs(x) - 5f) + z * z);
            return 10f + 2.2f * MathF.Max(side, end) + ridge * (1f - TestLand.Smooth(0.5f, 1.7f, MathF.Abs(x))) - 0.5f * (1f - TestLand.Smooth(1.2f, 2.4f, off));
        });
        var land = new Land(g);
        foreach (int s in (ReadOnlySpan<int>)[-1, 1]) land.Pour(5f * s, 0f, 1.5f, g.UnitsOf(4.5f));
        return land;
    }

    // Twelve ordinary pools on level ground. Every household still has to
    // find a quiet bank, carry the grain and put its own building up.
    public static Land Pools()
    {
        var g = new FlowGrid(256, 256);
        float cell = g.Settings.CellSize;
        g.SetGround((x, z) =>
        {
            float u = MathF.IEEERemainder((x - 127.5f) * cell - 5.75f, 11.5f);
            float v = MathF.IEEERemainder((z - 127.5f) * cell, 11.5f);
            return 9 + TestLand.Smooth(2.2f, 4f, MathF.Sqrt(u * u + v * v));
        });
        var land = new Land(g);
        for (int row = -1; row <= 1; row++)
            for (int col = -2; col < 2; col++)
                land.Pour((col + 0.5f) * 11.5f, row * 11.5f, 3.5f, g.UnitsOf((row + col) % 2 == 0 ? 23 : 11));
        return land;
    }
}
