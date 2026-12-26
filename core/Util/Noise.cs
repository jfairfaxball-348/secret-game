using System.Runtime.CompilerServices;

namespace SecretGame.Core.Util;

/// <summary>Seeded gradient noise built from an integer hash. No tables, no trigonometry, repeatable everywhere.</summary>
/// <remarks>
/// It is called tens of millions of times while loading, before the runtime would find out by itself that it is worth compiling well. So it is told
/// (<see cref="MethodImplOptions.AggressiveOptimization"/>).
/// </remarks>
public static class Noise
{
    private const MethodImplOptions Often = MethodImplOptions.AggressiveOptimization;

    /// <summary>Thirty-two well mixed bits for a pair of whole numbers.</summary>
    public static uint Hash(int x, int y, uint seed)
    {
        uint h = seed ^ ((uint)x * 0x8DA6B343u) ^ ((uint)y * 0xD8163841u);
        h = (h ^ (h >> 16)) * 0x7FEB352Du;
        h = (h ^ (h >> 15)) * 0x846CA68Bu;
        return h ^ (h >> 16);
    }

    private static float Corner(int ix, int iy, float fx, float fy, uint seed)
    {
        // Sixteen-bit gradients on a diamond, scaled to roughly unit length.
        uint h = Hash(ix, iy, seed);
        float gx = (h & 0xFFFF) * (2f / 65535f) - 1f;
        float gy = (h >> 16) * (2f / 65535f) - 1f;
        float inv = 1f / MathF.Sqrt(gx * gx + gy * gy + 1e-6f);
        return (gx * fx + gy * fy) * inv;
    }

    /// <summary>Smooth noise, roughly in [-1, 1], with features about one unit across.</summary>
    [MethodImpl(Often)]
    public static float Gradient(float x, float y, uint seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
        float v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
        float a = Corner(ix, iy, fx, fy, seed);
        float b = Corner(ix + 1, iy, fx - 1f, fy, seed);
        float c = Corner(ix, iy + 1, fx, fy - 1f, seed);
        float d = Corner(ix + 1, iy + 1, fx - 1f, fy - 1f, seed);
        float top = a + (b - a) * u, bottom = c + (d - c) * u;
        return (top + (bottom - top) * v) * 1.41421356f;
    }

    /// <summary><see cref="Gradient"/> that begins again every so many units both ways, so that it can fill a texture without a seam.</summary>
    public static float Tiled(float x, float y, int period, uint seed) => Tiled(x, y, period, period, seed);

    /// <summary>The same with a period of its own along each axis.</summary>
    [MethodImpl(Often)]
    public static float Tiled(float x, float y, int periodX, int periodY, uint seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
        float v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
        int left = Wrap(ix, periodX), right = Next(left, periodX), top = Wrap(iy, periodY), bottom = Next(top, periodY);
        float a = Corner(left, top, fx, fy, seed);
        float b = Corner(right, top, fx - 1f, fy, seed);
        float c = Corner(left, bottom, fx, fy - 1f, seed);
        float d = Corner(right, bottom, fx - 1f, fy - 1f, seed);
        float upper = a + (b - a) * u, lower = c + (d - c) * u;
        return (upper + (lower - upper) * v) * 1.41421356f;
    }

    /// <summary>Several octaves of <see cref="Tiled"/>, each twice as fine as the last, normalised to roughly [-1, 1].</summary>
    [MethodImpl(Often)]
    public static float TiledFractal(float x, float y, int period, uint seed, int octaves, float gain = 0.5f)
    {
        float sum = 0f, amplitude = 1f, total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Tiled(x, y, period, seed + (uint)i * 0x9E3779B9u) * amplitude;
            total += amplitude;
            amplitude *= gain;
            x *= 2f;
            y *= 2f;
            period *= 2;
        }
        return sum / total;
    }

    /// <summary>
    /// Distances from a place to the nearest and the second nearest of some scattered points, about one to a unit square,
    /// that begin again every so many units both ways. For bubbles, grains and cracks.
    /// </summary>
    [MethodImpl(Often)]
    public static (float Nearest, float Second) TiledPoints(float x, float y, int period, uint seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y), first = Wrap(ix - 1, period), row = Wrap(iy - 1, period);
        float nearest = 9f, second = 9f;
        for (int j = iy - 1; j <= iy + 1; j++, row = Next(row, period))
            for (int i = ix - 1, column = first; i <= ix + 1; i++, column = Next(column, period))
            {
                uint h = Hash(column, row, seed);
                float dx = i + 0.1f + 0.8f * (h & 0xFFFF) / 65535f - x, dy = j + 0.1f + 0.8f * (h >> 16) / 65535f - y;
                float away = dx * dx + dy * dy;
                if (away < nearest) (nearest, second) = (away, nearest);
                else if (away < second) second = away;
            }
        return (MathF.Sqrt(nearest), MathF.Sqrt(second));
    }

    private static int Wrap(int i, int period) => i % period is var left && left < 0 ? left + period : left;
    private static int Next(int i, int period) => i + 1 == period ? 0 : i + 1;

    /// <summary>Several octaves of <see cref="Gradient"/>, normalised to roughly [-1, 1].</summary>
    [MethodImpl(Often)]
    public static float Fractal(float x, float y, uint seed, int octaves, float lacunarity = 2.03f, float gain = 0.5f)
    {
        float sum = 0f, amplitude = 1f, total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Gradient(x, y, seed + (uint)i * 0x9E3779B9u) * amplitude;
            total += amplitude;
            amplitude *= gain;
            x = x * lacunarity + 19.19f;
            y = y * lacunarity - 7.31f;
        }
        return sum / total;
    }
}
