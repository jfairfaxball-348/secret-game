using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Lands;
using SecretGame.Core.Saving;

namespace SecretGame.Kit;

internal static class Banks
{
    public static int Run(string[] args)
    {
        bool tell = args.Contains("--tell");
        if (args.Any(a => a is not ("--tell" or "--short"))) throw new ArgumentException("Use --tell or --short.");
        foreach (ulong seed in new ulong[] { 1, 2, 5 })
        {
            var land = BankHand.Court(seed);
            Console.WriteLine($"Seed {seed}, dry {land.Fingerprint():X16}");
            HashSet<Life> seen = [];
            foreach (var habit in Enum.GetValues<HabitAtWater>())
            {
                var p = new Playing(LandFile.Copy(land), 0, BankHand.Start, weight: 1);
                var hand = new BankHand(habit);
                p.Fray.Silts.Wake();
                long all = p.Everything;
                Playing? q = null;
                var again = new BankHand(habit);
                for (int i = 1; i <= 60 * 30; i++)
                {
                    p.Let(hand.Decide);
                    if (q == null) { for (int k = 0; k < 4; k++) again.Decide(); }
                    else q.Let(again.Decide);
                    if (i is 155 or 592 or 976)
                    {
                        if (q != null) Match(p, q);
                        q = Reopen(p);
                    }
                    if (tell && i % 30 == 0 && seed == 1)
                        Console.WriteLine($"{habit} {i/30} {p.Who.Body.At.Z:F2} {p.Exchange.Content:F2} {p.Seen.DepthAt(0,0):F2} {Show(p)}");
                }
                Console.WriteLine($"  {habit} {p.Land.Fingerprint():X16} {p.Exchange.Content:F3} m3, {Show(p)}");
                Match(p, q!);
                var b = p.Fray.Silts.Banks.Single();
                if (p.Everything != all || p.Land.Unaccounted != 0 || !seen.Add(b.Life) || b.Repeats == 0 ||
                    b.Built != House.Courses) throw new InvalidOperationException("The four banks did not part cleanly.");
            }
        }
        if (args.Contains("--short")) return 0;
        var crowd = new Playing(BankHand.Pools(), 0, 0);
        crowd.Fray.Silts.Wake();
        crowd.For(88);
        Console.WriteLine($"Total {crowd.Fray.Silts.Count}: {Show(crowd)}");
        Match(crowd, Reopen(crowd));
        if (crowd.Fray.Silts.Count < 300) return No("Too few of them in all.");
        var shard = Sounding.Make(5);
        var bowl = new Playing(shard.Land, 0, -6, weight: 0.88f);
        Haunts.Fill(bowl.Fray, shard.Haunts[0], shard.Start);
        long atFirst = bowl.Everything;
        var fighter = new SoundingHand(true, Hearing.Practised(), 5);
        for (int i = 0; i < 1800 && bowl.Fray.Guardian!.Phase != Measure.Still; i++) bowl.Let(() => fighter.Decide(bowl.Fray));
        if (bowl.Fray.Guardian!.Phase != Measure.Still) return No("The first guardian was not stilled in a minute.");
        // Nobody gets up for that any more. Only once they have been seen, after the second of them, and then here as well.
        bowl.For(4);
        if (bowl.Fray.Silts.Awake) return No("They got up too early.");
        bowl.Fray.Silts.Wake();
        bowl.For(32);
        Console.WriteLine($"After the break, {bowl.Fray.Guardian!.Strokes} strokes: {Show(bowl)}");
        var reopened = Reopen(bowl);
        foreach (var run in new[] { bowl, reopened }) { new Tinker(run).Slam(); run.For(4); }
        Match(bowl, reopened);
        if (bowl.Everything != atFirst || bowl.Fray.Silts.Count == 0 || bowl.Fray.Guardian.Phase != Measure.Still) return No("After the break something is missing, or nobody is there.");
        return 0;
    }

    private static int No(string why)
    {
        Console.WriteLine(why);
        return 1;
    }

    internal static Playing Reopen(Playing p)
    {
        var feet = FootingTime.Take(p.Seen, 0.007, false, p.Land.Grid.Steps, new());
        var here = Place.Take(new Shard(p.Land, 22, Form.Bowl, 1), p.Fray, true);
        var place = JourneyFile.ReadPlace(JourneyFile.WritePlace(here));
        var q = new Playing(place.Shard.Land, 0, 0);
        feet.Restore(q.Seen);
        place.Restore(q.Fray, true);
        Match(p, q);
        return q;
    }

    private static void Match(Playing p, Playing q)
    {
        if (p.Land.Fingerprint() != q.Land.Fingerprint() || p.Everything != q.Everything ||
            !Fields.Write(s => p.Fray.Keep(s)).AsSpan().SequenceEqual(Fields.Write(s => q.Fray.Keep(s))))
            throw new InvalidOperationException("A different bank on reopening.");
    }

    private static string Show(Playing p) => string.Join(" + ", p.Fray.Silts.Banks.Select(b =>
        $"{b.Life} ({b.Home.X:F1},{b.Home.Y:F1}) {b.Count} people, {b.Loads} loads, {b.Repeats}x {b.Lesson}, {b.Deep:F3} m {b.Current:F3} m/s"));
}
