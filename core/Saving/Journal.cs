namespace SecretGame.Core.Saving;

/// <summary>Four slots, each complete in itself. Replace only the oldest. A crash anywhere
/// before the same-directory rename leaves even the previous three untouched. No mutable
/// pointer file, ordering by modification time or reliance on a clean shutdown.</summary>
public sealed class Journal(string directory)
{
    private long _serial;
    private string Slot(long n) => Path.Combine(directory, $"{n % 4}.dat");
    private string FileOf(Visit p) => Path.Combine(directory, $"{p.Id:N}.dat");

    public Journey? Open()
    {
        List<(long Serial, byte[] Data)> good = [];
        bool found = false;
        for (int i = 0; i < 4; i++)
        {
            string file = Slot(i);
            if (!File.Exists(file)) continue;
            found = true;
            try
            {
                byte[] data = File.ReadAllBytes(file);
                long serial = JourneyFile.Serial(data);
                if (serial > 0 && serial % 4 == i) good.Add((serial, data));
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException) { }
        }
        foreach (var (serial, data) in good.OrderByDescending(g => g.Serial))
        {
            try
            {
                Journey j = JourneyFile.Read(data);
                if (j.Past.Any(p => !File.Exists(FileOf(p)))) continue;
                _serial = serial;
                return j;
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException) { }
        }
        if (found) throw new InvalidDataException("No intact generation. Files left untouched.");
        return null;
    }

    public Place Earlier(Visit visit)
    {
        Place place = JourneyFile.ReadPlace(File.ReadAllBytes(FileOf(visit)));
        if (place.Shard.Seed != visit.Seed || place.Shard.Form != visit.Form || place.Shard.Land.Remains.Count != visit.Sites)
            throw new InvalidDataException("Mismatched visit.");
        return place;
    }

    private readonly HashSet<Guid> _fresh = [];

    /// <summary>Writes a visit that no generation names yet. Until one does, nobody may sweep it away.</summary>
    public void Store(Visit visit, Place place)
    {
        lock (_fresh) _fresh.Add(visit.Id);
        Atomic(FileOf(visit), JourneyFile.WritePlace(place), false);
    }

    public void Save(Journey j)
    {
        long serial = checked(_serial + 1);
        Atomic(Slot(serial), JourneyFile.Write(j, serial), true);
        _serial = serial;
        lock (_fresh) foreach (Visit p in j.Past) _fresh.Remove(p.Id);
    }

    /// <summary>Takes away the visits that nothing leads to any more. Each of the four generations may still be needed, and so may whatever was written since the last.
    /// If one of them cannot be read, nobody knows what it needed, and everything stays. Only the writer may call this, between two of its pages.</summary>
    public int Sweep(Visit[] now)
    {
        if (!Directory.Exists(directory)) return 0;
        HashSet<Guid> needed = [.. now.Select(p => p.Id)];
        try
        {
            for (int i = 0; i < 4; i++) if (File.Exists(Slot(i))) needed.UnionWith(JourneyFile.Names(File.ReadAllBytes(Slot(i))));
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException or NotSupportedException) { return 0; }
        int gone = 0;
        foreach (string file in Directory.GetFiles(directory))
        {
            string name = Path.GetFileName(file);
            if (!name.EndsWith(".dat") && !name.EndsWith(".dat.new") || !Guid.TryParseExact(name[..name.IndexOf('.')], "N", out Guid id) || needed.Contains(id)) continue;
            lock (_fresh) if (_fresh.Contains(id)) continue;
            File.Delete(file);
            gone++;
        }
        return gone;
    }

    private void Atomic(string file, byte[] bytes, bool replace)
    {
        Directory.CreateDirectory(directory);
        string pending = file + ".new";
        using (var f = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            f.Write(bytes);
            f.Flush(true);
        }
        File.Move(pending, file, replace);
    }
}
