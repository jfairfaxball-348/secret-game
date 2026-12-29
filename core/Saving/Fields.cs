using System.Numerics;
using System.Text;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Saving;

/// <summary>One explicit layout shared by the reader and writer. Fixed little-endian scalars, no
/// runtime type names, padding, reflection or lossy coordinates. Only use between simulation steps.
/// The write side returns its argument unchanged. See JourneyFile for the enclosing version.</summary>
public sealed class Fields
{
    private readonly BinaryReader? _r;
    private readonly BinaryWriter? _w;
    public bool Reading => _r != null;
    public BinaryReader Reader => _r ?? throw new InvalidOperationException();
    public BinaryWriter Writer => _w ?? throw new InvalidOperationException();

    internal Fields(Stream stream, bool read)
    {
        if (read) _r = new BinaryReader(stream, Encoding.UTF8, true);
        else _w = new BinaryWriter(stream, Encoding.UTF8, true);
    }

    public static byte[] Write(Action<Fields> keep)
    {
        using var data = new MemoryStream();
        keep(new Fields(data, false));
        return data.ToArray();
    }

    public static void Read(byte[] bytes, Action<Fields> keep)
    {
        using var data = new MemoryStream(bytes, false);
        keep(new Fields(data, true));
        if (data.Position != data.Length) throw new InvalidDataException("Unexpected data at end of record.");
    }

    public int Value(int n) { if (Reading) return Reader.ReadInt32(); Writer.Write(n); return n; }
    public long Value(long n) { if (Reading) return Reader.ReadInt64(); Writer.Write(n); return n; }
    public ulong Value(ulong n) { if (Reading) return Reader.ReadUInt64(); Writer.Write(n); return n; }
    public float Value(float n) { if (Reading) return Reader.ReadSingle(); Writer.Write(n); return n; }
    public double Value(double n) { if (Reading) return Reader.ReadDouble(); Writer.Write(n); return n; }
    public bool Value(bool b) { if (Reading) return Reader.ReadBoolean(); Writer.Write(b); return b; }
    public T Value<T>(T v) where T : struct, Enum => Reading ? (T)Enum.ToObject(typeof(T), Reader.ReadInt32()) : Put(v);
    private T Put<T>(T v) where T : struct, Enum { Writer.Write(Convert.ToInt32(v)); return v; }
    public Vector2 Value(Vector2 v) => new(Value(v.X), Value(v.Y));
    public Vector3 Value(Vector3 v) => new(Value(v.X), Value(v.Y), Value(v.Z));
    public Vector2? Value(Vector2? v) => Value(v.HasValue) ? Value(v.GetValueOrDefault()) : null;
    public void Vectors(Vector3[] a) { for (int i = 0; i < a.Length; i++) a[i] = Value(a[i]); }
    public void Bones(Pose p) { Vectors(p.Joints); Vectors(p.Fronts); }

    public int Count(int n, int limit = 65536)
    {
        int count = Value(n);
        return count >= 0 && count <= limit ? count : throw new InvalidDataException("Invalid count.");
    }

    public void Set(HashSet<int> items)
    {
        int n = Count(items.Count);
        if (Reading)
        {
            items.Clear();
            while (n-- > 0) items.Add(Reader.ReadInt32());
        }
        else foreach (int item in items) Writer.Write(item);
    }

    public void List<T>(List<T> items, Func<T, T> keep)
    {
        int n = Count(items.Count);
        if (Reading)
        {
            items.Clear();
            for (int i = 0; i < n; i++) items.Add(keep(default!));
        }
        else foreach (T item in items) keep(item);
    }
}
