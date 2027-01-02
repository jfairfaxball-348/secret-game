using System.Globalization;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>
/// A bot that changes the toy land on purpose, as whoever plays could, each change measured against a land that nobody touched for just as long. Then all of it is saved and
/// loaded, and has to be the same to the last bit, and to go on the same.
///
///   tinker [--each] [--seed=1]
///   tinker --made=40 [--from=1] [--only=Tank] [--each]
///
/// --each    every change on a land of its own, to see what goes wrong
/// --depth=quarter takes the forms of that depth with --made
/// --made    not on the toy land, but on so many that are made from numbers: every small machine that stands there, each on a land as it was. Whoever fails gets two more goes, from anywhere on the
///           land, for a bot slips and misses now and then, and that is no fault of the place. Fails if one kind of them still cannot be used in more than a tenth of all places. --each tells what the
///           bot did wherever it failed in the end
/// </summary>
internal static class Tinkering
{
    private sealed record Row(string Name, string Of, double Without, double With, double Loaded, double Seconds, double Least)
    {
        public bool Changed => Math.Abs(With - Without) > Least;
    }

    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var o = args.Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.OrdinalIgnoreCase);
        ulong seed = o.TryGetValue("seed", out string? s) ? ulong.Parse(s) : 1;
        bool each = o.ContainsKey("each");
        if (o.TryGetValue("made", out string? made)) return Made(LandMaker.In(Enum.Parse<Depth>(o.GetValueOrDefault("depth", "half"), true)), made.Length > 0 ? int.Parse(made) : 40, o.TryGetValue("from", out string? from) ? ulong.Parse(from) : 1, o.GetValueOrDefault("only"), each);
        Tinker.Change[][] rounds = each ? Tinker.Changes.Select(c => new[] { c }).ToArray() : [Tinker.Changes];
        var (rows, same, story) = (new List<Row>[rounds.Length], new bool[rounds.Length], new string[rounds.Length]);
        Parallel.For(0, rounds.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, r => (rows[r], same[r], story[r]) = Round(rounds[r], seed));
        Console.WriteLine($"{"what it did",-36}{"measured in",-36}{"without it",12}{"with it",12}{"loaded",12}   done after");
        foreach (Row row in rows.SelectMany(x => x)) Console.WriteLine($"{row.Name,-36}{row.Of,-36}{row.Without,12:F1}{row.With,12:F1}{row.Loaded,12:F1}{row.Seconds,11:F0} s{(row.Changed ? "" : "   NOT CHANGED")}");
        Console.WriteLine();
        Console.WriteLine(same.All(x => x) ? "Saved and loaded, every land has the same mark, and still the same after another three seconds." : "NOT the same after loading.");
        foreach (string line in story) Console.WriteLine(line);
        return same.All(x => x) && rows.SelectMany(x => x).All(r => r.Changed) ? 0 : 1;
    }

    private static int Made(Form[] forms, int many, ulong from, string? only, bool each)
    {
        const int most = 3;
        var found = new List<(ulong Seed, Form Form, int Goes, Handiwork.Result Result)>[many];
        Parallel.For(0, many, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) }, k =>
        {
            found[k] = [];
            ulong seed = from + (ulong)k;
            Shard shard = LandMaker.Make(seed, forms[k % forms.Length]);
            byte[] as_ = LandFile.Write(shard.Land);
            int before = -1;
            for (int which = 0; which < shard.Works.Count; which++)
            {
                Placed work = shard.Works[which];
                // Some reach over several places and still are one.
                if (work.First == before || only != null && !work.Work.ToString().Equals(only, StringComparison.OrdinalIgnoreCase)) continue;
                before = work.First;
                Handiwork.Result result = default;
                int goes = 0;
                while (goes < most && !result.Done) result = Handiwork.Try(shard.With(LandFile.Read(as_, shard.Land.Grid.Settings)), which, seed + (ulong)goes, elsewhere: goes++ > 0);
                found[k].Add((seed, shard.Form, goes, result));
            }
        });
        var all = found.SelectMany(f => f).ToArray();
        Console.WriteLine($"{"machine",-10}{"what it did",-24}{"first go",11}{"in the end",12}{"of",5}   {"seconds",7}");
        bool good = true;
        foreach (var kind in all.GroupBy(f => f.Result.Work).OrderBy(g => g.Key))
        {
            int done = kind.Count(f => f.Result.Done);
            good &= done >= 0.9f * kind.Count();
            Console.WriteLine($"{kind.Key,-10}{kind.First().Result.Did,-24}{kind.Count(f => f.Goes == 1 && f.Result.Done),11}{done,12}{kind.Count(),5}   {kind.Average(f => f.Result.Seconds),7:F0}   {string.Join(", ", kind.Where(f => !f.Result.Done).Select(f => $"{f.Form} {f.Seed} ({f.Result.Before:F1} to {f.Result.After:F1} {f.Result.Of})"))}");
        }
        Console.WriteLine($"{all.Count(f => f.Result.Done)} of {all.Length} on {many} lands, {all.Count(f => f.Goes == 1 && f.Result.Done)} at the first go.");
        if (each) foreach (var f in all.Where(f => !f.Result.Done)) Console.WriteLine($"  {f.Form} {f.Seed}, {f.Result.Work}\n" + string.Concat(f.Result.Diary.Select(l => $"    {l}\n")));
        return good ? 0 : 1;
    }

    private static (List<Row>, bool, string) Round(Tinker.Change[] changes, ulong seed)
    {
        Land land = ToyLand.Make(256, seed), alone = ToyLand.Make(256, seed);
        var play = new Playing(land, ToyLand.Start.X, ToyLand.Start.Y);
        var bot = new Tinker(play);
        var done = new double[changes.Length];
        string story = "";
        for (int i = 0; i < changes.Length; i++)
        {
            changes[i].Do(bot);
            story += $"  {changes[i].Name}\n" + string.Concat(bot.Diary.Select(l => $"    {l}\n"));
            bot.Diary.Clear();
            if (changes.Length == 1 || i == changes.Length - 1) bot.Wait(changes[i].Settles);
            done[i] = play.Seconds;
        }
        while (alone.Grid.Steps < land.Grid.Steps) alone.Step();
        byte[] file = LandFile.Write(land);
        Land loaded = LandFile.Read(file, new FlowSettings());
        var rows = changes.Select((c, i) => new Row(c.Name, c.Of, c.Measure(alone), c.Measure(land), c.Measure(loaded), done[i], c.Least)).ToList();
        bool same = loaded.Fingerprint() == land.Fingerprint();
        for (int i = 0; i < 90; i++) { land.Step(); loaded.Step(); }
        return (rows, same && loaded.Fingerprint() == land.Fingerprint(), story + $"  {file.Length / 1024} KB, {land.Unaccounted} units unaccounted for");
    }
}
