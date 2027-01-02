using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Lands;

/// <summary>
/// Goes down the strand after somebody has left one of its lands or changed its order. Each land in turn is opened, gets what the ones above it let go of now, and goes
/// on by itself for a while, with its people. What it then lets go of itself is measured and passed on. It is the same land, and runs by the same rules as under
/// somebody's feet. Nothing that was kept is changed: each of them is written anew.
///
/// That while is less than a minute, however long nobody was there. What people make of their ground in days is laid within it, bit by bit, so that the fluid finds its way meanwhile. Whoever was there and
/// comes back to it sees that happen, see <see cref="Lapse"/>.
/// </summary>
public static class Tide
{
    /// <summary>For how long a land goes on, and how much of that is measured, in its own steps.</summary>
    public const int Runs = 1200, Measures = Fall.Turn;
    /// <summary>What came all at once comes down in this many steps.</summary>
    private const int Bursts = 360;
    /// <summary>A single land goes on for as long as it takes until the last of what was laid on it has come to rest, more or less. Nobody waits for what it lets go of.</summary>
    public const int Alone = 900;
    /// <summary>In how many bits the ground is laid, for each of them in turn so many steps apart. An eighth of that is left, for whoever comes to see the end of it.</summary>
    private const int Bits = 48, Apart = Silts.Most;
    /// <summary>A land that nobody has looked after for so many hours is due, even if nothing above it has changed.</summary>
    public const double Waits = 18;
    /// <summary>The first land that has to go on, or -1.</summary>
    /// <param name="hours">For how long nobody has looked after one.</param>
    /// <param name="from">Those above this one have to wait.</param>
    public static int First(Strand strand, Func<Mooring, double> hours, int from = 0) => strand.All.FindIndex(Math.Clamp(from, 0, strand.All.Count), m => m.Due || hours(m) >= Waits);

    private readonly record struct Pot(Vector2 At, Sinker What);

    /// <summary>What came all at once over the rim of a land, and has not come down yet.</summary>
    public readonly record struct Burst(ulong From, Spill What);

    /// <param name="from">The first land that is to go on.</param>
    /// <param name="hours">For how long nobody has been on one, or looked after it here.</param>
    /// <param name="open">Reads one as it was left. One that is not to be had stays as it is.</param>
    /// <param name="done">Gets each as it is now, as soon as it is ready.</param>
    /// <param name="breathe">Called often. Returns whether to give up.</param>
    /// <param name="whole">Gets a copy of the strand as it is by then after each land, and what is still on its way down. Whoever gives up has that, and can go on from there another time. Not while one of
    /// somebody's pots is falling: those are not written down anywhere then.</param>
    /// <param name="wave">What was still on its way when somebody gave up the last time.</param>
    /// <returns>The strand as it is afterwards, or null if it was given up.</returns>
    public static Strand? Run(Strand before, int from, Func<Mooring, double> hours, Func<Mooring, Place?> open, Action<Mooring, Place> done, Func<bool>? breathe = null, Action<Strand, Burst[]>? whole = null,
        Burst[]? wave = null)
    {
        Strand strand = before.Copy();
        var once = new List<Spill>[strand.All.Count];
        var pots = new List<Pot>[strand.All.Count];
        for (int i = 0; i < once.Length; i++) (once[i], pots[i]) = ([.. (wave ?? []).Where(b => b.From == strand.All[i].Seed).Select(b => b.What)], []);
        // What is not reached this time has to go on another time, for what comes down on it may not be what it was.
        for (int i = Math.Max(from, 0); i < strand.All.Count; i++) strand.Measured(i, strand.All[i] with { Due = true });
        for (int i = Math.Max(from, 0); i < strand.All.Count; i++)
        {
            Mooring m = strand.All[i];
            if (breathe?.Invoke() == true) return null;
            if (open(m) is not { } place)
            {
                strand.Measured(i, m with { Due = false });
                continue;
            }
            Shard shard = place.Shard;
            Land land = shard.Land;
            strand.Feed(land, m.Seed);
            List<Fall> bursts = strand.On(i, j => once[j]);
            foreach (Pot pot in pots[i]) Drop(land, pot);
            long[] arrived = m.Counted;
            long since = m.CountedAt;
            var town = new Town(place, hours(m));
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
            if (whole != null && pots.Skip(i + 1).All(p => p.Count == 0))
                whole(strand.Copy(), [.. once.Take(i + 1).SelectMany((over, j) => over.Where(s => strand.Below(j, new(s.X, s.Y)).Which > i).Select(s => new Burst(strand.All[j].Seed, s)))]);
        }
        whole?.Invoke(strand.Copy(), []);
        return strand;
    }

    /// <summary>The same for a single land that is tied to nothing, when somebody comes back to it. Nothing that was kept is changed.</summary>
    /// <param name="guest">The place where they will be standing then, if that is known. New people settle near it first.</param>
    public static Place? Age(Place place, double hours, Func<bool>? breathe = null, Spare? guest = null) => Goes(new Town(place, hours, guest), breathe)?.Leave();

