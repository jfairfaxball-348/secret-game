using System.Diagnostics;
using System.Globalization;
using SecretGame.Core.Flow;

namespace SecretGame.Kit;

/// <summary>
/// Runs one land many ways at once, without the engine, and saves a sheet of maps seen from straight above:
/// a row for each way, a column for each moment. For tuning. Numbers about each run are printed in the same order.
/// With --load every way goes on from the same stored land, and times count from there.
/// With --save every moment is also kept as a file that a capture can open with --load, so that pictures of a long history take seconds.
/// </summary>
internal static class Lab
{
    public static int Run(string[] args)
    {
        if (args.FirstOrDefault(a => !a.StartsWith("--")) is string stray) { Console.WriteLine($"Not an option: {stray}"); return 2; }
        var o = args.Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.OrdinalIgnoreCase);
        string[] known = ["out", "ways", "times", "seed", "cells", "panel", "set", "load", "land", "do", "dry", "save"];
        if (o.Keys.FirstOrDefault(k => !known.Contains(k, StringComparer.OrdinalIgnoreCase)) is string odd) { Console.WriteLine($"There is no option called {odd}."); return 2; }
        string Text(string name, string fallback) => o.TryGetValue(name, out string? v) && v.Length > 0 ? v : fallback;
        string file = Text("out", "lab.png");
        string[] ways = Text("ways", "").Split('|');
        float[] times = Text("times", "20,60,180,420").Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        ulong[] seeds = Text("seed", "1").Split(',').Select(ulong.Parse).ToArray();
        int[] sizes = Text("cells", "256").Split(',').Select(int.Parse).ToArray();
        int panel = int.Parse(Text("panel", "384"));

