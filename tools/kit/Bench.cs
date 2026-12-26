using System.Diagnostics;
using System.Numerics;
using SecretGame.Core.Flow;

namespace SecretGame.Kit;

/// <summary>Times the simulation on this processor.</summary>
internal static class Bench
{
    public static int Run(string[] args)
    {
        Console.WriteLine($"vectors of {Vector<float>.Count} floats, {Environment.ProcessorCount} threads");
        // The runtime compiles hot code twice, the second time in the background. Let that finish before timing anything.
        for (int i = 0; i < 4; i++)
        {
            Measure(64, wear: i % 2 == 0);
            Thread.Sleep(150);
        }
        Console.WriteLine("  grid      flow only      with wear      99th pct   per cell   spilled");
        foreach (int size in (int[])[128, 192, 256, 384, 512])
        {
            var flow = Measure(size, wear: false);
            var wear = Measure(size, wear: true);
            Console.WriteLine($"{size,4}x{size,-4} {flow.Median,9:F3} ms {wear.Median,11:F3} ms {wear.Slowest,11:F3} ms {wear.Median * 1e6 / (size * size),7:F2} ns   {wear.SpilledShare,5:P0}");
        }
        return 0;
    }

    private static (double Median, double Slowest, double SpilledShare) Measure(int size, bool wear)
    {
        var grid = TestLand.Create(size, 1);
        long poured = 0;
        var times = new List<double>();
        for (int step = 0; step < 1500; step++)
        {
            // A steady pour at the top keeps fluid moving over a good part of the land throughout.
            poured += grid.Pour(size * 0.47f, size * 0.52f, size * 0.03f, 1.2f);
            long start = Stopwatch.GetTimestamp();
            grid.Step(wear);
            if (step >= 500) times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort();
        return (times[times.Count / 2], times[(int)(times.Count * 0.99)], (double)grid.SpilledUnits / poured);
    }
}
