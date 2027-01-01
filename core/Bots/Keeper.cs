using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Bots;

/// <summary>What somebody wants of a whole strand of lands: that fluid stays, that it runs, or that it goes past.</summary>
public enum Manner { Ponds, Flood, Heights }

/// <summary>What has become of a strand, in numbers that do not say whether that is good.</summary>
/// <param name="Wet">Which share of the ground is under fluid.</param>
/// <param name="Over">How much goes over the last rim, in m³/s.</param>
/// <param name="High">Which share of the households live above the middle height of their land.</param>
/// <param name="Fed">How many lands get something from above, and on how many there is a place to arrive.</param>
/// <param name="Homes">How many households have a life of their own, how many are one of many, and how many there were when somebody left.</param>
public readonly record struct Tally(int Tied, float Wet, float Over, float High, int Fed, int Feet, int Homes, int Sing, int Were)
{
    public bool Viable => Tied >= 6 && Fed >= 4 && Feet == Tied && 3 * Homes >= Were;

    private static bool Apart(float a, float b) => MathF.Abs(a - b) >= 0.2f * MathF.Max(MathF.Max(a, b), 1e-3f);

    /// <summary>Two of the three numbers have to be a fifth apart.</summary>
    public int Parts(in Tally other) => (Apart(Wet, other.Wet) ? 1 : 0) + (Apart(Over, other.Over) ? 1 : 0) + (Apart(High, other.High) ? 1 : 0);
}

/// <summary>
/// Goes from land to land with one thing in mind, works on each of them with ordinary hands and feet, and ties it below the others where that suits. It reads off the land and the strand
/// what anybody could see there.
/// </summary>
/// <param name="picks">Whether it also picks the land it falls to by what it sees of the three. Otherwise all go the same way, and only what they do there makes a difference.</param>
public sealed class Keeper(Wayfarer w, Manner how, ulong seed = 1, bool picks = true)
{
    public List<string> Diary { get; } = [];
    private readonly Dictionary<ulong, int> _were = [];
    private Playing Play => w.Play;
    private Land Land => w.Shard.Land;
    private Vector2 At => new(Play.Who.Body.At.X, Play.Who.Body.At.Z);

    /// <summary>So many lands, one after the other, and one more to come down on.</summary>
    public void Run(int lands)
    {
        for (int n = 0; n < lands; n++)
        {
            Tend();
            Hang();
            _were[w.Shard.Seed] = Play.Fray.Silts.Banks.Count;
            w.Go(picks && n < lands - 1 ? Pick() : n % 3);
        }
    }

    /// <summary>Of the three below: the one with the most fluid standing on it, the one that lets go of the most, or the driest.</summary>
    private int Pick()
    {
        int best = 1;
        float most = float.MinValue;
        for (int side = 0; side < 3; side++)
        {
            if (w.Ahead(side)?.Land is not { } land) continue;
            int wet = 0, all = 0;
            for (float z = -52f; z <= 52f; z += 1.6f)
                for (float x = -52f; x <= 52f; x += 1.6f)
                    if (land.Has(x, z)) { all++; if (land.DepthAt(x, z) > 0.2f) wet++; }
            float share = (float)wet / Math.Max(all, 1), worth = how switch { Manner.Ponds => share, Manner.Flood => land.Springs.Sum(s => (float)s.UnitsPerStep), _ => -share };
            if (worth > most) (most, best) = (worth, side);
        }
        return best;
    }

    // ---- on a land ----------------------------------------------------------------------------------------------

    private void Tend()
    {
        float came = Play.Seconds;
        var bot = new Tinker(Play, seed) { Scout = new Scout(Land) };
        switch (how)
        {
            case Manner.Ponds:
                // Where it would gather anyway there is soon more room for it.
                Hollows(bot, 2, low: true);
                break;
            case Manner.Flood:
                // Everything that stands here is to run off, and what there is to give goes to the bottom, over whoever lives there.
                Hollows(bot, 1, low: true);
                if (Fill(bot)) Open(bot, 2);
                if (Fill(bot) && Lowest() is { } b)
                {
                    Vector2 off = At - b.Home;
                    bot.Go(b.Home + Vector2.Normalize(off + new Vector2(0.1f, 0f)) * 4f, 1.5f, 25f);
                    Give(bot, b.Home);
                }
                break;
            default:
                // A little of it up to where nothing ever gets to by itself, and away with what lies low.
                Hollows(bot, 4, low: false);
                if (Fill(bot)) Open(bot, 1);
                break;
        }
        Fill(bot, 0.6f);
        // Nobody can say what has become of a land before somebody lives there.
        bot.Wait(MathF.Max(0f, Stays - (Play.Seconds - came)));
        Diary.Add($"{w.Shard.Form} {w.Shard.Seed}");
        Diary.AddRange(bot.Diary);
    }

    /// <summary>For how long it is on a land at least, in seconds.</summary>
    private const float Stays = 36f;

