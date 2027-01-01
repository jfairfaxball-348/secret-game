using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>Only the main thread takes snapshots. A single writer in order packs, flushes
/// and renames them. Departure is a fence: no later page can name a half-written visit.</summary>
/// <param name="ahead">By how much the clock on the wall is taken to be ahead of what it says. Only on the stage.</param>
internal sealed class TravelBook(string path, bool pulse, TimeSpan ahead = default)
{
    private readonly Journal _journal = new(path);
    private readonly MemoryStream _history = new(4 << 20);
    private Land? _buffer;
    private Task _writing = Task.CompletedTask;
    private Visit[] _past = [];
    private byte[]? _departure;
    private double _last = -1;
    private bool _immediate = true;
    private const double Interval = 0.65;
    public double Seconds { get; private set; }
    public double Began { get; private set; }
    /// <summary>What hour it is on the lands, and for how many hours the book has been closed.</summary>
    public double Hour { get; private set; }
    public double Closed { get; private set; }
    private DateTime _written;
    private DateTime Now => DateTime.UtcNow + ahead;
    public int Writes { get; private set; }
    public int Visits => _past.Length;
    /// <summary>How many files have been taken away.</summary>
    public int Swept { get; private set; }
    public Journey? Open()
    {
        Journey? j = _journal.Open();
        if (j == null) return null;
        Began = Seconds = _last = j.Seconds;
        _written = Now;
        Hour = j.Hour + (Closed = Away.Between(j.Written, _written));
        _past = j.Past;
        _departure = j.Air == null ? null : j.Player;
        _immediate = false;
        return j;
    }

    public void Check(Journey j, Player player, LandView view)
    {
        if (!pulse) return;
        bool air = j.Air != null;
        if (!air && !player.Fray.Strand.Save().AsSpan().SequenceEqual((j.Strand ?? new()).Save()))
            throw new InvalidDataException("The resume changed the strand.");
        if (j.Origin != null && !player.Fray.Origin.Save().AsSpan().SequenceEqual(j.Origin))
            throw new InvalidDataException("The resume changed the opening.");
        int layout = BitConverter.ToInt32(air ? j.Player : j.Here!.People);
        if (!player.Save(air, layout).AsSpan().SequenceEqual(j.Player))
            throw new InvalidDataException("The resume changed the traveller.");
        if (air)
        {
            if (!player.Air!.Save().AsSpan().SequenceEqual(j.Air))
                throw new InvalidDataException("The resume changed the descent.");
        }
        else
        {
            if (!Fields.Write(s => player.Fray.Keep(s, layout: layout)).AsSpan().SequenceEqual(j.Here!.People) ||
                view.SeenSteps != j.Feet!.Step || view.Seen.Blend != j.Feet.Blend)
                throw new InvalidDataException("The resume changed the cast or the ground.");
            _history.Position = 0;
            view.Seen.History(_history, false);
            if (!_history.GetBuffer().AsSpan(0, (int)_history.Position).SequenceEqual(j.Feet.History.AsSpan()))
                throw new InvalidDataException("The resume changed the footing.");
        }
        Console.Error.WriteLine(FormattableString.Invariant($"restored {Began:R}"));
    }

    public Visit[] Past => _past;
    public Place Earlier(Visit visit) => _journal.Earlier(visit);

    private void Queue(Action write)
    {
        Task previous = _writing;
        _writing = Task.Run(async () => { await previous.ConfigureAwait(false); write(); });
    }

    /// <summary>When this is over, everything that has been left so far can be opened again. Ask for it on the main thread.</summary>
    public Task Kept => _writing;

    /// <summary>A land that went on by itself is written anew, and the older one stays until no generation leads there. Any thread may do that.</summary>
    public Visit Renew(Visit was, Place place, double hour)
    {
        var visit = was with { Id = Guid.NewGuid(), Sites = place.Shard.Land.Remains.Count, Hour = hour };
        _journal.Store(visit, place);
        return visit;
    }

    /// <summary>On the stage: one has been to these lands before the book begins.</summary>
    public void Given(Visit[] past)
    {
        _past = past;
        _immediate = true;
    }

    /// <summary>That is what has become of some of the lands that one has been to. They stay in the same order, for what is offered next goes by that.</summary>
    public void Renewed(Visit[] some)
    {
        if (some.Length == 0) return;
        _past = [.. _past.Select(p => Array.Find(some, s => s.Seed == p.Seed) ?? p)];
        _immediate = true;
    }

    public void Leave(Shard shard, Player player, int which, bool below)
    {
        Place place = Place.Take(shard, player.Fray, false);
        var visit = new Visit(Guid.NewGuid(), shard.Seed, shard.Form, which, shard.Land.Remains.Count, below, Hour);
        Hour += Away.Fall;
        _past = [.. _past.Where(p => p.Seed != shard.Seed), visit];
        _departure = player.Save(true);
        Queue(() => _journal.Store(visit, place));
        _immediate = true;
    }

    public void Arrived()
    {
        _departure = null;
        _immediate = true;
    }

    public void Finish() => _writing.GetAwaiter().GetResult();

    public void Record(ulong seed, int which, ulong from, Form form, int side, Passage phase, Player player,
        LandView view, Shard? shard, double delta, bool final, int first, bool opened, bool below)
    {
        Seconds += Math.Min(delta, 0.1);
        Dive? flight = player.Air?.Flight;
        if (pulse && !final)
            Console.Error.WriteLine(FormattableString.Invariant($"tick {Seconds:R} {Seconds - Began:R} {phase} {flight?.Left ?? -1:R} {which} {player.Landings}"));
        if (final) Finish();
        else
        {
            if (!_immediate && Seconds - _last < Interval) return;
            if (!_writing.IsCompleted || flight == null && !view.CanCopy) return;
            Finish();
        }
        _last = Seconds;
        _immediate = false;
        // Somebody may have closed the lid on it, and opened that again the next day.
        DateTime now = Now;
        if (Away.Between(_written, now) is > Away.Brief and var slept) Hour += slept;
        _written = now;
        Place? here = null;
        FootingTime? time = null;
        if (flight == null)
        {
            time = view.SaveTime(_history);
            here = Place.Take(shard!, player.Fray, true, _buffer);
            _buffer = here.Shard.Land;
        }
        var page = new Journey(seed, which, from, form, side, phase, Seconds, _past,
            flight == null ? player.Save(false) : _departure!, here, time, player.Air?.Flight != null ? player.Air.Save() : null,
            player.Fray.Origin.Save(), first, opened, below, player.Fray.Strand.Copy(), Hour, now);
        // Long before the disk is full of lands that nothing leads to any more.
        bool sweeps = ++Writes % 20 == 0;
        Queue(() =>
        {
            _journal.Save(page);
            if (sweeps) Swept += _journal.Sweep(page.Past);
        });
        if (final) Finish();
    }
}
