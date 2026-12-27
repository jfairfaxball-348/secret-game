using System.Numerics;

namespace SecretGame.Core.Play;

/// <summary>Somebody else, as far as whoever pours, draws or strikes has to know of them.</summary>
/// <param name="Which">Their number in the <see cref="Fray"/>.</param>
/// <param name="At">The middle of their feet, or of whatever is lowest of them.</param>
/// <param name="Awake">Whether they are up to anything.</param>
public readonly record struct Other(int Which, Vector3 At, Vector3 Speed, float Wide, float Tall, bool Awake, Exchange Exchange)
{
    public Vector3 Middle => At + new Vector3(0f, 0.6f * Tall, 0f);
    public Vector2 From(Vector3 at) => new(At.X - at.X, At.Z - at.Z);
}
