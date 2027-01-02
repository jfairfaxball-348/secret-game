using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Core.Saving;

public enum Passage { Here, Free, Changing, Approaching }

/// <summary>An immutable visit, written once before the first save that names it. The current
/// land is always in the save itself. Only older lands are shared between generations.</summary>
/// <param name="Hour">What hour it was by the journey when somebody left, or when the land was last looked after while nobody was there. See <see cref="Away"/>.</param>
public sealed record Visit(Guid Id, ulong Seed, Form Form, int Left, int Sites, Depth Depth = Depth.Half, double Hour = 0);

public sealed record Place(Shard Shard, byte[] People)
{
    public static Place Take(Shard shard, Fray fray, bool traveller, Land? reuse = null) =>
        new(shard.With(LandFile.Copy(shard.Land, reuse)), Fields.Write(s => fray.Keep(s, traveller)));

    /// <summary>A land with nobody on it.</summary>
    public static Place Of(Shard shard)
    {
        SeenLand seen = SeenLand.Of(shard.Land);
        return new(shard, Fields.Write(s => new Fray(shard.Land, seen, new Somebody(seen, new Exchange(shard.Land)), seed: shard.Seed).Keep(s, false)));
    }

    public void Restore(Fray fray, bool traveller) => Fields.Read(People, s => fray.Keep(s, traveller));

    /// <summary>Who lives there, for somebody who only looks at it from afar. Nothing there is changed by it, but nobody else may be at work on it.</summary>
    public Hearth[] Hearths()
    {
        SeenLand seen = SeenLand.Of(Shard.Land);
        var fray = new Fray(Shard.Land, seen, new Somebody(seen, new Exchange(Shard.Land)), seed: Shard.Seed);
        Restore(fray, false);
        return fray.Silts.Hearths();
    }
}

/// <summary>While the next step is in flight its result is in the land file but the hands
/// still see the preceding two pictures. Keep the land's private clock with them.</summary>
public sealed record FootingTime(double Clock, bool Pending, float Blend, long Step, ArraySegment<byte> History)
{
    public static FootingTime Take(SeenLand seen, double clock, bool pending, long step, MemoryStream buffer)
    {
        buffer.Position = 0;
        seen.History(buffer, false);
        return new(clock, pending, seen.Blend, step, new(buffer.GetBuffer(), 0, (int)buffer.Position));
    }

    public void Restore(SeenLand seen)
    {
        using var stream = new MemoryStream(History.Array!, History.Offset, History.Count, false);
        seen.History(stream, true);
        if (stream.Position != stream.Length) throw new InvalidDataException("Wrong picture size.");
        seen.Blend = Blend;
    }
}

public sealed record Journey(ulong Seed, int Departures, ulong From, Form Form, int Side, Passage Phase,
    double Seconds, Visit[] Past, byte[] Player, Place? Here, FootingTime? Feet, byte[]? Air, byte[]? Origin = null,
    Progress Went = default, Depth Depth = Depth.Half, Strand? Strand = null, double Hour = 0, DateTime Written = default)
{
    /// <summary>On the left, take turns offering places with clay. Never offer the land underfoot.</summary>
    public static Visit? Return(Visit[] past, ulong from, int departure, ulong? centre = null)
    {
        var choices = past.Where(p => p.Seed != from && p.Seed != centre && p.Sites > 0).ToArray();
        return choices.Length == 0 ? null : choices[departure % choices.Length];
    }
}

