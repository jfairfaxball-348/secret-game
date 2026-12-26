using System.Numerics;

namespace SecretGame.Core.Look;

/// <summary>
/// Makes smooth solid shapes out of a few simple ones that flow into each other: cones with round ends, and stretched balls, each a part of one
/// bone. A shape is held as "how far is it from here to the surface", and turned into triangles once, while loading.
/// Everything alive in the game is made this way, so there are no models to draw by hand.
/// </summary>
public sealed class Solid
{
    private enum Kind { Cone, Ball, Ring, Drum }

    /// <param name="A">One end, or the middle.</param>
    /// <param name="B">The other end, or the three radii.</param>
    /// <param name="Turn">Into the shape's own axes. Only for what is flattened or stretched.</param>
    private readonly record struct Part(Kind Kind, int Bone, Vector3 A, Vector3 B, float RadiusA, float RadiusB, float Soft, bool Carves, Matrix4x4 Turn, Vector3 Squeeze);

    private readonly List<Part> _parts = [];
    private readonly List<(int A, int B, int Keeps)> _apart = [];

    /// <summary>A limb from one place to another.</summary>
    /// <param name="soft">Over how many metres it flows into what was there before.</param>
    /// <param name="flat">Makes it so many times wider along x, y and z, as seen in the world. 1 is round.</param>
    public Solid Cone(int bone, Vector3 a, Vector3 b, float radiusA, float radiusB, float soft, Vector3? flat = null)
    {
        Vector3 f = flat ?? Vector3.One;
        _parts.Add(new Part(Kind.Cone, bone, a / f, b / f, radiusA, radiusB, soft, false, Matrix4x4.Identity, f));
        return this;
    }

    /// <summary>A ball with three radii of its own, turned about x by so many radians.</summary>
    public Solid Ball(int bone, Vector3 centre, Vector3 radii, float soft, float lean = 0f, bool carves = false)
    {
        _parts.Add(new Part(Kind.Ball, bone, centre, radii, 0f, 0f, soft, carves, Matrix4x4.CreateRotationX(-lean), Vector3.One));
        return this;
    }

    /// <summary>An oval ring that stands upright and looks along z, before it is turned about x by so many radians.</summary>
    /// <param name="wide">From its middle to the middle of the band, along x, and "tall" along y.</param>
    /// <param name="thick">How thick the band is to every side, and "deep" so many times more along z.</param>
    public Solid Ring(int bone, Vector3 centre, float wide, float tall, float thick, float deep, float soft, float lean = 0f)
    {
        _parts.Add(new Part(Kind.Ring, bone, centre, new Vector3(wide, tall, thick * deep), thick, deep, soft, false, Matrix4x4.CreateRotationX(-lean), Vector3.One));
        return this;
    }

    /// <summary>A round block that stands upright, with edges that are rounded off this much.</summary>
    public Solid Drum(int bone, Vector3 foot, float tall, float radiusFoot, float radiusTop, float edge)
    {
        _parts.Add(new Part(Kind.Drum, bone, foot, new Vector3(tall, edge, 0f), radiusFoot, radiusTop, 0f, false, Matrix4x4.Identity, Vector3.One));
        return this;
    }

    /// <summary>Takes away what a limb from one place to another would fill.</summary>
    public Solid Bore(Vector3 a, Vector3 b, float radiusA, float radiusB, float soft)
    {
        _parts.Add(new Part(Kind.Cone, 0, a, b, radiusA, radiusB, soft, true, Matrix4x4.Identity, Vector3.One));
        return this;
    }

    /// <summary>Two bones that move past each other, as legs do. Nothing hangs between them: whatever lies there stays with a third.</summary>
    public Solid Apart(int a, int b, int keeps)
    {
        _apart.Add((a, b, keeps));
        return this;
    }

