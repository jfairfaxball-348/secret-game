using System.Diagnostics;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;

namespace SecretGame.Kit;

/// <summary>Has a bot tie one land below the other, and says what came of it.</summary>
internal static class Strands
{
    public static int Run(string[] args)
    {
        string folder = args[0];
        string Text(string name, string usual) => args.FirstOrDefault(a => a.StartsWith($"--{name}=")) is { } a ? a[(name.Length + 3)..] : usual;
        ulong seed = ulong.Parse(Text("seed", "1"));
        int many = int.Parse(Text("lands", "6"));
        string name = Text("save", "");
        if (args.Contains("--ways")) return Ways(seed, many, int.Parse(Text("voyages", "3")), name.Length > 0 ? Path.Combine(folder, name) : null, args.Contains("--tell"), args.Contains("--same"));
        var clock = Stopwatch.StartNew();
        var w = new Wayfarer(seed, 0.9f);
        for (int n = 0; n < many; n++)
        {
            bool well = w.Rig(new Rigger().Tie(w.Shard.Seed).Slide(w.Shard.Seed, n % 3 * 9f - 9f));
            Console.WriteLine($"{clock.Elapsed.TotalSeconds,6:F1} s  {w.Shard.Form} {w.Shard.Seed}: tied {well}, {w.Play.Exchange.Content:F1} m3 left, slow pass {w.Turned.TotalSeconds:F1} s");
            w.Go(1);
            w.Play.Exchange.Carry(0.9f);
        }
        for (int i = 0; i < w.Strand.All.Count; i++)
        {
            Mooring m = w.Strand.All[i];
            Console.WriteLine($"  {i}: {m.Seed} slide {m.Slide:F1}, lets go of {m.Steady.Sum(s => s.Units) / 429497f / 10f:F2} m3/s at {m.Steady.Length} places, gets {w.Strand.On(i).Sum(f => f.Units) / 429497f / 10f:F2} in {w.Strand.On(i).Count} falls");
        }
        for (int i = 0; i < w.Strand.All.Count; i++)
            foreach (Fall f in w.Strand.On(i)) Console.WriteLine($"    {i}: {f.Units / 429497f / 10f:F2} m3/s comes down at {f.X:F1},{f.Y:F1}, {f.Radius:F1} m wide");
        if (name.Length > 0) w.Write(Path.Combine(folder, name + ".strand"));
        return 0;
    }

    /// <summary>Three bots that want different things go from the same land, each on a copy of its own. What counts as alive and as different was fixed before any of them had gone.</summary>
    private static int Ways(ulong seed, int many, int voyages, string? save, bool tell, bool same)
    {
        var clock = Stopwatch.StartNew();
        Manner[] ways = Enum.GetValues<Manner>();
        var found = new Tally[voyages * ways.Length];
        var said = new string[found.Length];
        Parallel.For(0, found.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 4) }, n =>
        {
            var w = new Wayfarer(seed + (ulong)(n / ways.Length), 0.9f) { Opened = true };
            w.Play.Fray.Silts.Wake();
            var bot = new Keeper(w, ways[n % ways.Length], seed, picks: !same);
            bot.Run(many);
            found[n] = bot.Look();
            said[n] = string.Join("\n", bot.Diary);
            if (save != null) w.Write($"{save}-{seed + (ulong)(n / ways.Length)}-{ways[n % ways.Length]}.strand");
        });
        int poor = 0, whole = 0;
        for (int v = 0; v < voyages; v++)
        {
            int before = poor;
            Console.WriteLine($"Voyage {seed + (ulong)v}");
            for (int k = 0; k < ways.Length; k++)
            {
                Tally t = found[v * ways.Length + k];
                if (tell) Console.WriteLine(said[v * ways.Length + k]);
                Console.WriteLine($"  {ways[k],-8} {t.Tied} tied, {t.Fed} fed, foot on {t.Feet}, {100 * t.Wet,4:F1}% wet, {t.Over,5:F2} m3/s over the last rim, {100 * t.High,3:F0}% of homes high, {t.Homes} of {t.Were} live, {t.Sing} sing{(t.Viable ? "" : "  NOT VIABLE")}");
                if (!t.Viable) poor++;
                for (int j = 0; j < k; j++)
                    if (found[v * ways.Length + j].Parts(t) is < 2 and var parts) { Console.WriteLine($"           too much like {ways[j]}: {parts} of 3 apart"); poor++; }
            }
            if (poor == before) whole++;
        }
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0} s, {poor} short of what was asked, nothing short on {whole} of {voyages} voyages");
        return poor == 0 ? 0 : 1;
    }
}
