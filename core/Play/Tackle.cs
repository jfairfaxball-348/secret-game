using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

/// <summary>
/// The hands of whoever is played on the <see cref="Lands.Strand"/>, as long as they look at it. The land underfoot has a place in the row even before it is tied. There it can be
/// moved like all others, but it is only a guest.
/// </summary>
public sealed class Tackle
{
    /// <summary>So many steps of the body one has to hold on, to tie a land or to let go of it.</summary>
    public const int Ties = 96;
    /// <summary>What a knot weighs, in m³. Whoever lets go of the land has that back.</summary>
    public const float Weighs = 5f;
    /// <summary>How fast a land is pushed aside, in m/s.</summary>
    private const float Runs = 14f;
    /// <summary>After how many steps the choice goes on by itself, at first and then.</summary>
    private const int Waits = 50, Goes = 20;

    public bool Open { get; private set; }
    /// <summary>Whether this was looked at last, and not the inside.</summary>
    public bool Last { get; private set; }
    /// <summary>Which row is chosen, from the top.</summary>
    public int At { get; private set; }
    /// <summary>How many lands are above the guest, and how far it is aside.</summary>
    public int Place { get; private set; }
    public float Slide { get; private set; }
    /// <summary>For how many steps one has held on: above zero to tie, below to let go.</summary>
    public int Holds { get; private set; }
    /// <summary>Counts the knots that were tied, loosened and exchanged, for whoever shows or plays that.</summary>
    public int Tied { get; private set; }
    public int Loosened { get; private set; }
    public int Swapped { get; private set; }
    private int _way, _wait;
    private bool _free = true, _back;

    /// <summary>In which row the guest stands, or -1 if the land underfoot is tied.</summary>
    public int Guest(Strand strand, ulong here) => strand.Find(here) < 0 ? Math.Clamp(Place, 0, strand.All.Count) : -1;
    public int Rows(Strand strand, ulong here) => strand.All.Count + (strand.Find(here) < 0 ? 1 : 0);
    /// <summary>Which land of the strand is in that row, or -1 for the guest.</summary>
    public int Which(Strand strand, ulong here, int row)
    {
        int guest = Guest(strand, here);
        return guest < 0 || row < guest ? row : row == guest ? -1 : row - 1;
    }

    internal void Arrive(Strand strand, ulong here)
    {
        (Open, Holds, _way, _wait, _free, _back, Slide, Place) = (false, 0, 0, 0, true, false, 0f, strand.All.Count);
        At = strand.Find(here) is var i && i >= 0 ? i : Place;
    }

    internal void Look()
    {
        (Open, Last, Holds, _way, _wait, _free) = (true, true, 0, 0, 0, false);
    }

    /// <summary>The loose thread leads to whatever was chosen. From the land underfoot it leads nowhere, and falls as it always did.</summary>
    internal void Close(Strand strand, ulong here, in Wish wish)
    {
        int which = Which(strand, here, At);
        strand.Lead(which >= 0 && strand.All[which].Seed != here ? strand.All[which].Seed : 0);
        (Open, Holds, _back) = (false, 0, Held(wish));
    }

    /// <summary>The inside is looked at from now on.</summary>
    internal void Turn() => Last = false;

    private static bool Held(in Wish wish) => wish.Pour > 0 || wish.Draw > 0 || (wish.Held & (Deeds.Strike | Deeds.Heavy | Deeds.Jump)) != 0;

    public bool Returning => _back;

    /// <summary>What is still held down when one returns does nothing outside until it has been let go.</summary>
    internal Wish Outside(in Wish wish)
    {
        if (!_back) return wish;
        _back = Held(wish);
        return _back ? wish with { Pour = 0, Draw = 0, Held = wish.Held & ~Deeds.Jump, Pressed = wish.Pressed & ~(Deeds.Heavy | Deeds.Strike | Deeds.Jump) } : wish;
    }

