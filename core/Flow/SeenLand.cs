using System.Runtime.InteropServices;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Flow;

/// <summary>
/// A land as it is on the screen: somewhere between the last two pictures of it (see <see cref="LandPicture"/>). The land itself is
/// worked on by a thread of its own and must not be asked in the meantime. This can be asked at any moment by whatever stands,
/// walks, floats or lands on it, and the answer is what the player sees there.
/// </summary>
public sealed class SeenLand : IGround
{
    /// <summary>What a picture holds for each cell.</summary>
    private const int Ground = 0, Depth = 1, Speed = 3, Numbers = 4;

    private readonly byte[][] _pictures;
    private readonly int _width, _height;
    private readonly float _cell;
    private int _before, _now = 1, _next = 2;

    public SeenLand(FlowGrid grid)
    {
        (_width, _height, _cell) = (grid.Width, grid.Height, grid.Settings.CellSize);
        _pictures = [new byte[_width * _height * 16], new byte[_width * _height * 16], new byte[_width * _height * 16]];
    }

    /// <summary>Cells along each side.</summary>
    public int Width => _width;
    public int Height => _height;

    /// <summary>0 shows the earlier picture, 1 the later one.</summary>
    public float Blend { get; set; }

    /// <summary>Where the next picture is to be written. Nobody else looks at it until <see cref="Turn"/>.</summary>
    public byte[] Next => _pictures[_next];

    /// <summary>The later of the two pictures that show.</summary>
    public byte[] Now => _pictures[_now];

    /// <summary>The picture that was written becomes the later one, and the later one the earlier.</summary>
    public void Turn() => (_before, _now, _next) = (_now, _next, _before);

    /// <summary>Whether there is land at a place. It ends in the middle of the outermost cells, as the drawn ground does.</summary>
    public bool Has(float x, float z) => MathF.Abs(x) <= (_width - 1) * 0.5f * _cell && MathF.Abs(z) <= (_height - 1) * 0.5f * _cell;

    /// <summary>The height of the ground at a place, in metres from the middle of the land. Beyond the rim it is that of the rim.</summary>
    public float GroundAt(float x, float z) => At(x, z, Ground);

    /// <summary>How deep the fluid stands at a place, or 0.</summary>
    public float DepthAt(float x, float z) => MathF.Max(At(x, z, Depth), 0f);

    /// <summary>How fast the fluid runs there, in m/s.</summary>
    public float SpeedAt(float x, float z) => At(x, z, Speed);

    /// <summary>How much the ground rises towards x and towards z, metre for metre.</summary>
    public (float X, float Z) SlopeAt(float x, float z)
    {
        float half = 0.5f * _cell;
        return ((GroundAt(x + half, z) - GroundAt(x - half, z)) / _cell, (GroundAt(x, z + half) - GroundAt(x, z - half)) / _cell);
    }

    /// <summary>The same smooth surface that the shaders draw, as in <see cref="LandPicture.Smooth"/>.</summary>
    private float At(float x, float z, int what)
    {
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
