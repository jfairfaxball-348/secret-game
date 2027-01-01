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
                var bot = new Chorister(q, ways[k]);
                if (began) bot.Go(50f);
                q = Banks.Reopen(q);
                if (began) new Chorister(q, ways[k]).Go(50f);
                found[n, k] = new Found(began, at, q.Fray.Silts.Choir.Houses, q.Fray.Silts.Banks.Count, q.Who.Sings, q.Everything - all);
                said[n] += $"\n   {ways[k]}\n" + string.Join("\n", bot.Diary);
            }
        });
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
