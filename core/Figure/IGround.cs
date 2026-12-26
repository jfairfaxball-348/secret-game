using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>What somebody who moves about has to know of the place they are in. Metres from the middle of the land.</summary>
public interface IGround
{
    /// <summary>Whether there is land at a place at all. Beyond the rim there is nothing to stand on.</summary>
    bool Has(float x, float z);

    /// <summary>The height of the ground.</summary>
    float GroundAt(float x, float z);

    /// <summary>How deep the fluid stands there, or 0.</summary>
    float DepthAt(float x, float z);

    /// <summary>How fast the fluid runs there along x and z, in m/s.</summary>
    Vector2 FlowAt(float x, float z) => default;

    /// <summary>How fast whatever one stands on there moves by itself, in m/s. The ground does not.</summary>
    Vector3 MovesAt(float x, float z) => default;

    /// <summary>For whoever stands at one place and feels about with a foot for another: that place, or the last one before the thing that they stand on ends.</summary>
    Vector2 Feels(Vector2 from, Vector2 to) => to;
}
