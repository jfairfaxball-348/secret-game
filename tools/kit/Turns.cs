using System.Globalization;
using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Kit;

/// <summary>
/// The first land once more, long after somebody has left it, when somebody lives there. Plays the first minutes on each, leaves it, lets the hours go by as a voyage does, comes down where one came down the first
/// time, and does nothing: who is there, who can be seen from there, who looks up, and who shows what was once done there. With --depth=quarter it is the land in the middle of the first three there.
///
///   turn [--lands=16] [--seed=101] [--hours=400] [--depth=quarter]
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
