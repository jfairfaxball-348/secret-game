using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Lands;

/// <summary>A land that is tied to the strand. Everything here is known without opening its file. Nothing in it ever changes:
/// a slow thread can go on reading one that the hands have just replaced.</summary>
/// <param name="Knot">The weight that holds it there, in units. Whoever lets go of the land gets that back.</param>
public sealed record Mooring(ulong Seed, long Knot)
{
    /// <summary>How far it has been pushed to the right of the strand, in metres.</summary>
    public float Slide { get; init; }
    /// <summary>Something above it has changed since it was last looked at.</summary>
    public bool Due { get; init; }
    public Spill[] Steady { get; init; } = [];
    /// <summary>What had gone over each stretch of its rim when that was last counted, after how many steps, and which of its pots were gone.</summary>
    public long[] Counted { get; init; } = [];
    public long CountedAt { get; init; }
    public ulong Gone { get; init; }
    /// <summary>Where there is land, a bit for each of 32 by 32 squares.</summary>
    public uint[] Shape { get; init; } = [];
    public float Wide { get; init; } = 100f;

    private const int Side = 32;

    public static Mooring Of(Land land, ulong seed, long knot)
    {
        var shape = new uint[Side];
        float cell = land.Wide / Side;
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
                if (land.Inside((x + 0.5f - Side / 2) * cell, (y + 0.5f - Side / 2) * cell) > 1.3f) shape[y] |= 1u << x;
        return new Mooring(seed, knot) { Shape = shape, Wide = land.Wide }.Count(land);
    }

    public Mooring Count(Land land)
    {
        ulong gone = 0;
        for (int i = 0; i < land.Sinkers.All.Count; i++) if (land.Sinkers.All[i].Gone) gone |= 1UL << i;
        return this with { Counted = (long[])land.Grid.RimUnits.Clone(), CountedAt = land.Grid.Steps, Gone = gone };
    }

    /// <summary>Whether something that comes down there meets this land.</summary>
    public bool Under(Vector2 at)
    {
        int x = (int)MathF.Floor(at.X / Wide * Side) + Side / 2, y = (int)MathF.Floor(at.Y / Wide * Side) + Side / 2;
        return (uint)x < Side && (uint)y < Side && (Shape[y] & (1u << x)) != 0;
    }

    /// <summary>Where that which runs down along the thread comes down on it: below the knot, or as near to that as there is ground all around.</summary>
    public Vector2? Knotted
    {
        get
        {
            float cell = Wide / Side, least = float.MaxValue;
            Vector2? best = null;
            for (int y = 1; y < Side - 1; y++)
            {
                uint all = Shape[y] & (Shape[y] << 1) & (Shape[y] >> 1) & Shape[y - 1] & Shape[y + 1];
                for (int x = 1; x < Side - 1; x++)
                {
                    if ((all & (1u << x)) == 0) continue;
                    var at = new Vector2((x + 0.5f - Side / 2) * cell, (y + 0.5f - Side / 2) * cell);
                    float far = Vector2.DistanceSquared(at, new(-Slide, 0f));
                    if (far < least) (least, best) = (far, at);
                }
            }
            return best;
        }
    }

    internal static Mooring Keep(Fields s, Mooring? m)
    {
        ulong seed = s.Value(m?.Seed ?? 0);
        long knot = s.Value(m?.Knot ?? 0);
        float slide = s.Value(m?.Slide ?? 0f), wide = s.Value(m?.Wide ?? 0f);
        bool due = s.Value(m?.Due ?? false);
        long at = s.Value(m?.CountedAt ?? 0);
        ulong gone = s.Value(m?.Gone ?? 0);
        long[] counted = m?.Counted ?? new long[s.Count(0, 1024)];
        if (!s.Reading) s.Value(counted.Length);
        for (int i = 0; i < counted.Length; i++) counted[i] = s.Value(counted[i]);
        uint[] shape = m?.Shape ?? new uint[Side];
        for (int i = 0; i < Side; i++) shape[i] = (uint)s.Value((int)shape[i]);
        List<Spill> steady = [.. m?.Steady ?? []];
        s.List(steady, a => Outfall.Keep(s, a));
        if (knot < 0 || !(MathF.Abs(slide) <= Strand.Far) || !(wide > 1f) || steady.Any(a => a.Units < 0 || a.Silt < 0))
            throw new InvalidDataException("Bad mooring.");
        return s.Reading ? new Mooring(seed, knot) { Slide = slide, Due = due, Steady = [.. steady], Counted = counted, CountedAt = at, Gone = gone, Shape = shape, Wide = wide } : m!;
    }
}