    private static float Away(in Part p, Vector3 at)
    {
        if (p.Kind == Kind.Cone)
        {
            at /= p.Squeeze;
            Vector3 along = p.B - p.A, from = at - p.A;
            float t = Math.Clamp(Vector3.Dot(from, along) / MathF.Max(along.LengthSquared(), 1e-9f), 0f, 1f);
            // Rounder than a straight cone: limbs swell.
            float away = (from - along * t).Length() - (p.RadiusA + (p.RadiusB - p.RadiusA) * t);
            return away * MathF.Min(p.Squeeze.X, MathF.Min(p.Squeeze.Y, p.Squeeze.Z));
        }
        if (p.Kind == Kind.Drum)
        {
            float edge = p.B.Y, half = 0.5f * p.B.X - edge, foot = p.RadiusA - edge, top = p.RadiusB - edge;
            var q = new Vector2(new Vector2(at.X - p.A.X, at.Z - p.A.Z).Length(), at.Y - p.A.Y - 0.5f * p.B.X);
            // From the flat ends, and from the side.
            var flat = new Vector2(q.X - MathF.Min(q.X, q.Y < 0f ? foot : top), MathF.Abs(q.Y) - half);
            Vector2 upper = new(top, half), side = new(top - foot, 2f * half);
            Vector2 off = q - upper + side * Math.Clamp(Vector2.Dot(upper - q, side) / side.LengthSquared(), 0f, 1f);
            return (off.X < 0f && flat.Y < 0f ? -1f : 1f) * MathF.Sqrt(MathF.Min(flat.LengthSquared(), off.LengthSquared())) - edge;
        }
        Vector3 own = Vector3.Transform(at - p.A, p.Turn);
        if (p.Kind == Kind.Ring)
        {
            // From the nearest place on the oval, found well enough by its slope.
            var flat = new Vector2(own.X, own.Y);
            float share = (flat / new Vector2(p.B.X, p.B.Y)).Length(), steepness = (flat / new Vector2(p.B.X * p.B.X, p.B.Y * p.B.Y)).Length();
            float off = steepness < 1e-6f ? -MathF.Min(p.B.X, p.B.Y) : share * (share - 1f) / steepness;
            return new Vector2(off, own.Z / p.RadiusB).Length() - p.RadiusA;
        }
        float near = (own / p.B).Length(), steep = (own / (p.B * p.B)).Length();
        return steep < 1e-6f ? -MathF.Min(p.B.X, MathF.Min(p.B.Y, p.B.Z)) : near * (near - 1f) / steep;
    }