    /// <summary>One step of the body. Up is up here, and nothing goes by where one looks.</summary>
    /// <param name="still">Whether nobody is at work on the land right now. Nothing that has weight changes hands otherwise.</param>
    internal void Step(in Wish wish, Strand strand, ulong here, Land land, Somebody who, Outfall rim, bool still)
    {
        int rows = Rows(strand, here), guest = Guest(strand, here);
        At = Math.Clamp(At, 0, rows - 1);
        float up = MathF.Abs(wish.Move.Y), aside = MathF.Abs(wish.Move.X);
        int way = up > 0.5f && up > aside ? wish.Move.Y > 0f ? -1 : 1 : 0;
        if (way == 0) (_way, _wait) = (0, 0);
        else if (way != _way || --_wait <= 0)
        {
            (_wait, _way) = (way != _way ? Waits : Goes, way);
            int to = Math.Clamp(At + way, 0, rows - 1);
            if (to != At) (At, Holds) = (to, 0);
        }
        int which = Which(strand, here, At);
        if (way == 0 && aside > 0.3f)
        {
            float by = wish.Move.X * Runs * Body.StepSeconds;
            if (which < 0) Slide = Math.Clamp(Slide + by, -Strand.Far, Strand.Far);
            else strand.Push(which, by);
        }
        if ((wish.Pressed & Deeds.Strike) != 0 && rows > 1)
        {
            // The last one has nothing below it, and changes places with the one above.
            int upper = At + 1 < rows ? At : At - 1;
            if (guest == upper || guest == upper + 1) Place = guest == upper ? upper + 1 : upper;
            else strand.Swap(Which(strand, here, upper));
            At = At == upper ? upper + 1 : upper;
            Holds = 0;
            Swapped++;
            which = Which(strand, here, At);
        }
        bool pours = wish.Pour > 0.3f, draws = !pours && wish.Draw > 0.3f;
        if (!pours && !draws) (_free, Holds) = (true, 0);
        if (!_free || !pours && !draws) return;
        Exchange vessel = who.Exchange;
        long knot = land.Grid.UnitsOf(Weighs);
        if (pours ? which >= 0 || strand.All.Count >= Strand.Most || vessel.Carried < knot : which < 0)
        {
            Holds = 0;
            return;
        }
        Holds = pours ? Math.Min(Math.Max(Holds, 0) + 1, Ties) : Math.Max(Math.Min(Holds, 0) - 1, -Ties);
        if (Math.Abs(Holds) < Ties || !still) return;
        (_free, Holds) = (false, 0);
        if (pours)
        {
            vessel.Pass(-knot);
            strand.Tie(Mooring.Of(land, here, knot) with { Slide = Slide, Steady = rim.Last }, Place - 1);
            Tied++;
            return;
        }
        Mooring gone = strand.All[which];
        long back = strand.Loosen(which), fits = Math.Min(back, vessel.Capacity - vessel.Carried);
        vessel.Pass(fits);
        // What there is no room for runs down whoever it is, and stays on this land.
        if (back > fits) land.Flights.Throw(who.Body.At + new Vector3(0f, 2.2f, 0f), new Vector3(0f, 1f, 0f), 1.2f, back - fits);
        if (gone.Seed == here) (Place, Slide) = (which, gone.Slide);
        else if (guest > which) Place--;
        At = Math.Clamp(At, 0, Rows(strand, here) - 1);
        Loosened++;
    }

    internal void Keep(Fields s)
    {
        Open = s.Value(Open);
        Last = s.Value(Last);
        At = s.Count(At, Strand.Most);
        Place = s.Count(Place, Strand.Most);
        Slide = s.Value(Slide);
        Holds = s.Value(Holds);
        _way = s.Value(_way);
        _wait = s.Value(_wait);
        _free = s.Value(_free);
        _back = s.Value(_back);
        if (!(MathF.Abs(Slide) <= Strand.Far) || Math.Abs(Holds) > Ties) throw new InvalidDataException("Bad tackle.");
    }
}
