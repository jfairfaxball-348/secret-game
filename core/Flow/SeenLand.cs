using System.Numerics;
using System.Runtime.InteropServices;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Flow;

/// <summary>One of the <see cref="Sinkers"/> as it is on the screen.</summary>
/// <param name="At">The middle of its foot.</param>
/// <param name="Full">How much of what it could hold is in it, 0 to 1.</param>
/// <param name="Hung">Where the line that it hangs from comes down, if it is one of two on one line.</param>
public readonly record struct SeenSinker(Vector3 At, Vector3 Speed, Vector2 Tilt, float Turn, float Radius, float Tall, float Full, bool Rests, bool Gone, Vector2? Hung)
{
    public float Top => At.Y + Tall;
    /// <summary>How high its top is, so far from its middle. It leans.</summary>
    public float TopAt(float dx, float dz) => Top + Tilt.X * dx + Tilt.Y * dz;
    /// <summary>How wide it is at a height above its foot.</summary>
    public float WideAt(float above) => Radius * (1f - (1f - Sinker.Narrow) * Math.Clamp(above / Tall, 0f, 1f));
    /// <summary>See <see cref="Sinker.Mass"/>.</summary>
    public float Mass => Sinker.MassOf(Radius, Full);
}

/// <summary>
/// A land as it is on the screen: somewhere between the last two pictures of it (see <see cref="LandPicture"/>). The land itself is
/// worked on by a thread of its own and must not be asked in the meantime. This can be asked at any moment by whatever stands,
/// walks, floats or lands on it, and the answer is what the player sees there.
/// </summary>
public sealed class SeenLand : IGround
{
    /// <summary>Is the line to a point clear of banks, pools and hanging weights?</summary>
    public bool ClearTo(Vector3 eye, Vector3 point)
    {
        int n = (int)MathF.Ceiling(Vector3.Distance(eye, point) / 0.45f);
        for (int i = 1; i < n; i++)
        {
            var p = Vector3.Lerp(eye, point, i / (float)n);
            if (Has(p.X, p.Z) && p.Y < GroundAt(p.X, p.Z) + DepthAt(p.X, p.Z)) return false;
            for (int k = 0; k < Sinkers; k++)
            {
                var pot = SinkerAt(k);
                if (pot.Gone || p.Y < pot.At.Y || p.Y > pot.Top) continue;
                float x = p.X - pot.At.X, z = p.Z - pot.At.Z;
                if (x*x + z*z < pot.Radius * pot.Radius) return false;
            }
        }
        return true;
    }

    /// <summary>What a picture holds for each cell.</summary>
    private const int Ground = 0, Depth = 1, Speed = 3, Numbers = 4;

    private readonly byte[][] _pictures;
    /// <summary>For each cell how fast the fluid runs along x and z. The shaders need not know, so it is not in the pictures.</summary>
    private readonly float[][] _ways;
    private SeenSinker[][] _sinkers = [[], [], []];
    private int _width, _height;
    private float _cell;
    private Brink? _brink;
    private int _before, _now = 1, _next = 2;
    /// <summary>Where weight leans towards weight: how much lower each block of cells feels for the fluid about it (<see cref="FlowGrid.FindLakes"/>), and how much each sinker could hold, in m³.</summary>
    private readonly float[][] _lakes = [[], [], []];
    private float[] _holds = [];
    private float _block;

    public SeenLand(FlowGrid grid)
    {
        (_width, _height, _cell, _brink, Leans, _block) = (grid.Width, grid.Height, grid.Settings.CellSize, grid.Brink, grid.Leans, grid.Block);
        if (Leans > 0f) for (int i = 0; i < 3; i++) _lakes[i] = new float[grid.BlocksX * grid.BlocksY];
        _pictures = [new byte[_width * _height * 16], new byte[_width * _height * 16], new byte[_width * _height * 16]];
        _ways = [new float[_width * _height * 2], new float[_width * _height * 2], new float[_width * _height * 2]];
    }

