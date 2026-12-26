using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Tests;

/// <summary>A place made for one test: any shape, with fluid of any depth, and an end if it is given one.</summary>
internal sealed class Place(Func<float, float, float> height, Func<float, float, float>? depth = null, float half = 1e6f) : IGround
{
    public static readonly Place Flat = new((_, _) => 0f);

    public static Place Slope(float rise) => new((x, _) => x * rise);

    public bool Has(float x, float z) => MathF.Abs(x) < half && MathF.Abs(z) < half;
    public float GroundAt(float x, float z) => height(x, z);
    public float DepthAt(float x, float z) => depth?.Invoke(x, z) ?? 0f;
    public Vector2 Flow { get; init; }
    public Vector2 FlowAt(float x, float z) => Flow;
}
