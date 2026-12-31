using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Lands;

namespace SecretGame.Core.Play;

/// <summary>One discarded fitting at a reachable shoulder of the landmark. Work this
/// out while making the place, before anyone is waiting for the next picture.</summary>
public readonly record struct Find(Piece Piece, Vector2 At)
{
    public static Piece Next(int visit) => (Piece)(1 + 4 * (visit % 3) + visit / 3 % 4);

    public static Find On(Shard shard, int visit)
    {
        if (shard.Sounding) return default;
        var land = shard.Land;
        var reach = new Reach(land.Grid, 0.5f);
        var ways = reach.Ways(reach.Near(shard.Start, 6f), false, out _);
        float least = float.MaxValue;
        Vector2 best = shard.Start;
        for (int i = 0; i < ways.Length; i++)
        {
            if (!reach.Stands(i) || !(ways[i] < 1e5f)) continue;
            Vector2 p = reach.Middle(i);
            if (land.Inside(p.X, p.Y) < 3f) continue;
            float distance = Vector2.Distance(p, shard.Start);
            float cost = Vector2.Distance(p, shard.Landmark.At) + Math.Max(16f - distance, 0) * 3
                + 8 * Math.Min(land.DepthAt(p.X, p.Y), 2f) + ways[i] * 0.12f;
            if (cost >= least) continue;
            bool clear = true;
            foreach (var s in land.Sinkers.All)
                if (Vector2.Distance(p, new(s.At.X, s.At.Z)) < s.Radius + 2f) clear = false;
            if (clear) (least, best) = (cost, p);
        }
        return new(Next(visit), best);
    }
}
