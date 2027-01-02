using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using SecretGame.Core.Util;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Flow;

/// <summary>
/// A whole land as a small block of bytes, and back, exactly: a land that was saved and loaded goes on to the last bit like
/// one that was not. That works because every number in it is a whole multiple of a known step (<see cref="FlowGrid.Unit"/>).
///
/// Layout: "SGLD", version (2 bytes), two spare bytes, checksum of all that follows (4), length of the body before packing (4),
/// the packed body. Every change to the body raises <see cref="Version"/>, keeps a reader for the old one, and adds a file
/// written by the old one to tests/data.
///
/// The tuning in <see cref="FlowSettings"/> is not saved, so old lands follow new tuning. Only the size of a cell and the kind of rim are.
/// </summary>
public static class LandFile
{
    /// <summary>
    /// 1: Session 02. 2: Session 05, whatever stands on the land, hangs over it or flies, after everything else. 3: Session 07, where the land ends, after the kind of rim.
    /// </summary>
    // 4: Session 09. The clay that stays, in the posture of the last blow.
    // 5: the measures of the owner at the instant of each loss.
    // 6: pressures and displacements still due after a sinker hits.
    // 7: the signs and fittings in the fired clay.
    // 8: what comes down from other lands, its books, and how fast a lump may fall.
    // 9: how strongly weight leans towards weight there, and how far aside that draws each lump.
    public const ushort Version = 9;
    private const int HeadLength = 16;
    private const float PerFine = 256f;
    private static ReadOnlySpan<byte> Magic => "SGLD"u8;

    /// <summary>Detach only what Write reads. The shore and the frozen poses never change.
    /// Recycle a previous copy after its writer has finished. Use between two land steps.</summary>
    public static Land Copy(Land land, Land? buffer = null)
    {
        FlowGrid g = land.Grid;
        if (buffer == null || buffer == land || buffer.Grid.Brink != g.Brink || buffer.Grid.Settings != g.Settings ||
            buffer.Grid.Width != g.Width || buffer.Grid.Height != g.Height)
            buffer = new Land(new FlowGrid(g.Width, g.Height, g.Settings, g.Brink));
        FlowGrid b = buffer.Grid;
        b.Steps = g.Steps;
        b.Leans = g.Leans;
        b.CopyPending(g);
        g.RimUnits.CopyTo(b.RimUnits, 0);
        g.RimSiltUnits.CopyTo(b.RimSiltUnits, 0);
        g.Layers.Hardness.CopyTo(b.Layers.Hardness, 0);
        g.Layers.Bend.CopyTo(b.Layers.Bend, 0);
        g.Layers.Tough.CopyTo(b.Layers.Tough, 0);
        g.Hardness.CopyTo(b.Hardness, 0);
        g.Ground.CopyTo(b.Ground, 0);
        g.Loose.CopyTo(b.Loose, 0);
        g.Depth.CopyTo(b.Depth, 0);
        g.Silt.CopyTo(b.Silt, 0);
        g.FlowX.CopyTo(b.FlowX, 0);
        g.FlowY.CopyTo(b.FlowY, 0);
        buffer.PouredUnits = land.PouredUnits;
        buffer.DrawnUnits = land.DrawnUnits;
        buffer.SprungUnits = land.SprungUnits;
        buffer.DrainedUnits = land.DrainedUnits;
        buffer.RainedUnits = land.RainedUnits;
        buffer.RainedSiltUnits = land.RainedSiltUnits;
        buffer.Falls.Clear();
        buffer.Falls.AddRange(land.Falls);
        buffer.Springs.Clear();
        buffer.Springs.AddRange(land.Springs);
        buffer.Drains.Clear();
        buffer.Drains.AddRange(land.Drains);
        buffer.Remains.Clear();
        buffer.Remains.AddRange(land.Remains);
        buffer.Sinkers.LostUnits = land.Sinkers.LostUnits;
        buffer.Sinkers.All.Clear();
        foreach (Sinker sinker in land.Sinkers.All) buffer.Sinkers.All.Add(sinker.Copy());
        buffer.Flights.LostUnits = land.Flights.LostUnits;
        buffer.Flights.All.Clear();
        buffer.Flights.All.AddRange(land.Flights.All);
        return buffer;
    }

