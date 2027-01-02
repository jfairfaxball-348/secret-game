using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>
/// Decides who lies where in the ground of a land that was made. What has to be true of it (and <see cref="Wrong"/> looks after it):
/// <list type="bullet">
/// <item>It begins quietly. The first of them lies a good way off on foot, is alone, and is of the kind that is easiest to understand.</item>
/// <item>Every place has one idea that comes from the place itself: they drink beside fluid, those who are almost not there haunt where nothing lies about to give them, and whoever is too heavy
/// stands where weight is. All kinds together are only at the far end.</item>
/// <item>Between two places there is so much room that nobody has to do with both at once, and the machine nearest to the beginning can be tried out in peace.</item>
/// <item>They lie on dry and fairly level ground, not too near to an edge, and where one can get to.</item>
/// </list>
/// Lower down all of that holds as well. There each form of land has one kind that belongs to it, and that one is the first. And whoever is heavy lies far from fluid, or it would come to them.
/// </summary>
public static class Lairs
{
    /// <summary>How far anybody in one place is from anybody in the next, and from where one comes down, straight, and how far the first of them is on foot, in metres.</summary>
    public const float Apart = 16.5f, Clear = 19f, Late = 27f;
    /// <summary>How far they are at least from the machine that comes first.</summary>
    private const float Peace = 13f;
    private const float Uneven = 1.6f, Dry = 0.03f;
    /// <summary>How much lower fluid beside them has to be, in metres.</summary>
    private const float Above = 0.3f;

    /// <summary>Somewhere that somebody could lie.</summary>
    /// <param name="Way">How far it is there on foot from where one comes down.</param>
    /// <param name="Fluid">How much there is within nine metres, in m³.</param>
    /// <param name="Weights">How many things that hold weight stand or hang about there.</param>
    /// <param name="Off">How far it is to the next fluid, in metres, where weight leans towards weight. Anywhere else that does not matter.</param>
    private readonly record struct Spot(Vector2 At, float Way, float Fluid, int Weights, float High, float Off);

    /// <summary>Who belongs to lands of that form, and is the first that one meets there.</summary>
    public static Kind Own(Form form) => form switch
    {
        Form.Rings or Form.Knolls => Kind.Swarf,
        Form.Whorl or Form.Poles => Kind.Gemel,
        Form.Pocks or Form.Rift => Kind.Ladle,
        Form.Anvil => Kind.Quern,
        _ => Kind.Ewer,
    };

    /// <summary>How far fluid has to be from somebody who lies asleep, so that it does not come and wake them, in metres. What they have in them draws it.</summary>
    internal static float Shuns(Kind kind) => kind switch { Kind.Quern => 10.5f, Kind.Toller => 10f, Kind.Gemel => 8f, Kind.Ladle => 5.5f, _ => 4.5f };

