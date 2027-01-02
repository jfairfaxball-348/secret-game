using System;
using System.Linq;
using Godot;
using Environment = Godot.Environment;

namespace SecretGame.Game.World;

/// <summary>
/// How much drawing the graphics chip is asked to do. High is the picture as it is meant. Every step below gives up what is missed
/// least for the time it saves: first sharpness, because nearly all the time goes into colouring pixels, then the exact mirror.
/// The land itself runs the same at every level, to the last bit.
/// </summary>
/// <param name="Scale">The world is drawn at this share of the window's width and height, and made larger with care for its edges.</param>
/// <param name="MirrorSteps">How many steps a mirrored ray takes. With none, calm fluid shows only the sky.</param>
/// <param name="Squares">Squares of the surfaces' mesh to a cell, along a side.</param>
public sealed record Quality(string Name, float Scale, int MirrorSteps, int Squares, bool Glow, bool Shadows)
{
    public static readonly Quality[] All =
    [
        new("high", 1f, 10, 2, true, true),
        new("middle", 0.5625f, 5, 1, true, true),
        new("low", 0.5f, 0, 1, false, false),
    ];

    public static Quality Named(string name) =>
        All.FirstOrDefault(q => q.Name == name) ?? throw new ArgumentException($"There is no quality called {name}. There are {string.Join(", ", All.Select(q => q.Name))}.");

    public void Apply(Viewport view, LandView land, Heavens heavens)
    {
        view.Scaling3DMode = Scale < 1f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        view.Scaling3DScale = Scale;
        land.Set("mirror_steps", MirrorSteps);
        land.SetMeshSquares(Squares * (land.Seen.Width - 1));
        land.Filings.Sparse = Scale < 1f;
        heavens.Environment.GlowEnabled = Glow;
        heavens.Sun.ShadowEnabled = Shadows;
    }
}