    public static byte[] Write(Land land)
    {
        var body = new MemoryStream();
        using (var w = new BinaryWriter(body, System.Text.Encoding.UTF8, leaveOpen: true)) WriteBody(w, land);
        byte[] plain = body.ToArray();
        var file = new MemoryStream();
        file.Write(stackalloc byte[HeadLength]);
        using (var pack = new BrotliStream(file, new BrotliCompressionOptions { Quality = Effort }, leaveOpen: true)) pack.Write(plain);
        byte[] bytes = file.ToArray();
        Magic.CopyTo(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4), Version);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), plain.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), Checksum.Crc32(bytes.AsSpan(12)));
        return bytes;
    }

    /// <summary>How hard the packer tries, 0 to 11. More is slower and only a little smaller.</summary>
    private const int Effort = 4;

    /// <exception cref="InvalidDataException">The bytes are not a land, are damaged, or come from a newer version.</exception>
    public static Land Read(ReadOnlySpan<byte> bytes, FlowSettings? tuning = null)
    {
        if (bytes.Length < HeadLength || !bytes[..4].SequenceEqual(Magic)) throw new InvalidDataException("This is not a saved land.");
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]);
        if (version > Version) throw new InvalidDataException($"This land was saved by a newer version ({version}).");
        if (version == 0 || BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]) is < 0 or > 128 * 1024 * 1024)
            throw new InvalidDataException("Invalid land version or size.");
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]) != Checksum.Crc32(bytes[12..])) throw new InvalidDataException("This saved land is damaged.");
        var plain = new byte[BinaryPrimitives.ReadInt32LittleEndian(bytes[12..])];
        using (var unpack = new BrotliStream(new MemoryStream(bytes[HeadLength..].ToArray()), CompressionMode.Decompress)) unpack.ReadExactly(plain);
        using var r = new BinaryReader(new MemoryStream(plain));
        return ReadBody(r, tuning ?? new FlowSettings(), version);
    }

    private static void WriteBody(BinaryWriter w, Land land)
    {
        FlowGrid g = land.Grid;
        w.Write((ushort)g.Width);
        w.Write((ushort)g.Height);
        w.Write(g.Settings.CellSize);
        w.Write((byte)g.Settings.Rim);
        w.Write(g.Brink != null);
        if (g.Brink != null) WriteNumbers(w, Array.ConvertAll(g.Brink.Inside, far => (int)(far * Brink.PerMetre)), g.Width);
        foreach (long v in (long[])[g.Steps, land.PouredUnits, land.DrawnUnits, land.SprungUnits, land.DrainedUnits]) w.Write(v);
        w.Write((ushort)land.Springs.Count);
        foreach (Spring s in land.Springs) { w.Write(s.X); w.Write(s.Y); w.Write(s.Radius); w.Write(s.UnitsPerStep); }
        w.Write((ushort)land.Drains.Count);
        foreach (Drain d in land.Drains) { w.Write(d.X); w.Write(d.Y); w.Write(d.Radius); w.Write(d.UnitsPerStep); }
        foreach (long v in g.RimUnits) w.Write(v);
        foreach (long v in g.RimSiltUnits) w.Write(v);
        foreach (float v in g.Layers.Hardness) w.Write(v);
        foreach (float[] field in (float[][])[g.Layers.Bend, g.Layers.Tough]) WriteField(w, g, field, 0, 0, PerFine);
        foreach (float[] field in (float[][])[g.Ground, g.Loose, g.Depth, g.Silt]) WriteField(w, g, field, 0, 0, FlowGrid.PerUnit);
        WriteField(w, g, g.FlowX, 1, 0, FlowGrid.PerUnit);
        WriteField(w, g, g.FlowY, 0, 1, FlowGrid.PerUnit);
        WriteNumbers(w, StaleBands(g), g.Width);
        w.Write((ushort)land.Sinkers.All.Count);
        w.Write(land.Sinkers.LostUnits);
        foreach (Sinker s in land.Sinkers.All) WriteSinker(w, s);
        w.Write((ushort)land.Flights.All.Count);
        w.Write(land.Flights.LostUnits);
        foreach (Lump l in land.Flights.All)
        {
            foreach (float v in (ReadOnlySpan<float>)[l.At.X, l.At.Y, l.At.Z, l.Speed.X, l.Speed.Y, l.Speed.Z, l.Radius, l.Age]) w.Write(v);
            w.Write(l.Units);
            w.Write(l.Most);
            w.Write(l.Bent.X);
            w.Write(l.Bent.Y);
        }
        w.Write(land.Remains.Count);
        foreach (Remnant site in land.Remains)
        {
            site.Write(w);
            w.Write(site.Owner.Code);
            w.Write(site.Marks.Code);
        }
        g.WritePending(w);
        w.Write(land.RainedUnits);
        w.Write(land.RainedSiltUnits);
        w.Write((ushort)land.Falls.Count);
        foreach (Fall f in land.Falls) { w.Write(f.X); w.Write(f.Y); w.Write(f.Radius); w.Write(f.Units); w.Write(f.Silt); w.Write(f.Sings); }
        w.Write(land.Leans);
    }

    /// <summary>These are not whole numbers, so they are written bit by bit as they are.</summary>
    private static void WriteSinker(BinaryWriter w, Sinker s)
    {
        foreach (float v in (ReadOnlySpan<float>)[s.Radius, s.Tall, s.At.X, s.At.Y, s.At.Z, s.Speed.X, s.Speed.Y, s.Speed.Z, s.Tilt.X, s.Tilt.Y, s.TiltSpeed.X, s.TiltSpeed.Y, s.Turn, s.Under, s.Sunk, s.Hung.X, s.Hung.Y, s.Both]) w.Write(v);
        w.Write(s.Most);
        w.Write(s.Held);
        w.Write((short)s.Partner);
        w.Write((short)s.On);
        w.Write(s.Rests);
        w.Write(s.Gone);
    }

    private static Sinker ReadSinker(BinaryReader r)
    {
        float Next() => r.ReadSingle();
        Vector2 Two() => new(Next(), Next());
        Vector3 Three() => new(Next(), Next(), Next());
        var (radius, tall, at, speed, tilt, tiltSpeed, turn, under, sunk, hung, both) = (Next(), Next(), Three(), Three(), Two(), Two(), Next(), Next(), Next(), Two(), Next());
        return new Sinker(radius, tall, r.ReadInt64())
        {
            At = at, Speed = speed, Tilt = tilt, TiltSpeed = tiltSpeed, Turn = turn, Under = under, Sunk = sunk, Hung = hung, Both = both,
            Held = r.ReadInt64(), Partner = r.ReadInt16(), On = r.ReadInt16(), Rests = r.ReadBoolean(), Gone = r.ReadBoolean(),
        };
    }

    private static Land ReadBody(BinaryReader r, FlowSettings tuning, int version)
    {
        int width = r.ReadUInt16(), height = r.ReadUInt16();
        var settings = tuning with { CellSize = r.ReadSingle(), Rim = (Rim)r.ReadByte() };
        Brink? brink = version >= 3 && r.ReadBoolean() ? new Brink(width, height, settings.CellSize, Array.ConvertAll(ReadNumbers(r, width, height), far => far / Brink.PerMetre)) : null;
        var g = new FlowGrid(width, height, settings, brink);
        g.Steps = r.ReadInt64();
        var land = new Land(g) { PouredUnits = r.ReadInt64(), DrawnUnits = r.ReadInt64(), SprungUnits = r.ReadInt64(), DrainedUnits = r.ReadInt64() };
        for (int n = r.ReadUInt16(); n > 0; n--) land.Springs.Add(new Spring(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadInt64()));
        for (int n = r.ReadUInt16(); n > 0; n--) land.Drains.Add(new Drain(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadInt64()));
        foreach (long[] rim in (long[][])[g.RimUnits, g.RimSiltUnits])
            for (int i = 0; i < rim.Length; i++) rim[i] = r.ReadInt64();
        for (int i = 0; i < Layers.Bands; i++) g.Layers.Hardness[i] = r.ReadSingle();
        foreach (float[] field in (float[][])[g.Layers.Bend, g.Layers.Tough]) ReadField(r, g, field, 0, 0, PerFine);
        foreach (float[] field in (float[][])[g.Ground, g.Loose, g.Depth, g.Silt]) ReadField(r, g, field, 0, 0, FlowGrid.PerUnit);
        ReadField(r, g, g.FlowX, 1, 0, FlowGrid.PerUnit);
        ReadField(r, g, g.FlowY, 0, 1, FlowGrid.PerUnit);
        int[] stale = ReadNumbers(r, width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = g.At(x, y);
                g.Hardness[i] = g.Layers.Hardness[g.Layers.BandAt(i, g.Ground[i] - g.Loose[i]) + stale[y * width + x]] * g.Layers.Tough[i];
            }
        g.Remeasure();
        if (version < 2) return land;
        int many = r.ReadUInt16();
        land.Sinkers.LostUnits = r.ReadInt64();
        for (int k = 0; k < many; k++) land.Sinkers.All.Add(ReadSinker(r));
        many = r.ReadUInt16();
        land.Flights.LostUnits = r.ReadInt64();
        for (int k = 0; k < many; k++)
            land.Flights.All.Add(new Lump
            {
                At = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), Speed = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                Radius = r.ReadSingle(), Age = r.ReadSingle(), Units = r.ReadInt64(), Most = version >= 8 ? r.ReadSingle() : 0f,
                Bent = version >= 9 ? new Vector2(r.ReadSingle(), r.ReadSingle()) : default,
            });
        if (version >= 4)
            for (int i = r.ReadInt32(); i > 0; i--)
            {
                Remnant site = Remnant.Read(r);
                if (version >= 5) site = site with { Owner = new Imprint(r.ReadInt32()) };
                if (version >= 7) site = site with { Marks = Patina.Read(r.ReadUInt64()) };
                land.Remains.Add(site);
            }
        if (version >= 6) g.ReadPending(r);
        if (version >= 8)
        {
            (land.RainedUnits, land.RainedSiltUnits) = (r.ReadInt64(), r.ReadInt64());
            for (int n = r.ReadUInt16(); n > 0; n--) land.Falls.Add(new Fall(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadInt64(), r.ReadInt64(), r.ReadBoolean()));
        }
        if (version >= 9) land.Leans = r.ReadSingle();
        if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Unexpected land data.");
        return land;
    }

    /// <summary>
    /// The rock at the surface is only looked up now and then, so a cell may still hold the hardness of a band it has just
    /// been cut out of. This is how many bands away the one in use is: nearly always none.
    /// </summary>
    private static int[] StaleBands(FlowGrid g)
    {
        var away = new int[g.Width * g.Height];
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                int i = g.At(x, y), band = g.Layers.BandAt(i, g.Ground[i] - g.Loose[i]);
                bool Is(int b) => b is >= 0 and < Layers.Bands && g.Layers.Hardness[b] * g.Layers.Tough[i] == g.Hardness[i];
                int k = 0;
                while (!Is(band + k) && Math.Abs(k) <= Layers.Bands) k = k <= 0 ? 1 - k : -k;
                if (!Is(band + k)) throw new InvalidDataException("A cell has a hardness that is not in its layers.");
                away[y * g.Width + x] = k;
            }
        return away;
    }

    private static void WriteField(BinaryWriter w, FlowGrid g, float[] field, int moreX, int moreY, float perStep)
    {
        int width = g.Width + moreX, height = g.Height + moreY;
        var whole = new int[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float scaled = field[g.At(x, y)] * perStep;
                int n = (int)scaled;
                if (n != scaled) throw new InvalidDataException("A field holds a number that is not whole, so it cannot be saved exactly.");
                whole[y * width + x] = n;
            }
        WriteNumbers(w, whole, width);
    }

    private static void ReadField(BinaryReader r, FlowGrid g, float[] field, int moreX, int moreY, float perStep)
    {
        int width = g.Width + moreX, height = g.Height + moreY;
        int[] whole = ReadNumbers(r, width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) field[g.At(x, y)] = whole[y * width + x] / perStep;
    }

    /// <summary>
    /// Each number is written as its difference from a guess made from its neighbours to the left and above, small numbers of
    /// either sign first, one byte of all of them at a time. Smooth fields then turn into long runs of zeros, which pack to nothing.
    /// </summary>
    private static void WriteNumbers(BinaryWriter w, int[] n, int width)
    {
        var bytes = new byte[n.Length * 4];
        for (int i = 0; i < n.Length; i++)
        {
            int miss = n[i] - Guess(n, i, width);
            uint sign = (uint)((miss << 1) ^ (miss >> 31));
            for (int b = 0; b < 4; b++) bytes[b * n.Length + i] = (byte)(sign >> (8 * b));
        }
        w.Write(bytes);
    }

    private static int[] ReadNumbers(BinaryReader r, int width, int height)
    {
        var n = new int[width * height];
        byte[] bytes = r.ReadBytes(n.Length * 4);
        if (bytes.Length != n.Length * 4) throw new InvalidDataException("This saved land ends too soon.");
        for (int i = 0; i < n.Length; i++)
        {
            uint sign = 0;
            for (int b = 0; b < 4; b++) sign |= (uint)bytes[b * n.Length + i] << (8 * b);
            n[i] = Guess(n, i, width) + ((int)(sign >> 1) ^ -(int)(sign & 1));
        }
        return n;
    }

    private static int Guess(int[] n, int i, int width)
    {
        int x = i % width;
        if (i < width) return x == 0 ? 0 : n[i - 1];
        int above = n[i - width];
        if (x == 0) return above;
        int left = n[i - 1], corner = n[i - width - 1];
        // On a slope, carry the slope on. Beside an edge, follow the edge.
        return corner >= Math.Max(left, above) ? Math.Min(left, above) : corner <= Math.Min(left, above) ? Math.Max(left, above) : left + above - corner;
    }
}
