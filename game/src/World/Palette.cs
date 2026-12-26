using Godot;

namespace SecretGame.Game.World;

/// <summary>
/// The colours of one depth, in linear light. Every shader takes them from the same global values (see look.gdshaderinc), so
/// changing depth is one call. Keep them few: each depth has a narrow palette of its own, and only weight may be bright.
/// </summary>
public sealed record Palette(string Name)
{
    /// <summary>Overhead, at the level of the eye, and far below.</summary>
    public Vector3 High { get; init; }
    public Vector3 Mist { get; init; }
    public Vector3 Deep { get; init; }
    /// <summary>The drapes of haze, and the far shapes.</summary>
    public Vector3 Veil { get; init; }
    public Vector3 Shapes { get; init; }
    public Vector3 Sun { get; init; }
    /// <summary>Soft rock, hard rock, and what lies on level ground.</summary>
    public Vector3 Bone { get; init; }
    public Vector3 Slate { get; init; }
    public Vector3 Dust { get; init; }
    public Vector3 Glow { get; init; }

    /// <summary>Bone and blue-green.</summary>
    public static readonly Palette Half = new("half")
    {
        High = new(0.010f, 0.036f, 0.045f),
        Mist = new(0.105f, 0.165f, 0.165f),
        Deep = new(0.003f, 0.013f, 0.018f),
        Veil = new(0.34f, 0.36f, 0.32f),
        Shapes = new(0.52f, 0.53f, 0.47f),
        Sun = new(2.45f, 2.26f, 1.90f),
        Bone = new(0.335f, 0.32f, 0.28f),
        Slate = new(0.048f, 0.070f, 0.075f),
        Dust = new(0.365f, 0.355f, 0.315f),
        Glow = new(0.74f, 0.86f, 0.88f),
    };

    public void Apply()
    {
        void Set(string name, Vector3 v) => RenderingServer.GlobalShaderParameterSet(name, v);
        Set("sky_high", High);
        Set("sky_mist", Mist);
        Set("sky_deep", Deep);
        Set("sky_veil", Veil);
        Set("shape_tint", Shapes);
        Set("sun_tint", Sun);
        Set("bone", Bone);
        Set("slate", Slate);
        Set("dust", Dust);
        Set("glow_tint", Glow);
    }
}
