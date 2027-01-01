using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>
/// A land as it is seen from far away: every other cell of it, with the light of the sun already on it, and how it broke off. Nothing of the land is kept, so that the whole strand can be looked at
/// while one stands on another land.
/// </summary>
public sealed class Vista
{
    public const int Size = 128;
    public readonly ulong Seed;
    /// <summary>Which of the two lights it lies in.</summary>
    public readonly bool Below;
    /// <summary>Row by row: how high the ground is, how deep the fluid, and how far inside the edge it is. The last is two in one: whole 64ths of a metre by which the layers are
    /// bent, and in what is left of it how much sun there is, up to 0.98.</summary>
    public readonly Vector4[] Cells = new Vector4[Size * Size];
    /// <summary>What it is made of, for each band of rock: how hard it is, and a tone of its own.</summary>
    public readonly float[] Bands;
    /// <summary>As in <see cref="BrokenStone.Picture"/>.</summary>
    public readonly Vector4[] Stone;
    /// <summary>How wide it is, and how high it lies on the whole, in metres.</summary>
    public readonly float Wide, Middle;
    /// <summary>Who lived there when it was last looked at.</summary>
    public readonly Hearth[] Hearths;

    /// <param name="sun">Towards the light.</param>
    public Vista(Land land, ulong seed, bool below, Vector3 sun, Hearth[]? hearths = null)
    {
        (Seed, Below, Wide, Hearths) = (seed, below, land.Wide, hearths ?? []);
        FlowGrid g = land.Grid;
        if (g.Width != 2 * Size || g.Height != 2 * Size || g.Brink == null) throw new ArgumentException("Only whole lands are seen from far away.");
        double sum = 0;
        int solid = 0;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int k = g.At(2 * x, 2 * y);
                float inside = g.Brink.Inside[2 * y * g.Width + 2 * x];
                // Streams are narrower than what is left out. The deepest of four stands for all of them.
                float deep = MathF.Max(MathF.Max(g.Depth[k], g.Depth[k + 1]), MathF.Max(g.Depth[k + g.Stride], g.Depth[k + g.Stride + 1]));
                Cells[y * Size + x] = new Vector4(g.Ground[k], deep, inside, 1f);
                if (inside <= 0f) continue;
                sum += g.Ground[k];
                solid++;
            }
        Middle = solid > 0 ? (float)(sum / solid) : 10f;
        Level();
        Light(sun);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                Cells[y * Size + x].W = 0.98f * Cells[y * Size + x].W + MathF.Floor(64f * g.Layers.Bend[g.At(2 * x, 2 * y)]);
        Bands = Tones(g.Layers);
        Stone = new BrokenStone(g.Brink.Smooth, g.Verges, 1, true).Picture;
    }

    /// <summary>The rock itself. Bands that follow each other and are as hard make one bed, and every bed has a tone of its own.</summary>
    public static float[] Tones(Layers layers)
    {
        var all = new float[2 * Layers.Bands];
        float tone = 0.5f;
        for (int i = 0; i < Layers.Bands; i++)
        {
            uint h = (uint)i * 2654435761u;
            if (i == 0 || MathF.Abs(layers.Hardness[i] - layers.Hardness[i - 1]) >= 0.01f) tone = (h >> 16) / 65535f;
            (all[2 * i], all[2 * i + 1]) = (layers.Hardness[i], tone);
        }
        return all;
    }

    /// <summary>Beyond the edge there is no ground, and whoever asks for it there gets a depth without an end. What is drawn at the edge needs the ground as it would go on.</summary>
    private void Level()
    {
        var known = new bool[Cells.Length];
        for (int i = 0; i < Cells.Length; i++) known[i] = Cells[i].Z > 0.15f;
        for (int pass = 0; pass < 4; pass++)
        {
            var before = (bool[])known.Clone();
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int k = y * Size + x, n = 0;
                    if (before[k]) continue;
                    float sum = 0f;
                    for (int j = Math.Max(y - 1, 0); j <= Math.Min(y + 1, Size - 1); j++)
                        for (int i = Math.Max(x - 1, 0); i <= Math.Min(x + 1, Size - 1); i++)
                            if (before[j * Size + i]) (sum, n) = (sum + Cells[j * Size + i].X, n + 1);
                    if (n == 0) continue;
                    (Cells[k].X, Cells[k].Y, known[k]) = (sum / n, 0f, true);
                }
        }
    }

    /// <summary>Where the ground between a place and the sun stands higher than the light comes in, it is dark there.</summary>
    private void Light(Vector3 sun)
    {
        float cell = Wide / Size, level = new Vector2(sun.X, sun.Z).Length(), climbs = sun.Y / level * cell;
        var (dx, dy) = (sun.X / level, sun.Z / level);
        float Top(float x, float y)
        {
            int i = (int)x, j = (int)y;
            if (x < 0f || y < 0f || i >= Size - 1 || j >= Size - 1) return -99f;
            float fx = x - i, fy = y - j;
            ref Vector4 a = ref Cells[j * Size + i], b = ref Cells[j * Size + i + 1], c = ref Cells[(j + 1) * Size + i], d = ref Cells[(j + 1) * Size + i + 1];
            if (a.Z < 0f || b.Z < 0f || c.Z < 0f || d.Z < 0f) return -99f;
            return float.Lerp(float.Lerp(a.X, b.X, fx), float.Lerp(c.X, d.X, fx), fy);
        }
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                ref Vector4 here = ref Cells[y * Size + x];
                if (here.Z < -2f) continue;
                float height = here.X + here.Y, lit = 1f;
                for (int n = 1; n <= 26 && lit > 0f; n++)
                    lit = MathF.Min(lit, 1f - (Top(x + dx * n, y + dy * n) - height - climbs * n) / (0.25f + 0.05f * n));
                here.W = Math.Clamp(lit, 0f, 1f);
            }
    }

    /// <summary>How high the ground is at a place, in metres, or the nearest that there is.</summary>
    public float GroundAt(float x, float y)
    {
        int i = Math.Clamp((int)MathF.Round((x / Wide + 0.5f) * Size - 0.25f), 0, Size - 1), j = Math.Clamp((int)MathF.Round((y / Wide + 0.5f) * Size - 0.25f), 0, Size - 1);
        return Cells[j * Size + i].X;
    }
}
