using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace SecretGame.Core.Flow;

/// <summary>
/// Lower down weight does not only fall. It leans towards other weight.
///
/// For the fluid that is one more height under it: near much of it the ground feels lower. So a lake stands a little higher in its middle, a stream bends towards it, and whoever is full has
/// a hill of fluid about their feet. Who pulls is worked out for blocks of cells, and read off between them without a kink, as everything that is drawn is.
///
/// Three things have to stay as they are. All of it together gives back less than it took (<see cref="Gain"/>), or a wide lake would fall into its own middle. It is worked out anew before
/// every part of a step from what lies there then, or waves would grow. And nothing is summed across vector lanes, as everywhere here.
/// </summary>
public sealed partial class FlowGrid
{
    /// <summary>How strongly weight leans towards weight on this land. 0 above, where nothing in this file is ever run.</summary>
    public float Leans { get; internal set; }

    /// <summary>Cells along the side of a block.</summary>
    public const int Side = 4;
    /// <summary>Blocks beyond every edge of the map, so that nobody has to look whether they are still on it.</summary>
    private const int Margin = 16;
    /// <summary>How far fluid pulls at other fluid, and how near it pulls no harder, in metres.</summary>
    private const float Far = 16f, Soft = 3f;
    /// <summary>How many metres of height one cubic metre makes, one metre away.</summary>
    private const float PullOfFluid = 0.025f;
    /// <summary>The same for what is held in a vessel, which is all in one place.</summary>
    private const float PullOfVessel = 0.16f, FarOfVessel = 12f, SoftOfVessel = 3.5f;
    /// <summary>More depth than this does not pull any harder, in metres. And so much of a block, in metres over one cell, does not pull at all.</summary>
    private const float Deepest = 4f, Traces = 0.5f;

    /// <summary>What is held in one place during the next step: by a vessel, or by somebody.</summary>
    private readonly record struct Held(float X, float Y, float Metres);

    private readonly List<Held> _held = [];
    private float[]? _pull, _kernel;

    private int Across => Width / Side + 2 * Margin;
    private int Down => Height / Side + 2 * Margin;

    /// <summary>Blocks along each side, and how wide one is, in metres.</summary>
    public int BlocksX => Width / Side;
    public int BlocksY => Height / Side;
    public float Block => Side * Settings.CellSize;

    /// <summary>Somebody holds so much there during the next step, in m³. Position in cells.</summary>
    internal void Weigh(float x, float y, float cubicMetres)
    {
        if (Leans > 0f && cubicMetres > 1f) _held.Add(new Held(x, y, cubicMetres));
    }

    /// <summary>How much lower a wide sheet feels for every metre that it is deeper. Below 1, or nothing would hold it apart.</summary>
    public float Gain
    {
        get
        {
            float sum = 0f;
            foreach (float k in Kernel()) sum += k;
            return sum * Side * Side;
        }
    }

    /// <summary>It reaches no further than so many blocks, however small they are.</summary>
    private const int Most = 15, Wide = 2 * Margin;

    /// <summary>By how much a metre of fluid over one cell lowers the blocks round about, row by row, each row padded to a whole number of vectors.</summary>
    private float[] Kernel()
    {
        if (_kernel != null) return _kernel;
        float cell = Settings.CellSize;
        var kernel = new float[(2 * Most + 1) * Wide];
        for (int y = -Most; y <= Most; y++)
            for (int x = -Most; x <= Most; x++)
                kernel[(y + Most) * Wide + x + Most] = PullOfFluid * cell * cell * Falling(MathF.Sqrt(x * x + y * y) * Block, Soft, Far);
        return _kernel = kernel;
    }

    /// <summary>It grows weaker with the distance, and ends without a step.</summary>
    private static float Falling(float away, float soft, float far) => away >= far ? 0f : 1f / (away + soft) - 1f / (far + soft);

    /// <summary>How much lower each block feels for the fluid about it, in metres, row by row. For whoever is not fluid, and for whoever draws it.</summary>
    public void FindLakes(Span<float> into)
    {
        _lakes ??= new float[Across * Down];
        PullOfLakes(_lakes, all: true);
        for (int j = 0; j < BlocksY; j++) _lakes.AsSpan((j + Margin) * Across + Margin, BlocksX).CopyTo(into[(j * BlocksX)..]);
    }

    private float[]? _lakes;

