using System.Globalization;
using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

internal static class Soundings
{
    private sealed record Trial(bool Won, float Time, int Hits, float Loss, int Cheated, int Phase, float Style, int Warnings, string Cause, Hearing Heard);

    private static Trial Try(Shard original, byte[]? history, bool heavy, Hearing memory, bool careless, ulong seed, bool tell)
    {
        Shard s = original.With(LandFile.Copy(original.Land));
        var p = new Playing(s.Land, s.Start.X, s.Start.Y, weight: heavy ? 0.88f : 0.22f, seed: s.Seed);
        if (history != null) p.Who.BeginTrial(history);
        Haunts.Fill(p.Fray, s.Haunts.Single(), s.Start);
        var g = p.Fray.Guardian!;
        var bot = new SoundingHand(heavy, memory, seed, careless);
        long all = p.Everything;
        int hits = 0, played = 0, own = 0, cheats = 0, warns = 0, stroke = -1, warning = 0;
        float loss = 0;
        string cause = "";
        var last = g.Phase;
        void Note()
        {
            if (p.Fray.Lost && cause.Length > 0) return;
            if (g.Strokes != stroke) (stroke, warning) = (g.Strokes, 0);
            if (g.Mood == Mood.Gathers) warning++;
            if (g.Engaged)
            {
                played++;
                if (heavy ? p.Who.Body.Weight > 0.5f : p.Who.Body.Weight < 0.5f) own++;
            }
            if (tell && (played % 120 == 0 && g.Engaged || g.Phase != last || p.Fray.News.Count > 0))
                Console.WriteLine($" {p.Seconds,6:F2} {g.Phase} {g.Mood} {g.Exchange.Content,5:F1} vs {p.Exchange.Content,5:F1} at {p.Who.Body.At.X:F1},{p.Who.Body.At.Z:F1} {p.Who.Body.Stance} {p.Who.Heeds} {p.Who.Pouring:F1}/{p.Who.Drawing:F1} {string.Join(" ", p.Fray.News.Select(t => t.What))}");
            last = g.Phase;
            foreach (var t in p.Fray.News)
            {
                if (t.What == What.Cheated) cheats++;
                if (t.Who != Fray.Player) continue;
                if (t.By != g.Which || warning < 60)
                    throw new InvalidOperationException($"Unexplained contact in {stroke}, {warning} ticks.");
                warns++;
                hits++;
                loss += t.Much;
                if (t.What != What.CastOff) continue;
                var delta = t.At - g.Tip;
                float distance = MathF.Sqrt(delta.X * delta.X + delta.Z * delta.Z);
                cause = $"{g.Cut}#{stroke} warned {warning} ticks, tip {distance:F2}m";
                if (distance > g.Size + Somebody.Wide || p.Exchange.Weight > 0.01f)
                    throw new InvalidOperationException("The killing blow missed or the body was not empty.");
            }
        }
        while (p.Seconds < 72 && !p.Fray.Lost && g.There && p.Who.Body.Lost < 1)
            p.Let(() =>
            {
                Note();
                return bot.Decide(p.Fray);
            });
        if (p.Fray.Lost && cause.Length == 0) Note();
        if (p.Fray.Lost && cause.Length == 0 || all != p.Everything)
            throw new InvalidOperationException($"Trial {seed} at {p.Seconds}, cast {p.Fray.Lost}, cause {cause}, missing {all - p.Everything}, outside {p.Who.Body.Lost}, at {p.Who.Body.At}.");
        if (p.Who.Body.Lost >= 1) cause = $"departure at {p.Who.Body.At}";
        return new(!g.There, p.Seconds, hits, loss, cheats, (int)g.Phase, (float)own / Math.Max(1, played), warns, cause, bot.Heard);
    }

    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Any(a => a is not ("--short" or "--tell") && !a.StartsWith("--seed="))) return 2;
        ulong first = ulong.Parse(args.SingleOrDefault(a => a.StartsWith("--seed="))?[7..] ?? "1");
        bool brief = args.Contains("--short"), tell = args.Contains("--tell");
        byte[][]? histories = brief ? null : Channels.Comparisons();
        int[] wins = new int[4], hits = new int[4], styles = new int[2];
        int deaths = 0, left = 0, lucky = 0, contacts = 0, pairs = 0, reckless = 0;
        float[] paid = new float[4];
        foreach (ulong seed in brief ? new ulong[] { first } : [1, 2, 5, 13, 21, 34])
        {
            Shard s = Sounding.Make(seed);
            Console.WriteLine($"Bowl {seed}, {s.Verdict}");
            if (s.Verdict.Wrong != null) return 1;
            foreach (bool heavy in new[] { false, true })
            {
                void Say(string name, Trial t)
                {
                    if (t.Cause.StartsWith("departure")) left++;
                    else if (t.Cause.Length > 0) deaths++;
                    contacts += t.Warnings;
                    Console.WriteLine($" {seed,3} {(heavy ? "heavy" : "light")} {name,-10} {(t.Won ? "won" : t.Cause.Length == 0 ? "time" : "lost")} {t.Time,5:F1}s {t.Phase} {t.Hits} hits {t.Loss,5:F1}m3 {t.Cheated} slips {t.Style:P1} {t.Cause}");
                }
                Hearing earlier = new();
                for (int i = 0; i < 4; i++)
                {
                    Trial t = Try(s, null, heavy, earlier, false, seed, tell && i == 3);
                    Say($"attempt {i + 1}", t);
                    earlier.Remember(t.Heard);
                    if (t.Won) wins[i]++;
                    hits[i] += t.Hits;
                    paid[i] += t.Loss;
                }
                for (int i = 0; i < (brief ? 2 : 5); i++)
                {
                    Trial t = Try(s, null, heavy, new(), true, seed * 100 + (ulong)i, tell);
                    Say("careless", t);
                    reckless++;
                    if (t.Won) lucky++;
                }
                for (int i = 0; i < (histories?.Length ?? 1); i++)
                {
                    Trial t = Try(s, histories?[i], heavy, Hearing.Practised(), false, seed, tell);
                    Say(i == 0 ? "dry" : i == 1 ? "short" : "deep", t);
                    if (t.Won && t.Style > 0.5f) styles[heavy ? 1 : 0]++;
                }
                pairs++;
            }
        }
        Console.WriteLine($"Wins per {pairs}: {string.Join(", ", wins)}, hits {string.Join(", ", hits)}, paid {string.Join(", ", paid.Select(x => x.ToString("F1")))}");
        Console.WriteLine($"Careless {lucky}/{reckless}, light and heavy wins at own weight {styles[0]} and {styles[1]} of {pairs / 2 * (histories?.Length ?? 1)} each. {contacts} explained contacts including {deaths} deaths. {left} departures.");
        return wins[^1] > wins[0] && wins[^1] >= 0.75f * pairs && hits[^1] < hits[0] && paid[^1] < paid[0]
            && lucky == 0 && styles.All(n => n >= 0.8f * pairs / 2 * (histories?.Length ?? 1)) ? 0 : 1;
    }
}
