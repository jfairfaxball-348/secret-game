using System.Diagnostics;
using System.Globalization;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>
/// Makes many lands at once, without the engine, looks each of them over, and draws maps of them.
///
///   lands [--seeds=24] [--from=1] [--form=Bowl|all] [--out=lands.png] [--columns=6] [--panel=320] [--history=14] [--tries=8] [--reach=0.5] [--list] [--deep=60] [--depth=quarter]
///
/// --depth   the forms of that depth, all of them in turn, unless one is asked for
/// --list    a line for every land, and not only for those that are no good
/// --tries   how many of each may be made until one is good
/// --deep    looks at each of them much longer: lets it run for so many seconds more, has bots cross it at three weights before and after, and compares every land with every other
/// --reach   marks on the maps what somebody of this weight cannot get to, and from where they cannot get back
/// </summary>
internal static class Atlas
{
    public static int Run(string[] args)
    {
        if (args.FirstOrDefault(a => !a.StartsWith("--")) is string stray) { Console.WriteLine($"Not an option: {stray}"); return 2; }
        var o = args.Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.OrdinalIgnoreCase);
        string[] known = ["seeds", "from", "form", "out", "columns", "panel", "history", "reach", "list", "tries", "deep", "depth"];
        if (o.Keys.FirstOrDefault(k => !known.Contains(k, StringComparer.OrdinalIgnoreCase)) is string odd) { Console.WriteLine($"There is no option called {odd}."); return 2; }
        string Text(string name, string fallback) => o.TryGetValue(name, out string? v) && v.Length > 0 ? v : fallback;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int many = int.Parse(Text("seeds", "24")), columns = int.Parse(Text("columns", "6")), panel = int.Parse(Text("panel", "320")), tries = int.Parse(Text("tries", LandMaker.Tries.ToString()));
        ulong from = ulong.Parse(Text("from", "1"));
        float history = float.Parse(Text("history", LandMaker.History.ToString())), weight = float.Parse(Text("reach", "-1"));
        string asked = Text("form", ""), file = Text("out", "");
        bool lists = o.ContainsKey("list"), deep = o.ContainsKey("deep");
        float longer = float.Parse(Text("deep", "60"));
        var after = new Trial[deep ? many : 0];
        Form[] forms = LandMaker.In(Enum.Parse<Depth>(Text("depth", "half"), true));
        Form? FormOf(int k) => asked == "all" || asked == "" && forms != LandMaker.Half ? forms[k % forms.Length] : asked.Length > 0 ? Enum.Parse<Form>(asked, true) : null;

