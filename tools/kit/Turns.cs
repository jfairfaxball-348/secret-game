using System.Globalization;
using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using SecretGame.Core.Util;

namespace SecretGame.Kit;

/// <summary>
/// The first land once more, long after somebody has left it, when somebody lives there. Plays the first minutes on each, leaves it, lets the hours go by as a voyage does, comes down where one came down the first
/// time, and does nothing: who is there, who can be seen from there, who looks up, and who shows what was once done there. With --depth=quarter it is the land in the middle of the first three there.
///
///   turn [--lands=16] [--seed=101] [--hours=400] [--depth=quarter]
///
/// With --rain=1.5,3,7 something else: so many m³/s come down on lands where people live, as if others were tied above them, and three days go by. What they make of their ground then, and how many of them stand in
/// deep fluid afterwards, on lands of both depths. Lower down weight draws weight, and nobody has told them.
/// </summary>
internal static class Turns
{
    private readonly record struct Found(Form Form, int Houses, int People, int Built, float Near, int Seen, int Look, float Shows, Gesture What, string Trouble)
    {
        /// <summary>Somebody is to be seen at once, and nobody has to fight before they have looked round.</summary>
        public bool Good => Houses > 1 && Seen > 4 && Look > 4 && Trouble == "";
    }

    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var o = args.Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.OrdinalIgnoreCase);
        int lands = int.Parse(o.GetValueOrDefault("lands", "16"));
        ulong seed = ulong.Parse(o.GetValueOrDefault("seed", "101"));
        double hours = double.Parse(o.GetValueOrDefault("hours", "400"));
        bool low = o.TryGetValue("depth", out string? depth) && Enum.Parse<Depth>(depth, true) == Depth.Quarter;
        if (o.TryGetValue("rain", out string? rain)) return Rains(lands, seed, hours, rain.Split(',').Select(float.Parse).ToArray());
        var all = new Found[lands];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, lands, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) }, i => all[i] = Of(seed + (ulong)i, hours, low));
        Console.WriteLine("voyage  land      houses  people  courses  nearest  in sight  look up  show what was done");
        for (int i = 0; i < lands; i++)
        {
            Found f = all[i];
            Console.WriteLine($"{seed + (ulong)i,6}  {f.Form,-9}{f.Houses,7}{f.People,8}{f.Built,9}{f.Near,8:F0} m{f.Seen,9}{f.Look,10}   {(f.Shows > 0f ? $"{f.What} after {f.Shows:F1} s" : "-"),-20}{f.Trouble}{(f.Good ? "" : "  not good")}");
        }
        float good = all.Count(f => f.Good) / (float)lands, shows = all.Count(f => f.Shows > 0f) / (float)lands;
        Console.WriteLine($"{good:P0} of them are as they should be, and on {shows:P0} somebody shows what was done there. {watch.Elapsed.TotalSeconds:F0} s.");
        return good >= 0.85f && shows >= 0.7f && all.All(f => f.Houses > 0) ? 0 : 1;
    }

    private readonly record struct Town(int Houses, int Deep, int Many, float Wet, float Deepest, float Lowest, int Works, float Laid, string Kinds);

    private static int Rains(int lands, ulong seed, double hours, float[] rates)
    {
        var all = new Town[2, rates.Length, lands];
        Parallel.For(0, 2 * lands, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) }, n =>
        {
            int i = n / 2, low = n % 2;
            var voyage = new Voyage(seed + (ulong)i);
            var (number, form) = low == 1 ? voyage.Lower(i % 5) : voyage[i % 5];
            Shard shard = LandMaker.Make(number, form);
            var play = new Playing(shard.Land, shard.Start.X, shard.Start.Y, seed: number, facing: shard.Facing);
            byte[] lived = JourneyFile.WritePlace(Tide.Wake(new Place(shard, Fields.Write(s => play.Fray.Keep(s, false))), hours)!);
            Rng rng = Rng.For(number, "rain");
            Vector2 at = shard.Start;
            for (int k = 0; k < 200; k++)
                if (new Vector2(rng.Range(-34f, 34f), rng.Range(-34f, 34f)) is var p && shard.Land.Inside(p.X, p.Y) > 6f && Vector2.Distance(p, shard.Start) > 12f) { at = p; break; }
            for (int r = 0; r < rates.Length; r++)
            {
                Place before = JourneyFile.ReadPlace(lived);
                Land land = before.Shard.Land;
                land.Falls.Add(new Fall(at.X, at.Y, 1.8f, (long)(rates[r] * land.Grid.UnitsOf(1) * Fall.Turn * land.Grid.Settings.StepSeconds)));
                // First it runs in, and then they have their days.
                for (int s = 0; s < 900; s++) land.Step();
                Place place = Tide.Age(before, 72)!;
                SeenLand seen = SeenLand.Of(place.Shard.Land);
                var fray = new Fray(place.Shard.Land, seen, new Somebody(seen, new Exchange(place.Shard.Land)), seed: number);
                place.Restore(fray, false);
                all[low, r, i] = Look(place.Shard.Land, fray.Silts);
            }
        });
        Console.WriteLine("m³/s   depth    houses  in deep fluid  of the many   wet  deepest   at work   done   what they make");
        for (int r = 0; r < rates.Length; r++)
            for (int low = 0; low < 2; low++)
            {
                Town[] t = [.. Enumerable.Range(0, lands).Select(i => all[low, r, i])];
                int houses = t.Sum(x => x.Houses), works = t.Sum(x => x.Works);
                string kinds = string.Join(", ", t.SelectMany(x => x.Kinds.Split(' ', StringSplitOptions.RemoveEmptyEntries)).GroupBy(k => k).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}"));
                Console.WriteLine($"{rates[r],4:F1}   {(Depth)low,-8}{houses,7}{t.Sum(x => x.Deep) / (float)houses,15:P0}{t.Sum(x => x.Many) / (float)houses,13:P0}{t.Average(x => x.Wet),7:P0}{t.Average(x => x.Deepest),7:F1} m{works / (float)houses,10:P0}{t.Sum(x => x.Laid * x.Works) / Math.Max(works, 1),7:P0}   {kinds}");
            }
        return 0;
    }

    private static Town Look(Land land, Silts silts)
    {
        int whole = 0, wet = 0;
        float deepest = 0f;
        for (float z = -50f; z <= 50f; z += 0.8f)
            for (float x = -50f; x <= 50f; x += 0.8f)
            {
                if (!land.Has(x, z)) continue;
                whole++;
                if (land.DepthAt(x, z) > 0.05f) wet++;
                deepest = MathF.Max(deepest, land.DepthAt(x, z));
            }
        var works = silts.Banks.Where(b => b.Works != null).ToArray();
        return new(silts.Banks.Count, silts.Banks.Count(b => !b.Sings && land.DepthAt(b.Home.X, b.Home.Y) > 0.4f), silts.Banks.Count(b => b.Sings), wet / (float)whole, deepest, 0f, works.Length,
            works.Length == 0 ? 0f : works.Average(b => b.Works!.Laid), string.Join(' ', works.Select(b => b.Works!.Kind)));
    }

    private static Found Of(ulong seed, double hours, bool low)
    {
        var (number, form) = low ? new Voyage(seed).Lower(1) : new Voyage(seed)[0];
        Shard shard = LandMaker.Make(number, form);
        var play = new Playing(shard.Land, shard.Start.X, shard.Start.Y, seed: number, facing: shard.Facing);
        foreach (Haunts.Haunt haunt in shard.Haunts) Haunts.Fill(play.Fray, haunt, shard.Start);
        // A newcomer tries out everything that they have, about where they woke.
        for (int i = 0; i < 1500; i++)
        {
            int k = i % 250;
            Vector2 back = shard.Start - new Vector2(play.Who.Body.At.X, play.Who.Body.At.Z);
            Vector2 way = k is > 190 and < 240 ? back / MathF.Max(back.Length(), 4f) : k is > 60 and < 110 ? Way(i / 250 * 2.4f) * 0.5f : default;
            play.Step(new Wish(way, k is > 120 and < 128 ? Deeds.Jump : Deeds.None, k == 120 ? Deeds.Jump : Deeds.None, Pour: k < 50 ? 1f : 0f, Draw: k is > 130 and < 180 ? 1f : 0f));
        }
        var goes = new Traveller(Skill.Average, number, shard.Land, 30f);
        for (int i = 0; i < 2100 && play.Who.Body.Lost < 1f; i++) play.Let(() => goes.Decide(play.Fray));
        play.Fray.Depart();
        var left = new Place(shard, Fields.Write(s => play.Fray.Keep(s, false)));

        Place place = Tide.Wake(left, hours)!;
        shard = place.Shard;
        var again = new Playing(shard.Land, shard.Start.X, shard.Start.Y, seed: number, facing: shard.Facing);
        shard.FindFoot(again.Seen);
        shard.FaceMost(again.Seen, place.Hearths());
        place.Restore(again.Fray, false);
        again.Fray.Silts.Wake();
        again.Arrive(shard.Start.X, shard.Start.Y, shard.Facing);
        Silts silts = again.Fray.Silts;
        int seen = 0, looks = 0;
        float shows = 0f;
        Gesture what = Gesture.None;
        string trouble = "";
        int stands = -1;
        for (int i = 0; i < 900 && (stands < 0 || i < stands + 330); i++)
        {
            again.Step(default);
            Vector3 at = again.Who.Body.At;
            if (stands < 0 && again.Who.Body.OnGround)
            {
                stands = i;
                // From behind them, where the eye is.
                Vector2 ahead = Way(again.Who.Body.Facing);
                Vector3 eye = at + new Vector3(-5f * ahead.X, 3f, -5f * ahead.Y);
                foreach (var b in silts.Banks)
                    foreach (Silt s in b.People)
                    {
                        Vector2 to = s.At - new Vector2(at.X, at.Z);
                        if (to.Length() < 34f && Vector2.Dot(to, ahead) > 0.76f * to.Length() && again.Seen.ClearTo(eye, new Vector3(s.At.X, s.Height + 0.4f, s.At.Y))) seen++;
                    }
            }
            if (stands < 0) continue;
            int now = 0;
            foreach (var b in silts.Banks)
            {
                if (b.Gazes)
                    foreach (Silt s in b.People)
                        if (MathF.Cos(s.Facing - MathF.Atan2(at.X - s.At.X, at.Z - s.At.Y)) > 0.97f) now++;
                if (shows == 0f && b.Copying != Gesture.None && !b.Gazes && Vector2.Distance(b.Home, new(at.X, at.Z)) < 30f && i > stands + 90) (shows, what) = ((i - stands) / 30f, b.Copying);
            }
            looks = Math.Max(looks, now);
            if (again.Fray.Foes.FirstOrDefault(f => f.Awake) is { } foe && trouble == "") trouble = $"{foe.Kind} gets up after {(i - stands) / 30f:F0} s";
        }
        float near = silts.Banks.Count == 0 ? 999f : silts.Banks.Min(b => Vector2.Distance(b.Home, shard.Start));
        return new(form, silts.Banks.Count, silts.Count, silts.Banks.Count == 0 ? 0 : silts.Banks.Max(b => b.Built), near, seen, looks, shows, what, trouble);
    }

    private static Vector2 Way(float turn) => new(MathF.Sin(turn), MathF.Cos(turn));
}
