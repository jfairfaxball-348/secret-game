using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Core.Figure;

// Each hollow has a floor of its own. The two lower pools share a saddle.
// The central bowl feeds only the lower of the two lips, until we dam it.
public enum Gift
{
    Leap, Float, Hoist,
    Slip, Glide, Decoy,
    Plunge, Quarry, Shock,
    Pour, Recoil, Drench,
    Draw, Tow, Siphon,
    Strike, Lift, Split,
    Root, Shell, Recover,
    Run, Wade, Vault,
}

/// <summary>Cells run outwards from the crown. Clockwise from above, like the stick.
/// A reach has three beds, a headwater and a fork. Only the orders of the reaches
/// vary. A given benefit always has the same two neighbours down its stream.</summary>
public sealed class Watershed
{
    public const int Size = 128, Ways = 8;
    public const float Centre = (Size - 1) * 0.5f;
    private const float Cut = 0.48f;
    internal static readonly FlowSettings Settings = new()
    {
        CellSize = 0.25f, Rim = Rim.Wall, Gravity = 15, Viscosity = 0.014f,
        Roughness = 0.32f, BeadHeight = 0.045f, BeadDepth = 0.04f
    };

    public FlowGrid Grid { get; } = new(Size, Size, Settings);
    public readonly record struct Reach(Vector2 Axis, float Bend, float Curl, float Neck, float Long, float Short, float Spread, Gift First)
    {
        public Vector2 Across => new(-Axis.Y, Axis.X);
        private float Meander(float u) => Bend * Math.Clamp((u - 11) / 15, 0, 1) + Curl * MathF.Sin((u - 11) * 0.16f);
        private float Divide(float u) => Spread * Math.Clamp((u - 27) / 20, 0, 1);
        public float Bank(float u, int side = 0) => Meander(u) + side * Divide(u);
        public Vector2 At(float u, int side = 0) => new Vector2(Centre) + Axis * u + Across * Bank(u, side);
        public Vector2 Pool(int side) => At(side switch { -1 => Short, 1 => Long, _ => Neck }, side);
        public Gift Gives(int side) => First + (side < 0 ? 1 : side > 0 ? 2 : 0);
    }
    public Reach[] Rivers { get; } = new Reach[Ways];
    public int OriginalDams { get; }
    private readonly float[] _rock, _worn;
    private readonly sbyte[] _dyke, _basin, _river;
    private readonly long[] _held = new long[24];

    public float Wear(int i) => _worn[i];
    public long Held(Gift gift) => _held[(int)gift];
    public static Vector2 Axis(int way)
    {
        var (x, y) = MathF.SinCos(way * MathF.Tau / Ways);
        return new Vector2(x, -y);
    }

    public static int Direction(Vector2 stick) =>
        (int)MathF.Round(MathF.Atan2(stick.X, -stick.Y) * (Ways / MathF.Tau)) & (Ways - 1);

    internal Watershed(ulong seed)
    {
        var rng = Rng.For(seed, "watershed");
        Span<int> order = [0, 1, 2, 3, 4, 5, 6, 7];
        for (int i = 0; i < Ways; i++)
        {
            int j = i + rng.Next(Ways - i);
            (order[j], order[i]) = (order[i], order[j]);
            if (rng.Chance(0.5f)) OriginalDams |= 1 << i;
            Rivers[i] = new Reach(Axis(i), rng.Range(-2.4f, 2.4f), rng.Range(-1.4f, 1.4f),
                rng.Range(23, 26), rng.Range(46, 51), rng.Range(46, 51), rng.Range(9.4f, 11.5f), (Gift)(3 * order[i]));
        }
        int n = Grid.Ground.Length;
        _worn = new float[n];
        _dyke = new sbyte[n];
        _basin = new sbyte[n];
        _river = new sbyte[n];
        Array.Fill(_basin, (sbyte)-1);
        Grid.SetGround(Shape);
        _rock = (float[])Grid.Ground.Clone();
        ShapeDams(OriginalDams);
    }

