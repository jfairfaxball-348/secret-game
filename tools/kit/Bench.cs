using System.Diagnostics;
using System.Numerics;
using SecretGame.Core.Flow;

namespace SecretGame.Kit;

/// <summary>Times the simulation on this processor.</summary>
internal static class Bench
{
    public static int Run(string[] args)
    {
        string? asked = args.FirstOrDefault(a => a.StartsWith("--cells="))?[8..];
        int[] sizes = asked?.Split(',').Select(int.Parse).ToArray() ?? [128, 192, 256, 384, 512];
        Console.WriteLine($"vectors of {Vector<float>.Count} floats, {Environment.ProcessorCount} threads");
        string? busy = MachineState.Busy();
        // The runtime compiles hot code twice, the second time in the background. Let that finish before timing anything.
        for (int i = 0; i < 4; i++)
        {
            Measure(64, wear: i % 2 == 0);
            MeasureDeep(64);
            Measure(64, wear: true, "hill", leans: true);
            Thread.Sleep(150);
        }
        Console.WriteLine("  grid      flow only      with wear      99th pct   ending sooner        leaning   30 m deep everywhere");
        foreach (int size in sizes)
        {
            var flow = Measure(size, wear: false);
            var wear = Measure(size, wear: true);
            var ends = Measure(size, wear: true, "ragged");
            var leans = Measure(size, wear: true, "hollow", leans: true);
            var deep = MeasureDeep(size);
            Console.WriteLine($"{size,4}x{size,-4} {flow.Median,9:F3} ms {wear.Median,11:F3} ms {wear.Slowest,11:F3} ms {ends.Median,12:F3} ms {leans.Median,11:F3} ms {deep.Median,11:F3} ms in {deep.Parts} part(s)");
        }
        if (busy != null) Console.WriteLine(busy);
        return 0;
    }

    private static (double Median, double Slowest) Measure(int size, bool wear, string land = "hill", bool leans = false)
    {
        Land whole = TestLand.Named(land, size, 1);
        // As in the second depth, with a dozen who hold something.
        if (leans) whole.Leans = 1f;
        var grid = whole.Grid;
        var times = new List<double>();
        for (int step = 0; step < 1100; step++)
        {
            // A steady pour at the top keeps fluid moving over a good part of the land throughout.
            grid.Pour(size * 0.47f, size * 0.52f, size * 0.03f, grid.UnitsOf(1.2));
            long start = Stopwatch.GetTimestamp();
            for (int k = 0; leans && k < 12; k++) whole.Weigh(new Vector3(4f * k - 22f, 0f, 3f * k - 20f), 30f);
            grid.Step(wear);
            whole.Laden.Clear();
            if (step >= 500) times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort();
        return (times[times.Count / 2], times[(int)(times.Count * 0.99)]);
    }

    /// <summary>The worst case: every cell under 30 m of fluid, so that each step is split into several.</summary>
    private static (double Median, int Parts) MeasureDeep(int size)
    {
        var grid = new FlowGrid(size, size, new FlowSettings { CellSize = 100f / size, Rim = Rim.Wall });
        for (int y = 0; y < size; y++) grid.Depth.AsSpan(grid.At(0, y), size).Fill(30f);
        grid.Pour(size * 0.5f, size * 0.5f, size * 0.1f, grid.UnitsOf(500));
        var times = new List<double>();
        for (int step = 0; step < 200; step++)
        {
            long start = Stopwatch.GetTimestamp();
            grid.Step();
            if (step >= 50) times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort();
        return (times[times.Count / 2], grid.Parts);
    }
}
