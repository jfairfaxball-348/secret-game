using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Lands;

/// <summary>
/// Goes down the strand after somebody has left one of its lands or changed its order. Each land in turn is opened, gets what the ones above it let go of now, and goes
/// on by itself for a while, with its people. What it then lets go of itself is measured and passed on. It is the same land, and runs by the same rules as under
/// somebody's feet. Nothing that was kept is changed: each of them is written anew.
/// </summary>
public static class Tide
{
    /// <summary>For how long a land goes on, and how much of that is measured, in its own steps.</summary>
    public const int Runs = 1200, Measures = Fall.Turn;
    /// <summary>What came all at once comes down in this many steps.</summary>
    private const int Bursts = 360;

    private readonly record struct Pot(Vector2 At, Sinker What);

    /// <param name="from">The first land that is to go on.</param>
    /// <param name="open">Reads one as it was left. One that is not to be had stays as it is.</param>
    /// <param name="done">Gets each as it is now, as soon as it is ready.</param>
    /// <param name="breathe">Called often. Returns whether to give up.</param>
    /// <returns>The strand as it is afterwards, or null if it was given up.</returns>
    public static Strand? Run(Strand before, int from, Func<Mooring, Place?> open, Action<Mooring, Place> done, Func<bool>? breathe = null)
    {
        Strand strand = before.Copy();
        var once = new List<Spill>[strand.All.Count];
        var pots = new List<Pot>[strand.All.Count];
        for (int i = 0; i < once.Length; i++) (once[i], pots[i]) = ([], []);
        for (int i = Math.Max(from, 0); i < strand.All.Count; i++)
        {
            Mooring m = strand.All[i];
            if (open(m) is not { } place) continue;
            Shard shard = place.Shard;
            Land land = shard.Land;
            strand.Feed(land, m.Seed);
            List<Fall> bursts = strand.On(i, j => once[j]);
            foreach (Pot pot in pots[i]) Drop(land, pot);
            long[] arrived = m.Counted;
            long since = m.CountedAt;
            var town = new Town(place);
            var (fluid, silt) = (new long[land.Grid.RimUnits.Length], new long[land.Grid.RimUnits.Length]);
            for (int n = 0; n < Runs; n++)
            {
                if (n == Runs - Measures) { land.Grid.RimUnits.CopyTo(fluid, 0); land.Grid.RimSiltUnits.CopyTo(silt, 0); }
                if (n < Bursts) foreach (Fall f in bursts) if (Share(f.Units, n) is > 0 and var units) land.Rain(f.X, f.Y, f.Radius, units);
                town.Step();
                if (n % 16 == 0 && breathe?.Invoke() == true) return null;
            }
            Spill[] steady = [.. Outfall.Since(land, fluid, silt).Select(s => s with { Sings = town.Sings(new(s.X, s.Y)) })];
            // Whatever went over while somebody was there, or has since, beyond what always does.
            if (arrived.Length == fluid.Length)
                for (int k = 0; k < fluid.Length; k++)
                {
                    long always = (land.Grid.RimUnits[k] - fluid[k]) * (land.Grid.Steps - Measures - since) / Fall.Turn;
                    if (fluid[k] - arrived[k] - always is >= Outfall.Least and var extra && Outfall.Middle(land.Grid, k) is var at)
                        once[i].Add(new Spill(at.X, at.Y, extra, 0, false));
                }
            for (int k = 0; k < land.Sinkers.All.Count; k++)
            {
                Sinker s = land.Sinkers.All[k];
                if (!s.Gone || (m.Gone & (1UL << k)) != 0) continue;
                if (strand.Below(i, new(s.At.X, s.At.Z)) is var (to, at) && to >= 0) pots[to].Add(new Pot(at, s));
            }
            Mooring now = (m with { Steady = steady, Due = false }).Count(land);
            strand.Measured(i, now);
            done(now, town.Leave());
        }
        return strand;
    }

    private static long Share(long all, int n) => (n + 1) * all / Bursts - n * all / Bursts;

    /// <summary>A pot that went over a rim comes down on the next land. What it fell through has half filled it, or it would only hang there.</summary>
    private static void Drop(Land land, Pot pot)
    {
        if (land.Sinkers.All.Count >= Sinkers.Most) return;
        float ground = land.GroundAt(pot.At.X, pot.At.Y);
        var s = new Sinker(pot.What.Radius, pot.What.Tall, pot.What.Most)
        {
            Turn = pot.What.Turn, Held = pot.What.Most / 2, At = new Vector3(pot.At.X, ground + 24f, pot.At.Y), Under = ground
        };
        land.Sinkers.All.Add(s);
        land.RainedUnits += s.Held;
    }

    /// <summary>Who lives on a land, while nobody else is there. Everybody who would fight rests meanwhile.</summary>
    private sealed class Town
    {
        private readonly Place _place;
        private readonly Land _land;
        private readonly SeenLand _seen;
        private readonly LandPicture _picture;
        private readonly Fray _fray;
        private readonly Somebody _nobody;

        public Town(Place place)
        {
            (_place, _land) = (place, place.Shard.Land);
            _picture = new LandPicture(_land.Grid);
            _seen = new SeenLand(_land.Grid);
            for (int i = 0; i < 2; i++) Look();
            _nobody = new Somebody(_seen, new Exchange(_land));
            _fray = new Fray(_land, _seen, _nobody, seed: place.Shard.Seed);
            place.Restore(_fray, false);
            // Nobody is there, but people gather where most comes down.
            Vector2 at = _land.Falls.Count > 0 ? new(_land.Falls[0].X, _land.Falls[0].Y) : place.Shard.Start;
            _nobody.Body.Drop(new Vector3(at.X, 1000f, at.Y), default, 0f);
        }

        private void Look()
        {
            _seen.Take(_land, _picture);
            _seen.Turn();
        }

        private int _steps;

        public void Step()
        {
            _nobody.Exchange.HandOver();
            _nobody.Exchange.Act();
            _land.Step();
            if (!_fray.Silts.Awake) return;
            // They see where the fluid was a moment ago. A whole look costs more than all the rest.
            if (_steps++ % 4 == 0) Look();
            for (int i = 0; i < 4; i++) _fray.Silts.Step(_seen, _nobody, false, _land.Falls);
        }

        public bool Sings(Vector2 rim) => _fray.Silts.Sings(rim);

        /// <summary>The same land again. It is nobody else's from now on, so there is no need for a copy.</summary>
        public Place Leave() => new(_place.Shard, Fields.Write(s => _fray.Keep(s, false)));
    }
}
