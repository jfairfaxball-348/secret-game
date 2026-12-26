using Godot;
using SecretGame.Game.Harness;
using SecretGame.Game.Play;

namespace SecretGame.Game;

/// <summary>Entry point. Reads what this run was asked for and starts it.</summary>
public sealed partial class Main : Node
{
    public override void _Ready()
    {
        RunOptions options = RunOptions.FromCommandLine();
        var scene = new PlayScene(options);
        AddChild(scene);
        if (options.Has("prices")) AddChild(new PriceList(scene, options.Size("size", new Vector2I(1920, 1080)), options.Text("only", "")));
        else if (options.Has("react")) AddChild(new Reaction(scene, options.Whole("react", 20), options.Frames("rates", [60, 30])));
        else if (options.Has("out"))
            AddChild(new CaptureDirector(options.Text("out", ""), options.Frames("frames", [60]), options.Whole("columns", 3), options.Size("size", new Vector2I(1920, 1080)), options.Number("play", 0f), options.Has("draw-all"))
            {
                Laps = scene.Player is { } player ? [player.Laps, scene.View.Laps, scene.View.Aside] : [scene.View.Laps, scene.View.Aside],
                Facts = scene.Facts,
                Crop = options.Numbers("crop") is [var left, var top, var wide, var tall] ? new Rect2I((int)left, (int)top, (int)wide, (int)tall) : null,
                Slit = options.Numbers("slit") is [var x0, var y0, var x1, var y1] ? [new Vector2I((int)x0, (int)y0), new Vector2I((int)x1, (int)y1)] : null,
            });
    }
}
