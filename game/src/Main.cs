using Godot;
using SecretGame.Game.Harness;
using SecretGame.Game.Play;
using SecretGame.Game.World;

namespace SecretGame.Game;

/// <summary>Entry point. Reads what this run was asked for and starts it.</summary>
public sealed partial class Main : Node
{
    private PlayScene _scene = null!;
    private bool _ending;

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Finish(GetTree());
    }

    /// <summary>Stop the mixer while it still has a chance to give up the stream. Waiting in _ExitTree is too late.</summary>
    public static void Finish(SceneTree tree, int code = 0)
    {
        var main = (Main)tree.CurrentScene;
        if (main._ending) return;
        main._ending = true;
        tree.Paused = true;
        // That worker may itself wait for a quiet interval to end before staging another land.
        main._scene.Crossing?.Stop();
        Rubbish.Wait();
        if (!main._scene.Silence()) { tree.Quit(code); return; }
        // Allow two complete mixer periods even with the slow dummy driver. Asking about a
        // disposed object's id here makes another managed binding while the mixer drops it.
        ulong by = Time.GetTicksMsec() + 250;
        tree.ProcessFrame += Done;
        void Done()
        {
            if (Time.GetTicksMsec() < by) return;
            tree.ProcessFrame -= Done;
            tree.Quit(code);
        }
    }

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;
        Loading.Done("the engine");
        Rubbish.Wait();
        Ahead.Begin();
        RunOptions options = RunOptions.FromCommandLine();
        var scene = _scene = new PlayScene(options);
        AddChild(scene);
        if (options.Has("prices")) AddChild(new PriceList(scene, options.Size("size", new Vector2I(1920, 1080)), options.Text("only", "")));
        else if (options.Has("react")) AddChild(new Reaction(scene, options.Whole("react", 20), options.Frames("rates", [60, 30])));
        else if (options.Has("out"))
        {
            int landings = options.Whole("landings", 0);
            float until = options.Number("until", 0);
            if (options.Has("until") && (!options.Has("record") || until <= 0 || scene.Player == null))
                throw new System.ArgumentException("--until requires a positive time and --record.");
            AddChild(new CaptureDirector(options.Text("out", ""), options.Frames("frames", [60]), options.Whole("columns", 3), options.Size("size", new Vector2I(1920, 1080)), options.Number("play", 0f), options.Has("draw-all"))
            {
                Enough = options.Has("rise") ? () => scene.Player?.Fray.Origin.Rose == true : until > 0 ? () => scene.Crossing!.Elapsed >= until - 1e-6 :
                    landings > 0 ? () => scene.Player?.Landings >= landings : null,
                Laps = scene.Player is { } player ? [player.Laps, scene.View.Laps, scene.View.Aside] : [scene.View.Laps, scene.View.Aside],
                Facts = scene.Facts,
                Where = scene.Where,
                Watch = options.Has("watch") ? scene : null,
                Doings = scene.Crossing is { } crossing ? (() => crossing.Doing, Crossing.Doings) :
                    scene.Player is { } local && options.Text("land", "") == "pools"
                        ? (() => local.Fray.Silts.Count switch { < 200 => 0, < 384 => 1, _ => 2 },
                            ["fewer than 200", "200 to 383", "all 384"]) : null,
                Apart = scene.Player is { } somebody ? () => somebody.Laps.Taken[2] : null,
                Crop = options.Numbers("crop") is [var left, var top, var wide, var tall] ? new Rect2I((int)left, (int)top, (int)wide, (int)tall) : null,
                Slit = options.Numbers("slit") is [var x0, var y0, var x1, var y1] ? [new Vector2I((int)x0, (int)y0), new Vector2I((int)x1, (int)y1)] : null,
            });
        }
        Rubbish.Clear();
        if (options.Has("collect")) Rubbish.AllTheTime(options.Whole("collect", 0), () => scene.Crossing is { Hands: true });
    }

    /// <summary>
    /// The last thing we do, however the program is left. The engine never finishes if it is told to stop while more pipelines wait to be compiled than it compiles at a time, and that
    /// is so during the first seconds of the first start ever. So this puts a piece of work at the end of that queue and waits for its turn, with the window already out of the way.
    /// </summary>
    public override void _ExitTree()
    {
        // From here on the engine takes everything apart.
        Rubbish.Wait();
        long last = WorkerThreadPool.AddTask(Callable.From(() => { }));
        for (int n = 0; n < 10 && !WorkerThreadPool.IsTaskCompleted(last); n++) OS.DelayMsec(5);
        if (!WorkerThreadPool.IsTaskCompleted(last)) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Minimized);
        WorkerThreadPool.WaitForTaskCompletion(last);
    }
}