    internal static List<Haunts.Haunt> Of(Shard shard, Rng rng)
    {
        bool below = shard.Depth == Depth.Quarter;
        Kind own = Own(shard.Form);
        var all = new List<Haunts.Haunt>();
        List<Spot> spots = Spots(shard);
        if (spots.Count == 0) return all;
        float farthest = spots.Max(s => s.Way), middle = spots.Average(s => s.High);
        var taken = new List<Vector2>();
        // Somebody belongs to the same place as the first of them if they lie a few metres from it.
        bool Put(string name, Func<Spot, float> likes, ReadOnlySpan<Kind> who)
        {
            Spot? best = null;
            float most = 0f, room = Apart + (who.Length > 1 ? 5f : 0f);
            foreach (Spot s in spots)
            {
                float score = s.Off < Shuns(who[0]) ? 0f : likes(s);
                if (score <= most || taken.Any(t => Vector2.Distance(t, s.At) < room)) continue;
                (most, best) = (score, s);
            }
            if (best is not { } first) return false;
            var places = new List<Vector2> { first.At };
            for (int k = 1; k < who.Length; k++)
            {
                Vector2? next = null;
                float good = float.MaxValue;
                foreach (Spot s in spots)
                {
                    float far = Vector2.Distance(s.At, first.At), near = places.Min(p => Vector2.Distance(p, s.At));
                    if (near < 3.6f || far > 7f || s.Off < Shuns(who[k]) || MathF.Abs(s.High - first.High) > 3f || taken.Any(t => Vector2.Distance(t, s.At) < Apart)) continue;
                    float cost = MathF.Abs(near - 4.8f) + 0.3f * far;
                    if (cost < good) (good, next) = (cost, s.At);
                }
                if (next is not { } there) return false;
                places.Add(there);
            }
            var them = new (Kind, float, float)[who.Length];
            for (int k = 0; k < who.Length; k++) them[k] = (who[k], places[k].X, places[k].Y);
            all.Add(new Haunts.Haunt(name, them));
            taken.AddRange(places);
            return true;
        }
        // How well a place is left alone by everybody who is there already. That spreads them over the land.
        float Lone(Spot s) => MathF.Min(taken.Count == 0 ? 30f : taken.Min(t => Vector2.Distance(t, s.At)), 30f) / 30f;

        // Not before one has had time to look about.
        float wished = MathF.Min(38f, 0.45f * farthest);
        if (!Put("the first", s => s.Way < Late ? 0f : 40f / (40f + MathF.Abs(s.Way - wished)) + 0.12f * MathF.Min(s.Fluid / 10f, 1f), [own])) return all;
        float from = all[0].Middle is var one ? spots.Where(s => Vector2.Distance(s.At, one) < 0.1f).Min(s => s.Way) : 0f;
        bool Later(Spot s) => s.Way > from;
        foreach (Kind[] last in below ? LastBelow(own) : [[Kind.Toller, Kind.Ewer, Kind.Moult], [Kind.Toller, Kind.Moult]])
            if (Put("the last", s => s.Way < 0.7f * farthest || !Later(s) ? 0f : s.Way / farthest + 0.2f * Lone(s), last)) break;
        // The rest in between, each kind of place at most twice, and never one of them right after another.
        (string Name, Func<Spot, float> Likes, Kind[][] Who)[] ideas =
        [
            ("where they drink", s => !Later(s) || s.Fluid < 9f ? 0f : 0.35f * MathF.Min(s.Fluid / 30f, 1f) + Lone(s), [[Kind.Ewer, Kind.Ewer], [Kind.Ewer]]),
            ("where nothing lies about", s => !Later(s) || s.Fluid > 2.5f ? 0f : 0.35f * Ease(-6f, 9f, s.High - middle) + Lone(s), [[Kind.Moult, Kind.Moult], [Kind.Moult]]),
            ("where weight is", s => !Later(s) || s.Weights == 0 ? 0f : 0.15f * MathF.Min(s.Weights, 3) + Lone(s), [[Kind.Toller]]),
        ];
        if (below)
        {
            // Two others besides the one that belongs there, so that no two lands have the same in the same order.
            Kind[] others = [.. Below.Where(k => k != own)];
            Kind near = others[rng.Next(3)], other = others[rng.Next(3)];
            ideas =
            [
                ("more of them", s => !Later(s) ? 0f : Lone(s), More(own)),
                // Whatever goes round something, or comes down over something, finds it there.
                ("where weight is", s => !Later(s) || s.Weights == 0 ? 0f : 0.15f * MathF.Min(s.Weights, 3) + Lone(s), More(near)),
                // Some came down with everything else. They have learned nothing.
                ("where they drink", s => !Later(s) || s.Fluid < 7f ? 0f : 0.35f * MathF.Min(s.Fluid / 30f, 1f) + Lone(s), [[Kind.Ewer, Kind.Ewer, Kind.Swarf], [Kind.Ewer, Kind.Ewer], [Kind.Ewer]]),
                // Here somebody gives them what they lack.
                ("where nothing lies about", s => !Later(s) || s.Fluid > 4f ? 0f : 0.35f * Ease(-6f, 9f, s.High - middle) + Lone(s), [[Kind.Ladle, Kind.Moult, Kind.Moult], [Kind.Ladle, Kind.Moult], [Kind.Moult, Kind.Moult]]),
                ("alone with what it has", s => !Later(s) ? 0f : 0.3f * Ease(8f, 13f, s.Off) + Lone(s), other == near ? [[Kind.Quern], [Kind.Toller]] : More(other)),
            ];
        }
        int turn = rng.Next(ideas.Length), wanted = 4 + rng.Next(3), way = rng.Chance(0.5f) ? 1 : 2;
        for (int k = 0; k < (below ? 9 : 6) && all.Count < wanted; k++)
        {
            var (name, likes, groups) = ideas[(turn + k * way) % ideas.Length];
            foreach (Kind[] who in groups) if (Put(name, likes, who)) break;
        }
        return all;
    }