    /// <summary>What lies there pulls, written into a map with a margin. In metres of height, all of it above zero.</summary>
    /// <param name="all">Look at every block. During a step those that are asleep can be left out: there is not enough in them.</param>
    private void PullOfLakes(float[] map, bool all = false)
    {
        Array.Clear(map);
        float[] kernel = Kernel();
        int reach = Math.Min(Most, (int)MathF.Ceiling(Far / Block)), across = Across;
        ref float to = ref MemoryMarshal.GetArrayDataReference(map);
        ref float by = ref MemoryMarshal.GetArrayDataReference(kernel);
        for (int j = 0; j < Height / Side; j++)
        {
            int first = all ? 0 : Width, last = all ? Width : 0;
            for (int y = j * Side; y < (j + 1) * Side && !all; y++) (first, last) = (Math.Min(first, _from[y]), Math.Max(last, _to[y]));
            for (int i = first / Side; i < (last + Side - 1) / Side; i++)
            {
                // Sums of whole units below 256 metres are exact, in whatever order.
                float sum = 0f;
                for (int y = 0; y < Side; y++)
                {
                    int cell = At(i * Side, j * Side + y);
                    sum += (MathF.Min(Depth[cell], Deepest) + MathF.Min(Depth[cell + 1], Deepest)) + (MathF.Min(Depth[cell + 2], Deepest) + MathF.Min(Depth[cell + 3], Deepest));
                }
                if (sum <= Traces) continue;
                var much = new System.Numerics.Vector<float>((sum - Traces) * Leans);
                for (int y = -reach; y <= reach; y++)
                {
                    int row = (j + Margin + y) * across + i + Margin - Most, from = (y + Most) * Wide;
                    for (int x = 0; x < Wide; x += System.Numerics.Vector<float>.Count) Store(Load(ref to, row + x) + much * Load(ref by, from + x), ref to, row + x);
                }
            }
        }
    }

    /// <summary>And so does what is held.</summary>
    private void PullOfHeld(float[] map)
    {
        int across = Across, reach = (int)MathF.Ceiling(FarOfVessel / Block);
        foreach (Held h in _held)
        {
            float x = (h.X + 0.5f) / Side - 0.5f, y = (h.Y + 0.5f) / Side - 0.5f, much = PullOfVessel * Leans * h.Metres;
            int i = (int)MathF.Round(x), j = (int)MathF.Round(y);
            for (int row = Math.Max(j - reach, -2); row <= Math.Min(j + reach, BlocksY + 1); row++)
                for (int column = Math.Max(i - reach, -2); column <= Math.Min(i + reach, BlocksX + 1); column++)
                {
                    float dx = (column - x) * Block, dy = (row - y) * Block;
                    map[(row + Margin) * across + column + Margin] += much * Falling(MathF.Sqrt(dx * dx + dy * dy), SoftOfVessel, FarOfVessel);
                }
        }
    }

    /// <summary>The ground as the fluid feels it while everything pulls.</summary>
    private float[] ApplyLean()
    {
        _pull ??= new float[Across * Down];
        PullOfLakes(_pull);
        PullOfHeld(_pull);
        Ground.CopyTo(_felt, 0);
        int across = Across, blocks = BlocksX + 2;
        Span<float> line = stackalloc float[blocks + 2];
        Vector128<float> before = Vector128.Create(Counts(-1, 0), Counts(-1, 1), Counts(-1, 2), Counts(-1, 3)), middle = Vector128.Create(Counts(0, 0), Counts(0, 1), Counts(0, 2), Counts(0, 3)),
            after = Vector128.Create(Counts(1, 0), Counts(1, 1), Counts(1, 2), Counts(1, 3));
        ref float felt = ref MemoryMarshal.GetArrayDataReference(_felt);
        for (int y = -1; y <= Height; y++)
        {
            // Whatever is asleep does not feel anything.
            bool awake = y >= 0 && _pipeFrom[y] < _pipeTo[y] || y < Height && _pipeFrom[y + 1] < _pipeTo[y + 1];
            if (!awake) continue;
            int j = (y >> 2) + Margin, part = y & 3;
            float a = Counts(-1, part), b = Counts(0, part), c = Counts(1, part);
            for (int i = 0; i < line.Length; i++)
            {
                int at = j * across + i + Margin - 2;
                line[i] = a * _pull[at - across] + b * _pull[at] + c * _pull[at + across];
            }
            int row = At(-Side, y);
            for (int i = 0; i < blocks; i++)
            {
                var lean = before * line[i] + middle * line[i + 1] + after * line[i + 2];
                nuint cell = (nuint)(row + i * Side);
                (Vector128.LoadUnsafe(ref felt, cell) - lean).StoreUnsafe(ref felt, cell);
            }
        }
        return _felt;
    }

    /// <summary>How much of a block, the one before it and the one after it count for the cell so far into it.</summary>
    private static float Counts(int block, int cell)
    {
        float f = (cell + 0.5f) / Side - 0.5f;
        return block == 0 ? 0.75f - f * f : 0.5f * (0.5f + block * f) * (0.5f + block * f);
    }

    /// <summary>How much lower one cell feels now than it is. 0 on a land where nothing leans.</summary>
    public float LeanAt(int x, int y)
    {
        if (_pull == null || Leans <= 0f) return 0f;
        float sum = 0f;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++) sum += Counts(i, x & 3) * Counts(j, y & 3) * _pull[((y >> 2) + Margin + j) * Across + (x >> 2) + Margin + i];
        return sum;
    }
}
