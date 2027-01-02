using System.Numerics;
using System.Runtime.InteropServices;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>Something heavy that draws whatever is lighter: a vessel, or somebody.</summary>
/// <param name="Who">The number of a foe, <see cref="Fray.Player"/>, or <see cref="Lodes.Vessels"/> and the number of a sinker.</param>
/// <param name="At">Its middle.</param>
/// <param name="Much">What is in it, in m³.</param>
public readonly record struct Lode(int Who, Vector3 At, Vector3 Speed, float Wide, float Much);

/// <summary>
/// All that is heavy on a land where weight leans towards weight, as it is seen in this step, and how that draws everybody. Above there is none, and nothing here does anything.
/// It is found anew before every step, so there is nothing to save.
/// </summary>
public sealed class Lodes
{
    /// <summary>From this number on they are sinkers.</summary>
    public const int Vessels = 1000;
    /// <summary>How hard a lake draws for every metre in a metre that fluid would run to it, in m/s².</summary>
    private const float Lakes = 26f;

    private readonly List<Lode> _all = [];
    private SeenLand? _seen;

    public bool Any => _seen != null;
    public ReadOnlySpan<Lode> All => CollectionsMarshal.AsSpan(_all);

    /// <summary>Only what stands about, for a land with nobody on it.</summary>
    public void Find(SeenLand seen)
    {
        _all.Clear();
        _seen = seen.Leans > 0f ? seen : null;
        if (_seen != null) Vessel(seen);
    }

    private void Vessel(SeenLand seen)
    {
        for (int k = 0; k < seen.Sinkers; k++)
        {
            SeenSinker s = seen.SinkerAt(k);
            if (!s.Gone) Add(new Lode(Vessels + k, s.At + new Vector3(0f, 0.5f * s.Tall, 0f), s.Speed, s.Radius, seen.HeldAt(k, s.Full)));
        }
    }

    internal void Find(Fray fray, SeenLand seen)
    {
        _all.Clear();
        _seen = seen.Leans > 0f ? seen : null;
        if (_seen == null) return;
        Somebody who = fray.Who;
        if (!fray.Lost && !fray.Dropped) Add(new Lode(Fray.Player, who.Body.At + new Vector3(0f, 0.9f, 0f), who.Body.Speed, Somebody.Wide, who.Exchange.Content));
        // Those who lie in the ground as well. Iron knows where they are.
        foreach (Foe foe in fray.Foes) if (foe.There && !foe.Drops) Add(new Lode(foe.Which, foe.Middle, foe.Bulk.Speed, foe.Wide, foe.Exchange.Content * foe.Draws));
        Vessel(seen);
    }

    private void Add(in Lode lode)
    {
        if (lode.Much > Leaning.Least) _all.Add(lode);
    }

    /// <summary>How hard somebody is drawn, and which way, in m/s².</summary>
    /// <param name="middle">Their middle.</param>
    /// <param name="own">What is in them, in m³.</param>
    /// <param name="who">Their number. Nobody draws themselves.</param>
    public Vector3 On(Vector3 middle, Vector3 speed, float own, float wide, int who)
    {
        if (_seen == null) return Vector3.Zero;
        Vector3 sum = Vector3.Zero;
        foreach (ref readonly Lode lode in All)
            if (lode.Who != who) sum += Leaning.Draws(lode.At - middle, speed - lode.Speed, own, lode.Much, lode.Wide + wide);
        // A lake draws as well, the less the higher they are above it.
        Vector2 down = _seen.LeanAt(middle.X, middle.Z);
        float high = MathF.Max(middle.Y - _seen.GroundAt(middle.X, middle.Z), 0f), heeds = Lakes * 30f / (own + 30f) / (1f + high * high / 60f);
        return (sum + new Vector3(down.X, 0f, down.Y) * heeds) * _seen.Leans;
    }

    /// <summary>Whatever draws hardest at a place, if it is not one of two.</summary>
    /// <param name="own">What is in whoever asks.</param>
    public Lode? Heaviest(Vector3 middle, float own, int but, int or = Fray.Nobody, float most = 999f)
    {
        Lode? best = null;
        float hard = 0.05f;
        foreach (ref readonly Lode lode in All)
        {
            float away = (lode.At - middle).Length() - lode.Wide;
            if (lode.Who == but || lode.Who == or || away > most || Leaning.Force(own, lode.Much, away) is var force && force <= hard) continue;
            (best, hard) = (lode, Leaning.Force(own, lode.Much, away));
        }
        return best;
    }

    /// <summary>One of them by number, if it is still there and heavy enough.</summary>
    public Lode? Of(int who)
    {
        foreach (ref readonly Lode lode in All) if (lode.Who == who) return lode;
        return null;
    }

    /// <summary>
    /// How somebody who stands is moved by what draws them, in m/s. A little of it feet can hold, and with much in them they hold anything. Nobody is drawn over an edge in this way.
    /// </summary>
    public static Vector2 Drift(Vector3 pull, float weight, IGround ground, Vector3 at)
    {
        const float holds = 1.8f, gives = 0.24f, most = 2.3f;
        var level = new Vector2(pull.X, pull.Z);
        float hard = level.Length();
        if (hard <= holds) return Vector2.Zero;
        Vector2 way = level / hard;
        var soon = new Vector2(at.X, at.Z) + way * 0.7f;
        if (!ground.Has(soon.X, soon.Y) || at.Y - ground.GroundAt(soon.X, soon.Y) - ground.DepthAt(soon.X, soon.Y) > 1.2f) return Vector2.Zero;
        return way * (MathF.Min((hard - holds) * gives, most) * (1f - weight));
    }
}