    private static readonly Kind[] Below = [Kind.Swarf, Kind.Gemel, Kind.Ladle, Kind.Quern];

    /// <summary>Several of a kind, or fewer if there is no room.</summary>
    private static Kind[][] More(Kind kind) => kind switch
    {
        Kind.Swarf => [[Kind.Swarf, Kind.Swarf, Kind.Swarf], [Kind.Swarf, Kind.Swarf], [Kind.Swarf]],
        Kind.Quern => [[Kind.Quern, Kind.Swarf], [Kind.Quern]],
        _ => [[kind, kind], [kind]],
    };

    /// <summary>Who is at the far end, lower down: all kinds if there is room, and the one that belongs there at any rate.</summary>
    private static Kind[][] LastBelow(Kind own) =>
    [
        [Kind.Quern, Kind.Gemel, Kind.Ladle, Kind.Swarf],
        own == Kind.Quern ? [Kind.Quern, Kind.Ladle, Kind.Swarf] : [own, Kind.Toller, Kind.Swarf],
        own == Kind.Gemel ? [Kind.Gemel, Kind.Ladle, Kind.Swarf] : [Kind.Gemel, Kind.Swarf, own],
        [Kind.Ladle, Kind.Swarf, Kind.Swarf],
        [Kind.Swarf, Kind.Swarf],
    ];

    /// <summary>All places where somebody could lie, by what is about them.</summary>
    private static List<Spot> Spots(Shard shard)
    {
        Land land = shard.Land;
        FlowGrid grid = land.Grid;
        var spots = new List<Spot>();
        var reach = new Reach(grid, 0.5f);
        int start = reach.Near(shard.Start);
        if (start < 0) return spots;
        float[] ways = reach.Ways(start, false, out _);
        int[] back = reach.From(start, backwards: true);
        Vector2? quiet = First(shard, ways, reach);
        for (int i = 0; i < ways.Length; i++)
        {
            if (!reach.Stands(i) || back[i] < 0 || ways[i] > 1e6f || ways[i] < Late) continue;
            Vector2 at = reach.Middle(i);
            if (land.Inside(at.X, at.Y) < 3.6f || Vector2.Distance(at, shard.Start) < Clear || quiet is { } place && Vector2.Distance(at, place) < Peace) continue;
            if (!Good(shard, at)) continue;
            float fluid = 0f;
            for (int n = 0; n < 60; n++)
            {
                float r = 9f * MathF.Sqrt((n + 0.5f) / 60f);
                var (sin, cos) = MathF.SinCos(n * 2.39996f);
                if (land.Inside(at.X + r * cos, at.Y + r * sin) > 0f) fluid += land.DepthAt(at.X + r * cos, at.Y + r * sin);
            }
            int weights = land.Sinkers.All.Count(s => Vector2.Distance(new Vector2(s.At.X, s.At.Z), at) < 11f);
            spots.Add(new Spot(at, ways[i], fluid / 60f * MathF.PI * 81f, weights, land.GroundAt(at.X, at.Y), land.Leans > 0f ? Off(land, at) : float.PositiveInfinity));
        }
        return spots;
    }

