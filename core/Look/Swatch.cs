using SecretGame.Core.Util;

namespace SecretGame.Core.Look;

/// <summary>
/// The two pictures that every surface in the game is made from: patterns, one to a colour, that repeat without a seam.
/// Shaders look them up at several sizes. That is much cheaper than working noise out for every pixel, and it blurs correctly in the distance.
/// </summary>
public static class Swatch
{
    /// <summary>
    /// For fluid. Red: folds, like those of satin or of paint stirred into paint, each with one sharp edge and one soft. Green and blue: how
    /// a softer version of them slopes along u and v, a half being level. Alpha: froth, bright in the middle of each bubble.
    /// </summary>
    public static byte[] Silk(int size)
    {
        var folds = new float[size * size];
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++) folds[y * size + x] = Folds(x / (float)size, y / (float)size);
        });
        // Smoothed before its slopes are taken, or the sharp edges would glitter.
        var soft = (float[])folds.Clone();
        int reach = Math.Max(1, size / 256);
        for (int pass = 0; pass < 3; pass++) soft = Blur(soft, size, reach);
        var pixels = new byte[size * size * 4];
        Parallel.For(0, size, y =>
        {
            int up = (y + size - 1) % size, down = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int left = (x + size - 1) % size, right = (x + 1) % size, p = (y * size + x) * 4;
                float per = size * 0.5f * SilkSlope;
                pixels[p] = Byte(folds[y * size + x]);
                pixels[p + 1] = Byte(0.5f + (soft[y * size + right] - soft[y * size + left]) * per);
                pixels[p + 2] = Byte(0.5f + (soft[down * size + x] - soft[up * size + x]) * per);
                pixels[p + 3] = Byte(Froth(x / (float)size, y / (float)size));
            }
        });
        return pixels;
    }

    /// <summary>A slope of 1 in green or blue is this many folds high for each whole picture across.</summary>
    private const float SilkSlope = 1f / 45f;

    private static float[] Blur(float[] from, int size, int reach)
    {
        var across = new float[from.Length];
        var both = new float[from.Length];
        float share = 1f / (2 * reach + 1);
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float sum = 0f;
                for (int k = -reach; k <= reach; k++) sum += from[y * size + (x + k + size) % size];
                across[y * size + x] = sum * share;
            }
        });
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float sum = 0f;
                for (int k = -reach; k <= reach; k++) sum += across[(y + k + size) % size * size + x];
                both[y * size + x] = sum * share;
            }
        });
        return both;
    }

    /// <summary>For everything else. Red: cracks, dark lines around bright pieces. Green: soft clouds. Blue: strands, much longer along v than across. Alpha: fine grain.</summary>
    public static byte[] Matter(int size)
    {
        var pixels = new byte[size * size * 4];
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                int p = (y * size + x) * 4;
                pixels[p] = Byte(Cracks(u, v));
                pixels[p + 1] = Byte(0.5f + 0.72f * Noise.TiledFractal(u * 4f, v * 4f, 4, 0x51CEu, 6));
                pixels[p + 2] = Byte(Strands(u, v));
                pixels[p + 3] = Byte(0.5f + 0.8f * Noise.TiledFractal(u * 32f, v * 32f, 32, 0xF19Eu, 4, 0.7f));
            }
        });
        return pixels;
    }

    private static float Folds(float u, float v)
    {
        const int across = 4;
        float x = u * across, y = v * across;
        // Pulled about twice, so that the folds wind and crowd together in places instead of lying evenly.
        float pullX = Noise.TiledFractal(x, y, across, 0x1111u, 3), pullY = Noise.TiledFractal(x, y, across, 0x2222u, 3);
        x += 0.85f * pullX;
        y += 0.85f * pullY;
        float height = Noise.TiledFractal(x, y, across, 0x3333u, 3, 0.45f);
        float fold = height * 4.2f + 0.35f * pullX;
        fold -= MathF.Floor(fold);
        float ridge = Ease(0f, 0.16f, fold) * MathF.Pow(1f - fold, 1.25f) * 1.35f;
        float broad = 0.5f + 0.9f * Noise.TiledFractal(x + 2.3f, y, across, 0x4444u, 2);
        return 0.62f * ridge + 0.42f * broad;
    }

    private static float Froth(float u, float v)
    {
        var (near, next) = Noise.TiledPoints(u * 22f, v * 22f, 22, 0x5555u);
        var (fine, fineNext) = Noise.TiledPoints(u * 61f, v * 61f, 61, 0x6666u);
        float large = Ease(0.02f, 0.30f, next - near), small = Ease(0.02f, 0.32f, fineNext - fine);
        return Math.Clamp(large * (0.55f + 0.45f * small), 0f, 1f);
    }

    private static float Cracks(float u, float v)
    {
        const int across = 9;
        float x = u * across + 0.35f * Noise.TiledFractal(u * 8f, v * 8f, 8, 0x7777u, 3), y = v * across + 0.35f * Noise.TiledFractal(u * 8f, v * 8f, 8, 0x8888u, 3);
        var (near, next) = Noise.TiledPoints(x, y, across, 0x9999u);
        return Ease(0.0f, 0.13f, next - near);
    }

    private static float Strands(float u, float v)
    {
        // The same noise at two sizes, drawn out along v.
        float coarse = Noise.Tiled(u * 24f, v * 3f, 24, 3, 0xAAAAu), fine = Noise.Tiled(u * 61f, v * 7f, 61, 7, 0xBBBBu), finest = Noise.Tiled(u * 140f, v * 17f, 140, 17, 0xCCCCu);
        return 0.5f + 0.42f * coarse + 0.30f * fine + 0.16f * finest;
    }

    private static float Ease(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static byte Byte(float v) => (byte)(Math.Clamp(v, 0f, 1f) * 255f + 0.5f);
}
