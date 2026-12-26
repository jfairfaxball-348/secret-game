using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace SecretGame.Game.Harness;

/// <summary>
/// Saves chosen frames of whatever is on screen, one contact sheet of all of them, and a report with timings.
/// Then quits. Run the engine with --fixed-fps so that frame numbers mean the same moment on every machine.
///
/// The size is enforced here, not on the engine's command line: when the lid is closed or the window is on a
/// private desktop, Windows rescales a new window by the display's scale factor after it has been created.
/// </summary>
public sealed partial class CaptureDirector : Node
{
    private readonly string _folder;
    private readonly int[] _frames;
    private readonly int _columns;
    private readonly Vector2I _size;
    private readonly float _play;
    private readonly List<Image> _taken = [];
    private FrameLog _log = null!;
    private int _frame, _next, _waited;
    private double _firstPicture;
    private bool _saving;

    /// <summary>Exit code when the picture never reached the requested size.</summary>
    public const int WrongSize = 4;

    /// <summary>Extra facts a shot wants in its report.</summary>
    public Godot.Collections.Dictionary Notes { get; } = [];

    /// <param name="play">When above zero: ignore the frame list, play for this many real seconds, then save the last picture.</param>
    public CaptureDirector(string folder, int[] frames, int columns, Vector2I size, float play)
    {
        _play = play;
        _folder = folder;
        _size = size;
        _frames = play > 0 ? [int.MaxValue] : frames.OrderBy(f => f).ToArray();
        _columns = Math.Max(1, columns);
        ProcessPriority = 1000;
    }

    public override void _Ready()
    {
        Directory.CreateDirectory(_folder);
        _log = new FrameLog(GetViewport());
        Fit();
        RenderingServer.FramePostDraw += AfterDraw;
    }

    public override void _ExitTree() => RenderingServer.FramePostDraw -= AfterDraw;

    private void Fit()
    {
        Window window = GetWindow();
        window.Mode = Window.ModeEnum.Windowed;
        window.Borderless = true;
        window.Position = Vector2I.Zero;
        window.Size = _size;
    }

    private void AfterDraw()
    {
        if (_saving) return;
        if (_frame == 0)
        {
            ViewportTexture picture = GetViewport().GetTexture();
            if (picture.GetWidth() != _size.X || picture.GetHeight() != _size.Y)
            {
                if (++_waited <= 30) { CallDeferred(MethodName.Fit); return; }
                GD.PrintErr($"ERROR: asked for {_size.X}x{_size.Y}, got {picture.GetWidth()}x{picture.GetHeight()}");
                _saving = true;
                GetTree().Quit(WrongSize);
                return;
            }
        }
        if (_frame == 0) _firstPicture = Report.SinceLaunch();
        _frame++;
        _log.Tick();
        if (_play > 0 && Report.SinceLaunch() - _firstPicture > _play * 1000) _frames[0] = _frame;
        if (_next < _frames.Length && _frame >= _frames[_next])
        {
            Image image = GetViewport().GetTexture().GetImage();
            image.Convert(Image.Format.Rgb8);
            Check(image.SavePng(Path.Combine(_folder, $"frame_{_frames[_next]:D5}.png")));
            _taken.Add(image);
            _next++;
        }
        if (_next < _frames.Length) return;
        _saving = true;
        SaveSheet();
        SaveReport();
        GetTree().Quit();
    }

    private void SaveSheet()
    {
        if (_taken.Count < 2) return;
        int columns = Math.Min(_columns, _taken.Count), rows = (_taken.Count + columns - 1) / columns;
        int width = Math.Min(_taken[0].GetWidth(), 1920 / columns);
        int height = _taken[0].GetHeight() * width / _taken[0].GetWidth();
        var sheet = Image.CreateEmpty(columns * width, rows * height, false, Image.Format.Rgb8);
        for (int i = 0; i < _taken.Count; i++)
        {
            _taken[i].Resize(width, height, Image.Interpolation.Lanczos);
            sheet.BlitRect(_taken[i], new Rect2I(0, 0, width, height), new Vector2I(i % columns * width, i / columns * height));
        }
        Check(sheet.SavePng(Path.Combine(_folder, "sheet.png")));
    }

    private void SaveReport()
    {
        Godot.Collections.Dictionary report = Report.Environment(GetViewport());
        report["captured_frames"] = _frames;
        report["first_picture_ms"] = Math.Round(_firstPicture);
        report["vsync"] = DisplayServer.WindowGetVsyncMode().ToString();
        report["timing"] = _log.Summary();
        foreach (Variant key in Notes.Keys) report[key] = Notes[key];
        File.WriteAllText(Path.Combine(_folder, "report.json"), Json.Stringify(report, "  "));
        GD.Print($"captured {_taken.Count} frame(s)");
    }

    private static void Check(Error error)
    {
        if (error != Error.Ok) throw new IOException($"Could not save a capture: {error}");
    }
}