    /// <summary>How far it is to the surface: below zero inside.</summary>
    public float At(Vector3 at)
    {
        float all = 9f;
        foreach (ref readonly Part p in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_parts))
        {
            float d = Away(p, at);
            all = p.Carves ? -Join(-all, d, p.Soft) : Join(all, d, p.Soft);
        }
        return all;
    }

    private static float Join(float a, float b, float soft)
    {
        float h = MathF.Max(soft - MathF.Abs(a - b), 0f);
        return MathF.Min(a, b) - (soft > 0f ? h * h / (4f * soft) : 0f);
    }

    private Vector3 Slope(Vector3 at)
    {
        const float e = 0.0015f;
        return new Vector3(At(at + new Vector3(e, 0, 0)) - At(at - new Vector3(e, 0, 0)), At(at + new Vector3(0, e, 0)) - At(at - new Vector3(0, e, 0)), At(at + new Vector3(0, 0, e)) - At(at - new Vector3(0, 0, e))) / (2f * e);
    }

    /// <summary>Corners, the way each of them faces, the four bones each follows and how much, and triangles, whose corners go round clockwise when seen from outside.</summary>
    public sealed record Mesh(Vector3[] Corners, Vector3[] Facing, float[] Bones, float[] Shares, int[] Triangles);

    /// <param name="cell">The size of its details in metres.</param>
    /// <param name="blend">Over how many metres a corner between two bones goes from one to the other.</param>
    public Mesh Triangles(float cell, float blend = 0.018f)
    {
        Vector3 low = new(9f), high = new(-9f);
        foreach (Part p in _parts)
        {
            if (p.Carves) continue;
            float widest = p.Kind == Kind.Ring ? MathF.Max(p.B.X, p.B.Y) + p.B.Z : p.Kind == Kind.Cone ? MathF.Max(p.RadiusA, p.RadiusB) * MathF.Max(p.Squeeze.X, MathF.Max(p.Squeeze.Y, p.Squeeze.Z)) : MathF.Max(p.B.X, MathF.Max(p.B.Y, p.B.Z));
            if (p.Kind == Kind.Drum) widest = MathF.Max(p.RadiusA, p.RadiusB);
            Vector3 a = p.A * p.Squeeze, b = p.Kind == Kind.Cone ? p.B * p.Squeeze : p.Kind == Kind.Drum ? p.A + new Vector3(0f, p.B.X, 0f) : p.A, r = new(widest + 2f * cell);
            low = Vector3.Min(low, Vector3.Min(a, b) - r);
            high = Vector3.Max(high, Vector3.Max(a, b) + r);
        }
        // Whole blocks of cells that are nowhere near the surface are passed over.
        const int block = 4;
        int nx = Blocks(high.X - low.X), ny = Blocks(high.Y - low.Y), nz = Blocks(high.Z - low.Z);
        int Blocks(float metres) => ((int)(metres / cell) / block + 1) * block;
        var value = new float[(nx + 1) * (ny + 1) * (nz + 1)];
        Array.Fill(value, float.NaN);
        int Index(int x, int y, int z) => (z * (ny + 1) + y) * (nx + 1) + x;
        Vector3 Place(int x, int y, int z) => low + new Vector3(x, y, z) * cell;
        float Value(int x, int y, int z)
        {
            ref float v = ref value[Index(x, y, z)];
            return float.IsNaN(v) ? v = At(Place(x, y, z)) : v;
        }
        var corner = new Dictionary<int, int>();
        var corners = new List<Vector3>();
        var cells = new List<(int X, int Y, int Z)>();
        float reach = block * cell * 0.5f * MathF.Sqrt(3f) * 1.4f;
        for (int bz = 0; bz < nz; bz += block)
            for (int by = 0; by < ny; by += block)
                for (int bx = 0; bx < nx; bx += block)
                {
                    if (MathF.Abs(At(Place(bx, by, bz) + new Vector3(block * cell * 0.5f))) > reach) continue;
                    for (int z = bz; z < bz + block; z++)
                        for (int y = by; y < by + block; y++)
                            for (int x = bx; x < bx + block; x++)
                            {
                                Vector3 sum = Vector3.Zero;
                                int crossed = 0;
                                for (int e = 0; e < 12; e++)
                                {
                                    var (ax, ay, az, qx, qy, qz) = Edge(e);
                                    float a = Value(x + ax, y + ay, z + az), b = Value(x + qx, y + qy, z + qz);
                                    if (a < 0f == b < 0f) continue;
                                    sum += Vector3.Lerp(new Vector3(ax, ay, az), new Vector3(qx, qy, qz), a / (a - b));
                                    crossed++;
                                }
                                if (crossed == 0) continue;
                                Vector3 at = Place(x, y, z) + sum / crossed * cell;
                                // Onto the true surface.
                                for (int k = 0; k < 2; k++)
                                {
                                    Vector3 slope = Slope(at);
                                    at -= slope * (At(at) / MathF.Max(slope.LengthSquared(), 0.2f));
                                }
                                corner[Index(x, y, z)] = corners.Count;
                                corners.Add(at);
                                cells.Add((x, y, z));
                            }
                }
        var triangles = new List<int>();
        void Face(int a, int b, int c, int d, bool turned)
        {
            if (turned) (b, d) = (d, b);
            triangles.AddRange([a, b, c, a, c, d]);
        }
        foreach (var (x, y, z) in cells)
        {
            // Every edge that is crossed joins the four cells around it.
            if (y > 0 && z > 0 && Crossed(x, y, z, x + 1, y, z, out bool inside) && All(x, y, z, 0, 1, 1, out int a, out int b, out int c, out int d)) Face(a, b, c, d, inside);
            if (x > 0 && z > 0 && Crossed(x, y, z, x, y + 1, z, out inside) && All(x, y, z, 1, 0, 1, out a, out b, out c, out d)) Face(a, b, c, d, !inside);
            if (x > 0 && y > 0 && Crossed(x, y, z, x, y, z + 1, out inside) && All(x, y, z, 1, 1, 0, out a, out b, out c, out d)) Face(a, b, c, d, inside);
        }
        bool Crossed(int ax, int ay, int az, int qx, int qy, int qz, out bool inside)
        {
            inside = Value(ax, ay, az) < 0f;
            return inside != Value(qx, qy, qz) < 0f;
        }
        bool All(int x, int y, int z, int dx, int dy, int dz, out int a, out int b, out int c, out int d)
        {
            // The two directions that the edge does not run in.
            var (ux, uy, uz) = dx == 1 ? (1, 0, 0) : (0, 1, 0);
            var (vx, vy, vz) = dz == 1 ? (0, 0, 1) : (0, 1, 0);
            b = c = d = 0;
            return corner.TryGetValue(Index(x, y, z), out a) & corner.TryGetValue(Index(x - ux, y - uy, z - uz), out b)
                & corner.TryGetValue(Index(x - ux - vx, y - uy - vy, z - uz - vz), out c) & corner.TryGetValue(Index(x - vx, y - vy, z - vz), out d);
        }

        var facing = new Vector3[corners.Count];
        var bones = new float[4 * corners.Count];
        var shares = new float[4 * corners.Count];
        int most = _parts.Max(p => p.Bone) + 1;
        Span<float> nearest = stackalloc float[most];
        for (int i = 0; i < facing.Length; i++)
        {
            facing[i] = Vector3.Normalize(Slope(corners[i]));
            nearest.Fill(9f);
            float least = 9f;
            foreach (Part p in _parts)
            {
                if (p.Carves) continue;
                float d = MathF.Max(Away(p, corners[i]), 0f);
                nearest[p.Bone] = MathF.Min(nearest[p.Bone], d);
                least = MathF.Min(least, d);
            }
            foreach (var (a, b, keeps) in _apart)
            {
                float between = nearest[a] - nearest[b], clear = Math.Clamp(MathF.Abs(between) / (1.5f * blend), 0f, 1f);
                if (nearest[a] > 8f || nearest[b] > 8f) continue;
                // Each lets go of what is as near to the other, and the third takes it.
                ref float further = ref nearest[between > 0f ? a : b], nearer = ref nearest[between > 0f ? b : a];
                if (nearest[keeps] < 4f * blend + least) nearest[keeps] = MathF.Min(nearest[keeps], nearest[keeps] * clear + least * (1f - clear));
                else continue;
                further = 9f;
                nearer += (1f - clear) * blend;
            }
            float all = 0f;
            for (int k = 0; k < 4; k++)
            {
                int best = 0;
                for (int b = 1; b < most; b++) if (nearest[b] < nearest[best]) best = b;
                float share = nearest[best] > 8f ? 0f : MathF.Exp(-(nearest[best] - least) / blend * 2.5f);
                (bones[4 * i + k], shares[4 * i + k]) = (best, share);
                all += share;
                nearest[best] = 9f;
            }
            for (int k = 0; k < 4; k++) shares[4 * i + k] /= all;
        }
        return new Mesh([.. corners], facing, bones, shares, [.. triangles]);
    }

    /// <summary>The two ends of each of the twelve edges of a cell.</summary>
    private static (int, int, int, int, int, int) Edge(int e) => e switch
    {
        0 => (0, 0, 0, 1, 0, 0), 1 => (0, 1, 0, 1, 1, 0), 2 => (0, 0, 1, 1, 0, 1), 3 => (0, 1, 1, 1, 1, 1),
        4 => (0, 0, 0, 0, 1, 0), 5 => (1, 0, 0, 1, 1, 0), 6 => (0, 0, 1, 0, 1, 1), 7 => (1, 0, 1, 1, 1, 1),
        8 => (0, 0, 0, 0, 0, 1), 9 => (1, 0, 0, 1, 0, 1), 10 => (0, 1, 0, 0, 1, 1), _ => (1, 1, 0, 1, 1, 1),
    };
}