        var runs = (from size in sizes from seed in seeds from way in ways select (size, seed, way)).ToArray();
        var rows = new byte[runs.Length][];
        var lines = new string[runs.Length];
        int wide = panel * times.Length;
        // Half the threads at most: the machine stays usable, and more would only share the same cores.
        Parallel.For(0, runs.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, r =>
        {
            var (size, seed, way) = runs[r];
            FlowSettings settings = new FlowSettings().Changed(Text("set", "")).Changed(way);
            string stored = Text("load", "");
            Land land = stored.Length > 0 ? LandFile.Read(File.ReadAllBytes(stored), settings) : TestLand.Named(Text("land", "hollow"), size, seed, settings);
            LandScript script = LandScript.Parse(Text("do", ""));
            if (o.ContainsKey("dry")) land.Springs.Clear();
            long already = land.Grid.Steps;
            var row = rows[r] = new byte[wide * panel * 3];
            float[] before = (float[])land.Grid.Ground.Clone();
            long start = Stopwatch.GetTimestamp();
            for (int t = 0; t < times.Length; t++)
            {
                while ((land.Grid.Steps - already) * settings.StepSeconds < times[t])
                {
                    script.Act(land);
                    land.Step();
                }
                Draw(land.Grid, row, wide, t * panel, panel);
                if (o.ContainsKey("save")) File.WriteAllBytes($"{Path.ChangeExtension(file, null)}-{r + 1}-{times[t]:0}.land", LandFile.Write(land));
            }
            lines[r] = $"{r + 1,2}. {size} seed {seed} {way,-40} {Describe(land, before)} {Stopwatch.GetElapsedTime(start).TotalMilliseconds / (land.Grid.Steps - already):F2} ms/step";
        });
        var all = new byte[wide * panel * runs.Length * 3];
        for (int r = 0; r < runs.Length; r++) rows[r].CopyTo(all, r * wide * panel * 3);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        Png.Write(file, wide, panel * runs.Length, all);
        foreach (string line in lines) Console.WriteLine(line);
        return 0;
    }

    /// <summary>What a run did to the land, in numbers.</summary>
    private static string Describe(Land land, float[] before)
    {
        FlowGrid g = land.Grid;
        int wet = 0, moving = 0;
        float cut = 0, built = 0, deepest = 0;
        double removed = 0;
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                int i = g.At(x, y);
                float change = g.Ground[i] - before[i];
                cut = MathF.Max(cut, -change);
                built = MathF.Max(built, change);
                deepest = MathF.Max(deepest, g.Depth[i]);
                removed += Math.Max(0, -change);
                if (g.Depth[i] > 0.012f) wet++;
                if (g.Depth[i] > 0.05f && Speed(g, i) > 1f) moving++;
            }
        double area = g.Settings.CellSize * g.Settings.CellSize, all = g.Width * g.Height;
        return string.Create(CultureInfo.InvariantCulture, $"wet {100 * wet / all,4:F1}% running {100 * moving / all,4:F1}% deepest {deepest,4:F1} m, cut {cut,4:F1} built {built,4:F1} m, moved {removed * area,6:F0} m3, spilled {g.CubicMetresOf(g.SpilledUnits),6:F0} m3");
    }

    private static float Speed(FlowGrid g, int i)
    {
        float fx = (g.FlowX[i] + g.FlowX[i + 1]) * 0.5f, fy = (g.FlowY[i] + g.FlowY[i + g.Stride]) * 0.5f;
        return MathF.Sqrt(fx * fx + fy * fy) / MathF.Max(g.Depth[i], 0.05f);
    }

    /// <summary>Shades the ground by slope and rock, and lays the fluid over it: darker is deeper, whiter is faster.</summary>
    internal static void Draw(FlowGrid g, byte[] into, int wide, int left, int panel)
    {
        float cell = g.Settings.CellSize;
        for (int py = 0; py < panel; py++)
            for (int px = 0; px < panel; px++)
            {
                int x = Math.Min(px * g.Width / panel, g.Width - 1), y = Math.Min(py * g.Height / panel, g.Height - 1), p = (py * wide + left + px) * 3;
                if (!g.Is(x, y)) { (into[p], into[p + 1], into[p + 2]) = (22, 32, 36); continue; }
                int i = g.At(x, y), l = g.Is(x - 1, y) ? i - 1 : i, r = g.Is(x + 1, y) ? i + 1 : i, u = g.Is(x, y - 1) ? i - g.Stride : i, d = g.Is(x, y + 1) ? i + g.Stride : i;
                bool wet = g.Depth[i] > 0.012f;
                float High(int c) => wet ? g.Ground[c] + g.Depth[c] : g.Ground[c];
                float nx = (High(l) - High(r)) / (2 * cell), ny = (High(u) - High(d)) / (2 * cell), n = 1f / MathF.Sqrt(nx * nx + ny * ny + 1f);
                float light = Math.Clamp((nx * -0.55f + ny * -0.55f + 0.63f) * n, 0f, 1f) * 0.95f + 0.12f;
                float hard = Math.Clamp((g.Hardness[i] - 1f) / 8f, 0f, 1f), loose = Math.Clamp(g.Loose[i] / 0.3f, 0f, 1f);
                float red = 0.72f - 0.42f * hard, green = 0.62f - 0.27f * hard, blue = 0.46f - 0.06f * hard;
                red += (0.93f - red) * loose * 0.8f;
                green += (0.84f - green) * loose * 0.8f;
                blue += (0.66f - blue) * loose * 0.8f;
                if (wet)
                {
                    float deep = Math.Clamp(g.Depth[i] / 2.5f, 0f, 1f), fast = Math.Clamp(Speed(g, i) / 6f, 0f, 1f), murk = Math.Clamp(g.Silt[i] / MathF.Max(g.Depth[i], 0.02f) * 3f, 0f, 1f);
                    red = 0.30f - 0.24f * deep + 0.6f * fast + 0.25f * murk;
                    green = 0.52f - 0.36f * deep + 0.42f * fast + 0.05f * murk;
                    blue = 0.72f - 0.30f * deep + 0.25f * fast - 0.15f * murk;
                    light = 0.55f + 0.45f * light;
                }
                into[p] = Byte(red * light);
                into[p + 1] = Byte(green * light);
                into[p + 2] = Byte(blue * light);
            }

        static byte Byte(float v) => (byte)(Math.Clamp(MathF.Sqrt(Math.Clamp(v, 0f, 1f)) * 0.35f + v * 0.65f, 0f, 1f) * 255f);
    }
}