    /// <summary>The largest bodies of fluid that can be got to on foot, each by its deepest place.</summary>
    private List<Vector2> Lakes()
    {
        const float step = 2f;
        const int side = 52;
        var deep = new float[side * side];
        Vector2 Of(int i) => new((i % side - side / 2) * step, (i / side - side / 2) * step);
        for (int i = 0; i < deep.Length; i++) if (Of(i) is var p && Land.Has(p.X, p.Y)) deep[i] = Land.DepthAt(p.X, p.Y);
        List<(float Much, Vector2 At)> all = [];
        var open = new Stack<int>();
        for (int i = 0; i < deep.Length; i++)
        {
            if (deep[i] < 0.25f) continue;
            float much = 0f, most = 0f;
            Vector2 at = default;
            open.Push(i);
            while (open.TryPop(out int k))
            {
                if (deep[k] < 0.25f) continue;
                much += deep[k];
                if (deep[k] > most) (most, at) = (deep[k], Of(k));
                deep[k] = 0f;
                if (k % side > 0) open.Push(k - 1);
                if (k % side < side - 1) open.Push(k + 1);
                if (k >= side) open.Push(k - side);
                if (k < side * (side - 1)) open.Push(k + side);
            }
            all.Add((much, at));
        }
        return [.. all.OrderByDescending(a => a.Much).Select(a => a.At)];
    }

    /// <summary>Lets so many of the largest lakes out.</summary>
    private void Open(Tinker bot, int many)
    {
        foreach (Vector2 pool in Lakes().Take(many)) Open(bot, pool);
    }