/// <summary>Make the same three choices before takeoff and on reopening a flight.
/// The next lands can be prepared while the fight is still undecided. Only
/// fresh lands change depth with the result. Visits always keep their own.</summary>
/// <param name="Turns">Whether all three are lands from before, and somebody lives on them.</param>
public readonly record struct Destinations(Visit? Left, bool Sounding, Visit? Middle, Visit? Right = null, bool Turns = false)
{
    /// <param name="way">Where the loose thread has been tied, or 0. It comes before all places with clay, unless one is there already.</param>
    public static Destinations Choose(Voyage voyage, Visit[] past, ulong from, int departure, in Progress went, ulong way = 0)
    {
        if (went.Turns) return Back(past, from, voyage[0].Seed, way);
        bool centre = voyage.Offers(departure, from, went);
        ulong great = voyage.Great(went.Depth);
        Visit? tied = way == 0 || way == from || centre && way == great ? null : Array.Find(past, p => p.Seed == way);
        return new(tied ?? Journey.Return(past, from, departure, centre ? great : null), centre,
            centre ? Array.Find(past, p => p.Seed == great) : null);
    }

    /// <summary>
    /// Three lands from the time above. In the middle the very first, where they woke and were alone for so long: whoever falls and does nothing comes to that. Then the one that a thread has been tied to, those where most
    /// of somebody has been left, and the older ones.
    /// </summary>
    private static Destinations Back(Visit[] past, ulong from, ulong first, ulong way)
    {
        List<Visit> known = [.. past.Where(p => p.Depth == Lands.Depth.Half && p.Seed != from)
            .OrderBy(p => p.Seed == first ? 0 : p.Seed == way ? 1 : 2).ThenByDescending(p => Math.Min(p.Sites, 3)).ThenBy(p => p.Left)];
        Visit? Of(int k) => k < known.Count ? known[k] : null;
        return new(Of(1), false, Of(0), Of(2), true);
    }

    public Visit? Earlier(int side) => side == 0 ? Left : side == 1 ? Middle : Right;
    /// <summary>In which light one of them lies.</summary>
    public Depth Depth(int side, in Progress went) => Earlier(side)?.Depth ?? (Turns ? Lands.Depth.Half : went.Depth);
}

public static class JourneyFile
{
    // Version two adds the traveller's origin outside both places and flights.
    // The cast and player blocks are unchanged. Lands migrate independently.
    // Three puts practice before the cast. Both visit and journey carry local use.
    // Four adds the inner water and the receipt from the bell to the traveller alone.
    // Five remembers the way down, including the tier each earlier place belongs to.
    // The cast has one new Kind with its own state. All existing layouts stay put.
    // Six keeps each bank's witnesses, buildings and people in the local cast.
    // Seven adds the lands that are tied together, and who has gone down with the water.
    // Eight adds what hour it is, when that was last written down, and when each land was last looked after.
    // Nine is for the second depth: how many of the great ones are broken, and in which depth each land lies.
    // Lands and casts have their own numbers for what is new there.
    public const int Version = 9;
    private const int JourneyMagic = 0x594a4753, PlaceMagic = 0x4c504753;
    private const int Limit = 64 << 20;

