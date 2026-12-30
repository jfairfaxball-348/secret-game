using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>Everything that can be asked of a body besides moving about.</summary>
[Flags]
public enum Deeds
{
    None = 0,
    Jump = 1,
    Slip = 2,
    /// <summary>A heavy strike on the ground, a slam in the air.</summary>
    Heavy = 4,
    Strike = 8,
    Focus = 16,
    Gear = 32,
    Depths = 64,
}

/// <summary>What whoever plays a body wants of it now. A person's hands and a bot's rules both end up as this and nothing else.</summary>
/// <param name="Move">Where to, along x and z, and how much, 0 to 1.</param>
/// <param name="Held">What is being held down.</param>
/// <param name="Pressed">What was pressed since the last time, even if it has been let go again since.</param>
/// <param name="Pour">How hard to pour, 0 to 1.</param>
/// <param name="Draw">How hard to draw, 0 to 1.</param>
public readonly record struct Wish(Vector2 Move, Deeds Held = Deeds.None, Deeds Pressed = Deeds.None, float Pour = 0f, float Draw = 0f)
{
    /// <summary>The same, for the later steps of a frame: a button is pressed only once.</summary>
    public Wish Again => this with { Pressed = Deeds.None };
}
