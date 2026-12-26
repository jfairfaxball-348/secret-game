using System.Diagnostics;
using SecretGame.Core.Look;

namespace SecretGame.Kit;

/// <summary>Saves the patterns of <see cref="Swatch"/> side by side, those for fluid above the others, each shifted by half to show that it has no seam.</summary>
internal static class SwatchPicture
{
    public static int Save(string[] args)
    {
        const int size = 512;
        long start = Stopwatch.GetTimestamp();
        byte[][] made = [Swatch.Silk(size), Swatch.Matter(size)];
        Console.WriteLine($"{Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} ms for two of {size}x{size}");
        var picture = new byte[size * 4 * size * 2 * 3];
        for (int y = 0; y < size * 2; y++)
            for (int x = 0; x < size * 4; x++)
            {
                byte v = made[y / size][(y % size * size + (x + size / 2) % size) * 4 + x / size];
                int p = (y * size * 4 + x) * 3;
                picture[p] = picture[p + 1] = picture[p + 2] = v;
            }
        Png.Write(args.Length > 0 ? args[0] : "swatch.png", size * 4, size * 2, picture);
        return 0;
    }
}
