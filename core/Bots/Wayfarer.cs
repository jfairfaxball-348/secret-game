using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Bots;

/// <summary>
/// A whole journey with nobody who draws it: land after land, by the same rules and in the same order as in play. What is kept of a land goes through the same bytes as
/// on the disk, so whatever a bot does to several lands at once is known to survive that.
/// </summary>
public sealed class Wayfarer
{
    private readonly Voyage _voyage;
    private readonly Dictionary<Guid, byte[]> _files = [];
    private readonly Dictionary<ulong, Shard> _ahead = [];
    private int _written;

    /// <summary>What hour it is on the lands.</summary>
    public double Hour { get; private set; }
    public Visit[] Past { get; private set; } = [];
    public Playing Play { get; }
    public Shard Shard { get; private set; }
    public int Which { get; private set; }
    /// <summary>Whether people get up on the lands. They are all lands of Half, also with the first of the great ones broken, as in the books from before there were others.</summary>
    public bool Opened { get; init; }
    private Progress Went => Opened ? new(1, int.MaxValue, int.MaxValue, true) : default;
    public Strand Strand => Play.Fray.Strand;
    /// <summary>Whether those who would fight are there too.</summary>
    public bool Peace { get; init; } = true;

    public Wayfarer(ulong seed, float weight = 0.6f)
    {
        _voyage = new Voyage(seed);
        var (number, form) = _voyage[0];
        Shard = LandMaker.Make(number, form);
        for (int i = 0; i < 160; i++) Shard.Land.Step();
        Play = new Playing(Shard.Land, Shard.Start.X, Shard.Start.Y, weight: weight, facing: Shard.Facing, seed: number);
    }

    /// <summary>Opens what was kept of a land.</summary>
    public Place Earlier(Visit visit) => JourneyFile.ReadPlace(_files[visit.Id]);

    /// <summary>One of the three lands below, as whoever falls sees it while there is still time to choose, or null if that way leads back to where somebody has been. It is there to be looked at.</summary>
    public Shard? Ahead(int side)
    {
        var offers = Destinations.Choose(_voyage, Past, Shard.Seed, Which, Went, Strand.Way);
        if (offers.Earlier(side) != null || side == 1 && offers.Sounding) return null;
        var (number, form) = _voyage.Below(Which, side);
        return _ahead.TryGetValue(number, out Shard? made) ? made : _ahead[number] = LandMaker.Make(number, form);
    }

    /// <summary>The strand and all lands on it, for somebody else to go on from there. Only for looking at it: whoever made it is not in there.</summary>
    public void Write(string path) => Write(path, Strand, [.. Strand.All.Select(m => Past.First(p => p.Seed == m.Seed)).Select(v => (v, _files[v.Id]))]);

    public static void Write(string path, Strand strand, (Visit Visit, Place Place)[] lands) => Write(path, strand, Array.ConvertAll(lands, l => (l.Visit, JourneyFile.WritePlace(l.Place))));

    private static void Write(string path, Strand strand, (Visit Visit, byte[] File)[] lands)
    {
        using var w = new BinaryWriter(File.Create(path));
        byte[] tied = strand.Save();
        w.Write(tied.Length);
        w.Write(tied);
        w.Write(lands.Length);
        foreach (var (v, file) in lands)
        {
            w.Write(v.Seed);
            w.Write((int)v.Form);
            w.Write(v.Left);
            w.Write(v.Depth == Depth.Quarter);
            w.Write(file.Length);
            w.Write(file);
        }
    }

    public static (Strand Strand, (Visit Visit, Place Place)[] Lands) Read(string path)
    {
        using var r = new BinaryReader(File.OpenRead(path));
        Strand strand = Strand.Load(r.ReadBytes(r.ReadInt32()));
        var lands = new (Visit, Place)[r.ReadInt32()];
        for (int i = 0; i < lands.Length; i++)
        {
            var visit = new Visit(new Guid(i + 1, 0, 0, new byte[8]), r.ReadUInt64(), (Form)r.ReadInt32(), r.ReadInt32(), 0, r.ReadBoolean() ? Depth.Quarter : Depth.Half);
            Place place = JourneyFile.ReadPlace(r.ReadBytes(r.ReadInt32()));
            lands[i] = (visit with { Sites = place.Shard.Land.Remains.Count }, place);
        }
        return (strand, lands);
    }