    /// <summary>How far it is from a place to fluid that could come there, up to twelve metres.</summary>
    private static float Off(Land land, Vector2 at)
    {
        for (float r = 2f; r < 12f; r += 1f)
        {
            int many = 6 + (int)(2f * r);
            for (int n = 0; n < many; n++)
            {
                var (sin, cos) = MathF.SinCos((n + 0.5f * (r % 2f)) * MathF.Tau / many);
                if (land.Inside(at.X + r * cos, at.Y + r * sin) > 0f && land.DepthAt(at.X + r * cos, at.Y + r * sin) > 0.12f) return r;
            }
        }
        return 12f;
    }

    /// <summary>The machine that one comes to first, if there is one within reach.</summary>
    private static Vector2? First(Shard shard, float[] ways, Reach reach)
    {
        float least = 60f;
        Vector2? first = null;
        foreach (Placed work in shard.Works)
            if (reach.Near(work.At, work.Radius) is var i and >= 0 && ways[i] < least) (least, first) = (ways[i], work.At);
        return first;
    }

    /// <summary>Whether somebody can lie there: dry, fairly level, with nothing on it, and not on top of something that is hard to get up to.</summary>
    private static bool Good(Shard shard, Vector2 at)
    {
        Land land = shard.Land;
        if (shard.Aloft.Any(a => Vector2.Distance(a.At, at) < a.Radius + 1f)) return false;
        foreach (Sinker s in land.Sinkers.All) if (Vector2.Distance(new Vector2(s.At.X, s.At.Z), at) < s.Radius + 1.8f) return false;
        float low = land.GroundAt(at.X, at.Y), high = low;
        if (land.DepthAt(at.X, at.Y) > Dry) return false;
        for (int n = 0; n < 12; n++)
        {
            var (sin, cos) = MathF.SinCos(n * MathF.Tau / 6f + (n < 6 ? 0f : 0.5f));
            float r = n < 6 ? 0.9f : 1.6f, x = at.X + r * cos, z = at.Y + r * sin, here = land.GroundAt(x, z);
            if (land.DepthAt(x, z) > Dry) return false;
            (low, high) = (MathF.Min(low, here), MathF.Max(high, here));
        }
        if (high - low >= Uneven) return false;
        // Nor beside fluid that only has to rise a little to wake them. Every river does that in its first minutes.
        for (int n = 0; n < 16; n++)
        {
            var (sin, cos) = MathF.SinCos(n * MathF.Tau / 8f);
            float r = n < 8 ? 2.6f : 4f, x = at.X + r * cos, z = at.Y + r * sin;
            if (land.DepthAt(x, z) > Dry && land.GroundAt(x, z) + land.DepthAt(x, z) > low - Above) return false;
        }
        return true;
    }

    /// <summary>What is wrong with who lies where, or null.</summary>
    public static string? Wrong(Shard shard)
    {
        IReadOnlyList<Haunts.Haunt> all = shard.Haunts;
        if (all.Count < 3) return "hardly anybody there";
        if (all.Sum(h => h.Who.Count()) > Fray.Most) return "too many of them";
        if (all[0].Who is not [var (alone, _, _)] || alone != Own(shard.Form)) return "the first is not alone";
        var reach = new Reach(shard.Land.Grid, 0.5f);
        float[] ways = reach.Ways(reach.Near(shard.Start), false, out _);
        float Way(Haunts.Haunt h) => h.Who.Min(w => reach.Near(new Vector2(w.X, w.Z)) is var i and >= 0 ? ways[i] : float.PositiveInfinity);
        float first = Way(all[0]);
        if (first < Late - 2f) return "somebody is there too soon";
        for (int k = 0; k < all.Count; k++)
        {
            if (Way(all[k]) > 1e6f) return "somebody cannot be reached";
            if (Way(all[k]) < first - 8f) return "somebody comes before the first";
            foreach (var (_, x, z) in all[k].Who)
            {
                if (Vector2.Distance(new Vector2(x, z), shard.Start) < Clear - 0.1f) return "somebody is too near to the beginning";
                for (int l = 0; l < k; l++) foreach (var (_, ox, oz) in all[l].Who) if (Length(x - ox, z - oz) < Apart - 0.1f) return "two places are too near to each other";
            }
        }
        return null;
    }
}
