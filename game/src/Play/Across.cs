using Godot;

namespace SecretGame.Game.Play;

/// <summary>Places and directions, from the engine's kind into that of core and back. They mean the same in both.</summary>
internal static class Across
{
    public static Vector3 Out(this System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    public static Vector2 Out(this System.Numerics.Vector2 v) => new(v.X, v.Y);
    public static System.Numerics.Vector3 In(this Vector3 v) => new(v.X, v.Y, v.Z);
}
