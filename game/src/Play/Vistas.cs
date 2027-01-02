using System;
using System.Collections.Generic;
using System.Threading;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Look;
using SecretGame.Core.Saving;
using SecretGame.Core.Util;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>What the lands on the strand look like from far away. A thread that gives way to all others opens one after the other, as long as one of them has changed.</summary>
public sealed class Vistas : IDisposable
{
    private readonly Dictionary<ulong, (Guid Visit, Vista? What)> _all = [];
    private readonly Helper _painter;
    private Visit? _next;
    private Func<Visit, Place>? _open;

    public Vistas() => _painter = new Helper("far lands", Paint, ThreadPriority.Lowest);

    /// <summary>The last that is known of a land, or null.</summary>
    public Vista? Of(ulong seed)
    {
        lock (_all) return _all.TryGetValue(seed, out var one) ? one.What : null;
    }

    /// <summary>On any thread, by whoever has that land open anyway.</summary>
    public void Put(Visit visit, Place place)
    {
        var made = new Vista(place.Shard.Land, visit.Seed, visit.Depth, Heavens.Towards.In(), place.Hearths());
        lock (_all) _all[visit.Seed] = (visit.Id, made);
    }

    /// <summary>Call now and then on the main thread. Has one made that is missing or out of date, if nobody is at it, and forgets those that were let go of.</summary>
    public void Want(Strand strand, Visit[] past, ulong here, Func<Visit, Place> open)
    {
        if (_painter.Busy)
        {
            if (!_painter.Ready) return;
            _painter.Finish();
        }
        lock (_all)
        {
            foreach (ulong seed in new List<ulong>(_all.Keys)) if (strand.Find(seed) < 0) _all.Remove(seed);
            foreach (Mooring m in strand.All)
            {
                if (m.Seed == here || Array.Find(past, p => p.Seed == m.Seed) is not { } visit) continue;
                if (_all.TryGetValue(m.Seed, out var one) && one.Visit == visit.Id) continue;
                (_next, _open) = (visit, open);
                break;
            }
        }
        if (_next != null) _painter.Start();
    }

    private void Paint()
    {
        var (visit, open) = (_next!, _open!);
        _next = null;
        try
        {
            Put(visit, open(visit));
        }
        catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            // It is only a picture. Its outline does instead, until that land is written the next time.
            lock (_all) _all[visit.Seed] = (visit.Id, null);
        }
    }

    public void Dispose() => _painter.Dispose();
}
