using System;
using Godot;

namespace SecretGame.Game.Play;

/// <summary>
/// Collects strokes and hands them to the engine as one piece. The engine's own calls for lines and circles take 13 microseconds each, and a page of strokes
/// has thousands: 40 to 60 ms for one picture. This takes well under one.
/// </summary>
public sealed class Ink
{
    private Vector2[] _points = new Vector2[1 << 15];
    private Color[] _colours = new Color[1 << 15];
    private int[] _corners = new int[1 << 17];
    private int _many, _used;
    /// <summary>The width of the soft edge: one pixel of the window, in the measure of whoever draws.</summary>
    private float _soft = 1f;

    /// <summary>A quarter of a circle, cut into so many parts: 2, 4 or 8.</summary>
    private static readonly Vector2[][] Bows = [Bow(2), Bow(4), Bow(8)];

    private static Vector2[] Bow(int parts)
    {
        // From straight left of the way round its end to straight right of it.
        var bow = new Vector2[2 * parts + 1];
        for (int i = 0; i < bow.Length; i++) bow[i] = Vector2.FromAngle(Mathf.Pi * (0.5f - i / (2f * parts)));
        return bow;
    }

    /// <param name="scale">How many pixels of the window one unit is wide.</param>
    public void Begin(float scale) => (_many, _used, _soft) = (0, 0, 1f / Mathf.Max(scale, 0.1f));

    private void Reserve(int points, int corners)
    {
        if (_many + points > _points.Length)
        {
            Array.Resize(ref _points, _points.Length * 2);
            Array.Resize(ref _colours, _colours.Length * 2);
        }
        if (_used + corners > _corners.Length) Array.Resize(ref _corners, _corners.Length * 2);
    }

    private void Put(Vector2 at, Color colour)
    {
        _points[_many] = at;
        _colours[_many++] = colour;
    }

    private void Four(int a, int b, int c, int d)
    {
        _corners[_used++] = a;
        _corners[_used++] = b;
        _corners[_used++] = c;
        _corners[_used++] = b;
        _corners[_used++] = d;
        _corners[_used++] = c;
    }

    /// <summary>How far the solid part goes and how far the soft edge, and the colour, which is weaker if it is thinner than a pixel.</summary>
    private (float Solid, float Edge) Reach(float half, ref Color colour)
    {
        if (half >= _soft * 0.5f) return (half - _soft * 0.5f, half + _soft * 0.5f);
        colour.A *= half / (_soft * 0.5f);
        return (0f, _soft);
    }

    /// <summary>From here to there, with round ends. If both are the same it is a dot.</summary>
    public void Stroke(Vector2 from, Vector2 to, float width, Color colour)
    {
        var (solid, edge) = Reach(width * 0.5f, ref colour);
        Color clear = colour with { A = 0f };
        Vector2 way = to - from;
        float length = way.Length();
        way = length > 1e-4f ? way / length : Vector2.Right;
        Vector2[] bow = Bows[edge > 8f * _soft ? 2 : edge > 3f * _soft ? 1 : 0];
        int round = 2 * bow.Length, first = _many;
        Reserve(2 * round, 3 * (round - 2) + 6 * round);
        for (int i = 0; i < round; i++)
        {
            // Round one end, and then round the other.
            bool far = i < bow.Length;
            Vector2 b = bow[far ? i : i - bow.Length], out_ = far ? way * b.X + new Vector2(-way.Y, way.X) * b.Y : -(way * b.X + new Vector2(-way.Y, way.X) * b.Y), end = far ? to : from;
            Put(end + out_ * solid, colour);
            Put(end + out_ * edge, clear);
        }
        for (int i = 1; i + 1 < round; i++)
        {
            _corners[_used++] = first;
            _corners[_used++] = first + 2 * i;
            _corners[_used++] = first + 2 * i + 2;
        }
        for (int i = 0; i < round; i++)
        {
            int next = (i + 1) % round;
            Four(first + 2 * i, first + 2 * i + 1, first + 2 * next, first + 2 * next + 1);
        }
    }

    /// <summary>The outline of a circle.</summary>
    public void Ring(Vector2 middle, float radius, float width, Color colour)
    {
        var (solid, edge) = Reach(width * 0.5f, ref colour);
        Color clear = colour with { A = 0f };
        int parts = Math.Clamp((int)(6f * Mathf.Sqrt(radius / _soft)), 12, 64), first = _many;
        Reserve(4 * parts, 18 * parts);
        for (int i = 0; i < parts; i++)
        {
            Vector2 way = Vector2.FromAngle(Mathf.Tau * i / parts);
            Put(middle + way * (radius + edge), clear);
            Put(middle + way * (radius + solid), colour);
            Put(middle + way * Mathf.Max(radius - solid, 0f), colour);
            Put(middle + way * Mathf.Max(radius - edge, 0f), clear);
        }
        for (int i = 0; i < parts; i++)
            for (int k = 0; k < 3; k++) Four(first + 4 * i + k, first + 4 * i + k + 1, first + 4 * ((i + 1) % parts) + k, first + 4 * ((i + 1) % parts) + k + 1);
    }

    /// <summary>Hands over everything since the beginning.</summary>
    public void Give(Rid to)
    {
        if (_used == 0) return;
        RenderingServer.CanvasItemAddTriangleArray(to, _corners.AsSpan(0, _used), _points.AsSpan(0, _many), _colours.AsSpan(0, _many), ReadOnlySpan<Vector2>.Empty, ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, default, -1);
    }
}
