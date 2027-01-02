using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using SecretGame.Game.Play;
using SecretGame.Game.World;

namespace SecretGame.Game.Harness;

/// <summary>
/// Drives an unattended run, then quits. It works in one of two ways.
///
/// Pictures: advances the scene by exact steps and saves the chosen frames, a contact sheet of all of them, and a
/// report. Frames nobody asked for are simulated but not drawn, so minutes of play take seconds. Needs --fixed-fps
/// on the engine's command line, so that frame N is the same moment on every run.
///
/// Play: runs in real time for some seconds and reports how smooth it was, with one picture at the end.
///
/// The size of what is drawn is the window's size. Do not ask the main viewport's texture for it: with a stretched
/// canvas the engine (4.8) multiplies that answer by the stretch, and it comes out wrong. Saved pictures are right.
/// </summary>
public sealed partial class CaptureDirector : Node
{
    /// <summary>Exit code when the window or a picture did not have the requested size.</summary>
    public const int WrongSize = 4;

    /// <summary>Frames drawn before each kept one, so that effects which build up over time have settled.</summary>
    private const int Lead = 16;

    private readonly string _folder;
    private readonly int[] _frames;
    private readonly int _columns;
    private readonly Vector2I _size;
    private readonly float _play;
    private readonly bool _drawAll;
    private readonly List<Image> _taken = [];
    private FrameLog _log = null!;
    private int _frame, _next, _waited;
    private double _firstPicture;
    private bool _ready, _done;

    /// <summary>Keeps only this part of every picture: left, top, width, height in pixels. A sheet then shows it at full size.</summary>
    public Rect2I? Crop { get; init; }

    /// <summary>
    /// A way to see motion in one still picture. Every frame from the first to the last asked for gives one row of it: what
    /// lies on this line, x and y of its two ends in pixels. Things that move along the line leave slanting streaks, the more so the faster
    /// they are, and whatever pulses or jumps shows as a band across.
    /// </summary>
    public Vector2I[]? Slit { get; init; }
    private readonly List<byte> _slit = [];
    private int _slitWide;

    /// <summary>Where the scene's own time goes. When set, a timed run reports it.</summary>
    public SecretGame.Core.Util.Laps[] Laps { get; init; } = [];

    /// <summary>What goes on besides. See <see cref="FrameLog.Doings"/>.</summary>
    public (Func<int> Now, string[] Names)? Doings { get; init; }
    /// <summary>See <see cref="FrameLog.Apart"/>.</summary>
    public Func<double>? Apart { get; init; }

    /// <summary>What a scene knows at the end and wants in the report.</summary>
    public Func<Godot.Collections.Dictionary>? Facts { get; init; }
    /// <summary>Says for every picture where it is taken.</summary>
    public Func<string>? Where { get; init; }
    private readonly Godot.Collections.Array<string> _where = [];
    /// <summary>For a timed run that is to end at a particular moment, with the duration as a backstop.</summary>
    public Func<bool>? Enough { get; init; }

    /// <summary>During a long trial, record progress and memory once a second without keeping a history in memory.</summary>
    public PlayScene? Watch { get; init; }
    private StreamWriter? _watch;
    private double _seconds;
    private int _nextSample = 1;

    /// <param name="play">When above zero: ignore the frame list and play for this many real seconds.</param>
    /// <param name="drawAll">Draw every frame, for things that only move when drawn, such as particles.</param>
    public CaptureDirector(string folder, int[] frames, int columns, Vector2I size, float play, bool drawAll)
    {
        _folder = folder;
        _frames = frames.OrderBy(f => f).ToArray();
        _columns = Math.Max(1, columns);
        _size = size;
        _play = play;
        _drawAll = drawAll || play > 0;
        ProcessPriority = 1000;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        Directory.CreateDirectory(_folder);
        // The scene waits until the window has its final size, so that frame 1 is always its first step.
        GetTree().Paused = true;
        _log = new FrameLog(GetViewport(), Laps) { Doings = Doings, Apart = Apart, Capacity = Watch == null ? int.MaxValue : 8192 };
        if (Watch != null)
        {
            _watch = new StreamWriter(Path.Combine(_folder, "watch.csv")) { AutoFlush = true };
            _watch.WriteLine("second,frame,elapsed,writes,landings,left,x,y,z,weight,pour,draw,paused,managed,after_gc,gen2,resident,private,video,silts");
        }
        Fit();
        RenderingServer.FramePostDraw += AfterDraw;
    }

    public override void _ExitTree()
    {
        RenderingServer.FramePostDraw -= AfterDraw;
        _watch?.Dispose();
        RenderingServer.RenderLoopEnabled = true;
    }

    public override void _Process(double delta)
    {
        if (!_ready || _done) return;
        _frame++;
        if (_watch != null && (_seconds += delta) >= _nextSample)
        {
            _nextSample++;
            Observe(Watch!, _watch);
        }
        RenderingServer.RenderLoopEnabled = _drawAll || Enough?.Invoke() == true || _next >= _frames.Length || _frames[_next] - _frame <= Lead || Slit != null && _next > 0;
    }

