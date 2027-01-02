using SecretGame.Core.Util;

namespace SecretGame.Core.Lands;

/// <summary>
/// In which order lands come. A number decides that as well. Every form comes once before any comes again, and none of those that were last is among the next few, so that whoever goes on always sees
/// something else than what they have just left.
/// </summary>
public sealed class Voyage(ulong seed)
{
    /// <summary>Whoever goes on comes out of the haze this high above the place where they are to land, as fast as anybody falls with what they carry.</summary>
    public const float High = 62f;

    /// <summary>So many lands lie between two of the same form at least.</summary>
    // Two consecutive groups of three must have no form in common.
    private const int Between = 5;

    /// <summary>The three seen below a departing traveller, left to right. The first departure is 0.</summary>
    public (ulong Seed, Form Form) Below(int departure, int side) => this[1 + 3 * departure + side];

    /// <summary>The same for somebody who may have got further down. Every depth counts its own lands, and begins with those that are easiest to read.</summary>
    public (ulong Seed, Form Form) Below(int departure, int side, in Progress went) =>
        went.Depth == Depth.Half || departure < went.Since ? Below(departure, side) : Lower(3 * (departure - went.Since) + side);

    /// <summary>One after the other, for whoever does not choose. Somebody may also begin further down, on the stage.</summary>
    public (ulong Seed, Form Form) One(int which, Depth depth) => depth == Depth.Half ? this[which]
        : which > 0 ? Lower(which) : (Rng.For(seed, "begins below").NextULong(), FirstBelow[(int)(seed % (ulong)FirstBelow.Length)]);

    /// <summary>What a land of Quarter with this number is made from. The first is 0.</summary>
    public (ulong Seed, Form Form) Lower(int which)
    {
        while (_laid.Count <= which) Lay();
        return (Rng.For(seed, $"lower land {which}").NextULong(), _laid[which]);
    }

    /// <summary>
    /// The next three of Quarter, left to right. There are only a few forms down there, so whoever always falls to the same side would soon come to one that they know. Of all ways to lay the three out, this
    /// takes the one in which that is longest ago on every side. Of the very first three, the one that is easiest to read lies in the middle, where whoever does nothing comes down.
    /// </summary>
    private void Lay()
    {
        int from = _laid.Count;
        while (_lower.Count < from + 3) Shuffle(_lower, LandMaker.Quarter, FirstBelow, "lower round");
        int Ago(int which, int side)
        {
            for (int k = from + side - 3; k >= 0; k -= 3) if (_laid[k] == _lower[from + which]) return (from + side - k) / 3;
            return LandMaker.Quarter.Length;
        }
        int[] best = Ways[0];
        int most = -1;
        foreach (int[] way in Ways)
        {
            int[] ago = [Ago(way[0], 0), Ago(way[1], 1), Ago(way[2], 2)];
            if (100 * ago.Min() + ago.Sum() is var worth && worth > most) (most, best) = (worth, way);
        }
        foreach (int which in best) _laid.Add(_lower[from + which]);
    }

    private static readonly int[][] Ways = [[1, 0, 2], [0, 1, 2], [2, 0, 1], [1, 2, 0], [0, 2, 1], [2, 1, 0]];

    // Keep the unchosen lands in their old positions. Until the foot parts
    // one can keep passing the same, twice-pierced bowl in the middle.
    public const int FirstOffer = 5;
    public ulong SoundingSeed { get; } = Rng.For(seed, "one sounding").NextULong();
    /// <summary>The land of the great one of Quarter.</summary>
    public ulong MoonsSeed { get; } = Rng.For(seed, "one with moons").NextULong();
    public ulong Great(Depth depth) => depth == Depth.Half ? SoundingSeed : MoonsSeed;
    /// <summary>Whether the great one that is next can be fallen to from there.</summary>
    public bool Offers(int departure, ulong from, in Progress went) =>
        went.Broken <= (int)went.Depth && departure >= went.Offered && from != Great(went.Depth);

    /// <summary>Everything in the air depends on where one came from, even when the lands ahead are the same.</summary>
    public static ulong Air(ulong from) => Rng.For(from, "through the air").NextULong();

    /// <summary>The first opens wide enough to see all three. The long ones are rare and never two in a row.</summary>
    public float Distance(int departure)
    {
        if (departure == 0) return 1200f;
        Rng rng = Rng.For(seed, $"depth {departure}");
        if (departure % 3 == 2 && rng.Chance(0.4f)) return 2880f;
        return 1200f + 120f * rng.Next(5);
    }

    /// <summary>What somebody sees who has never seen any: a land that one understands at a glance.</summary>
    private static readonly Form[] First = [Form.Stair, Form.Bowl, Form.Slab, Form.Shell];
    /// <summary>And what they see first of Quarter: where something heavy stands in the middle, and everything else goes by that.</summary>
    private static readonly Form[] FirstBelow = [Form.Rings, Form.Whorl, Form.Pocks];

    private readonly List<Form> _forms = [], _lower = [], _laid = [];

    /// <summary>What the land with this number is made from. The first is 0.</summary>
    public (ulong Seed, Form Form) this[int which]
    {
        get
        {
            while (_forms.Count <= which) Shuffle(_forms, LandMaker.Half, First, "round");
            return (Rng.For(seed, $"land {which}").NextULong(), _forms[which]);
        }
    }

    /// <summary>All forms of a depth once more, in another order.</summary>
    private void Shuffle(List<Form> order, Form[] all, Form[] first, string round)
    {
        Rng rng = Rng.For(seed, $"{round} {order.Count / all.Length}");
        List<Form> left = [.. all];
        for (int k = 0; k < all.Length; k++)
        {
            Form[] may = order.Count == 0 ? first : [.. left.Where(f => order.LastIndexOf(f) is var last && (last < 0 || order.Count - last > Between))];
            Form next = may[rng.Next(may.Length)];
            left.Remove(next);
            order.Add(next);
        }
    }
}
