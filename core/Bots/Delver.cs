using System.Numerics;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Bots;

/// <summary>A cut from a body of fluid to a rim, how high its bottom is, and how much work is in the way: height above that bottom times hardness, for each metre.</summary>
public readonly record struct Trench(Vector2 Rim, Vector2 From, float Bottom, float Much)
{
    public float Long => Vector2.Distance(Rim, From);
    public Vector2 At(float d) => Rim + (From - Rim) * (d / Long);
}

/// <summary>
/// Looks for the cut through a rim that would send the most of what runs off a land somewhere else. Whoever plays sees that with their eyes. This one tries it on copies of the land, with as many blows
/// as somebody has patience for. To make the cut afterwards takes the same hands and feet as ever.
/// </summary>
public static class Delver
{
    /// <summary>How long a copy runs, in steps, how far apart the blows are, and how many of them there are in each place at most.</summary>
    private const int Runs = 600, Blows = 10, Tries = 56;
    private const float Apart = 1.4f;

    /// <returns>The best cut with at most so much in its way, and how much goes over somewhere because of it that did not before, in units.</returns>
    public static (Trench Trench, long Moves)? Look(Func<Land> copy, float effort = 70f)
    {
        Land land = copy();
        SeenLand seen = SeenLand.Of(land);
        long[] before = Over(copy());
        long all = before.Sum();
        // A lake has to be let down below the place where it runs over now. A stream has to find a lower bed.
        List<(Vector2 At, float Bottom)> wet = [];
        for (float z = -52f; z <= 52f; z += 1.5f)
            for (float x = -52f; x <= 52f; x += 1.5f)
                if (land.Has(x, z) && land.DepthAt(x, z) is > 0.5f and var deep)
                {
                    float ground = land.GroundAt(x, z);
                    if (seen.FlowAt(x, z).Length() >= 0.6f) wet.Add((new(x, z), ground - 0.5f));
                    else foreach (float down in (ReadOnlySpan<float>)[1.1f, 2f, 3f]) if (deep >= down) wet.Add((new(x, z), ground + deep - down));
                }
        List<Trench> ways = [];
        for (int k = 0; k < before.Length; k += 2)
        {
            Vector2 rim = Outfall.Middle(land.Grid, k);
            long near = 0;
            for (int j = 0; j < before.Length; j++) if (Vector2.Distance(rim, Outfall.Middle(land.Grid, j)) < 11f) near += before[j];
            if (near > all / 20) continue;
            List<Trench> here = [];
            foreach (var (from, bottom) in wet)
            {
                if (Vector2.DistanceSquared(from, rim) is < 9f or > 30f * 30f) continue;
                var way = new Trench(rim, from, bottom, 0f);
                float much = 0f, far = way.Long;
                for (float d = 1f; d < far && much < effort; d += 1f)
                {
                    Vector2 p = way.At(d);
                    much += land.Has(p.X, p.Y) ? MathF.Max(0f, land.GroundAt(p.X, p.Y) - bottom) * Hard(land, p) : effort;
                }
                if (much < effort) here.Add(way with { Much = much });
            }
            // The easiest, the easiest from somewhere else, and the easiest of those that go deeper.
            Trench[] easy = [.. here.OrderBy(w => w.Much)];
            if (easy.Length == 0) continue;
            ways.Add(easy[0]);
            foreach (Trench w in easy) if (Vector2.Distance(w.From, easy[0].From) > 8f) { ways.Add(w); break; }
            foreach (Trench w in easy) if (w.Bottom < easy[0].Bottom - 0.8f) { ways.Add(w); break; }
        }
        ways = [.. ways.OrderBy(w => w.Much).Take(Tries)];
        var moves = new long[ways.Count];
        Parallel.For(0, ways.Count, i =>
        {
            Land tried = copy();
            for (float d = 0.9f; d < ways[i].Long; d += Apart)
            {
                Vector2 p = ways[i].At(d);
                if (!tried.Has(p.X, p.Y) || tried.DepthAt(p.X, p.Y) > 0.5f) continue;
                for (int n = 0; n < Blows && tried.GroundAt(p.X, p.Y) > ways[i].Bottom; n++) tried.Dent(p.X, p.Y, 1.95f, 2f);
            }
            long[] after = Over(tried);
            for (int k = 0; k < after.Length; k++) moves[i] += Math.Max(0, after[k] - before[k]);
        });
        int chosen = -1;
        for (int i = 0; i < moves.Length; i++) if (chosen < 0 || moves[i] > moves[chosen]) chosen = i;
        return chosen < 0 ? null : (ways[chosen], moves[chosen]);
    }

    private static float Hard(Land land, Vector2 p)
    {
        FlowGrid g = land.Grid;
        int x = Math.Clamp((int)(p.X / g.Settings.CellSize + 0.5f * g.Width), 0, g.Width - 1), y = Math.Clamp((int)(p.Y / g.Settings.CellSize + 0.5f * g.Height), 0, g.Height - 1);
        return g.Hardness[g.At(x, y)] / g.Gives(x, y);
    }

    /// <summary>What goes over each stretch of the rim in all of these steps. A lake that is let out does that once, and a stream that is led away for ever.</summary>
    private static long[] Over(Land land)
    {
        long[] from = [.. land.Grid.RimUnits];
        for (int i = 0; i < Runs; i++) land.Step();
        return [.. land.Grid.RimUnits.Zip(from, (a, b) => a - b)];
    }
}
