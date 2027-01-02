using Godot;
using SecretGame.Core.Lands;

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
    /// <summary>How far the drapes bend together, 0 to 1, and how much ink runs between them.</summary>
    public float Bends { get; init; }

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

    /// <summary>The first glimpse of Quarter. Iron dust over ink, the same cold silver.</summary>
    public static readonly Palette Quarter = new("quarter")
    {
        High = new(0.019f, 0.011f, 0.029f),
        Mist = new(0.225f, 0.088f, 0.053f),
        Deep = new(0.009f, 0.004f, 0.015f),
        Veil = new(0.50f, 0.225f, 0.125f),
        Bends = 1f,
        Shapes = new(0.49f, 0.35f, 0.28f),
        Sun = new(2.59f, 2.02f, 1.76f),
        Bone = new(0.39f, 0.195f, 0.121f),
        Slate = new(0.049f, 0.030f, 0.048f),
        Dust = new(0.46f, 0.31f, 0.215f),
        Glow = Half.Glow,
        Shades =
        [
            (new(0.39f, 0.195f, 0.121f), new(0.049f, 0.030f, 0.048f), new(0.46f, 0.31f, 0.215f)),
            (new(0.29f, 0.12f, 0.074f), new(0.052f, 0.04f, 0.057f), new(0.41f, 0.23f, 0.14f)),
            (new(0.23f, 0.164f, 0.16f), new(0.045f, 0.034f, 0.05f), new(0.42f, 0.26f, 0.20f)),
        ]
    };

    public static Palette At(Depth depth) => depth == Depth.Quarter ? Quarter : Half;

    /// <summary>The rock and what lies on it, in several shades that go together. Every land has one of them, so that no two that are seen one after the other look quite alike.</summary>
    private (Vector3 Bone, Vector3 Slate, Vector3 Dust)[] Shades { get; init; } =
    [
        // As it is above.
        (new(0.335f, 0.32f, 0.28f), new(0.048f, 0.070f, 0.075f), new(0.365f, 0.355f, 0.315f)),
        // Chalk over ink.
        (new(0.42f, 0.42f, 0.39f), new(0.036f, 0.048f, 0.062f), new(0.44f, 0.44f, 0.41f)),
        // Ochre.
        (new(0.36f, 0.275f, 0.175f), new(0.060f, 0.062f, 0.058f), new(0.40f, 0.34f, 0.25f)),
        // Green slate.
        (new(0.235f, 0.27f, 0.235f), new(0.034f, 0.074f, 0.070f), new(0.30f, 0.33f, 0.285f)),
        // Dark throughout.
        (new(0.155f, 0.165f, 0.170f), new(0.030f, 0.042f, 0.050f), new(0.25f, 0.255f, 0.25f)),
        // Rose clay.
        (new(0.34f, 0.255f, 0.225f), new(0.058f, 0.056f, 0.066f), new(0.37f, 0.32f, 0.29f)),
    ];

    public (Vector3 Bone, Vector3 Slate, Vector3 Dust) Shade(ulong? land) =>
        Shades[land is { } seed ? Core.Util.Rng.For(seed, "shade").Next(Shades.Length) : 0];

    /// <summary>Gives the rock the shade that belongs to a land with this number, or the usual one.</summary>
    public void Tint(ulong? land)
    {
        var (bone, slate, dust) = Shade(land);
        RenderingServer.GlobalShaderParameterSet("bone", bone);
        RenderingServer.GlobalShaderParameterSet("slate", slate);
        RenderingServer.GlobalShaderParameterSet("dust", dust);
    }

    private static readonly StringName SkyHigh = "sky_high", SkyMist = "sky_mist", SkyDeep = "sky_deep",
        SkyVeil = "sky_veil", SkyBends = "sky_bends", ShapeTint = "shape_tint", SunTint = "sun_tint", GlowTint = "glow_tint";

    public void Towards(Palette next, float share)
    {
        RenderingServer.GlobalShaderParameterSet(SkyHigh, High.Lerp(next.High, share));
        RenderingServer.GlobalShaderParameterSet(SkyMist, Mist.Lerp(next.Mist, share));
        RenderingServer.GlobalShaderParameterSet(SkyDeep, Deep.Lerp(next.Deep, share));
        RenderingServer.GlobalShaderParameterSet(SkyVeil, Veil.Lerp(next.Veil, share));
        RenderingServer.GlobalShaderParameterSet(SkyBends, Mathf.Lerp(Bends, next.Bends, share));
        RenderingServer.GlobalShaderParameterSet(ShapeTint, Shapes.Lerp(next.Shapes, share));
        RenderingServer.GlobalShaderParameterSet(SunTint, Sun.Lerp(next.Sun, share));
        RenderingServer.GlobalShaderParameterSet(GlowTint, Glow.Lerp(next.Glow, share));
    }

    public void Apply()
    {
        Towards(this, 0);
        Tint(null);
    }
}
