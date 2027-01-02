using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>Who rules a depth. There is one on a land that has nobody else, and whoever breaks it can go further down.</summary>
public abstract class Great(Kind kind, int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(kind, which, land, seen, fight, seed)
{
    /// <summary>It has to do with somebody.</summary>
    public abstract bool Engaged { get; }
    /// <summary>It is over for it, for good.</summary>
    public abstract bool Done { get; }

    /// <summary>A thing that flies about belongs to it, or to whoever is played, and does nothing to them.</summary>
    /// <param name="thing">The number of a sinker.</param>
    internal virtual bool Spares(int thing, int whom) => false;
    /// <summary>Whoever is played has struck such a thing. Returns whether it knows where that goes now.</summary>
    internal virtual bool Batted(int thing) => false;
    /// <summary>It has such a thing firmly enough for a sweep to ring off it.</summary>
    internal virtual bool Grasps(int thing) => false;
    /// <summary>Something has flown into it.</summary>
    internal virtual void Flung(int thing) { }
}