    /// <summary>Looks for the lowest way from there to a rim, and stamps it open wherever the ground is in the way.</summary>
    private void Open(Tinker bot, Vector2 pool)
    {
        float level = Land.GroundAt(pool.X, pool.Y) + Land.DepthAt(pool.X, pool.Y), least = float.MaxValue, far = 0f;
        Vector2 along = default;
        int most = 6;
        for (int k = 0; k < 64; k++)
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * k / 64f);
            float cost = 0f, d = 1f;
            for (; d < 70f && Land.Has(pool.X + sin * d, pool.Y + cos * d); d += 1f)
                cost += 0.06f + MathF.Max(0f, Land.GroundAt(pool.X + sin * d, pool.Y + cos * d) - level + 0.3f);
            if (cost < least) (least, along, far) = (cost, new(sin, cos), d);
        }
        for (float d = 1f; d < far - 1f; d += 2.2f)
        {
            Vector2 p = pool + along * d;
            if (Land.GroundAt(p.X, p.Y) < level - 0.25f) continue;
            if (bot.Go(p, 1f, 9f)) bot.Slam(2);
            if (--most == 0) return;
        }
    }

    /// <summary>Goes to the nearest place where it can take its fill, and does. Whoever finds none goes on with what they have.</summary>
    private bool Fill(Tinker bot, float full = 1f)
    {
        if (Play.Exchange.Weight >= full - 0.02f) return true;
        if (new Scout(Land).Well(At, Play.Exchange.Weight) is not { } well) return Play.Exchange.Weight > 0.4f;
        bot.Go(well, 2f, 30f);
        bot.Draw(well, full, 9f);
        return Play.Exchange.Weight > 0.4f;
    }

    /// <summary>Pours there, but keeps enough for a knot.</summary>
    private void Give(Tinker bot, Vector2 to, float most = 42f) => bot.Pour(to, MathF.Min(most, Play.Exchange.Content - Tackle.Weighs - 1f) / Core.Figure.Vessel.PourRate);

    /// <summary>Stamps hollows and fills them: large ones where it is low, or small ones up high, as far as one load goes.</summary>
    private void Hollows(Tinker bot, int many, bool low)
    {
        for (int n = 0; n < many; n++)
        {
            if ((low || n == 0 || Play.Exchange.Content < 9f) && !Fill(bot)) return;
            if (Flat(low) is not { } p || !bot.Go(p, 1.2f, 25f)) return;
            bot.Slam(3);
            bot.Go(p + Vector2.Normalize(-p + new Vector2(0.1f, 0f)) * 4f, 1.2f, 8f);
            Give(bot, p, low ? 20f : 9f);
        }
    }

    /// <summary>Of those who live within reach, whoever lives lowest.</summary>
    private House? Lowest() => Play.Fray.Silts.Banks.Where(b => !b.Sings).MinBy(b => Land.GroundAt(b.Home.X, b.Home.Y) + 0.15f * Vector2.Distance(b.Home, At));

    /// <summary>The lowest or the highest dry and level place around here that can be got to, with room for somebody.</summary>
    private Vector2? Flat(bool low)
    {
        var scout = new Scout(Land);
        List<(float Worth, Vector2 At)> all = [];
        for (int k = 20; k < 620; k++)
        {
            var (sin, cos) = MathF.SinCos(k * 2.399963f);
            Vector2 p = At + new Vector2(sin, cos) * (1.3f * MathF.Sqrt(k));
            if (!Land.Has(p.X, p.Y) || Land.Inside(p.X, p.Y) < 9f || Play.Seen.DepthAt(p.X, p.Y) > 0.02f) continue;
            var (x, z) = Play.Seen.SlopeAt(p.X, p.Y);
            if (x * x + z * z > 0.05f || Play.Fray.Silts.Banks.Any(b => Vector2.Distance(b.Pool, p) < 9f)) continue;
            if (Land.Sinkers.All.Any(s => !s.Gone && Vector2.Distance(new(s.At.X, s.At.Z), p) < 4f)) continue;
            all.Add((Land.GroundAt(p.X, p.Y) * (low ? -1f : 1f) - 0.08f * Vector2.Distance(At, p), p));
        }
        foreach (var (_, p) in all.OrderByDescending(a => a.Worth).Take(12))
            if (scout.Far(At, p, Play.Exchange.Weight) < 55f) return p;
        return null;
    }

    // ---- on the strand ------------------------------------------------------------------------------------------

    private void Hang()
    {
        ulong here = w.Shard.Seed;
        Strand strand = w.Strand;
        float slide = Aside(strand, here);
        float own = Play.Fray.Spills.Sum(s => (float)s.Units);
        int row = strand.All.Count;
        // Whoever wants fluid to stay has the land that holds it best at the bottom. Whoever wants it to run has it at the top.
        if (how != Manner.Heights) row = strand.All.Count(m => m.Steady.Sum(s => (float)s.Units) is var much && (how == Manner.Ponds ? much > own : much < own));
        bool well = w.Rig(new Rigger().Tie(here).Slide(here, slide).Move(here, row));
        Diary.Add($"       tied {(well ? "" : "not ")}in row {row}, {slide:F0} m aside, {Play.Exchange.Content:F1} m3 left");
    }

    /// <summary>How far aside it hangs best, by where the fluid would come down that is seen falling past.</summary>
    private float Aside(Strand strand, ulong here)
    {
        if (strand.All.Count == 0) return 0f;
        Mooring me = Mooring.Of(Land, here, 0);
        float middle = Level(Land), best = 0f, most = float.MinValue;
        for (float slide = -Strand.Far; slide <= Strand.Far; slide += 6f)
        {
            Strand all = strand.Copy();
            all.Tie(me with { Slide = slide }, all.All.Count - 1);
            float much = 0f, low = 0f, soon = 0f;
            foreach (Fall f in all.On(all.All.Count - 1))
            {
                much += f.Units;
                low += f.Units * (Math.Clamp((middle - Land.GroundAt(f.X, f.Y)) / 6f, 0f, 1f) + (Land.DepthAt(f.X, f.Y) > 0.2f ? 0.5f : 0f));
                soon += f.Units * Math.Clamp(1f - Land.Inside(f.X, f.Y) / 25f, 0f, 1f);
            }
            float worth = how switch
            {
                Manner.Ponds => low,
                Manner.Flood => 0.5f * much + soon,
                _ => much > 2f * Outfall.Least ? -much : -1e12f,
            } - MathF.Abs(slide);
            if (worth > most) (most, best) = (worth, slide);
        }
        return best;
    }

    private static float Level(Land land)
    {
        double sum = 0;
        int n = 0;
        for (float z = -48f; z <= 48f; z += 3f)
            for (float x = -48f; x <= 48f; x += 3f)
                if (land.Has(x, z)) (sum, n) = (sum + land.GroundAt(x, z), n + 1);
        return n == 0 ? 0f : (float)(sum / n);
    }

    // ---- what came of it ----------------------------------------------------------------------------------------

    /// <summary>Opens every land of the strand as it was kept, and looks.</summary>
    public Tally Look()
    {
        int wet = 0, all = 0, fed = 0, feet = 0, homes = 0, sing = 0, high = 0, houses = 0, were = 0;
        for (int i = 0; i < w.Strand.All.Count; i++)
        {
            Mooring m = w.Strand.All[i];
            Place place = w.Earlier(w.Past.First(p => p.Seed == m.Seed));
            Land land = place.Shard.Land;
            for (float z = -52f; z <= 52f; z += 0.8f)
                for (float x = -52f; x <= 52f; x += 0.8f)
                    if (land.Has(x, z)) { all++; if (land.DepthAt(x, z) > 0.05f) wet++; }
            if (w.Strand.On(i).Sum(f => f.Units) > Outfall.Least) fed++;
            SeenLand seen = SeenLand.Of(land);
            place.Shard.FindFoot(seen);
            if (land.Has(place.Shard.Start.X, place.Shard.Start.Y) && seen.DepthAt(place.Shard.Start.X, place.Shard.Start.Y) <= 0.35f) feet++;
            var fray = new Fray(land, seen, new Somebody(seen, new Exchange(land)), seed: m.Seed);
            place.Restore(fray, false);
            float middle = Level(land);
            foreach (House b in fray.Silts.Banks)
            {
                houses++;
                if (b.Sings) sing++; else homes++;
                if (land.GroundAt(b.Home.X, b.Home.Y) > middle) high++;
            }
            were += _were.GetValueOrDefault(m.Seed);
        }
        float over = w.Strand.All.Count == 0 ? 0f : w.Strand.All[^1].Steady.Sum(s => s.Units) / 429497f / (Fall.Turn / 30f);
        return new Tally(w.Strand.All.Count, (float)wet / Math.Max(all, 1), over, (float)high / Math.Max(houses, 1), fed, feet, homes, sing, were);
    }
}
