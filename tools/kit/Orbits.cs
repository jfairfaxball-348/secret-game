using System.Globalization;
using SecretGame.Core.Bots;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>
/// The great one of Quarter and whoever comes to it: bots that fight more or less well, and some that do one thing over and over. As in play they come back when they were cast off, so what
/// counts is how often that happens, and how long it takes them.
///
///   orbits [--fights=4] [--seed=1] [--only=skilled|Strikes|...] [--tell]
/// </summary>
internal static class Orbits
{
    /// <summary>After so many seconds nobody has won.</summary>
    private const float Longest = 100f;

    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var o = args.Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.OrdinalIgnoreCase);
        int fights = int.Parse(o.GetValueOrDefault("fights", "6"));
        ulong seed = ulong.Parse(o.GetValueOrDefault("seed", "1"));
        (string Name, Skill Skill, Habit Habit)[] bots =
        [
            .. new[] { Skill.Careless, Skill.Average, Skill.Skilled }.Select(s => (s.Name, s, Habit.None)),
            .. Enum.GetValues<Habit>().Where(h => h != Habit.None).Select(h => ($"only {h}", Skill.Skilled, h)),
        ];
        if (o.TryGetValue("only", out string? only)) bots = [.. bots.Where(b => b.Name.EndsWith(only, StringComparison.OrdinalIgnoreCase))];
        if (o.ContainsKey("tell")) { Tell(seed, bots[0].Skill, bots[0].Habit); return 0; }
        var all = new Bout.Journey[bots.Length, fights];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, bots.Length * fights, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) }, i =>
        {
            var (_, skill, habit) = bots[i / fights];
            ulong one = seed + (ulong)(i % fights);
            all[i / fights, i % fights] = Bout.Tour(Moons.Make(one), skill, one, habit == Habit.None ? Longest : 0.75f * Longest, habit: habit);
        });
        Console.WriteLine($"{all.Length} fights in {watch.Elapsed.TotalSeconds:F0} s.");
        Console.WriteLine($"{"",-24}{"won",6}{"at once",9}{"seconds",9}{"cast off",10}{"m³ lost",9}");
        float[] clean = new float[bots.Length], lost = new float[bots.Length];
        for (int b = 0; b < bots.Length; b++)
        {
            Bout.Journey[] of = [.. Enumerable.Range(0, fights).Select(k => all[b, k])];
            clean[b] = of.Count(j => j.Beaten == j.Of && j.Cast == 0) / (float)fights;
            lost[b] = of.Average(j => j.Lost);
            Console.WriteLine($"{bots[b].Name,-24}{100f * of.Count(j => j.Beaten == j.Of) / fights,5:F0}%{100f * clean[b],8:F0}%{of.Average(j => j.Seconds),9:F0}{of.Average(j => j.Cast),10:F1}{of.Average(j => j.Lost),9:F0}");
        }
        if (only != null) return 0;
        // Whoever knows how wins at the first try nearly always. Doing one thing over and over wins sometimes, and whoever takes no care hardly ever. To draw from it is half of what it takes, so
        // whoever does only that may get there too, if it costs them many times as much.
        bool good = clean[2] >= 0.8f && clean[2] >= clean[1] && clean[1] > clean[0] && Enumerable.Range(3, bots.Length - 3).All(b => clean[b] <= 0.5f || clean[b] < clean[2] && lost[b] > 6f * lost[2]);
        Console.WriteLine(good ? "Whoever knows how wins, and nothing done over and over does." : "It is won too easily, or not by whoever should.");
        return good ? 0 : 1;
    }

    private static void Tell(ulong seed, Skill skill, Habit habit)
    {
        float had = -1f;
        Console.WriteLine(Bout.Tour(Moons.Make(seed), skill, seed, Longest, (time, now, fray) =>
        {
            if (fray.Great is not Orrery o || time == had) return;
            had = time;
            System.Numerics.Vector3 at = fray.Who.Body.At;
            Console.WriteLine($"{time,5:F0} s  {o.Mood,-8}{o.Round,-7}{o.Exchange.Content,5:F0} vs {fray.Who.Exchange.Content,4:F0}  its {o.Count(Bound.Its)} yours {o.Count(Bound.Yours)} loose {o.Count(Bound.Nobody)}  {(o.At - at).Length(),5:F1} m off  {fray.Who.Body.Stance,-7}{now}");
        }, habit));
    }
}