    /// <summary>Is another land from now on, for everybody who asks this one. The other must not be used any more.</summary>
    public void Become(SeenLand other)
    {
        (_width, _height, _cell, _brink, _sinkers) = (other._width, other._height, other._cell, other._brink, other._sinkers);
        (_before, _now, _next, Blend) = (other._before, other._now, other._next, other.Blend);
        Remains = other.Remains;
        (Leans, _holds, _block) = (other.Leans, other._holds, other._block);
        other._lakes.CopyTo(_lakes, 0);
        other._pictures.CopyTo(_pictures, 0);
        other._ways.CopyTo(_ways, 0);
    }

    /// <summary>Cells along each side.</summary>
    public int Width => _width;
    public int Height => _height;

    /// <summary>How strongly weight leans towards weight here. See <see cref="FlowGrid.Leans"/>.</summary>
    public float Leans { get; private set; }

    /// <summary>How much lower each block of cells feels in the later picture for the fluid about it, in metres, row by row. Empty where nothing leans.</summary>
    public float[] Lakes => _lakes[_now];

    /// <summary>What is in a sinker that is so full, in m³. Only where weight leans.</summary>
    public float HeldAt(int k, float full) => k < _holds.Length ? _holds[k] * full : 0f;

    /// <summary>Which way fluid would run there only because of the other fluid about it, and how steeply, in metres for every metre.</summary>
    public Vector2 LeanAt(float x, float z)
    {
        if (Leans <= 0f) return Vector2.Zero;
        int across = (int)(_width * _cell / _block + 0.5f), down = (int)(_height * _cell / _block + 0.5f);
        x = Math.Clamp(x / _block + across * 0.5f - 0.5f, 0f, across - 1f);
        z = Math.Clamp(z / _block + down * 0.5f - 0.5f, 0f, down - 1f);
        int middleX = (int)MathF.Floor(x + 0.5f), middleZ = (int)MathF.Floor(z + 0.5f);
        float fx = x - middleX, fz = z - middleZ, alongX = 0f, alongZ = 0f;
        float[] before = _lakes[_before], now = _lakes[_now];
        static float Weight(int k, float f) => k == 0 ? 0.75f - f * f : 0.5f * (0.5f + k * f) * (0.5f + k * f);
        static float Steep(int k, float f) => k == 0 ? -2f * f : k * (0.5f + k * f);
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int p = Math.Clamp(middleZ + j, 0, down - 1) * across + Math.Clamp(middleX + i, 0, across - 1);
                float low = before[p] + (now[p] - before[p]) * Blend;
                alongX += Steep(i, fx) * Weight(j, fz) * low;
                alongZ += Weight(i, fx) * Steep(j, fz) * low;
            }
        return new Vector2(alongX, alongZ) / _block;
    }

    /// <summary>0 shows the earlier picture, 1 the later one.</summary>
    public float Blend { get; set; }

    /// <summary>The next picture, once it has been taken. Nobody but whoever takes it looks at it until <see cref="Turn"/>.</summary>
    public byte[] Next => _pictures[_next];

    public IReadOnlyList<Remnant> Remains { get; private set; } = [];

    /// <summary>Takes the next picture of a land. This may be done by the thread that works on the land, while others ask about the last two.</summary>
    public void Take(Land land, LandPicture picture)
    {
        // Shared immutable poses. HandOver appends on the main thread only.
        if (!ReferenceEquals(Remains, land.Remains)) Remains = land.Remains;
        picture.Write(MemoryMarshal.Cast<byte, float>(_pictures[_next].AsSpan()));
        picture.WriteWays(_ways[_next]);
        List<Sinker> all = land.Sinkers.All;
        if (Leans > 0f)
        {
            land.Grid.FindLakes(_lakes[_next]);
            if (_holds.Length != all.Count) _holds = new float[all.Count];
            for (int k = 0; k < all.Count; k++) _holds[k] = (float)land.Grid.CubicMetresOf(all[k].Most);
        }
        if (_sinkers[_next].Length != all.Count) _sinkers[_next] = new SeenSinker[all.Count];
        for (int k = 0; k < all.Count; k++)
        {
            Sinker s = all[k];
            _sinkers[_next][k] = new SeenSinker(s.At, s.Speed, s.Tilt, s.Turn, s.Radius, s.Tall, s.Full, s.Rests, s.Gone, s.Partner >= 0 ? s.Hung : null);
        }
    }

    /// <summary>Shows a land as it is now, for whoever has no use for a picture between two others: tests and bots.</summary>
    public static SeenLand Of(Land land)
    {
        var picture = new LandPicture(land.Grid);
        var seen = new SeenLand(land.Grid);
        for (int i = 0; i < 2; i++)
        {
            seen.Take(land, picture);
            seen.Turn();
        }
        return seen;
    }

    /// <summary>The later of the two pictures that show.</summary>
    public byte[] Now => _pictures[_now];
    public byte[] Previous => _pictures[_before];

    /// <summary>The two pictures currently underfoot can both predate the actual land
    /// if a worker was busy at quit. Keep their velocities and moving footholds too.</summary>
    public void History(Stream stream, bool read)
    {
        void Transfer(Span<byte> bytes)
        {
            if (read) stream.ReadExactly(bytes);
            else stream.Write(bytes);
        }
        foreach (int i in new[] { _before, _now })
        {
            Transfer(_pictures[i]);
            Transfer(MemoryMarshal.AsBytes(_ways[i].AsSpan()));
            if (read)
            {
                int n = stream.ReadByte();
                if (n is < 0 or > Flow.Sinkers.Most) throw new InvalidDataException("Invalid number of footholds.");
                _sinkers[i] = new SeenSinker[n];
            }
            else stream.WriteByte(checked((byte)_sinkers[i].Length));
            var fields = new Saving.Fields(stream, read);
            for (int k = 0; k < _sinkers[i].Length; k++)
            {
                SeenSinker a = _sinkers[i][k];
                SeenSinker value = new(fields.Value(a.At), fields.Value(a.Speed), fields.Value(a.Tilt), fields.Value(a.Turn),
                    fields.Value(a.Radius), fields.Value(a.Tall), fields.Value(a.Full), fields.Value(a.Rests), fields.Value(a.Gone), fields.Value(a.Hung));
                if (read) _sinkers[i][k] = value;
            }
            if (Leans <= 0f) continue;
            Transfer(MemoryMarshal.AsBytes(_lakes[i].AsSpan()));
            if (read && _holds.Length != _sinkers[i].Length) _holds = new float[_sinkers[i].Length];
            Transfer(MemoryMarshal.AsBytes(_holds.AsSpan()));
        }
    }

    /// <summary>The picture that was written becomes the later one, and the later one the earlier.</summary>
    public void Turn() => (_before, _now, _next) = (_now, _next, _before);

    /// <summary>Whether there is land at a place. If it fills its grid it ends in the middle of the outermost cells, as the drawn ground does.</summary>
    public bool Has(float x, float z) => _brink != null ? _brink.At(x, z) >= 0f : MathF.Abs(x) <= (_width - 1) * 0.5f * _cell && MathF.Abs(z) <= (_height - 1) * 0.5f * _cell;

    /// <summary>The way inwards from a place, away from the nearest edge or back to it from outside.</summary>
    public Vector2 Inwards(float x, float z) => _brink?.Inwards(x, z) ?? IGround.ToTheMiddle(x, z);

    /// <summary>The height of the ground at a place, in metres from the middle of the land. Beyond the rim it is that of the rim.</summary>
    public float GroundAt(float x, float z) => At(x, z, Ground);

    /// <summary>How deep the fluid stands at a place, or 0.</summary>
    public float DepthAt(float x, float z) => MathF.Max(At(x, z, Depth), 0f);

    /// <summary>How fast the fluid runs there, in m/s.</summary>
    public float SpeedAt(float x, float z) => At(x, z, Speed);

    /// <summary>How fast and which way the fluid runs there, in m/s.</summary>
    public Vector2 FlowAt(float x, float z)
    {
        x = Math.Clamp(x / _cell + _width * 0.5f - 0.5f, 0f, _width - 1.001f);
        z = Math.Clamp(z / _cell + _height * 0.5f - 0.5f, 0f, _height - 1.001f);
        int left = (int)x, top = (int)z, p = 2 * (top * _width + left);
        float fx = x - left, fz = z - top;
        float[] before = _ways[_before], now = _ways[_now];
        Vector2 At(int i) => new(before[i] + (now[i] - before[i]) * Blend, before[i + 1] + (now[i + 1] - before[i + 1]) * Blend);
        int down = 2 * _width;
        return Vector2.Lerp(Vector2.Lerp(At(p), At(p + 2), fx), Vector2.Lerp(At(p + down), At(p + down + 2), fx), fz);
    }

    /// <summary>How many things stand on the land or hang over it. Each keeps its number for ever.</summary>
    public int Sinkers => _sinkers[_now].Length;

    public SeenSinker SinkerAt(int k)
    {
        SeenSinker now = _sinkers[_now][k];
        if (k >= _sinkers[_before].Length) return now;
        SeenSinker before = _sinkers[_before][k];
        return now with { At = Vector3.Lerp(before.At, now.At, Blend), Tilt = Vector2.Lerp(before.Tilt, now.Tilt, Blend), Full = before.Full + (now.Full - before.Full) * Blend };
    }

    /// <summary>How one of them changes its way just now, in m/s², as it can be told from two pictures. What goes round something does not go on straight.</summary>
    public Vector3 SwervesAt(int k) => k < _sinkers[_before].Length && k < _sinkers[_now].Length ? (_sinkers[_now][k].Speed - _sinkers[_before][k].Speed) * 30f : Vector3.Zero;

    /// <summary>How much the ground rises towards x and towards z, metre for metre.</summary>
    public (float X, float Z) SlopeAt(float x, float z)
    {
        float half = 0.5f * _cell;
        return ((GroundAt(x + half, z) - GroundAt(x - half, z)) / _cell, (GroundAt(x, z + half) - GroundAt(x, z - half)) / _cell);
    }

    /// <summary>The same smooth surface that the shaders draw, as in <see cref="LandPicture.Smooth"/>.</summary>
    private float At(float x, float z, int what)
    {
        if (_brink != null) (x, z) = _brink.Onto(x, z) is var at ? (at.X, at.Y) : default;
        x = x / _cell + _width * 0.5f - 0.5f;
        z = z / _cell + _height * 0.5f - 0.5f;
        // The surface ends in the middle of the outermost cells.
        x = Math.Clamp(x, 0f, _width - 1f);
        z = Math.Clamp(z, 0f, _height - 1f);
        ReadOnlySpan<float> before = MemoryMarshal.Cast<byte, float>(_pictures[_before]), now = MemoryMarshal.Cast<byte, float>(_pictures[_now]);
        int middleX = (int)MathF.Floor(x + 0.5f), middleZ = (int)MathF.Floor(z + 0.5f);
        float fx = x - middleX, fz = z - middleZ, sum = 0f;
        static float Weight(int k, float f) => k == 0 ? 0.75f - f * f : 0.5f * (0.5f + k * f) * (0.5f + k * f);
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int p = (Math.Clamp(middleZ + j, 0, _height - 1) * _width + Math.Clamp(middleX + i, 0, _width - 1)) * Numbers + what;
                sum += Weight(i, fx) * Weight(j, fz) * (before[p] + (now[p] - before[p]) * Blend);
            }
        return sum;
    }
}
