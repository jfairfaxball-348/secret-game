using System.Globalization;
using SecretGame.Core.Bots;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>
/// Lets bots fight, and says how it went: three that fight more or less well, and some that do one thing over and over. Fails if the better one is not clearly better, or if one habit wins
/// everywhere.
///
///   spar [--fights=12] [--seed=1] [--only=skilled|Strikes|...] [--tell=ENCOUNTER]
///
/// --only    only the bot of that name
/// --tell    a number of an encounter, 0 to 4: everything that happens in its first fight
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
        if (o.TryGetValue("tell", out string? tell)) return Tell(bots[0], int.Parse(tell), seed);

        int n = Bout.Encounters.Length;
        var all = new Outcome[bots.Length * n * fights];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
        {
            Bot bot = bots[i / (n * fights)];
            all[i] = Bout.Fight(Bout.Encounters[i / fights % n].Who, bot.Skill, bot.Habit, seed + (ulong)(i % fights));
        });
        Console.WriteLine($"{all.Length} fights in {watch.Elapsed.TotalSeconds:F0} s, {fights} for each number. Won: of all. s: seconds, of those won. A minute: how many blows came, how many found the bot, and how many cubic metres that cost. Slip: how many went into what it had left behind.");
        Console.WriteLine();
        Console.WriteLine($"{"",-24}" + string.Concat(Bout.Encounters.Select(e => $"{e.Name,-36}")));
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
            for (int i = 0; i < all.Length; i++) if (!all[i].Won) Console.WriteLine($"  {bots[i / (n * fights)].Name}, {Bout.Encounters[i / fights % n].Name}, seed {seed + (ulong)(i % fights)}: {all[i]}");
        if (only != null) return 0;

        bool good = true;
        // Whoever fights better wins more often, or, where all of them win, loses less by it and is done sooner.
        var three = Enumerable.Range(0, 3).Select(b => all.Skip(b * n * fights).Take(n * fights).ToArray()).Select(of => (Won: of.Average(x => x.Won ? 1f : 0f), Lost: of.Average(x => x.Lost), Seconds: of.Average(x => x.Seconds))).ToArray();
        for (int b = 0; b < 3; b++) Console.WriteLine($"{bots[b].Name}: won {three[b].Won:P0}, lost {three[b].Lost:F1} m³ and took {three[b].Seconds:F0} s for each fight.");
        for (int b = 1; b < 3; b++)
        {
            bool more = three[b].Won - three[b - 1].Won > 0.10f, less = three[b].Lost < 0.7f * three[b - 1].Lost && three[b].Seconds < 0.85f * three[b - 1].Seconds;
            if (!(more && less) && !(three[b].Won >= three[b - 1].Won && less)) { good = false; Console.WriteLine($"{bots[b].Name} is not clearly better than {bots[b - 1].Name}."); }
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

    private static int Tell(Bot bot, int which, ulong seed)
    {
        Outcome end = Bout.Fight(Bout.Encounters[which].Who, bot.Skill, bot.Habit, seed, null, (time, tale, fray) =>
        {
            if (tale is not { } t)
            {
                System.Numerics.Vector3 at = fray.Who.Body.At;
                Console.WriteLine($"{time,6:F1} s  at {at.X:F1}, {at.Z:F1}, {at.Y:F1} high, {fray.Who.Body.Stance}, {fray.Who.Exchange.Weight:F2} full: " + string.Join(", ", fray.Foes.Select(f => $"{f.Kind} {f.Exchange.Weight:F2} {f.Mood} {(f.At - at) with { Y = 0f } is var off:F1} {off.Length():F1} m off, {f.At.Y - at.Y:F1} up")));
                return;
            }
            string Name(int k) => k == Fray.Player ? "bot" : k < 0 ? "the sky" : $"{fray.Foes[k].Kind} {k}";
            Console.WriteLine($"{time,6:F2} s  {Name(t.Who),-10}{t.What,-9} by {Name(t.By),-10}{t.Much,6:F1} m³   bot {fray.Who.Exchange.Weight:F2} full {fray.Who.Body.Stance}, " + string.Join(", ", fray.Foes.Select(f => $"{f.Kind} {f.Exchange.Weight:F2} {f.Mood}")));
        });
        Console.WriteLine(end);
        return 0;
    }
}
