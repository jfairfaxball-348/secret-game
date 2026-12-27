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
    private const int Between = 4;

    /// <summary>What somebody sees who has never seen any: a land that one understands at a glance.</summary>
    private static readonly Form[] First = [Form.Stair, Form.Bowl, Form.Slab, Form.Shell];

    private readonly List<Form> _forms = [];

    /// <summary>What the land with this number is made from. The first is 0.</summary>
    public (ulong Seed, Form Form) this[int which]
    {
        get
        {
            while (_forms.Count <= which) Shuffle();
            return (Rng.For(seed, $"land {which}").NextULong(), _forms[which]);
        }
    }

    /// <summary>All forms once more, in another order.</summary>
    private void Shuffle()
    {
        Rng rng = Rng.For(seed, $"round {_forms.Count / LandMaker.Forms}");
        List<Form> left = [.. Enum.GetValues<Form>()];
        for (int k = 0; k < LandMaker.Forms; k++)
        {
            Form[] may = _forms.Count == 0 ? First : [.. left.Where(f => _forms.LastIndexOf(f) is var last && (last < 0 || _forms.Count - last > Between))];
            Form next = may[rng.Next(may.Length)];
            left.Remove(next);
            _forms.Add(next);
        }
    }
}
