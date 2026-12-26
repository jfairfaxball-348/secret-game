using Godot;
using SecretGame.Game.Harness;
using SecretGame.Game.World;

namespace SecretGame.Game;

/// <summary>Entry point. Reads what this run was asked for and starts it.</summary>
public sealed partial class Main : Node
{
    public override void _Ready()
    {
        RunOptions options = RunOptions.FromCommandLine();
        var scene = new TestScene(options.Seed, options.Whole("cells", 192), options.Number("turn", 0.05f), options.Numbers("view"));
        AddChild(scene);
        if (options.Has("prices")) AddChild(new PriceList(scene, options.Size("size", new Vector2I(1920, 1080)), options.Text("only", "")));
        else if (options.Has("out"))
            AddChild(new CaptureDirector(options.Text("out", ""), options.Frames("frames", [60]), options.Whole("columns", 3), options.Size("size", new Vector2I(1920, 1080)), options.Number("play", 0f), options.Has("draw-all")));
    }
}