    private void Keep(ulong seed, Form form, int which, Place place, Depth depth)
    {
        var visit = new Visit(new Guid(++_written, 0, 0, new byte[8]), seed, form, which, place.Shard.Land.Remains.Count, depth, Hour);
        _files[visit.Id] = JourneyFile.WritePlace(place);
        Past = [.. Past.Where(p => p.Seed != seed), visit];
    }

    /// <summary>Has somebody's hands at the strand until they are out of it again. Returns whether all of it could be done.</summary>
    public bool Rig(Rigger hands)
    {
        for (int i = 0; i < 9000 && !hands.Done; i++) Play.Let(() => hands.Decide(Play.Fray));
        return hands.Done && hands.Failed == 0;
    }

    /// <summary>Lets go of this land and falls to one of the three below. The strand is looked through on the way.</summary>
    public void Go(int side)
    {
        ulong from = Shard.Seed;
        Play.Fray.Depart();
        Keep(from, Shard.Form, Which, Place.Take(Shard, Play.Fray, false), Went.Depth);
        Hour += Away.Fall;
        Strand.Left(from);
        Turn();
        var offers = Destinations.Choose(_voyage, Past, from, Which, Went, Strand.Way);
        var dive = new Dive(Voyage.Air(from), _voyage.Distance(Which), Play.Exchange);
        while (!dive.Done) dive.Step(Diver.Decide(dive, side));
        Visit? earlier = offers.Earlier(dive.Near);
        Place? saved = earlier == null ? null : Earlier(earlier);
        if (saved != null && Hour > earlier!.Hour) saved = Tide.Age(saved, Hour - earlier.Hour)!;
        var (number, form) = _voyage.Below(Which, dive.Near);
        Shard = saved?.Shard ?? (dive.Near == 1 && offers.Sounding ? Sounding.Make(_voyage.SoundingSeed) : _ahead.TryGetValue(number, out Shard? made) ? made : LandMaker.Make(number, form));
        _ahead.Clear();
        for (int i = 0; i < 160; i++) Shard.Land.Step();
        if (saved != null)
        {
            SeenLand seen = SeenLand.Of(Shard.Land);
            if (dive.Near == 0) Shard.FaceLastSite(seen);
            Shard.FindFoot(seen);
        }
        Play.Enter(Shard.Land, Shard.Start.X, Shard.Start.Y, facing: Shard.Facing, seed: Shard.Seed);
        if (saved != null) saved.Restore(Play.Fray, false);
        else if (!Peace) foreach (var haunt in Shard.Haunts) Haunts.Fill(Play.Fray, haunt, Shard.Start);
        if (Opened) Play.Fray.Silts.Wake();
        Play.Arrive(Shard.Start.X, Shard.Start.Y, Shard.Facing);
        dive.Arrive(Play.Exchange, Shard.Land, Play.Who.Body.At, new(MathF.Sin(Shard.Facing), MathF.Cos(Shard.Facing)));
        Which++;
        for (int i = 0; i < 300 && !Play.Who.Body.OnGround; i++) Play.Step(default);
    }

    /// <summary>How long that took the last time.</summary>
    public TimeSpan Turned { get; private set; }

    /// <summary>What goes on below while one falls.</summary>
    private void Turn()
    {
        Visit Of(Mooring m) => Past.First(p => p.Seed == m.Seed);
        double Hours(Mooring m) => Hour - Of(m).Hour;
        int first = Tide.First(Strand, Hours);
        Turned = default;
        if (first < 0) return;
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        List<(ulong Seed, Place Place)> fresh = [];
        Strand seen = Tide.Run(Strand, first, Hours, m => Earlier(Of(m)), (m, place) => fresh.Add((m.Seed, place)))!;
        foreach (var (seed, place) in fresh)
        {
            Visit was = Past.First(p => p.Seed == seed);
            Keep(seed, was.Form, was.Left, place, was.Depth);
        }
        Strand.Renew(seen);
        Turned = System.Diagnostics.Stopwatch.GetElapsedTime(began);
    }
}
