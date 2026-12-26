namespace SecretGame.Core.Flow;

/// <summary>
/// What lies under the surface: a stack of thin, even bands, each with its own hardness. Every column lifts or lowers the
/// stack a little, so that layers can tilt and fold, and can be tougher or weaker than its neighbours.
/// </summary>
public sealed class Layers
{
    /// <summary>Thickness of one band in metres. Thicker layers are several equal bands.</summary>
    public const float Band = 0.125f;
    public const int Bands = 1024;

    /// <summary>Hardness of each band, lowest first. 1 is soft earth.</summary>
    public readonly float[] Hardness = new float[Bands];

    /// <summary>By cell: added to a height to find its place in the stack. Positive sinks the layers.</summary>
    public readonly float[] Bend;

    /// <summary>By cell: multiplies the hardness of the whole column.</summary>
    public readonly float[] Tough;

    internal Layers(int cells)
    {
        Bend = new float[cells];
        Tough = new float[cells];
        Array.Fill(Hardness, 1f);
        Array.Fill(Tough, 1f);
    }

    /// <summary>Bends and toughness are kept in steps of 1/256, so that they can be saved exactly and small.</summary>
    public static float Quantise(float value) => MathF.Round(value * 256f) / 256f;

    /// <summary>Which band lies at a height inside a column, given the column's array index.</summary>
    public int BandAt(int cell, float height) => Math.Clamp((int)((height + Bend[cell]) * (1f / Band)), 0, Bands - 1);

    /// <summary>Hardness at a height inside a column, given the column's array index.</summary>
    public float At(int cell, float height) => Hardness[BandAt(cell, height)] * Tough[cell];
}
