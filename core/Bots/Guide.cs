using System.Numerics;
using SecretGame.Core.Lands;

namespace SecretGame.Core.Bots;

/// <summary>
/// The way to a place, worked out on a map of the whole land. A bot that only walks straight on is a fair judge of rough ground, but on a land with holes and bays in it that is no use. This is what
/// somebody would know who has seen the land from above.
/// </summary>
public sealed class Guide
{
    private readonly Reach _reach;
    private readonly float[] _ways;
    private readonly int[] _next;

    public Vector2 Goal { get; }

    public Guide(Reach reach, Vector2 goal)
    {
        (_reach, Goal) = (reach, goal);
        _ways = reach.Ways(reach.Near(goal, 6f), backwards: true, out _next);
    }

    /// <summary>How far it still is on foot, or infinite if there is no way.</summary>
    public float Far(Vector2 at) => _reach.Near(at) is var i && i >= 0 ? _ways[i] : float.PositiveInfinity;

    /// <summary>Where to go now from a place, as seen from there: as far along the way as one can go straight on. Whether one has to jump to get there.</summary>
    public Vector2 Toward(Vector2 at, out bool leaps)
    {
        leaps = false;
        int here = _reach.Near(at);
        if (here < 0 || _next[here] < 0) return Goal - at;
        int to = _next[here];
        if (Vector2.Distance(_reach.Middle(here), _reach.Middle(to)) > 1.5f * _reach.Apart)
        {
            leaps = Vector2.Distance(_reach.Middle(here), at) < 0.8f * _reach.Apart;
            return _reach.Middle(to) - at;
        }
        Vector2 best = _reach.Middle(to);
        for (int steps = 0; steps < 5 && _next[to] >= 0; steps++)
        {
            Vector2 from = _reach.Middle(to);
            to = _next[to];
            Vector2 there = _reach.Middle(to);
            if (Vector2.Distance(from, there) > 1.5f * _reach.Apart || !Free(at, there)) break;
            best = there;
        }
        return best - at;
    }

    /// <summary>Whether there is ground to stand on all the way.</summary>
    private bool Free(Vector2 from, Vector2 to)
    {
        int parts = (int)(Vector2.Distance(from, to) / (0.5f * _reach.Apart)) + 1;
        for (int k = 1; k < parts; k++) if (!_reach.Stands(_reach.At(Vector2.Lerp(from, to, k / (float)parts)))) return false;
        return true;
    }
}
