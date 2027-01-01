using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Lands;

/// <summary>
/// The time that somebody was away for, to be looked at. The land goes through it once more from where they left it, with the same people and by the same steps, only as many of them between two pictures as
/// it takes. What comes of it has already been worked out once, and this is the same to the last bit, so whatever is known about the end is true when it gets there.
/// </summary>
public sealed class Lapse
{
    private readonly Tide.Town _town;

    /// <param name="place">As it was left. It is used up.</param>
    internal Lapse(Place place, double hours, Spare guest) => _town = new(place, hours, guest);

    /// <summary>How many steps it takes, how many of them are behind it, and how many should be by now. Whoever looks at it says that.</summary>
    public static int All => Tide.Alone;
    public int Done { get; private set; }
    public int Due { get; set; }
    public bool Over => Done >= All;

    /// <summary>Who lives there, as far as it has got. Not to be asked while a step is under way.</summary>
    public Silts Silts => _town.Silts;

    public void Step()
    {
        if (Over) return;
        _town.Step();
        Done++;
    }
}
