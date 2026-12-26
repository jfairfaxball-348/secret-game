using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Game.Play;

/// <summary>
/// Pieces of the ground that fly when something heavy comes down on it. Each is thrown once, tumbles, comes down where the ground is by then, rolls on a
/// little and lies there for a while. Among them are drops of silver, if whoever came down is full of it. Only for the eye.
/// </summary>
public sealed partial class Clods(SeenLand land, ShaderMaterial look) : Swarm(260, Lump(), look, 3)
{
    private const float Pull = Flights.Pull, Longest = 3f;
    private Rng _rng = Rng.For(5, "clods");

    /// <param name="wide">How far from the middle they come from.</param>
    /// <param name="fast">How fast the fastest leave, in m/s.</param>
    /// <param name="size">Of the largest, in metres.</param>
    /// <param name="silver">Which share of them are drops, 0 to 1.</param>
    public void Throw(Vector3 at, float wide, int many, float fast, float size, float silver, float now)
    {
        float first = _rng.Range(0f, Mathf.Tau);
        for (int i = 0; i < many; i++)
        {
            var (sin, cos) = Mathf.SinCos(first + (i + _rng.Range(-0.4f, 0.4f)) * Mathf.Tau / many);
            // Those that go up steeply are few, and the small ones go furthest.
            float little = _rng.NextFloat(), quick = fast * _rng.Range(0.45f, 1f) * (1f - 0.35f * little), steep = _rng.Range(0.75f, 1.35f);
            Vector3 from = at + new Vector3(cos * wide, 0.05f, sin * wide) * _rng.Range(0.5f, 1f);
            var speed = new Vector3(cos * Mathf.Cos(steep), Mathf.Sin(steep), sin * Mathf.Cos(steep)) * quick;
            bool drop = _rng.NextFloat() < silver;
            Add([from.X, from.Y, from.Z, now, speed.X, speed.Y, speed.Z, size * (drop ? 0.35f : 0.25f + 0.75f * little * little), Flies(from, speed), _rng.NextFloat(), _rng.Range(5f, 12f), drop ? 1f : 0f]);
        }
    }

    /// <summary>For how long it is in the air, in seconds.</summary>
    private float Flies(Vector3 from, Vector3 speed)
    {
        for (float t = 0.05f; t < Longest; t += 0.05f)
        {
            Vector3 at = from + speed * t;
            if (!land.Has(at.X, at.Z)) return Longest;
            if (speed.Y - Pull * t < 0f && at.Y - 0.5f * Pull * t * t < land.GroundAt(at.X, at.Z) + 0.03f) return t;
        }
        return Longest;
    }

    /// <summary>A block with its corners knocked about. The shader makes each one of its own shape out of it.</summary>
    private static ArrayMesh Lump()
    {
        Rng rng = Rng.For(5, "clod");
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++) corners[i] = new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1) * new Vector3(rng.Range(0.45f, 0.8f), rng.Range(0.45f, 0.8f), rng.Range(0.45f, 0.8f));
        int[] sides = [0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5];
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int side = 0; side < 6; side++)
            foreach (int k in (System.ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3]) tool.AddVertex(corners[sides[side * 4 + k]]);
        tool.GenerateNormals();
        return tool.Commit();
    }
}