/// <summary>
/// The lands that somebody has tied one below the other. What leaves the rim of one is drawn in towards the strand on its way, and comes down on the next that is
/// in its way. Its order, and how far each has been pushed aside, decide what that is. A little of it gets to the thread itself, and runs down along that to whatever hangs there next.
/// </summary>
public sealed class Strand
{
    public const int Most = 12, MostFalls = 8;
    /// <summary>How far a land can be pushed aside, and what is left of a distance from the strand after the fall from one to the next.</summary>
    public const float Far = 42f, Draws = 0.6f;
    /// <summary>One part in so many runs down along the thread.</summary>
    public const int Clings = 16;

    public List<Mooring> All { get; } = [];
    /// <summary>Where the loose thread leads: the number of one of these lands, or 0.</summary>
    public ulong Way { get; private set; }
    /// <summary>Counts every change, for whoever has worked something out from it.</summary>
    public int Changes { get; private set; }

    public int Find(ulong seed) => All.FindIndex(m => m.Seed == seed);

    public Strand Copy()
    {
        var other = new Strand { Way = Way, Changes = Changes };
        other.All.AddRange(All);
        return other;
    }

    /// <summary>Everything from here down gets something else from above than it did.</summary>
    private void Stir(int from)
    {
        for (int i = Math.Max(0, from); i < All.Count; i++) All[i] = All[i] with { Due = true };
        Changes++;
    }

    /// <summary>Ties a land in below another, or at the very top.</summary>
    public bool Tie(Mooring land, int below)
    {
        if (All.Count >= Most || Find(land.Seed) >= 0) return false;
        int at = Math.Clamp(below + 1, 0, All.Count);
        All.Insert(at, land);
        Stir(at);
        return true;
    }

    /// <summary>From now on the loose thread leads to that land.</summary>
    public void Lead(ulong seed)
    {
        if (Way == seed) return;
        Way = seed;
        Changes++;
    }

    public long Loosen(int which)
    {
        long knot = All[which].Knot;
        if (Way == All[which].Seed) Way = 0;
        All.RemoveAt(which);
        Stir(which);
        return knot;
    }

    /// <summary>Changes places with the next one below. Returns whether there was one.</summary>
    public bool Swap(int which)
    {
        if (which < 0 || which + 1 >= All.Count) return false;
        (All[which], All[which + 1]) = (All[which + 1], All[which]);
        Stir(which);
        return true;
    }

    public void Push(int which, float by)
    {
        float to = Math.Clamp(All[which].Slide + by, -Far, Far);
        if (to == All[which].Slide) return;
        All[which] = All[which] with { Slide = to };
        Stir(which);
    }

    /// <summary>The slow thread has been through with them. Whoever was changed meanwhile keeps the change, and waits for the next time.</summary>
    /// <param name="only">Those that it got through with. All others are as they were, but may have to go on for what has become of these. Null for all.</param>
    public void Renew(Strand seen, ICollection<ulong>? only = null)
    {
        bool same = seen.Changes == Changes;
        foreach (Mooring m in seen.All)
        {
            int i = Find(m.Seed);
            if (i < 0) continue;
            if (only?.Contains(m.Seed) == false) All[i] = All[i] with { Due = All[i].Due || m.Due };
            else All[i] = m with { Slide = All[i].Slide, Knot = All[i].Knot, Due = same ? m.Due : All[i].Due };
        }
        Changes++;
    }