    /// <summary>
    /// The same for a land where nobody has lived yet. They get up only now, and the first of them settle where whoever comes down there will be looking. Those who sleep in the ground keep away from there.
    /// </summary>
    public static Place? Wake(Place place, double hours, Func<bool>? breathe = null)
    {
        Shard shard = place.Shard;
        Vector2 start = shard.Start, ahead = new(MathF.Sin(shard.Facing), MathF.Cos(shard.Facing));
        float far = Ahead;
        while (far > 0f && !shard.Land.Has(start.X + far * ahead.X, start.Y + far * ahead.Y)) far -= 1f;
        if (Goes(new Town(place, hours, new Spare(start, shard.Land.GroundAt(start.X, start.Y), Homecoming.Stands), start + far * ahead), breathe) is not { } town) return null;
        town.Hush(start);
        return town.Leave();
    }

    /// <summary>So far in front of whoever comes down the first of them settle, if there is a place for it. And nobody who would fight sleeps nearer to them than this, or as near as that to a house, in metres.</summary>
    private const float Ahead = 11f, Quiet = 26f, Beside = 7f;

    private static Town? Goes(Town town, Func<bool>? breathe)
    {
        for (int n = 0; n < Alone; n++)
        {
            town.Step();
            if (n % 16 == 0 && breathe?.Invoke() == true) return null;
        }
        return town;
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
    internal sealed class Town
    {
        private readonly Place _place;
        private readonly Land _land;
        private readonly SeenLand _seen;
        private readonly LandPicture _picture;
        private readonly Fray _fray;
        private readonly Somebody _nobody;

        private readonly double _hours;
        private readonly Spare? _guest;
        private int _steps;

        /// <param name="near">Where the first of them settle, if nobody has lived there until now.</param>
        public Town(Place place, double hours, Spare? guest = null, Vector2? near = null)
        {
            (_place, _land, _hours, _guest) = (place, place.Shard.Land, hours, guest);
            _picture = new LandPicture(_land.Grid);
            _seen = new SeenLand(_land.Grid);
            for (int i = 0; i < 2; i++) Look();
            _nobody = new Somebody(_seen, new Exchange(_land));
            _fray = new Fray(_land, _seen, _nobody, seed: place.Shard.Seed);
            place.Restore(_fray, false);
            if (near != null)
            {
                _fray.Silts.Wake();
                _fray.Silts.Free = guest?.At;
            }
            // Nobody is there, but people gather where most comes down.
            Vector2 at = near ?? guest?.At ?? (_land.Falls.Count > 0 ? new(_land.Falls[0].X, _land.Falls[0].Y) : place.Shard.Start);
            _nobody.Body.Drop(new Vector3(at.X, 1000f, at.Y), default, 0f);
            _fray.Silts.Ripen(hours);
        }

        private void Look()
        {
            _seen.Take(_land, _picture);
            _seen.Turn();
        }

        public void Step()
        {
            _nobody.Exchange.HandOver();
            _nobody.Exchange.Act();
            _land.Step();
            if (!_fray.Silts.Awake) return;
            // They see where the fluid was a moment ago. A whole look costs more than all the rest.
            if (_steps++ % 4 == 0) Look();
            // Where little comes down people settle high up by the springs, and where much does down by the lakes.
            float lure = _guest == null ? 2f * Soil.Firmness(_land) - 1f : 0f;
            for (int i = 0; i < 4; i++) _fray.Silts.Step(_seen, _nobody, false, _land.Falls, lure);
            // Whoever has settled there only now has had time as well, for all that anybody knows.
            if (_steps == Bits / 2 * Apart) _fray.Silts.Ripen(_hours);
            // Everybody in their turn, so that it goes on evenly.
            int bit = (_steps - 1) / Apart;
            if (bit < Bits) _fray.Silts.Lay(_land, 1f / (Bits + Bits / 8 - bit), _guest, which: (_steps - 1) % Apart);
            // And for half as long again they see to it that nobody drowns in what they have dug.
            else if (bit < Bits + Bits / 2) _fray.Silts.Mend(_land, (_steps - 1) % Apart, _guest);
        }

        public Silts Silts => _fray.Silts;

        /// <summary>Whoever sleeps in the ground goes to lie farther off.</summary>
        public void Hush(Vector2 start)
        {
            foreach (Foe foe in _fray.Foes) foe.Rest(start, Quiet, at => !_fray.Silts.Banks.Any(b => Vector2.DistanceSquared(b.Home, at) < Beside * Beside));
        }

        public bool Sings(Vector2 rim) => _fray.Silts.Sings(rim);

        /// <summary>The same land again. It is nobody else's from now on, so there is no need for a copy.</summary>
        public Place Leave() => new(_place.Shard, Fields.Write(s => _fray.Keep(s, false)));
    }
}
