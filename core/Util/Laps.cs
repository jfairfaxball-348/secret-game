using System.Diagnostics;

namespace SecretGame.Core.Util;

/// <summary>Adds up where the time of a frame goes, part by part. It costs next to nothing, so it is always on.</summary>
public sealed class Laps(params string[] names)
{
    private long _last;

    public string[] Names { get; } = names;

    /// <summary>What each part has taken since <see cref="Clear"/>, in milliseconds.</summary>
    public double[] Taken { get; } = new double[names.Length];

    public void Clear() => Array.Clear(Taken);

    public void Begin() => _last = Stopwatch.GetTimestamp();

    /// <summary>All the time since the last call belongs to this part.</summary>
    public void Lap(int part)
    {
        long now = Stopwatch.GetTimestamp();
        Taken[part] += (now - _last) * 1000.0 / Stopwatch.Frequency;
        _last = now;
    }
}
