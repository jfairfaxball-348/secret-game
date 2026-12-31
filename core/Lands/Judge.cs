using System.Numerics;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Lands;

/// <summary>What is known about a land once it has been looked over.</summary>
/// <param name="Reached">How much of the ground that one can stand on can be reached from where one comes down, and left again to there, for somebody without weight, half full and full. Tops of pillars are not asked for.</param>
/// <param name="Wet">How much of it is under fluid.</param>
/// <param name="Deepest">The deepest place, in metres.</param>
/// <param name="Runs">How many m² of fluid are on their way somewhere.</param>
/// <param name="Relief">How far it is from the lowest to the highest about the thing that one is meant to notice.</param>
public readonly record struct Verdict((float Light, float Middle, float Heavy) Reached, float Wet, float Deepest, float Runs, float Relief)
{
    /// <summary>What is wrong with it, in a few words, or null if nothing is.</summary>
    public string? Wrong { get; init; }
}

/// <summary>Looks a land over: whether one can get about on it, whether its fluid has somewhere to go, and whether there is anything on it.</summary>
internal static class Judge
{
    /// <summary>So much of the ground has to be within reach. The heavy ones need not get everywhere, for they can let go of weight.</summary>
    private const float Light = 0.97f, Middle = 0.97f, Heavy = 0.92f, Deep = 5f;
    /// <summary>What an old land may have lost of that, and by how much more it may be under fluid and deeper.</summary>
    private const float Lost = 0.04f, Wetter = 0.05f, Deeper = 1f;

    public static Verdict Of(Shard shard, float mostWet, bool later)
    {
        FlowGrid grid = shard.Land.Grid;
        var reached = (Get(shard, 0f), Get(shard, 0.5f), Get(shard, 1f));
        float cell = grid.Settings.CellSize, area = cell * cell, all = 0f, wet = 0f, deepest = 0f, runs = 0f, low = 999f, high = -999f;
        for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                if (grid.Brink is { } brink && !brink.Is(x, y)) continue;
                int i = grid.At(x, y);
                float depth = grid.Depth[i];
                all += area;
                if (depth > 0.05f) wet += area;
                deepest = MathF.Max(deepest, depth);
                if (depth > 0.05f && grid.Speed[i] > 0.5f) runs += area;
                var at = new Vector2((x + 0.5f - 0.5f * grid.Width) * cell, (y + 0.5f - 0.5f * grid.Height) * cell);
                if (Vector2.Distance(at, shard.Landmark.At) < shard.Landmark.Radius) (low, high) = (MathF.Min(low, grid.Ground[i]), MathF.Max(high, grid.Ground[i]));
            }
        var verdict = new Verdict(reached, wet / all, deepest, runs, high - low);
        return verdict with { Wrong = Complain(shard, verdict, all, mostWet, later) };
    }

    private static string? Complain(Shard shard, in Verdict v, float all, float mostWet, bool later)
    {
        float lost = later ? Lost : 0f;
        if (all < 2000f) return "too small";
        if (float.IsNaN(shard.Start.X)) return "nowhere to begin";
        if (v.Reached.Light < Light - lost) return "not all within reach of the light";
        if (v.Reached.Middle < Middle - lost) return "not all within reach";
        if (v.Reached.Heavy < Heavy - lost) return "too little within reach of the heavy";
        if (v.Wet > mostWet + (later ? Wetter : 0f)) return "drowned";
        if (v.Wet < 0.03f || v.Runs < 30f) return "dry";
        if (v.Deepest > Deep + (later ? Deeper : 0f)) return "too deep";
        if (v.Relief < 3.5f) return "nothing to notice";
        if (!shard.Sounding && shard.Works.Select(w => w.Work).Distinct().Count() < 2) return "nothing to play with";
        return null;
    }

    /// <summary>How much of the ground can be reached from the beginning, and left again.</summary>
    private static float Get(Shard shard, float weight)
    {
        var reach = new Reach(shard.Land.Grid, weight);
        int start = float.IsNaN(shard.Start.X) ? -1 : reach.Near(shard.Start);
        if (start < 0) return 0f;
        int[] there = reach.From(start), back = reach.From(start, backwards: true);
        int all = 0, good = 0;
        for (int i = 0; i < there.Length; i++)
        {
            if (!reach.Is(i) || !reach.Stands(i)) continue;
            Vector2 at = reach.Middle(i);
            if (shard.Aloft.Any(a => Vector2.Distance(a.At, at) < a.Radius)) continue;
            all++;
            if (there[i] >= 0 && back[i] >= 0) good++;
        }
        return good / MathF.Max(all, 1f);
    }
}
