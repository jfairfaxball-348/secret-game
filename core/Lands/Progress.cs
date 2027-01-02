namespace SecretGame.Core.Lands;

/// <summary>How far down. Each has a light, lands and inhabitants of its own, and one rule that is another than above.</summary>
public enum Depth
{
    Half,
    /// <summary>Weight leans towards weight here. See <see cref="Flow.FlowGrid.Leans"/>.</summary>
    Quarter,
}

/// <summary>How far somebody has got on the way down. The usual value is that of a beginning.</summary>
/// <param name="Broken">How many of the great ones have let go of what they held.</param>
/// <param name="Next">From which departure on the next of them can be fallen to, or 0 for <see cref="Voyage.FirstOffer"/>.</param>
/// <param name="Since">The first departure from which the lands of the lower depth are its own. A book from before there were any may be in the middle of a fall to others.</param>
/// <param name="Peopled">Whether anybody has been seen to live somewhere. From then on they get up wherever it is quiet.</param>
public readonly record struct Progress(int Broken = 0, int Next = 0, int Since = 0, bool Peopled = false)
{
    /// <summary>So many lands of the lower depth are passed at least before its great one can be fallen to.</summary>
    public const int Lower = 5;

    public int Offered => Next > 0 ? Next : Voyage.FirstOffer;
    /// <summary>Where lands that nobody has seen yet lie.</summary>
    public Depth Depth => Broken > 0 ? Depth.Quarter : Depth.Half;
    /// <summary>Below the second of them lies nothing but what one knows already, and somebody lives there.</summary>
    public bool Turns => Broken > 1 && !Peopled;

    /// <summary>As it is when one leaves the land of the great one of this depth, and has broken it.</summary>
    public Progress Break(int departure) => this with { Broken = Broken + 1, Next = departure + Lower, Since = Broken == 0 ? departure : Since };
}
