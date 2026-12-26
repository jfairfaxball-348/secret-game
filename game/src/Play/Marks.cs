using Godot;
using SecretGame.Core.Util;

namespace SecretGame.Game.Play;

/// <summary>
/// What feet and falls leave in the ground: a hole, cracks round it, and in both the silver that ran out of whoever is heavy. It is only drawn. The ground itself
/// does not change, and fluid that comes over it takes it away.
/// </summary>
/// <param name="most">How many there can be at a time.</param>
/// <param name="squares">Into how many each is divided along a side, to lie on uneven ground. It should come to 0.3 m or less.</param>
public sealed partial class Marks(ShaderMaterial look, int most, int squares) : Swarm(most, new PlaneMesh { Size = new Vector2(2f, 2f), SubdivideWidth = squares - 1, SubdivideDepth = squares - 1 }, look, 2)
{
    private Rng _rng = Rng.For(4, "marks");

    /// <param name="radius">Of all of it, with its cracks, in metres. "hole": of the hole alone.</param>
    /// <param name="silver">And "cracks": how much, 0 to 1.</param>
    /// <param name="now">The scene's clock.</param>
    public void Leave(float x, float z, float radius, float hole, float silver, float cracks, float lasts, float now) =>
        Add([x, z, now, radius, _rng.Range(0f, Mathf.Tau), silver, cracks, hole / radius, lasts, 0f, 0f, 0f]);
}
