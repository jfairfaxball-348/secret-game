using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Game.Play;

/// <summary>
/// What was knocked out of somebody, while it flies: a large drop for each piece of it, that goes the very way that the fluid itself goes, and small ones about it. They are drawn like
/// the pieces of <see cref="Clods"/>, and only for the eye. The fluid comes down by itself (<see cref="Flights"/>).
/// </summary>
public sealed partial class Drops(SeenLand land, ShaderMaterial look) : Swarm(420, Round(), look, 3)
{
    private const float Longest = 3f;
    private Rng _rng = Rng.For(6, "drops");

    public void Fly(in Gout gout, float now)
    {
        float fast = gout.Speed.Length();
        // What somebody takes runs into them in many small ones, and in more of them if it has some way to go.
        int pieces = gout.Taken ? 1 : Exchange.Pieces(gout.Much), about = gout.Taken ? fast > 6f ? 34 : 15 : pieces > 5 ? 2 : 4;
        float size = 0.16f * Mathf.Pow(gout.Much / pieces, 0.36f) * (gout.Taken ? 0.4f : 1f);
        for (int k = 0; k < pieces; k++)
        {
            Vector3 from = gout.From.Out(), speed = Exchange.Strays(gout.Speed, k, pieces).Out();
            for (int i = 0; i <= about; i++)
            {
                bool main = i == 0;
                Vector3 aside = main ? Vector3.Zero : new Vector3(_rng.Range(-1f, 1f), _rng.Range(-0.5f, 1.2f), _rng.Range(-1f, 1f)) * (0.24f * fast);
                float little = _rng.NextFloat();
                Throw(from + aside * 0.03f, speed * (main ? 1f : _rng.Range(0.7f, 1.2f)) + aside, main ? size : size * (0.14f + 0.40f * little * little), gout.Taken ? 0.24f : Longest, now);
            }
        }
    }

    /// <summary>In all directions, from something that breaks.</summary>
    public void Burst(Vector3 at, float wide, int many, float fast, float size, float now)
    {
        for (int i = 0; i < many; i++)
        {
            float turn = _rng.Range(0f, Mathf.Tau), up = _rng.Range(-0.1f, 1f), little = _rng.NextFloat(), flat = Mathf.Sqrt(1f - up * up);
            var way = new Vector3(Mathf.Cos(turn) * flat, up, Mathf.Sin(turn) * flat);
            Throw(at + way * wide, way * (fast * _rng.Range(0.4f, 1f)), size * (0.2f + 0.8f * little * little), Longest, now);
        }
    }

    public void Throw(Vector3 from, Vector3 speed, float size, float now) => Throw(from, speed, size, Longest, now);

    private void Throw(Vector3 from, Vector3 speed, float size, float most, float now) =>
        Add([from.X, from.Y, from.Z, now, speed.X, speed.Y, speed.Z, size, Mathf.Min(Clods.Flies(land, from, speed), most), _rng.NextFloat(), most < Longest ? 0.1f : 1f, 1f]);

    /// <summary>A ball with few corners, for they are small.</summary>
    private static ArrayMesh Round()
    {
        const int rings = 7, sides = 10;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r <= rings; r++)
        {
            var (flat, up) = Mathf.SinCos(Mathf.Pi * r / rings);
            for (int s = 0; s <= sides; s++)
            {
                var (sin, cos) = Mathf.SinCos(Mathf.Tau * s / sides);
                var way = new Vector3(cos * flat, up, sin * flat);
                tool.SetNormal(way);
                tool.AddVertex(way);
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s, b = a + sides + 1;
                foreach (int i in (System.ReadOnlySpan<int>)[a, a + 1, b, a + 1, b + 1, b]) tool.AddIndex(i);
            }
        return tool.Commit();
    }
}
