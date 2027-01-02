using System.Diagnostics;
using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Kit;

/// <summary>
/// Three bots that want different things close their books in the middle of a land. Each book is opened again after all kinds of times, and also by a clock that has gone wrong, and everything in it is
/// compared with what was there before: what they carry, where they stand, who lives there, and every land on their strand.
/// </summary>
internal static class Gaps
{
    private static readonly (string Name, TimeSpan Gone)[] All =
    [
        ("5 minutes", TimeSpan.FromMinutes(5)), ("1 hour", TimeSpan.FromHours(1)), ("1 day", TimeSpan.FromDays(1)), ("3 days", TimeSpan.FromDays(3)), ("3 weeks", TimeSpan.FromDays(21)), ("1 year", TimeSpan.FromDays(365)),
        ("1 hour back", TimeSpan.FromHours(-1)), ("40 years back", TimeSpan.FromDays(-14610)), ("900 years on", TimeSpan.FromDays(328725))
    ];
    private static readonly Vector3 Sun = Vector3.Normalize(new(0.5f, 0.6f, -0.4f));

    private sealed record Found(double Hours, bool Same, float Grown, int Homes, int Were, int Sights, float Shot, float Moved, double Took, string Rest, List<string> Wrong);

    public static int Run(string[] args)
    {
        string Text(string name, string usual) => args.FirstOrDefault(a => a.StartsWith($"--{name}=")) is { } a ? a[(name.Length + 3)..] : usual;
        ulong seed = ulong.Parse(Text("seed", "1"));
        int many = int.Parse(Text("lands", "3"));
        var clock = Stopwatch.StartNew();
        Manner[] ways = Enum.GetValues<Manner>();
        var books = new (Journey Journey, byte[] Bytes, Wayfarer From)[ways.Length];
        var written = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        Parallel.For(0, ways.Length, n =>
        {
            var w = new Wayfarer(seed, 0.9f) { Opened = true, Peace = false };
            w.Play.Fray.Silts.Wake();
            new Keeper(w, ways[n], seed).Run(many);
            // Long enough for somebody to settle there. They are at work on it when the book is closed.
            new Tinker(w.Play, seed) { Scout = new Scout(w.Shard.Land) }.Wait(38f + 3 * n);
            Playing p = w.Play;
            var j = new Journey(seed, w.Which, w.Shard.Seed, w.Shard.Form, 0, Passage.Here, p.Seconds, w.Past, [], Place.Take(w.Shard, p.Fray, true),
                FootingTime.Take(p.Seen, 0.021, false, p.Land.Grid.Steps, new()), null, p.Fray.Origin.Save(), Went: new(1, Peopled: true), Depth: Depth.Quarter, Strand: w.Strand.Copy(), Hour: w.Hour, Written: written);
            books[n] = (j, JourneyFile.Write(j, 7), w);
        });
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0} s for the journeys");
        var found = new Found[ways.Length, All.Length];
        Parallel.For(0, found.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => found[i / All.Length, i % All.Length] = Open(books[i / All.Length], written, All[i % All.Length].Gone));
        int wrong = 0;
        for (int n = 0; n < ways.Length; n++)
        {
            Console.WriteLine($"{ways[n]}, on {books[n].Journey.Form} {books[n].Journey.From}, {books[n].Journey.Strand!.All.Count} tied");
            for (int k = 0; k < All.Length; k++)
            {
                Found f = found[n, k];
                Console.WriteLine($"  {All[k].Name,-14} " + (f.Same ? "exactly as it was" :
                    $"{f.Hours,6:F0} h: {100 * f.Grown,3:F0}% grown, {f.Homes} homes ({f.Were} before), {f.Sights} new, {(f.Shot > 0 ? $"shown for {f.Shot:F1} s" : "nothing shown")}, {f.Moved:F2} m from where they stood, {f.Took:F1} s to open. {f.Rest}"));
                foreach (string s in f.Wrong) { Console.WriteLine("      WRONG: " + s); wrong++; }
            }
            // A lot in the first day, nearly all in three, and hardly any more after that.
            float Grown(int k) => found[n, k].Grown;
            float all = Grown(5);
            if (!(Grown(1) <= Grown(2) && Grown(2) <= Grown(3) && Grown(3) <= Grown(4) + 1e-3f && Grown(4) <= all + 1e-3f && Grown(2) >= 0.4f * all && Grown(3) >= 0.8f * all && all > 0.5f)) { Console.WriteLine("      WRONG: it does not grow as it should"); wrong++; }
        }
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0} s, {wrong} wrong");
        return wrong == 0 ? 0 : 1;
    }

    private static Found Open((Journey Journey, byte[] Bytes, Wayfarer From) book, DateTime written, TimeSpan gone)
    {
        List<string> wrong = [];
        void Check(bool good, string what) { if (!good) wrong.Add(what); }
        Journey j = JourneyFile.Read(book.Bytes);
        DateTime now = gone.Ticks > (DateTime.MaxValue - written).Ticks ? DateTime.MaxValue : written + gone;
        double hours = Away.Between(j.Written, now);
        Check(hours is >= 0 and <= Away.Most, $"{hours} hours");
        var clock = Stopwatch.StartNew();
        Homecoming? home = Homecoming.Of(j, hours, Sun);
        double took = clock.Elapsed.TotalSeconds;
        Playing was = Play(JourneyFile.Read(book.Bytes));
        if (home == null)
        {
            Check(hours <= Away.Brief, "nothing has gone on");
            Check(JourneyFile.Write(JourneyFile.Read(book.Bytes), 7).AsSpan().SequenceEqual(book.Bytes), "another book");
            return new(hours, true, 0, 0, 0, 0, 0, 0, took, "", wrong);
        }
        Check(hours > Away.Brief, "something has gone on");
        float shot = 0f;
        if (home.Greeting is { } greeting)
        {
            for (; !greeting.Over; shot += 1f / 120f) greeting.Step(default, default);
            while (!home.Lapse!.Over) home.Lapse.Step();
        }
        Land land = home.Journey.Here!.Shard.Land, before = was.Land;
        Check(land.Fingerprint() == home.Ends, "what is shown ends somewhere else");
        Check(land.Unaccounted == 0, "something is missing from the land");
        Playing q = Play(home.Journey);

        // What they have, and where they are.
        Check(q.Exchange.Carried == was.Exchange.Carried && q.Exchange.Capacity == was.Exchange.Capacity, "they carry something else");
        Check(q.Who.Slope.Total == was.Who.Slope.Total, "they have forgotten something");
        Check((home.Journey.Seconds, home.Journey.Departures, home.Journey.From, home.Journey.Hour) == (j.Seconds, j.Departures, j.From, j.Hour), "another moment");
        Vector3 at = q.Who.Body.At, stood = was.Who.Body.At;
        float moved = Vector2.Distance(new(at.X, at.Z), new(stood.X, stood.Z));
        Check(moved < 0.01f || was.Seen.DepthAt(stood.X, stood.Z) > 0.3f || moved < 6f, $"{moved:F1} m from where they stood");
        Check(q.Who.Body.Facing == was.Who.Body.Facing, "they look another way");
        Check(q.Seen.DepthAt(at.X, at.Z) < 0.6f, $"{q.Seen.DepthAt(at.X, at.Z):F1} m under");
        foreach (Foe f in q.Fray.Foes) Check(f.Mood == Mood.Sleeps && Vector2.Distance(new(f.At.X, f.At.Z), new(at.X, at.Z)) > 10f, $"{f.Kind} is awake, or close by");
        for (int i = 0; i < 360; i++) q.Step(default);
        Check(q.Who.Body.Stance == Stance.Stand && Vector3.Distance(q.Who.Body.At, at) < 2.5f, $"{q.Who.Body.Stance} {Vector3.Distance(q.Who.Body.At, at):F1} m away after three seconds");
        Check(q.Land.Unaccounted == 0, "something goes missing afterwards");

        // What was there.
        Same(before, land, was.Fray.Silts, q.Fray.Silts, "here", wrong);
        Check(home.Journey.Strand!.All.Select(m => m.Seed).SequenceEqual(j.Strand!.All.Select(m => m.Seed)), "another strand");
        Check(home.Journey.Past.SequenceEqual(j.Past), "other visits");

        // And everything else on the strand, as soon as somebody leaves.
        Strand strand = home.Journey.Strand;
        strand.Left(j.From);
        Visit? Of(ulong land) => Array.Find(j.Past, v => v.Seed == land);
        double Hours(Mooring m) => j.Hour + hours - Of(m.Seed)!.Hour;
        int lands = 0, turned = 0;
        clock.Restart();
        List<(ulong Seed, Place Place)> fresh = [];
        if (Tide.First(strand, Hours) is >= 0 and var first) Tide.Run(strand, first, Hours, m => book.From.Earlier(Of(m.Seed)!), (m, place) => fresh.Add((m.Seed, place)));
        string rest = $"{fresh.Count} others in {clock.Elapsed.TotalSeconds:F1} s";
        foreach (var (number, place) in fresh)
        {
            Place old = book.From.Earlier(Of(number)!);
            Check(place.Shard.Land.Unaccounted == 0, $"something is missing from {number}");
            turned += Same(old.Shard.Land, place.Shard.Land, People(old), People(place), $"on {number}", wrong);
            lands++;
        }
        if (turned > 0) rest += $", {turned} homes drowned there";
        return new(hours, false, Grown(q.Fray.Silts), q.Fray.Silts.Banks.Count, was.Fray.Silts.Banks.Count, home.Sights.Length, shot, moved, took, rest, wrong);
    }

    private static float Grown(Silts silts) => silts.Banks.Count == 0 ? 0f : silts.Banks.Average(b => b.Works?.Laid ?? 0f);

    private static Silts People(Place place)
    {
        SeenLand seen = SeenLand.Of(place.Shard.Land);
        var fray = new Fray(place.Shard.Land, seen, new Somebody(seen, new Exchange(place.Shard.Land)), seed: place.Shard.Seed);
        place.Restore(fray, false);
        return fray.Silts;
    }

    private static Playing Play(Journey j)
    {
        var q = new Playing(j.Here!.Shard.Land, 0, 0);
        j.Here.Restore(q.Fray, true);
        return q;
    }

    /// <summary>Whether everything that somebody had made or found there still is. Returns how many homes went under meanwhile.</summary>
    private static int Same(Land before, Land land, Silts were, Silts are, string where, List<string> wrong)
    {
        if (land.Remains.Count < before.Remains.Count) wrong.Add($"{before.Remains.Count - land.Remains.Count} of {before.Remains.Count} finds are gone {where}");
        int pots = before.Sinkers.All.Count(s => !s.Gone), left = land.Sinkers.All.Count(s => !s.Gone);
        if (left < pots) wrong.Add($"{pots - left} of {pots} pots are gone {where}");
        int turned = 0;
        foreach (House b in were.Banks)
        {
            if (are.Banks.FirstOrDefault(h => h.Home == b.Home) is not { } h) { wrong.Add($"somebody has left {where}"); continue; }
            if (h.Built < b.Built) wrong.Add($"{b.Built - h.Built} of {b.Built} courses of a house are gone {where}");
            if (h.Count < b.Count) wrong.Add($"{b.Count - h.Count} of {b.Count} people are gone {where}");
            if (h.Sings && !b.Sings) turned++;
        }
        return turned;
    }
}
