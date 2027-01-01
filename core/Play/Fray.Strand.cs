using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;

namespace SecretGame.Core.Play;

public sealed partial class Fray
{
    /// <summary>The lands that whoever is played has tied together. It goes with them.</summary>
    public Strand Strand { get; private set; } = new();
    public Tackle Tackle { get; } = new();
    /// <summary>What goes over the rim of the land underfoot.</summary>
    public Outfall Rim { get; } = new();
    /// <summary>For which state of the strand the land underfoot has been fed.</summary>
    private int _fed;
    /// <summary>The number of the land underfoot.</summary>
    public ulong Here => seed;
    public Land Land => land;
    /// <summary>Whether nobody steps the land right now. Whoever steps it on another thread says so, and only then are knots tied.</summary>
    public bool Still { get; set; } = true;
    /// <summary>Whether whoever is played looks at something that is not this land. Nothing goes on here meanwhile.</summary>
    public bool Within => who.Slope.Inside || Tackle.Open;
    /// <summary>Whether the first knot could be tied right here.</summary>
    public bool CanTie => Strand.All.Count == 0 && who.Exchange.Content >= Tackle.Weighs;

    /// <summary>Only while nobody steps the land.</summary>
    public void Take(Strand strand)
    {
        (Strand, _fed) = (strand, -1);
        Tackle.Arrive(strand, seed);
    }

    /// <summary>Between two steps of the land: what comes down on it follows the strand.</summary>
    private void Feed()
    {
        if (_fed == Strand.Changes) return;
        if (Strand.All.Count > 0 || _fed > 0) Strand.Feed(land, seed);
        _fed = Strand.Changes;
    }

    /// <summary>What goes over the rim here, and whether somebody goes with it.</summary>
    public Spill[] Spills => [.. Rim.Last.Select(s => s with { Sings = Silts.Sings(new(s.X, s.Y)) })];

    private void Hang()
    {
        // What goes over the rim here is known better than when it was tied.
        if (Strand.Find(seed) is var i && i >= 0 && Rim.Last.Length > 0) Strand.Measured(i, Strand.All[i] with { Steady = Spills });
        Tackle.Look();
    }

    /// <summary>Opens, closes and goes from one view to the other. The body waits exactly where we left it. Do not ask a second set of
    /// hands, or let a press here spend anything in the world outside. Returns whether the wish was for a view.</summary>
    public bool Inward(in Wish wish)
    {
        Slope slope = who.Slope;
        bool deep = slope.Total > 0;
        if ((wish.Pressed & Deeds.Depths) != 0)
        {
            if (slope.Inside) slope.Close(wish);
            else if (Tackle.Open) Tackle.Close(Strand, seed, wish);
            else if (!CanLook) return false;
            else if (Tackle.Last || !deep) Hang();
            else slope.Open(Origin.Original.Code);
            return true;
        }
        if (!Within) return false;
        if ((wish.Pressed & Deeds.Jump) != 0 && (Tackle.Open ? deep : slope.Rain == 0))
        {
            if (slope.Inside)
            {
                slope.Close(default);
                Hang();
            }
            else
            {
                Tackle.Close(Strand, seed, default);
                Tackle.Turn();
                slope.Open(Origin.Original.Code);
            }
            return true;
        }
        if (slope.Inside) slope.Step(wish);
        else Tackle.Step(wish, Strand, seed, land, who, Rim, Still);
        return true;
    }
}
