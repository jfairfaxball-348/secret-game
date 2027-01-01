using System.Diagnostics;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Saving;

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
        if (args.Contains("--rim")) return Rim(seed, name.Length > 0 ? Path.Combine(folder, name) : null, args.Contains("--tell"));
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
            ulong voyage = seed + (ulong)(n / ways.Length);
            var w = new Wayfarer(voyage, 0.9f) { Opened = true };
            w.Play.Fray.Silts.Wake();
            var bot = new Keeper(w, ways[n % ways.Length], voyage, picks: !same);
            bot.Run(many);
            found[n] = bot.Look();
            said[n] = string.Join("\n", tell ? bot.Diary : bot.Diary.Where(d => d.Contains("not tied")));
            if (save != null) w.Write($"{save}-{voyage}-{ways[n % ways.Length]}.strand");
        });
        int poor = 0, whole = 0;
        for (int v = 0; v < voyages; v++)
        {
            int before = poor;
            Console.WriteLine($"Voyage {seed + (ulong)v}");
            for (int k = 0; k < ways.Length; k++)
            {
                Tally t = found[v * ways.Length + k];
                if (said[v * ways.Length + k] is { Length: > 0 } words) Console.WriteLine(words);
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

    /// <summary>
    /// Twice the same voyage of four lands. Then both go back to the same one of them. One cuts a new way out through its rim, the other only stands there for as long. What is compared is every land,
    /// so whatever is different further down comes from that cut and from nothing else.
    /// </summary>
    private static int Rim(ulong seed, string? save, bool tell)
    {
        (Wayfarer W, Keeper Bot) Begin()
        {
            var w = new Wayfarer(seed, 0.9f) { Opened = true };
            w.Play.Fray.Silts.Wake();
            var bot = new Keeper(w, Manner.Ponds, seed);
            bot.Run(4);
            bot.Diary.Clear();
            return (w, bot);
        }
        static Place Of(Wayfarer w, ulong land) => w.Earlier(w.Past.First(p => p.Seed == land));
        static float Flow(IEnumerable<long> units) => units.Sum() / 429497f / 10f;
        var second = Task.Run(Begin);
        var (cut, hands) = Begin();
        var (left, idler) = second.Result;
        int row = -1;
        Trench way = default;
        float most = 0f;
        for (int i = 0; i < cut.Strand.All.Count - 1; i++)
        {
            ulong which = cut.Strand.All[i].Seed;
            if (Delver.Look(() => Of(cut, which).Shard.Land) is not { } found) continue;
            float much = found.Moves / 429497f;
            if (tell) Console.WriteLine($"  row {i}: {found.Trench.Long:F0} m with {found.Trench.Much:F0} m2 in the way, from {found.Trench.From} to {found.Trench.Rim}, would let {much:F0} m3 over in 30 s that go elsewhere or nowhere now");
            if (much > most) (row, way, most) = (i, found.Trench, much);
        }
        if (row < 0) { Console.WriteLine($"Voyage {seed}: nothing here that could be cut."); return 2; }
        ulong land = cut.Strand.All[row].Seed;
        float stayed = hands.Breach(land, way);
        if (tell) Console.WriteLine(string.Join("\n", hands.Diary));
        if (stayed < 0f || idler.Breach(land, null, stayed) < 0f) { Console.WriteLine($"Voyage {seed}: it did not get back to row {row}."); return 2; }
        if (save != null) { left.Write(save + "-left.strand"); cut.Write(save + "-cut.strand"); }
        Console.WriteLine($"Voyage {seed}: {stayed:F0} s on row {row}, a cut of {way.Long:F0} m with {way.Much:F0} m2 in the way, that was to let out {most:F0} m3");
        int changed = 0;
        for (int i = 0; i < left.Strand.All.Count; i++)
        {
            ulong which = left.Strand.All[i].Seed;
            Place was = Of(left, which), now = Of(cut, which);
            Land a = was.Shard.Land, b = now.Shard.Land;
            int all = 0, wetter = 0, drier = 0, moved = 0, touched = 0;
            for (float z = -52f; z <= 52f; z += 0.5f)
                for (float x = -52f; x <= 52f; x += 0.5f)
                {
                    if (!a.Has(x, z)) continue;
                    all++;
                    float deep = b.DepthAt(x, z) - a.DepthAt(x, z), up = b.GroundAt(x, z) - a.GroundAt(x, z);
                    if (deep > 0.15f) wetter++;
                    if (deep < -0.15f) drier++;
                    if (MathF.Abs(up) > 0.15f) moved++;
                    if (MathF.Abs(deep) > 0.15f || MathF.Abs(up) > 0.15f) touched++;
                }
            Console.WriteLine($"  row {i} {was.Shard.Form,-8} {(i == row ? "cut by hand" : i < row ? "above it" : "below it"),-11} {100f * touched / all,4:F1}% of the ground is another: {wetter / 4} m2 deeper, {drier / 4} shallower, {moved / 4} dug or filled. " +
                $"Lets go of {Flow(left.Strand.All[i].Steady.Select(s => s.Units)):F1} or {Flow(cut.Strand.All[i].Steady.Select(s => s.Units)):F1} m3/s. {was.Hearths().Count(h => h.Sings)} or {now.Hearths().Count(h => h.Sings)} of {now.Hearths().Length} banks sing");
            if (i == row + 1)
                foreach (var (name, w) in new[] { ("left alone", left), ("cut", cut) })
                    Console.WriteLine($"        {name}: " + string.Join("; ", w.Strand.On(i).Select(f => $"{Flow([f.Units]):F1} m3/s at {f.X:F0},{f.Y:F0}")));
            if (i > row && touched > all / 50) changed++;
        }
        return changed > 0 ? 0 : 1;
    }
}
