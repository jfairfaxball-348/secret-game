using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;

namespace SecretGame.Core.Bots;

/// <summary>
/// Knows the ways on a land for bots that have to get somewhere, as somebody does who has been there for a while. It looks at the land again now and then, for that changes.
/// </summary>
public sealed class Scout(Land land)
{
    /// <summary>For how long what it knows holds, in steps of the land.</summary>
    private const int Holds = 300;
    private static readonly float[] Weights = [0f, 0.25f, 0.5f, 0.75f, 1f];

    private readonly Dictionary<int, (long Seen, Reach Reach)> _reaches = [];
    private readonly Dictionary<(int Class, int Place), (long Seen, Guide Guide)> _guides = [];

    /// <summary>What somebody of this weight can reach. Rather a little heavier than lighter, for the heavy get fewer places.</summary>
    public Reach For(float weight)
    {
        int of = 0;
        while (of < Weights.Length - 1 && Weights[of] < weight - 0.05f) of++;
        long now = land.Grid.Steps;
        if (_reaches.TryGetValue(of, out var known) && now - known.Seen < Holds) return known.Reach;
        var reach = new Reach(land.Grid, Weights[of]);
        _reaches[of] = (now, reach);
        return reach;
    }

    /// <summary>The way to a place from anywhere.</summary>
    public Guide To(Vector2 goal, float weight)
    {
        Reach reach = For(weight);
        var key = ((int)(reach.Weight * 4f), reach.At(goal));
        long now = land.Grid.Steps;
        if (_guides.TryGetValue(key, out var known) && now - known.Seen < Holds) return known.Guide;
        if (_guides.Count > 40) _guides.Clear();
        var guide = new Guide(reach, goal);
        _guides[key] = (now, guide);
        return guide;
    }

    /// <summary>How far it is from one place to another on foot. More than any way is if there is none.</summary>
    public float Far(Vector2 from, Vector2 to, float weight) => MathF.Min(To(to, weight).Far(from), 999f);
}
