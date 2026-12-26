using System.Globalization;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>
/// A bot that changes the toy land on purpose, as whoever plays could, each change measured against a land that nobody touched for just as long. Then all of it is saved and
/// loaded, and has to be the same to the last bit, and to go on the same.
///
///   tinker [--each] [--seed=1]
///
/// --each    every change on a land of its own, to see what goes wrong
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