    /// <summary>Somebody has just left one of these lands, and it is not as it was. Everything below it may feel that.</summary>
    public void Left(ulong seed)
    {
        if (Find(seed) is var which && which >= 0) Stir(which);
    }

    /// <summary>The first that has to be looked at again, or -1.</summary>
    public int FirstDue => All.FindIndex(m => m.Due);

    public void Measured(int which, Mooring now) => All[which] = now;

    /// <summary>Follows something that leaves a land there until it meets another one. Returns which and where, or -1.</summary>
    public (int Which, Vector2 At) Below(int from, Vector2 at)
    {
        Vector2 off = at + new Vector2(All[from].Slide, 0f);
        for (int k = from + 1; k < All.Count; k++)
        {
            off *= Draws;
            Vector2 there = off - new Vector2(All[k].Slide, 0f);
            if (All[k].Under(there)) return (k, there);
        }
        return (-1, off);
    }

    /// <summary>What comes down on one of them, out of everything that the others let go of.</summary>
    public List<Fall> On(int which, Func<int, IReadOnlyList<Spill>>? of = null)
    {
        List<(Vector2 At, Spill What)> come = [];
        long runs = 0;
        for (int j = 0; j < which; j++)
            foreach (Spill spill in of?.Invoke(j) ?? All[j].Steady)
            {
                long clings = spill.Units / Clings;
                if (j + 1 == which) runs += clings;
                if (Below(j, new(spill.X, spill.Y)) is var (to, at) && to == which) come.Add((at, spill with { Units = spill.Units - clings }));
            }
        if (runs > 0 && All[which].Knotted is { } foot) come.Add((foot, new Spill(foot.X, foot.Y, runs, 0, false)));
        // The strongest decide where. All others join the one that is nearest, and nothing is left out.
        come.Sort((a, b) => a.What.Units != b.What.Units ? b.What.Units.CompareTo(a.What.Units) : a.At.X != b.At.X ? a.At.X.CompareTo(b.At.X) : a.At.Y.CompareTo(b.At.Y));
        List<(Vector2 At, long Units, long Silt, bool Sings)> falls = [];
        foreach (var (at, what) in come)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < falls.Count; i++)
                if (Vector2.Distance(falls[i].At, at) is var far && far < least) (best, least) = (i, far);
            if (best < 0 || least > 5.5f && falls.Count < MostFalls) falls.Add((at, what.Units, what.Silt, what.Sings));
            else falls[best] = (falls[best].At, falls[best].Units + what.Units, falls[best].Silt + what.Silt, falls[best].Sings || what.Sings);
        }
        return [.. falls.Where(f => f.Units > 0).Select(f => new Fall(f.At.X, f.At.Y, Wide(f.Units), f.Units, f.Silt, f.Sings))];
    }

    private static float Wide(long units) => Math.Clamp(0.8f + 0.9f * MathF.Sqrt(units / 3.0e6f), 0.8f, 2.6f);

    /// <summary>Lets come down on a land what the strand says, if it hangs there. Only between two of its steps.</summary>
    public void Feed(Land land, ulong seed)
    {
        land.Falls.Clear();
        if (Find(seed) is var which && which >= 0) land.Falls.AddRange(On(which));
    }

    public byte[] Save() => Fields.Write(Keep);

    public static Strand Load(byte[]? bytes)
    {
        var strand = new Strand();
        if (bytes is { Length: > 0 }) Fields.Read(bytes, strand.Keep);
        return strand;
    }

    private void Keep(Fields s)
    {
        Way = s.Value(Way);
        Changes = s.Value(Changes);
        s.List(All, m => Mooring.Keep(s, s.Reading ? null : m));
        if (All.Count > Most || All.DistinctBy(m => m.Seed).Count() != All.Count) throw new InvalidDataException("Bad strand.");
    }
}
