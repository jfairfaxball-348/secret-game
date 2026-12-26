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
}
