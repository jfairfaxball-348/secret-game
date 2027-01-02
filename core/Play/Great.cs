using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>Who rules a depth. There is one on a land that has nobody else, and whoever breaks it can go further down.</summary>
public abstract class Great(Kind kind, int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(kind, which, land, seen, fight, seed)
{
    /// <summary>It has to do with somebody.</summary>
    public abstract bool Engaged { get; }
    /// <summary>It is over for it, for good.</summary>
    public abstract bool Done { get; }
}
