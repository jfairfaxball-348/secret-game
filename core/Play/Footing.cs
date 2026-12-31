using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// A land as it is for somebody who stands at a certain height: the ground, and the tops of all sinkers that are not above their feet. Those that are
/// higher are in the way instead, and <see cref="Somebody"/> runs into them. Everybody needs one of their own, and has to say where they are
/// before each step.
/// </summary>
public sealed class Footing(SeenLand land) : IGround
{
    /// <summary>What is no higher than this over the feet can be stepped on.</summary>
    public const float Step = 0.5f;
    /// <summary>Sinkers further away than that need not be asked.</summary>
    private const float Near = 15f;

    private readonly (int Which, SeenSinker As)[] _near = new (int, SeenSinker)[12];
    private int _many;
    private float _feet;

    public SeenLand Land => land;
    internal Sounder? Root { get; set; }

    /// <summary>All sinkers close by, with their numbers.</summary>
    public ReadOnlySpan<(int Which, SeenSinker As)> Around => _near.AsSpan(0, _many);

    /// <summary>Call before every step of whoever stands there.</summary>
    public void Look(Vector3 at)
    {
        (_many, _feet) = (0, at.Y);
        for (int k = 0; k < land.Sinkers && _many < _near.Length; k++)
        {
            SeenSinker s = land.SinkerAt(k);
            float dx = s.At.X - at.X, dz = s.At.Z - at.Z;
            if (!s.Gone && dx * dx + dz * dz < Near * Near) _near[_many++] = (k, s);
        }
    }

    /// <summary>The place in <see cref="Around"/> of the highest sinker at a place that somebody at this height can stand on, or -1.</summary>
    private int Under(float x, float z, out float top)
    {
        int best = -1;
        top = float.MinValue;
        for (int i = 0; i < _many; i++)
        {
            SeenSinker s = _near[i].As;
            float dx = x - s.At.X, dz = z - s.At.Z, wide = s.Radius * Sinker.Narrow;
            if (dx * dx + dz * dz > wide * wide) continue;
            float high = s.TopAt(dx, dz);
            if (high <= _feet + Step && high > top) (best, top) = (i, high);
        }
        if (best >= 0 && land.Has(x, z) && land.GroundAt(x, z) >= top) best = -1;
        return best;
    }

    /// <summary>The number of the sinker that somebody would stand on there, or -1 if it is the land.</summary>
    public int On(float x, float z) => Under(x, z, out _) is var i && i >= 0 ? _near[i].Which : -1;

    public bool Has(float x, float z) => land.Has(x, z) || Under(x, z, out _) >= 0;

    // Hard shoulders. A hollow one can stand on the clay, but cannot push it away.
    private float Stone(float x, float z)
    {
        float high = Root?.Ledge(x, z) ?? 0f;
        for (int i = 0; i < land.Remains.Count; i++)
        {
            var at = land.Remains[i].At;
            float dx = x - at.X, dz = z - at.Z;
            float radius2 = dx * dx + dz * dz;
            if (radius2 < 0.22f) high = MathF.Max(high, MathF.Min(1.22f, 8f * (0.22f - radius2)));
        }
        return high;
    }

    public float GroundAt(float x, float z)
    {
        bool on = Under(x, z, out float top) >= 0;
        if (Root == null && land.Remains.Count == 0) return on ? top : land.GroundAt(x, z);
        float high = land.GroundAt(x, z) + Stone(x, z);
        return on ? MathF.Max(high, top) : high;
    }

    public float DepthAt(float x, float z)
    {
        float depth = land.DepthAt(x, z);
        if (depth <= 0f) return 0f;
        float here = depth - Stone(x, z);
        if (Under(x, z, out float top) >= 0) here = MathF.Min(here, land.GroundAt(x, z) + depth - top);
        return MathF.Max(here, 0f);
    }

    public Vector2 FlowAt(float x, float z) => land.FlowAt(x, z);

    public Vector2 Inwards(float x, float z) => land.Inwards(x, z);

    public Vector3 MovesAt(float x, float z) => Under(x, z, out _) is var i && i >= 0 ? _near[i].As.Speed : default;

    public Vector2 Feels(Vector2 from, Vector2 to)
    {
        int i = Under(from.X, from.Y, out _);
        if (i < 0) return to;
        SeenSinker s = _near[i].As;
        var middle = new Vector2(s.At.X, s.At.Z);
        Vector2 off = to - middle;
        float far = off.Length(), most = s.Radius * Sinker.Narrow * 0.98f;
        return far <= most ? to : middle + off * (most / far);
    }
}
