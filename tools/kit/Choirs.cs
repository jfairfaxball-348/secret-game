using System.Diagnostics;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Kit;

/// <summary>On real lands a bot floods a bank. From the same moment three others go on, each from a book of its own: one lets be what came of it, one holds it back, and one joins.</summary>
internal static class Choirs
{
    private readonly record struct Found(bool Began, int At, int After, int Banks, bool One, long Missing);

    public static int Run(string[] args)
    {
        ulong seed = args.FirstOrDefault(a => a.StartsWith("--seed=")) is { } s ? ulong.Parse(s[7..]) : 1;
        bool tell = args.Contains("--tell");
        var clock = Stopwatch.StartNew();
        const int lands = 12;
        Answer[] ways = Enum.GetValues<Answer>();
        var found = new Found[lands, ways.Length];
        var names = new string[lands];
        var said = new string[lands];
        Parallel.For(0, lands, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 4) }, n =>
        {
            var voyage = new Voyage(seed + (ulong)(n / 4));
            var (number, form) = voyage[n % 4];
            Shard shard = LandMaker.Make(number, form);
            for (int i = 0; i < 160; i++) shard.Land.Step();
            names[n] = $"{form} {number}";
            var p = new Playing(shard.Land, shard.Start.X, shard.Start.Y, weight: 0.9f, facing: shard.Facing, seed: number);
            p.Fray.Silts.Wake();
            p.For(14f);
            var first = new Chorister(p, Answer.LetsBe);
            bool began = first.Begin();
            said[n] = string.Join("\n", first.Diary);
            for (int k = 0; k < ways.Length; k++)
            {
                Playing q = Banks.Reopen(p);
                long all = q.Everything;
                int at = q.Fray.Silts.Choir.Houses;
                said[n] += $"\n   {ways[k]}";
                for (int half = 0; half < 2 && began; half++)
                {
                    if (half > 0) q = Banks.Reopen(q);
                    var bot = new Chorister(q, ways[k]);
                    for (int i = 0, told = 0; i < 10; i++)
                    {
                        // In the same pieces whether anybody reads it or not.
                        bot.Go(5f);
                        if (!tell) continue;
                        for (; told < bot.Diary.Count; told++) said[n] += "\n" + bot.Diary[told];
                        said[n] += "\n" + Say(q);
                    }
                }
                found[n, k] = new Found(began, at, q.Fray.Silts.Choir.Houses, q.Fray.Silts.Banks.Count, q.Who.Sings, q.Everything - all);
            }
        });
        // Every bank with its level and how deep its home lies: whether it is one of them (+), has no voice right now (o) or is itself (.), and how loud the others are at its pool.
        static string Say(Playing p) => $"{p.Seconds,8:F0} s  " + string.Join("  ", p.Fray.Silts.Banks.Select((b, i) =>
            $"{i}{(b.Hushed ? 'o' : b.Sings ? '+' : '.')}{p.Seen.GroundAt(b.Pool.X, b.Pool.Y) + p.Seen.DepthAt(b.Pool.X, b.Pool.Y):F1}/{p.Seen.DepthAt(b.Home.X, b.Home.Y):F1}/{p.Fray.Silts.Choir.At(b.Pool):F0}"));
        int begun = 0, grew = 0, held = 0, joined = 0, lost = 0;
        for (int n = 0; n < lands; n++)
        {
            if (tell) Console.WriteLine(said[n]);
            var (a, b, c) = (found[n, 0], found[n, 1], found[n, 2]);
            Console.WriteLine($"{names[n],-32} " + (!a.Began ? "no bank went under" : $"{a.At} of {a.Banks} sang; let be {a.After}, held {b.After}, answered {c.After}{(c.One ? " and one of them" : "")}"));
            for (int k = 0; k < ways.Length; k++) if (found[n, k].Missing != 0) lost++;
            if (!a.Began) continue;
            begun++;
            if (a.After > a.At) grew++;
            if (b.After < a.After || b.After == 0) held++;
            if (c.One) joined++;
        }
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0} s. Began on {begun} of {lands}, spread on {grew}, held on {held}, joined on {joined}. Something lost on {lost}.");
        return begun >= 6 && 2 * grew >= begun && 3 * held >= 2 * begun && 3 * joined >= 2 * begun && lost == 0 ? 0 : 1;
    }
}
