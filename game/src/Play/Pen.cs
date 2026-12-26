using Godot;
using SecretGame.Core.Look;

namespace SecretGame.Game.Play;

/// <summary>
/// Draws strokes on a flat layer. Whoever draws with it does so twice, first with the dark edge and then with the chalk, so that it can be read on
/// anything and never needs a panel behind it. It does not fade: strokes begin thin and grow, as if they were being cut.
/// </summary>
public readonly struct Pen(Ink on, bool edge, float share, Color? chalk = null)
{
    public static readonly Color Chalk = new(0.93f, 0.92f, 0.88f), Dim = new(0.47f, 0.52f, 0.52f), Edge = new(0.012f, 0.040f, 0.050f), Silver = new(0.36f, 0.51f, 0.55f);

    private readonly Color _colour = edge ? Edge : chalk ?? Chalk;

    public bool IsEdge => edge;

    /// <summary>The same with another colour.</summary>
    public Pen In(Color colour) => new(on, edge, share, colour);

    private float Width(float wide) => wide * share + (edge ? 5f * share : 0f);

    /// <summary>With round ends.</summary>
    public void Line(Vector2 a, Vector2 b, float wide)
    {
        float width = Width(wide);
        if (width >= 0.3f) on.Stroke(a, b, width, _colour);
    }

    public void Dot(Vector2 at, float radius) => Line(at, at, radius * 2f);

    /// <summary>The outline of a circle.</summary>
    public void Ring(Vector2 at, float radius, float wide) => on.Ring(at, radius, Width(wide), _colour);

    public void Path(System.ReadOnlySpan<Vector2> corners, float wide, bool closed = false)
    {
        for (int i = 0; i + 1 < corners.Length; i++) Line(corners[i], corners[i + 1], wide);
        if (closed) Line(corners[^1], corners[0], wide);
    }

    /// <summary>A box with its corners cut off.</summary>
    public void Box(Vector2 middle, Vector2 size, float cut, float wide)
    {
        Vector2 h = size * 0.5f;
        Path([middle + new Vector2(-h.X + cut, -h.Y), middle + new Vector2(h.X - cut, -h.Y), middle + new Vector2(h.X, -h.Y + cut), middle + new Vector2(h.X, h.Y - cut),
            middle + new Vector2(h.X - cut, h.Y), middle + new Vector2(-h.X + cut, h.Y), middle + new Vector2(-h.X, h.Y - cut), middle + new Vector2(-h.X, -h.Y + cut)], wide, true);
    }

    /// <summary>Writes a word that begins here, on this line, with capitals this high.</summary>
    public void Word(string text, Vector2 from, float high, float wide)
    {
        float unit = high / Letters.High;
        foreach (char c in text)
        {
            if (c == ' ') { from.X += (1.8f + Letters.Between) * unit; continue; }
            if (Letters.Of(c) is not { } letter) continue;
            foreach (System.Numerics.Vector2[] stroke in letter.Strokes)
                for (int i = 0; i + 1 < stroke.Length; i++)
                    Line(from + new Vector2(stroke[i].X, -stroke[i].Y) * unit, from + new Vector2(stroke[i + 1].X, -stroke[i + 1].Y) * unit, wide);
            from.X += (letter.Wide + Letters.Between) * unit;
        }
    }

    /// <summary>The same with its middle at a place.</summary>
    public void WordAt(string text, Vector2 middle, float high, float wide) => Word(text, middle + new Vector2(-Letters.Wide(text) * high / Letters.High * 0.5f, high * 0.5f), high, wide);
}
