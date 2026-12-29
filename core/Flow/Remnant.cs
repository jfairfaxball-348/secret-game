using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Flow;

/// <summary>The empty clay left in the instant of a blow. The figure is fixed relative to its feet.
/// It draws the scattered fluid back to its foot, then weeps what was in the clay itself.</summary>
public sealed record Remnant(Vector3 At, Vector2 Ahead, Pose Shape, long Began)
{
    public const int Weeps = 270;

    public static Remnant Of(Body body, Pose pose)
    {
        Pose shape = new();
        pose.CopyTo(shape);
        for (int i = 0; i < shape.Joints.Length; i++) shape.Joints[i] -= body.At;
        return new(body.At, body.Ahead, shape, -1);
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