    private static byte[] Pack(int magic, Action<BinaryWriter> body)
    {
        using var buffer = new MemoryStream();
        using var w = new BinaryWriter(buffer);
        w.Write(magic);
        w.Write(Version);
        body(w);
        w.Write(Checksum.Crc32(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
        return buffer.ToArray();
    }

    private static BinaryReader Open(int magic, byte[] data, out int version)
    {
        if (data.Length < 12 || data.Length > Limit ||
            BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(data.Length - 4)) != Checksum.Crc32(data.AsSpan(0, data.Length - 4)))
            throw new InvalidDataException("Damaged record.");
        var r = new BinaryReader(new MemoryStream(data, 0, data.Length - 4, false));
        if (r.ReadInt32() != magic) throw new InvalidDataException("Wrong record.");
        version = r.ReadInt32();
        if (version > Version) throw new NotSupportedException("A newer program wrote this file.");
        if (version < 1) throw new InvalidDataException("Unknown version.");
        return r;
    }

    private static int Count(BinaryReader r, int limit = 65536)
    {
        int n = r.ReadInt32();
        return n >= 0 && n <= limit ? n : throw new InvalidDataException("Invalid size.");
    }

    private static Depth Deep(int depth) => Enum.IsDefined((Depth)depth) ? (Depth)depth : throw new InvalidDataException("Unknown depth.");

    private static byte[] Bytes(BinaryReader r)
    {
        int n = Count(r, Limit);
        byte[] bytes = r.ReadBytes(n);
        if (bytes.Length != n) throw new EndOfStreamException();
        return bytes;
    }

    private static void Block(BinaryWriter w, byte[] data)
    {
        w.Write(data.Length);
        w.Write(data);
    }

    private static void End(BinaryReader r)
    {
        if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Unexpected trailing data.");
    }

    public static byte[] WritePlace(Place place) => Pack(PlaceMagic, w =>
    {
        void Point(Vector2 p) { w.Write(p.X); w.Write(p.Y); }
        Shard shard = place.Shard;
        w.Write(shard.Seed);
        w.Write((int)shard.Form);
        w.Write(shard.Tries);
        Point(shard.Start);
        w.Write(shard.Facing);
        Point(shard.Landmark.At);
        w.Write(shard.Landmark.Radius);
        w.Write(shard.MostWet);
        w.Write(shard.Aloft.Count);
        foreach (var (at, radius) in shard.Aloft) { Point(at); w.Write(radius); }
        w.Write(shard.Works.Count);
        foreach (var p in shard.Works)
        {
            w.Write((int)p.Work); Point(p.At); w.Write(p.Radius); w.Write(p.Size);
            w.Write(p.First); w.Write(p.Count); Point(p.To);
        }
        w.Write(shard.Haunts.Count);
        foreach (var haunt in shard.Haunts)
        {
            w.Write(haunt.Name);
            w.Write(haunt.Who.Length);
            foreach (var (kind, x, z) in haunt.Who) { w.Write((int)kind); w.Write(x); w.Write(z); }
        }
        Block(w, place.People);
        Block(w, LandFile.Write(shard.Land));
    });

    public static Place ReadPlace(byte[] data)
    {
        using var r = Open(PlaceMagic, data, out _);
        Vector2 Point() => new(r.ReadSingle(), r.ReadSingle());
        ulong seed = r.ReadUInt64();
        Form form = (Form)r.ReadInt32();
        int tries = r.ReadInt32();
        Vector2 start = Point();
        float facing = r.ReadSingle();
        var mark = (Point(), r.ReadSingle());
        float wet = r.ReadSingle();
        var aloft = new (Vector2, float)[Count(r)];
        for (int i = 0; i < aloft.Length; i++) aloft[i] = (Point(), r.ReadSingle());
        var works = new Placed[Count(r)];
        for (int i = 0; i < works.Length; i++)
            works[i] = new((Work)r.ReadInt32(), Point(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), Point());
        var haunts = new Haunts.Haunt[Count(r)];
        for (int i = 0; i < haunts.Length; i++)
        {
            string name = r.ReadString();
            var who = new (Kind, float, float)[Count(r)];
            for (int j = 0; j < who.Length; j++) who[j] = ((Kind)r.ReadInt32(), r.ReadSingle(), r.ReadSingle());
            haunts[i] = new(name, who);
        }
        byte[] people = Bytes(r);
        var shard = new Shard(LandFile.Read(Bytes(r)), seed, form, tries)
        {
            Start = start, Facing = facing, Landmark = mark, MostWet = wet, Aloft = aloft, Works = works, Haunts = haunts
        };
        End(r);
        return new(shard, people);
    }

    public static byte[] Write(Journey j, long serial) => Pack(JourneyMagic, w =>
    {
        w.Write(serial);
        w.Write(j.Seed); w.Write(j.Departures); w.Write(j.From); w.Write((int)j.Form);
        w.Write(j.Side); w.Write((int)j.Phase); w.Write(j.Seconds);
        w.Write(j.Went.Broken); w.Write(j.Went.Next); w.Write(j.Went.Since); w.Write(j.Went.Peopled); w.Write((int)j.Depth);
        w.Write(j.Hour); w.Write(j.Written.Ticks);
        w.Write(j.Past.Length);
        foreach (Visit p in j.Past)
        {
            w.Write(p.Id.ToByteArray()); w.Write(p.Seed); w.Write((int)p.Form); w.Write(p.Left); w.Write(p.Sites);
            w.Write((int)p.Depth); w.Write(p.Hour);
        }
        Block(w, j.Origin ?? []);
        Block(w, j.Strand?.Save() ?? []);
        Block(w, j.Player);
        if (j.Phase != Passage.Here) { Block(w, j.Air!); return; }
        Block(w, WritePlace(j.Here!));
        FootingTime f = j.Feet!;
        w.Write(f.Clock); w.Write(f.Pending); w.Write(f.Blend); w.Write(f.Step);
        w.Write(f.History.Count);
        using var buffer = new MemoryStream();
        using (var pack = new BrotliStream(buffer, CompressionLevel.Fastest, true)) pack.Write(f.History.AsSpan());
        Block(w, buffer.ToArray());
    });

    public static long Serial(byte[] data)
    {
        using var r = Open(JourneyMagic, data, out _);
        return r.ReadInt64();
    }

    /// <summary>The visits that a generation needs, without opening the land in it.</summary>
    public static HashSet<Guid> Names(byte[] data)
    {
        using var r = Open(JourneyMagic, data, out int version);
        r.BaseStream.Position += 48 + (version >= 9 ? 17 : version >= 5 ? 6 : 0) + (version >= 8 ? 16 : 0);
        HashSet<Guid> names = [];
        for (int n = Count(r, 1000000); n > 0; n--)
        {
            names.Add(new Guid(r.ReadBytes(16)));
            r.BaseStream.Position += 20 + (version >= 9 ? 4 : version >= 5 ? 1 : 0) + (version >= 8 ? 8 : 0);
        }
        return names;
    }

    public static Journey Read(byte[] data)
    {
        using var r = Open(JourneyMagic, data, out int version);
        r.ReadInt64();
        ulong seed = r.ReadUInt64();
        int departures = Count(r, 1000000);
        ulong from = r.ReadUInt64();
        Form form = (Form)r.ReadInt32();
        int side = r.ReadInt32();
        Passage phase = (Passage)r.ReadInt32();
        double seconds = r.ReadDouble();
        if (!Enum.IsDefined(phase) || !Enum.IsDefined(form) || side is < -1 or > 2 || !double.IsFinite(seconds))
            throw new InvalidDataException("Invalid journey.");
        // An older flight must still see the three original destinations,
        // including one that it has already caught.
        Progress went;
        Depth depth;
        if (version >= 9)
        {
            went = new(Count(r, (int)Lands.Depth.Quarter + 1), Count(r, 1000010), Count(r, 1000001), r.ReadBoolean());
            depth = Deep(r.ReadInt32());
        }
        else
        {
            int first = version >= 5 ? Count(r, 1000001) : Math.Max(Voyage.FirstOffer, departures + (phase == Passage.Here ? 0 : 1));
            bool opened = version >= 5 && r.ReadBoolean(), below = version >= 5 && r.ReadBoolean();
            // Whoever had broken the first of them has seen people already. The lands below were those of Half in another light until then, also those that somebody falls to right now.
            int since = departures + (phase == Passage.Here ? 0 : 1);
            went = opened ? new(1, since + Progress.Lower, since, true) : new(0, first);
            depth = below ? Lands.Depth.Quarter : Lands.Depth.Half;
        }
        // Nobody wrote down when an older book was closed. So no time has gone by since.
        double hour = version >= 8 ? r.ReadDouble() : 0;
        long written = version >= 8 ? r.ReadInt64() : 0;
        if (!(hour >= 0) || !double.IsFinite(hour) || written < 0 || written > DateTime.MaxValue.Ticks) throw new InvalidDataException("Invalid time.");
        Visit[] past = new Visit[Count(r, 1000000)];
        for (int i = 0; i < past.Length; i++)
            past[i] = new(new Guid(r.ReadBytes(16)), r.ReadUInt64(), (Form)r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), version >= 9 ? Deep(r.ReadInt32()) : version >= 5 && r.ReadBoolean() ? Lands.Depth.Quarter : Lands.Depth.Half, version >= 8 ? r.ReadDouble() : 0);
        if (past.Any(p => !(p.Hour >= 0) || !double.IsFinite(p.Hour))) throw new InvalidDataException("Invalid time.");
        byte[]? origin = version >= 2 ? Bytes(r) : null;
        Strand? strand = version >= 7 ? Strand.Load(Bytes(r)) : null;
        byte[] player = Bytes(r);
        Place? here = null;
        FootingTime? feet = null;
        byte[]? air = null;
        if (phase == Passage.Here)
        {
            here = ReadPlace(Bytes(r));
            if (here.Shard.Seed != from || here.Shard.Form != form) throw new InvalidDataException("Wrong land.");
            double clock = r.ReadDouble();
            bool pending = r.ReadBoolean();
            float blend = r.ReadSingle();
            long step = r.ReadInt64();
            byte[] history = new byte[Count(r, 16 << 20)];
            using var unpack = new BrotliStream(new MemoryStream(Bytes(r)), CompressionMode.Decompress);
            unpack.ReadExactly(history);
            feet = new(clock, pending, blend, step, history);
        }
        else air = Bytes(r);
        End(r);
        return new(seed, departures, from, form, side, phase, seconds, past, player, here, feet, air, origin is { Length: > 0 } ? origin : null, went, depth, strand, hour, new DateTime(written, DateTimeKind.Utc));
    }
}
