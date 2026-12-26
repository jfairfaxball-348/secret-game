using Godot;
using SecretGame.Core.Util;

namespace SecretGame.Game.Play;

/// <summary>Dust that feet raise from dry ground.</summary>
public sealed partial class Puffs(ShaderMaterial look) : Swarm(120, new QuadMesh { Size = new Vector2(2f, 2f), SubdivideWidth = 2, SubdivideDepth = 2 }, look, 3)
{
    private Rng _rng = Rng.For(4, "puffs");

    public void Raise(Vector3 from, Vector3 speed, float size, float thick, float lasts, float now) =>
        Add([from.X, from.Y, from.Z, now, speed.X, speed.Y, speed.Z, size, lasts, _rng.NextFloat(), thick, 0f]);

    /// <summary>All round a place where something came down.</summary>
    public void Ring(Vector3 at, int many, float fast, float size, float thick, float lasts, float now)
    {
        float first = _rng.Range(0f, Mathf.Tau);
        for (int i = 0; i < many; i++)
        {
            var (sin, cos) = Mathf.SinCos(first + (i + _rng.Range(-0.3f, 0.3f)) * Mathf.Tau / many);
            float much = _rng.Range(0.6f, 1.15f);
            Raise(at + new Vector3(cos, 0.15f, sin) * 0.25f, new Vector3(cos * fast * much, _rng.Range(0.10f, 0.35f) * fast, sin * fast * much), size * _rng.Range(0.7f, 1.2f), thick, lasts * much, now);
        }
    }
}
