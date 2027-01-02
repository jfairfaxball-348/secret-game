using System.Globalization;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>
/// Lets bots fight, and says how it went: three that fight more or less well, and some that do one thing over and over. Fails if the better one is not clearly better, or if one habit wins
/// everywhere.
///
///   spar [--fights=12] [--seed=1] [--only=skilled|Strikes|...] [--tell=ENCOUNTER] [--each] [--toys]
///   spar --made=26 [--from=1] [--only=average] [--each]
///   spar --made --from=11 --form=cracks --tell    what happens on this one, second for second
///
/// --only    only the bot of that name
/// --tell    a number of an encounter, 0 to 4: everything that happens in its first fight. With --toys the number of a place
/// --each    says of each fight that was not won how it ended
/// --toys    not on small lands, but in every place of the toy land where somebody lies. Fails if there is one where the average bot does not win more often than not
/// </summary>
internal static class Sparring
{
    private sealed record Bot(string Name, Skill Skill, Habit Habit);

    private static readonly Bot[] Bots =
    [
        new("careless", Skill.Careless, Habit.None), new("average", Skill.Average, Habit.None), new("skilled", Skill.Skilled, Habit.None),
        .. Enum.GetValues<Habit>().Where(h => h != Habit.None).Select(h => new Bot($"only {h}", Skill.Skilled, h)),
    ];

    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var o = args.Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.OrdinalIgnoreCase);
        int fights = o.TryGetValue("fights", out string? f) ? int.Parse(f) : 12;
        ulong seed = o.TryGetValue("seed", out string? s) ? ulong.Parse(s) : 1;
        Bot[] bots = o.TryGetValue("only", out string? only) ? Bots.Where(b => b.Name.EndsWith(only, StringComparison.OrdinalIgnoreCase)).ToArray() : Bots;
        if (bots.Length == 0) { Console.Error.WriteLine($"Nobody is called {only}."); return 2; }
        if (o.TryGetValue("made", out string? made))
        {
            Bot one = Bots.First(b => b.Name.Equals(o.GetValueOrDefault("only", "average"), StringComparison.OrdinalIgnoreCase));
            ulong first = o.TryGetValue("from", out string? starts) ? ulong.Parse(starts) : 1;
            Form? form = o.TryGetValue("form", out string? named) ? Enum.Parse<Form>(named, true) : null;
            return o.ContainsKey("tell") ? Tell(LandMaker.Make(first, form), one) : Made(LandMaker.In(Enum.Parse<Depth>(o.GetValueOrDefault("depth", "half"), true)), made.Length > 0 ? int.Parse(made) : 26, first, one, form, o.ContainsKey("each"));
        }
        var encounters = o.GetValueOrDefault("depth", "half").Equals("quarter", StringComparison.OrdinalIgnoreCase) ? Bout.Below : Bout.Encounters;
        if (o.TryGetValue("tell", out string? tell)) return Tell(bots[0], int.Parse(tell), seed, o.ContainsKey("toys"), encounters);
        if (o.ContainsKey("toys")) return Toys(o.ContainsKey("fights") ? fights : 4, seed, o.ContainsKey("each"));

        int n = encounters.Length;
        var all = new Outcome[bots.Length * n * fights];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
        {
            Bot bot = bots[i / (n * fights)];
            all[i] = Bout.Fight(encounters[i / fights % n].Who, bot.Skill, bot.Habit, seed + (ulong)(i % fights));
        });
        Console.WriteLine($"{all.Length} fights in {watch.Elapsed.TotalSeconds:F0} s, {fights} for each number. Won: of all. s: seconds, of those won. A minute: how many blows came, how many found the bot, and how many cubic metres that cost. Slip: how many went into what it had left behind.");
        Console.WriteLine();
        Console.WriteLine($"{"",-24}" + string.Concat(encounters.Select(e => $"{e.Name,-36}")));
        Console.WriteLine($"{"",-24}" + string.Concat(Enumerable.Repeat($"{"won",5}{"cast",5}{"s",4} |{"came",5}{"found",6}{"cost",5}{"slip",5} ", n)));
        var share = new float[bots.Length, n];
        for (int b = 0; b < bots.Length; b++)
        {
            Console.Write($"{bots[b].Name,-24}");
            for (int e = 0; e < n; e++)
            {
                Outcome[] of = all.AsSpan((b * n + e) * fights, fights).ToArray(), won = of.Where(x => x.Won).ToArray();
                share[b, e] = won.Length / (float)fights;
                float minutes = of.Sum(x => x.Seconds) / 60f;
                Console.Write($"{100f * share[b, e],4:F0}%{100f * of.Count(x => x.Cast) / fights,4:F0}%{(won.Length > 0 ? $"{won.Average(x => x.Seconds):F0}" : "-"),4} |{of.Sum(x => x.Blows) / minutes,5:F0}{of.Sum(x => x.Taken) / minutes,6:F0}{of.Sum(x => x.Lost) / minutes,5:F0}{of.Sum(x => x.Cheated) / minutes,5:F0} ");
            }
            Console.WriteLine();
        }
        Console.WriteLine();
        Console.WriteLine($"How the others went: {all.Sum(x => x.CastOff)} cast off, {all.Sum(x => x.Broke)} broke, {all.Sum(x => x.Fell)} fell off the land, and {all.Count(x => x.Dropped)} bots did ({string.Join(", ", string.Concat(all.Select(x => x.Fallen)).GroupBy(c => c).Select(g => $"{g.Key}: {g.Count()}"))}).");
        if (o.ContainsKey("each"))
            for (int i = 0; i < all.Length; i++) if (!all[i].Won) Console.WriteLine($"  {bots[i / (n * fights)].Name}, {encounters[i / fights % n].Name}, seed {seed + (ulong)(i % fights)}: {all[i]}");
        if (only != null) return 0;

        bool good = true;
        // Whoever fights better wins more often, or, where all of them win, loses less by it and is done sooner.
        var three = Enumerable.Range(0, 3).Select(b => all.Skip(b * n * fights).Take(n * fights).ToArray()).Select(of => (Won: of.Average(x => x.Won ? 1f : 0f), Lost: of.Average(x => x.Lost), Seconds: of.Average(x => x.Seconds))).ToArray();
        for (int b = 0; b < 3; b++) Console.WriteLine($"{bots[b].Name}: won {three[b].Won:P0}, lost {three[b].Lost:F1} m³ and took {three[b].Seconds:F0} s for each fight.");
        for (int b = 1; b < 3; b++)
        {
            bool less = three[b].Lost < 0.7f * three[b - 1].Lost && three[b].Seconds < 0.85f * three[b - 1].Seconds;
            if (three[b].Won < three[b - 1].Won || !less) { good = false; Console.WriteLine($"{bots[b].Name} is not clearly better than {bots[b - 1].Name}."); }
        }
        for (int b = 3; b < bots.Length; b++)
        {
            float worst = Enumerable.Range(0, n).Min(e => share[b, e]);
            if (worst <= 0.34f) continue;
            good = false;
            Console.WriteLine($"{bots[b].Name}: that wins everywhere, {worst:P0} at the least.");
        }
        if (good) Console.WriteLine("The better one is clearly better, and nothing done over and over wins everywhere.");
        return good ? 0 : 1;
    }

    /// <summary>In every place of the toy land where somebody lies.</summary>
    private static int Toys(int fights, ulong seed, bool each)
    {
        Bot[] bots = Bots[..3];
        int n = Haunts.All.Length;
        var all = new Outcome[bots.Length * n * fights];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i => all[i] = Bout.Visit(Haunts.All[i / fights % n], bots[i / (n * fights)].Skill, seed + (ulong)(i % fights)));
        Console.WriteLine($"{all.Length} fights on the toy land in {watch.Elapsed.TotalSeconds:F0} s, {fights} for each number. Won: of all. Cast, fell: the bot had nothing left, or fell off the land. s and m³: how long each took, and what was knocked out of the bot.");
        Console.WriteLine();
        Console.WriteLine($"{"",-28}" + string.Concat(bots.Select(b => $"{b.Name,-32}")));
        Console.WriteLine($"{"",-28}" + string.Concat(Enumerable.Repeat($"{"won",5}{"cast",6}{"fell",6}{"s",5}{"m³",6}    ", bots.Length)));
        bool good = true;
        for (int e = 0; e < n; e++)
        {
            Console.Write($"{Haunts.All[e].Name,-28}");
            for (int b = 0; b < bots.Length; b++)
            {
                Outcome[] of = all.AsSpan((b * n + e) * fights, fights).ToArray();
                float won = of.Average(x => x.Won ? 1f : 0f);
                Console.Write($"{100f * won,4:F0}%{100f * of.Average(x => x.Cast ? 1f : 0f),5:F0}%{100f * of.Average(x => x.Dropped ? 1f : 0f),5:F0}%{of.Average(x => x.Seconds),5:F0}{of.Average(x => x.Lost),6:F1}    ");
                if (b == 1 && won <= 0.5f) good = false;
            }
            Console.WriteLine();
        }
        if (each)
            for (int i = 0; i < all.Length; i++) if (!all[i].Won) Console.WriteLine($"  {bots[i / (n * fights)].Name}, {i / fights % n}, seed {seed + (ulong)(i % fights)}: {all[i]}");
        Console.WriteLine();
        Console.WriteLine(good ? "The average one wins more often than not in every place." : "There is a place in which the average one does not win.");
        return good ? 0 : 1;
    }

    private static int Made(Form[] forms, int many, ulong from, Bot bot, Form? form, bool each)
    {
        var all = new (ulong Seed, Form Form, Bout.Journey Journey)[many];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, many, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) }, k =>
        {
            ulong seed = from + (ulong)k;
            Shard shard = LandMaker.Make(seed, form ?? forms[k % forms.Length]);
            all[k] = (seed, shard.Form, Bout.Tour(shard, bot.Skill, seed));
        });
        Console.WriteLine($"{many} lands in {watch.Elapsed.TotalSeconds:F0} s. The {bot.Name} one comes down on each and goes to everybody who lies there.");
        Console.WriteLine($"{"form",-10}{"all beaten",11}{"beaten",9}{"seconds",9}{"first up",10}{"calm",7}{"at once",9}{"cast off",10}{"ran off",9}{"m³ lost",9}");
        foreach (var g in all.GroupBy(a => a.Form).OrderBy(g => g.Key).Append(all.GroupBy(_ => (Form)99).First()))
            Console.WriteLine($"{(g.Key == (Form)99 ? "all" : g.Key),-10}{g.Count(a => a.Journey.Beaten == a.Journey.Of),7}/{g.Count(),-3}{100f * g.Sum(a => a.Journey.Beaten) / g.Sum(a => a.Journey.Of),8:F0}%{g.Average(a => a.Journey.Seconds),9:F0}{g.Average(a => a.Journey.First),10:F0}{100f * g.Average(a => a.Journey.Calm),6:F0}%{g.Max(a => a.Journey.Together),9}{g.Average(a => a.Journey.Cast),10:F1}{g.Average(a => a.Journey.Dropped),9:F1}{g.Average(a => a.Journey.Lost),9:F0}");
        foreach (var a in all.Where(a => each || a.Journey.Beaten < a.Journey.Of)) Console.WriteLine($"  {a.Form} {a.Seed}: {a.Journey}");
        // It runs straight at somebody from the first moment. They lie no nearer than Lairs.Clear and wake at 11 m, so it needs a second for that at the very least.
        bool good = all.Sum(a => a.Journey.Beaten) >= 0.95f * all.Sum(a => a.Journey.Of) && all.Min(a => a.Journey.First) > 1f;
        Console.WriteLine(good ? "Nearly everybody is beaten, and nobody gets up at once." : "Too many are left, or somebody gets up at once.");
        return good ? 0 : 1;
    }

    private static int Tell(Shard shard, Bot bot)
    {
        Console.WriteLine(Bout.Tour(shard, bot.Skill, shard.Seed, 300f, (time, now, fray) =>
        {
            Body body = fray.Who.Body;
            Foe[] near = [.. fray.Foes.Where(f => f.There && f.Mood != Mood.Sleeps)];
            Console.WriteLine($"{time,5:F0} s  {body.At.X,5:F1},{body.At.Z,5:F1},{body.At.Y,5:F1}  {body.Stance,-7}{fray.Who.Exchange.Weight,5:F2} full  {now,-26}" + string.Join(", ", near.Select(f => $"{f.Which} {f.Kind} {f.Exchange.Weight:F2} {f.Mood} {f.At.X:F1},{f.At.Z:F1},{f.At.Y:F1}")));
        }));
        return 0;
    }

    private static int Tell(Bot bot, int which, ulong seed, bool toys, (string Name, Kind[] Who)[] encounters)
    {
        void Say(float time, Tale? tale, Fray fray)
        {
            if (tale is not { } t)
            {
                System.Numerics.Vector3 at = fray.Who.Body.At;
                Console.WriteLine($"{time,6:F1} s  at {at.X:F1}, {at.Z:F1}, {at.Y:F1} high, {fray.Who.Body.Stance}, {fray.Who.Exchange.Weight:F2} full: " + string.Join(", ", fray.Foes.Select(f => $"{f.Kind} {f.Exchange.Weight:F2} {f.Mood} {(f.At - at) with { Y = 0f } is var off:F1} {off.Length():F1} m off, {f.At.Y - at.Y:F1} up")));
                return;
            }
            string Name(int k) => k == Fray.Player ? "bot" : k < 0 ? "the sky" : $"{fray.Foes[k].Kind} {k}";
            Console.WriteLine($"{time,6:F2} s  {Name(t.Who),-10}{t.What,-9} by {Name(t.By),-10}{t.Much,6:F1} m³   bot {fray.Who.Exchange.Weight:F2} full {fray.Who.Body.Stance}, " + string.Join(", ", fray.Foes.Select(f => $"{f.Kind} {f.Exchange.Weight:F2} {f.Mood}")));
        }
        Console.WriteLine(toys ? Bout.Visit(Haunts.All[which], bot.Skill, seed, Say) : Bout.Fight(encounters[which].Who, bot.Skill, bot.Habit, seed, null, Say));
        return 0;
    }
}
