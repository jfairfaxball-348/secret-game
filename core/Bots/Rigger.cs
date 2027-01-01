using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Core.Bots;

/// <summary>
/// Hands that arrange the strand as somebody wants it. They have nothing but what a player has: a look down, pushes and presses, and the way back. What to do is said beforehand, by the numbers
/// of the lands, so that it stays right while the rows change places.
/// </summary>
public sealed class Rigger
{
    private enum Job { Ties, Loosens, Slides, Moves, Leads }
    private readonly record struct Order(Job Job, ulong Land, float To);

    private readonly Queue<Order> _orders = [];
    private bool _pressed, _looks;
    private int _patience;

    /// <summary>They are out of the view again, and everything is done that could be.</summary>
    public bool Done { get; private set; }
    /// <summary>Orders that could not be carried out, such as a knot without the weight for it.</summary>
    public int Failed { get; private set; }

    private Rigger Add(Job job, ulong land, float to)
    {
        _orders.Enqueue(new Order(job, land, to));
        return this;
    }

    public Rigger Tie(ulong land) => Add(Job.Ties, land, 0f);
    public Rigger Loosen(ulong land) => Add(Job.Loosens, land, 0f);
    /// <summary>To the side, in metres from the line.</summary>
    public Rigger Slide(ulong land, float to) => Add(Job.Slides, land, Math.Clamp(to, -Strand.Far, Strand.Far));
    /// <summary>Into that row, counted from the top.</summary>
    public Rigger Move(ulong land, int row) => Add(Job.Moves, land, row);
    /// <summary>Returns with that one chosen, so that the loose thread leads there. Whoever is on it themselves goes nowhere in particular.</summary>
    public Rigger Lead(ulong land) => Add(Job.Leads, land, 0f);

    /// <summary>In which row a land is, or -1.</summary>
    private static int Row(Fray fray, ulong land)
    {
        Tackle tackle = fray.Tackle;
        int guest = tackle.Guest(fray.Strand, fray.Here), which = fray.Strand.Find(land);
        if (land == fray.Here && guest >= 0) return guest;
        return which < 0 ? -1 : guest >= 0 && which >= guest ? which + 1 : which;
    }

    /// <summary>A press lasts one step, and the next one comes after a step without.</summary>
    private Wish Tap(Wish wish)
    {
        _pressed = !_pressed;
        return _pressed ? wish : default;
    }

    public Wish Decide(Fray fray)
    {
        if (Done) return default;
        if (++_patience > 2400) { _patience = 0; if (_orders.TryDequeue(out _)) Failed++; }
        Tackle tackle = fray.Tackle;
        if (!tackle.Open)
        {
            _looks = false;
            if (_orders.Count == 0) { Done = !fray.Within; if (Done) return default; }
            if (fray.Who.Slope.Inside) return Tap(new Wish(default, Pressed: _orders.Count == 0 ? Deeds.Depths : Deeds.Jump));
            return fray.CanLook ? Tap(new Wish(default, Pressed: Deeds.Depths)) : default;
        }
        // Whatever was held on the way in counts for nothing until it is let go of.
        if (!_looks) { _looks = true; return default; }
        if (_orders.Count == 0) return Tap(new Wish(default, Pressed: Deeds.Depths));
        Order order = _orders.Peek();
        int row = Row(fray, order.Land);
        bool tied = fray.Strand.Find(order.Land) >= 0;
        // Once it has been let go of, it is nowhere.
        if (row < 0) return Next(order.Job == Job.Loosens);
        int to = Math.Clamp((int)order.To, 0, tackle.Rows(fray.Strand, fray.Here) - 1);
        // One changes places with the next below it. To go up, the one above has to do that.
        int chosen = order.Job == Job.Moves && row > to ? row - 1 : row;
        if (tackle.At != chosen) return Tap(new Wish(new Vector2(0f, tackle.At > chosen ? 1f : -1f)));
        switch (order.Job)
        {
            case Job.Ties:
                if (tied) return Next(true);
                if (fray.Strand.All.Count >= Strand.Most || fray.Who.Exchange.Content < Tackle.Weighs) return Next(false);
                return new Wish(default, Pour: 1f);
            case Job.Loosens:
                return tied && order.Land != 0 ? new Wish(default, Draw: 1f) : Next(true);
            case Job.Slides:
                float slide = tied ? fray.Strand.All[fray.Strand.Find(order.Land)].Slide : tackle.Slide, off = order.To - slide;
                // Close to where it should be, a lighter push.
                return MathF.Abs(off) < 0.06f ? Next(true) : new Wish(new Vector2(MathF.CopySign(Math.Clamp(MathF.Abs(off) * 1.5f, 0.35f, 1f), off), 0f));
            case Job.Moves:
                return row == to ? Next(true) : Tap(new Wish(default, Pressed: Deeds.Strike));
            default:
                _orders.Dequeue();
                return new Wish(default, Pressed: Deeds.Depths);
        }
    }

    private Wish Next(bool well)
    {
        _orders.Dequeue();
        _patience = 0;
        if (!well) Failed++;
        return default;
    }
}
