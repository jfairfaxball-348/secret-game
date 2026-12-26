using System;
using Godot;

namespace SecretGame.Game.Play;

/// <summary>Something flat before the world, on which somebody else draws. It is drawn again only when that is asked for.</summary>
public sealed partial class Sheet : Node2D
{
    private readonly Action<Sheet> _draw;

    /// <summary>For whoever draws. It is empty when they begin.</summary>
    public Ink Ink { get; } = new();

    /// <summary>
    /// Strokes have to be drawn in the first pictures even if nobody can see them, or the graphics driver would prepare them in the middle of play.
    /// </summary>
    private int _rehearses = 4;

    /// <summary>
    /// In the first pictures whoever draws here draws all there ever is, and it is thrown away. The code for it is then ready, or the first real time would
    /// take 20 ms.
    /// </summary>
    public bool Rehearses => _rehearses > 0;

    public Sheet(Action<Sheet> draw)
    {
        _draw = draw;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>How large it is, in the measure in which it is drawn. The window's height is always 1080 or more.</summary>
    public Vector2 Room => GetViewport().GetVisibleRect().Size;

    public override void _Process(double delta)
    {
        if (_rehearses < 0) return;
        _rehearses--;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float scale = GetViewport().GetScreenTransform().X.X;
        Ink.Begin(scale);
        _draw(this);
        if (Rehearses)
        {
            Ink.Begin(scale);
            Ink.Stroke(new Vector2(8f, 8f), new Vector2(20f, 12f), 4f, new Color(0f, 0f, 0f, 0.01f));
            DrawRect(new Rect2(Vector2.Zero, Room), new Color(0f, 0f, 0f, 0.01f));
        }
        Ink.Give(GetCanvasItem());
    }
}