    private void Observe(PlayScene scene, StreamWriter writer)
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var at = scene.Player?.Body.At ?? default;
        var who = scene.Player?.Fray.Who;
        var gc = GC.GetGCMemoryInfo();
        ulong video = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed);
        writer.Write(FormattableString.Invariant($"{_seconds:F3},{_frame},{scene.Crossing?.Elapsed ?? 0:F3},{scene.Crossing?.Writes ?? 0},{scene.Player?.Landings ?? 0},{scene.Player?.Air?.Flight?.Left ?? -1:F2},"));
        writer.Write(FormattableString.Invariant($"{at.X:F3},{at.Y:F3},{at.Z:F3},{scene.Player?.Body.Weight ?? 0:F4},{who?.Pouring ?? 0:F2},{who?.Drawing ?? 0:F2},{GetTree().Paused},"));
        writer.WriteLine(FormattableString.Invariant($"{GC.GetTotalMemory(false)},{gc.HeapSizeBytes - gc.FragmentedBytes},{GC.CollectionCount(2)},{process.WorkingSet64},{process.PrivateMemorySize64},{video},{scene.Player?.Fray.Silts.Count ?? 0}"));
    }

    private void Fit()
    {
        Window window = GetWindow();
        window.Mode = Window.ModeEnum.Windowed;
        window.Borderless = true;
        window.Position = Vector2I.Zero;
        window.Size = _size;
    }

    private bool CheckSize()
    {
        Vector2I actual = DisplayServer.WindowGetSize();
        if (actual == _size) return true;
        if (++_waited > 30) Give($"asked for a window of {_size.X}x{_size.Y}, got {actual.X}x{actual.Y}");
        return false;
    }

    private void Give(string reason)
    {
        GD.PrintErr($"ERROR: {reason}");
        _done = true;
        Main.Finish(GetTree(), WrongSize);
    }

    private void AfterDraw()
    {
        if (_done) return;
        if (!_ready)
        {
            if (!CheckSize()) return;
            _ready = true;
            _firstPicture = Report.SinceLaunch();
            Loading.Done("the first picture");
            if (_play > 0) _log.Tick();
            GetTree().Paused = false;
            return;
        }
        if (_play > 0)
        {
            _log.Tick();
            if ((Enough?.Invoke() == true || Report.SinceLaunch() - _firstPicture > _play * 1000) && Keep("last")) Finish();
            return;
        }
        if (Slit is [var from, var to] && _frame >= _frames[0]) AddRow(from, to);
        if (_next < _frames.Length && _frame >= _frames[_next] && !Keep($"frame_{_frames[_next++]:D5}")) return;
        if (Enough?.Invoke() == true) { if (Keep("last")) Finish(); }
        else if (_next >= _frames.Length) Finish();
    }

    private bool Keep(string name)
    {
        Image image = GetViewport().GetTexture().GetImage();
        if (image.GetSize() != _size)
        {
            Give($"asked for a picture of {_size.X}x{_size.Y}, got {image.GetWidth()}x{image.GetHeight()}");
            return false;
        }
        image.Convert(Image.Format.Rgb8);
        if (Crop is { } part) image = image.GetRegion(part);
        Check(image.SavePng(Path.Combine(_folder, name + ".png")));
        _taken.Add(image);
        if (Where != null) _where.Add(Where());
        return true;
    }

    private void AddRow(Vector2I from, Vector2I to)
    {
        Image image = GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        byte[] pixels = image.GetData();
        int wide = image.GetWidth(), steps = Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
        for (int i = 0; i <= steps; i++)
        {
            int x = from.X + (to.X - from.X) * i / steps, y = from.Y + (to.Y - from.Y) * i / steps;
            _slit.AddRange(pixels.AsSpan((y * wide + x) * 3, 3));
        }
        _slitWide = steps + 1;
    }

    private void Finish()
    {
        _done = true;
        SaveSheet();
        if (_slitWide > 0)
        {
            int rows = _slit.Count / (3 * _slitWide);
            var slit = Image.CreateFromData(_slitWide, rows, false, Image.Format.Rgb8, _slit.ToArray());
            // Three pixels to a frame, so that it can be read.
            slit.Resize(_slitWide, rows * 3, Image.Interpolation.Nearest);
            Check(slit.SavePng(Path.Combine(_folder, "slit.png")));
        }
        SaveReport();
        Main.Finish(GetTree());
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
        Godot.Collections.Dictionary report = Report.Environment();
        report["first_picture_ms"] = Math.Round(_firstPicture);
        report["loading"] = Loading.Told;
        report["cleared_too_early"] = Rubbish.ClearedTooEarly;
        report["building_asked_for_mb"] = Rubbish.Asked;
        report["frames_simulated"] = _frame;
        if (_play > 0) report["timing"] = _log.Summary();
        else report["pictures"] = _frames;
        if (_where.Count > 0) report["where"] = _where;
        if (Facts != null) report["facts"] = Facts();
        string text = Json.Stringify(report, "  ");
        GC.KeepAlive(report);
        File.WriteAllText(Path.Combine(_folder, "report.json"), text);
        GD.Print($"saved {_taken.Count} picture(s) from {_frame} frame(s)");
    }

    private static void Check(Error error)
    {
        if (error != Error.Ok) throw new IOException($"Could not save a picture: {error}");
    }
}
