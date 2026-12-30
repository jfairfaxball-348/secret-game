using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Flow;

/// <summary>The empty clay left in the instant of a blow. The figure is fixed relative to its feet.
/// It draws the scattered fluid back to its foot, then weeps what was in the clay itself.</summary>
public sealed record Remnant(Vector3 At, Vector2 Ahead, Pose Shape, long Began)
{
    public Imprint Owner { get; init; }
    public Patina Marks { get; init; }
    public const int Weeps = 270;

    public static Remnant Of(Body body, Pose pose)
    {
        Pose shape = new();
        pose.CopyTo(shape);
        for (int i = 0; i < shape.Joints.Length; i++) shape.Joints[i] -= body.At;
        return new(body.At, body.Ahead, shape, -1);
    }

    /// <summary>The place that used to be safe may now be a pool. Find a dry bank
    /// facing the figure, clear of sinkers and of the edge. Keep the last safe
    /// place if nothing near the clay will hold a body.</summary>
    public (Vector2 Start, float Facing) Bank(SeenLand seen, Vector2 fallback)
    {
        Vector2 middle = new(At.X, At.Z);
        for (int k = 0; k < 48; k++)
        {
            var (sin, cos) = MathF.SinCos(k * 2.399963f);
            Vector2 p = middle + new Vector2(sin, cos) * (5.5f + k * 0.11f);
            if (!seen.Has(p.X, p.Y) || seen.DepthAt(p.X, p.Y) > 0.16f) continue;
            float h = seen.GroundAt(p.X, p.Y);
            bool clear = true;
            for (int j = 0; j < 8; j++)
            {
                var (x, z) = MathF.SinCos(j * MathF.PI / 4f);
                if (!seen.Has(p.X + 4f * x, p.Y + 4f * z) ||
                    MathF.Abs(seen.GroundAt(p.X + x, p.Y + z) - h) > 0.24f) clear = false;
            }
            for (int j = 0; j < seen.Sinkers; j++)
            {
                SeenSinker s = seen.SinkerAt(j);
                if (!s.Gone && Vector2.Distance(p, new(s.At.X, s.At.Z)) < s.Radius + 1.5f) clear = false;
            }
            for (int j = 1; j < 6; j++)
            {
                Vector2 q = Vector2.Lerp(p, middle, j / 6f);
                if (!seen.Has(q.X, q.Y) || seen.GroundAt(q.X, q.Y) > h + 1f) clear = false;
            }
            if (clear) { fallback = p; break; }
        }
        return (fallback, MathF.Atan2(At.X - fallback.X, At.Z - fallback.Y));
    }

    // If the last blow caught someone just past the rim, the empty shell snags on the lip.
    internal Remnant Settle(Land land)
    {
        Vector2 foot = new(At.X, At.Z);
        if (!land.Has(foot.X, foot.Y))
        {
            foot = land.Grid.Brink?.Onto(foot.X, foot.Y) ??
                Vector2.Clamp(foot, new(-land.Wide * 0.48f, -land.Deep * 0.48f), new(land.Wide * 0.48f, land.Deep * 0.48f));
            foot += land.Inwards(foot.X, foot.Y) * 0.45f;
        }
        return this with { At = new(foot.X, At.Y, foot.Y), Began = land.Grid.Steps };
    }

    internal void Step(Land land)
    {
        long age = land.Grid.Steps - Began;
        float x = At.X, z = At.Z;
        if (age < 18)
        {
            land.Dent(x, z, 2.1f, 0.055f);
            land.Press(x, z, 4f, -1.1f);
        }
        // A short runnel pointing the way they faced. Even on a dry ridge the fired clay
        // holds a finite last spring. Book it here, just like any other spring.
        if (age is >= 12 and < 57)
        {
            float reach = 0.6f + 0.086f * (age - 12);
            land.Dent(x + reach * Ahead.X, z + reach * Ahead.Y, 1.06f, 0.068f);
        }
        if (age < Weeps)
        {
            float rate = 1.14f * (1f - (float)age / Weeps);
            land.SprungUnits += land.Grid.Pour(land.CellX(x), land.CellY(z), 0.84f / land.Grid.Settings.CellSize, land.PerStep(rate));
        }
        // It goes on parting water, even when almost buried.
        land.Stand(x, z, 0.42f, land.GroundAt(x, z) + 1.12f);
    }

    public void Write(BinaryWriter w)
    {
        void Three(Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        Three(At);
        w.Write(Ahead.X);
        w.Write(Ahead.Y);
        w.Write(Began);
        foreach (Vector3 v in Shape.Joints) Three(v);
        foreach (Vector3 v in Shape.Fronts) Three(v);
    }

    public static Remnant Read(BinaryReader r)
    {
        Vector3 Three() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        Remnant site = new(Three(), new(r.ReadSingle(), r.ReadSingle()), new Pose(), r.ReadInt64());
        foreach (ref Vector3 v in site.Shape.Joints.AsSpan()) v = Three();
        foreach (ref Vector3 v in site.Shape.Fronts.AsSpan()) v = Three();
        return site;
    }
}