    private static float Square(float t) => t * t;
    private float Shape(int x, int y)
    {
        var p = new Vector2(x - Centre, y - Centre);
        int i = Grid.At(x, y), k = Direction(p);
        _river[i] = (sbyte)k;
        Reach r = Rivers[k];
        float u = Vector2.Dot(p, r.Axis), v = Vector2.Dot(p, r.Across);
        float h = 17.5f - 0.11f * u + 0.2f * MathF.Sin(v * 0.8f + u * 0.3f);
        float d = v - r.Bank(u);
        if (u < 28)
        {
            // A raised back behind the source keeps each pour on its own side.
            float slope = 9.15f + Math.Max(0, r.Neck - u) * 0.24f;
            h = Math.Min(h, slope + 0.155f * Square(d) + Square(Math.Max(0, 11 - u)));
        }
        float inner = Square(u - r.Neck) + Square(d);
        h = Math.Min(h, 8.5f + 0.062f * inner);
        if (inner < 39) _basin[i] = (sbyte)r.First;
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            float off = v - r.Bank(u, side);
            if (u >= 25 && u <= 48)
            {
                float lip = 9.54f - Math.Max(0, u - 29) * 0.235f;
                h = Math.Min(h, lip + 0.17f * Square(off));
                if (Math.Abs(u - 34) < 1.65f && Math.Abs(off) < 5 && d * side > 0)
                    _dyke[i] = (sbyte)((k + 1) * side);
            }
            float outer = Square(u - (side < 0 ? r.Short : r.Long)) + Square(off);
            h = Math.Min(h, 3.5f + 0.079f * outer);
            if (outer < 61) _basin[i] = (sbyte)r.Gives(side);
        }
        return h;
    }

    internal void ShapeDams(int dams)
    {
        for (int i = 0; i < _dyke.Length; i++)
        {
            int k = _dyke[i];
            if (k != 0)
                Grid.Ground[i] = ((dams & (1 << (Math.Abs(k) - 1))) != 0) == (k > 0) ? 13f : _rock[i] - _worn[i];
        }
    }

    // The same rock is underneath. Reuse the large arrays and wash away the
    // depth, motion and all previous cuts without generating another hill.
    internal void Wash()
    {
        Array.Clear(_worn);
        Array.Clear(_held);
        _rock.CopyTo(Grid.Ground, 0);
        ShapeDams(OriginalDams);
        Array.Clear(Grid.Depth);
        Array.Clear(Grid.FlowX);
        Array.Clear(Grid.FlowY);
        Array.Clear(Grid.Speed);
        Grid.Steps = 0;
    }

    // The inside has no loose banks to topple into its pools. Only moving,
    // substantial strands cut the bed, by at most the thickness of the glaze.
    internal int Measure(bool cut, int previous)
    {
        Array.Clear(_held);
        FlowGrid g = Grid;
        for (int y = 0; y < Size; y++)
        {
            int start = g.At(0, y);
            for (int i = start; i < start + Size; i++)
            {
                float depth = g.Depth[i];
                if (depth == 0) continue;
                int basin = _basin[i];
                if (basin >= 0) _held[basin] += (long)(depth * FlowGrid.PerUnit);
                if (!cut || depth < 0.035f || g.Speed[i] < 0.7f || g.Ground[i] > _rock[i]) continue;
                float rate = Math.Min(1, depth * 2) * Math.Min(1, (g.Speed[i] - 0.7f) * 0.42f);
                _worn[i] = FlowGrid.Quantise(Math.Min(Cut, _worn[i] + 0.005f * rate));
                g.Ground[i] = _rock[i] - _worn[i];
            }
        }
        // The two waterlines differ slightly. A ripple cannot chatter a benefit on and off.
        int awake = 0;
        for (int i = 0; i < _held.Length; i++)
            if (_held[i] >= g.UnitsOf(Slope.Need((Gift)i) * ((previous & (1 << i)) == 0 ? 1 : 0.88)))
                awake |= 1 << i;
        return awake;
    }

    // Call back a whole branch from its ends inwards, including the last film.
    // Account for every drop once, even where the stick lies on a divide.
    internal long Recall(int way, long wanted)
    {
        long left = wanted;
        var r = Rivers[way];
        foreach (int side in (ReadOnlySpan<int>)[-1, 1, 0])
        {
            Vector2 p = r.Pool(side);
            left -= Grid.Draw(p.X, p.Y, 8, Math.Min(left, side == 0 ? wanted : wanted / 2));
        }
        if (left > 0)
        {
            for (int i = 0; i < _river.Length && left > 0; i++)
            {
                if (_river[i] != way) continue;
                long take = Math.Min(left, (long)(Grid.Depth[i] * FlowGrid.PerUnit));
                Grid.Depth[i] -= take * FlowGrid.Unit;
                left -= take;
            }
        }
        return wanted - left;
    }

    // Only the insides of a closed grid change. Exact moving water and cuts,
    // including a flowing pipe across a cell just emptied by a draw.
    internal void Keep(Saving.Fields s, int dams)
    {
        FlowGrid g = Grid;
        g.Steps = s.Value(g.Steps);
        if (!s.Reading)
        {
            for (int y = 0; y < Size; y++)
                for (int i = g.At(0, y); i < g.At(Size, y); i++)
                {
                    if (g.Depth[i] == 0 && g.FlowX[i] == 0 && g.FlowY[i] == 0 && _worn[i] == 0) continue;
                    s.Value(i);
                    s.Value(g.Depth[i]); s.Value(g.FlowX[i]); s.Value(g.FlowY[i]); s.Value(_worn[i]);
                }
            s.Value(-1);
            return;
        }
        int last = -1;
        for (int i = s.Value(0); i != -1; i = s.Value(0))
        {
            if (i <= last || i >= g.Depth.Length) throw new InvalidDataException("Bad cell.");
            last = i;
            float depth = s.Value(0f), x = s.Value(0f), y = s.Value(0f), cut = s.Value(0f);
            if (!(depth >= 0 && depth < 256 && cut >= 0 && cut <= 0.5f && float.IsFinite(x) && float.IsFinite(y)))
                throw new InvalidDataException("Bad channel.");
            g.Depth[i] = depth;
            g.FlowX[i] = x;
            g.FlowY[i] = y;
            _worn[i] = cut;
            g.Ground[i] = _rock[i] - cut;
        }
        ShapeDams(dams);
        g.Remeasure();
    }
}