        int rows = (many + columns - 1) / columns, wide = columns * panel;
        byte[] picture = file.Length > 0 ? new byte[wide * rows * panel * 3] : [];
        var lines = new string[many];
        var of = new (Form Form, int Tries, string? Wrong, double Took)[many];
        var stand = new int[many];
        var lie = new int[many];
        long start = Stopwatch.GetTimestamp();
        Parallel.For(0, many, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) }, k =>
        {
            long began = Stopwatch.GetTimestamp();
            Shard shard = LandMaker.Make(from + (ulong)k, FormOf(k), history, tries);
            double took = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            Verdict v = shard.Verdict;
            of[k] = (shard.Form, shard.Tries, v.Wrong, took);
            (stand[k], lie[k]) = (shard.Land.Sinkers.All.Count, shard.Haunts.Sum(h => h.Who.Count()));
            lines[k] = $"{from + (ulong)k,6} {shard.Form,-9} tries {shard.Tries,2}  reach {100f * v.Reached.Light,3:F0} {100f * v.Reached.Middle,3:F0} {100f * v.Reached.Heavy,3:F0}  wet {100f * v.Wet,4:F1}%  deepest {v.Deepest,4:F1}  runs {v.Runs,4:F0}  relief {v.Relief,4:F1}  {took,5:F0} ms  {string.Join(" ", shard.Works.Select(w => w.Work).Distinct())}  {string.Join(" ", shard.Haunts.Select(h => string.Concat(h.Who.Select(w => w.Kind.ToString()[0]))))}  {v.Wrong}";
            if (picture.Length > 0)
            {
                byte[] tile = Map(shard, panel, weight);
                int left = k % columns * panel, top = k / columns * panel;
                for (int y = 0; y < panel; y++) Array.Copy(tile, y * panel * 3, picture, ((top + y) * wide + left) * 3, panel * 3);
            }
            if (!deep) return;
            after[k] = Trial.Of(shard, longer);
            if (after[k].Wrong is { } wrong) lines[k] += $"  LATER: {wrong}";
        });
        double all = Stopwatch.GetElapsedTime(start).TotalSeconds;
        if (lists) foreach (string line in lines) Console.WriteLine(line);
        else foreach (int k in Enumerable.Range(0, many).Where(k => of[k].Wrong != null || deep && after[k].Wrong != null)) Console.WriteLine(lines[k]);
        Console.WriteLine("form       lands   good   at the first try   tries, mean and most   what was wrong in the end");
        foreach (var form in of.GroupBy(l => l.Form).OrderBy(g => g.Key))
            Console.WriteLine($"{form.Key,-9} {form.Count(),6} {form.Count(l => l.Wrong == null),6} {form.Count(l => l.Tries == 1 && l.Wrong == null),18} {form.Average(l => l.Tries),13:F1} {form.Max(l => l.Tries),6}     {string.Join(", ", form.Where(l => l.Wrong != null).GroupBy(l => l.Wrong).Select(g => $"{g.Key} {g.Count()}"))}");
        double[] took = of.Select(l => l.Took).Order().ToArray();
        Console.WriteLine($"{many} lands in {all:F1} s, {of.Count(l => l.Wrong == null)} good. Each took {took[many / 2]:F0} ms in the middle, {took[many * 19 / 20]:F0} ms or more for one in twenty, {took[^1]:F0} at most, with many at once.");
        Console.WriteLine($"Of what can be moved there are {stand.Min()} to {stand.Max()} on a land, {stand.Average():F0} on the average, and room for {Sinkers.Most}. Of the others there are {lie.Min()} to {lie.Max()}, {lie.Average():F0} on the average, and room for {Fray.Most}.");
        bool good = of.All(l => l.Wrong == null);
        if (deep) good &= Trial.Sum(after, Enumerable.Range(0, many).Select(k => $"{from + (ulong)k} {of[k].Form}").ToArray());
        if (file.Length > 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            Png.Write(file, wide, rows * panel, picture);
        }
        return good ? 0 : 1;
    }

    /// <summary>A map of a land with whatever stands on it.</summary>
    /// <param name="weight">If it is not below zero: marks what somebody of this weight cannot reach in red, and from where they cannot get back in blue.</param>
    public static byte[] Map(Shard shard, int panel, float weight = -1f)
    {
        var tile = new byte[panel * panel * 3];
        Lab.Draw(shard.Land.Grid, tile, panel, 0, panel);
        if (weight >= 0f)
        {
            var reach = new Reach(shard.Land.Grid, weight);
            int start = reach.Near(shard.Start);
            int[] there = reach.From(start), back = reach.From(start, backwards: true);
            for (int i = 0; i < there.Length; i++)
                if (reach.Is(i) && (there[i] < 0 || back[i] < 0)) Dot(tile, panel, reach.Middle(i).X, reach.Middle(i).Y, reach.Stands(i) ? 0.45f : 0.1f, there[i] < 0 ? back[i] < 0 ? (255, 60, 200) : (255, 60, 60) : (70, 160, 255));
        }
        Dot(tile, panel, shard.Start.X, shard.Start.Y, 1.2f, (90, 220, 90));
        foreach (Sinker s in shard.Land.Sinkers.All) if (!s.Gone) Dot(tile, panel, s.At.X, s.At.Z, s.Radius, s.Full < Sinker.Hangs ? (250, 245, 235) : s.Full < Sinker.Floats ? (240, 200, 120) : (190, 80, 50));
        foreach (var (kind, x, z) in shard.Haunts.SelectMany(h => h.Who)) Dot(tile, panel, x, z, 1.2f, kind switch { Kind.Ewer => (60, 200, 190), Kind.Toller => (20, 20, 20), _ => (225, 130, 235) });
        return tile;
    }

    /// <summary>
    /// A round mark on a map. Green is where one comes down. Things that stand there are white if they hang, yellow if they float and red if they stand fast. Whoever lies in the ground is green-blue if
    /// they drink, black if they are too heavy and violet if they are almost not there.
    /// </summary>
    internal static void Dot(byte[] tile, int panel, float x, float z, float radius, (int R, int G, int B) colour)
    {
        float scale = panel / 100f, px = (x + 50f) * scale, py = (z + 50f) * scale, wide = MathF.Max(radius * scale, 1.5f);
        for (int j = Math.Max(0, (int)(py - wide)); j <= Math.Min(panel - 1, (int)(py + wide)); j++)
            for (int i = Math.Max(0, (int)(px - wide)); i <= Math.Min(panel - 1, (int)(px + wide)); i++)
            {
                if ((i - px) * (i - px) + (j - py) * (j - py) > wide * wide) continue;
                int p = (j * panel + i) * 3;
                (tile[p], tile[p + 1], tile[p + 2]) = ((byte)colour.R, (byte)colour.G, (byte)colour.B);
            }
    }
}
