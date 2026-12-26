namespace SecretGame.Core.Util;

/// <summary>Seeded gradient noise built from an integer hash. No tables, no trigonometry, repeatable everywhere.</summary>
public static class Noise
{
    private static uint Hash(int x, int y, uint seed)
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

    /// <summary>Several octaves of <see cref="Gradient"/>, normalised to roughly [-1, 1].</summary>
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
