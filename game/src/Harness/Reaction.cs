using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Game.Play;

namespace SecretGame.Game.Harness;

/// <summary>
/// Measures how long a press takes until a finished picture shows the answer. A thread of its own posts the same message that Windows sends for a real
/// key, at any moment of a frame, and the clock stops when the picture in which the body has left the ground has gone to the screen. The program is held to a
/// steady rate, as a screen would hold it. What comes after that, the graphics chip and the screen itself, has to be added.
/// </summary>
public sealed partial class Reaction : Node
{
    private const uint KeyDown = 0x0100, KeyUp = 0x0101;
    private const nint Space = 0x20, Place = 0x39 << 16 | 1;

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint w, nint l);

    private readonly PlayScene _scene;
    private readonly int[] _rates;
    private readonly int _times;
    private readonly nint _window = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
    private readonly AutoResetEvent _next = new(false);
    private readonly List<double> _heard = [], _seen = [], _graphics = [];
    private long _posted;
    private int _rate;
    private float _rest;
    private bool _waits, _answered, _ends;

    /// <param name="rates">Pictures a second, one after the other.</param>
    public Reaction(PlayScene scene, int times, int[] rates)
    {
        (_scene, _times, _rates) = (scene, times, rates);
        // After whoever is played has moved.
        ProcessPriority = 500;
    }

    public override void _Ready()
    {
        Engine.MaxFps = _rates[0];
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        RenderingServer.FramePostDraw += AfterDraw;
        new System.Threading.Thread(Presses) { IsBackground = true }.Start();
    }

    public override void _ExitTree()
    {
        RenderingServer.FramePostDraw -= AfterDraw;
        _ends = true;
        _next.Set();
    }

    private void Presses()
    {
        // Always the same moments, and none of them in step with the pictures.
        var random = new Random(4);
        while (true)
        {
            _next.WaitOne();
            if (_ends) return;
            System.Threading.Thread.Sleep(20 + random.Next(40));
            long until = Stopwatch.GetTimestamp() + (long)(random.NextDouble() * 0.034 * Stopwatch.Frequency);
            while (Stopwatch.GetTimestamp() < until) System.Threading.Thread.SpinWait(50);
            Interlocked.Exchange(ref _posted, Stopwatch.GetTimestamp());
            PostMessage(_window, KeyDown, Space, Place);
            System.Threading.Thread.Sleep(50);
            PostMessage(_window, KeyUp, Space, Place | unchecked((nint)0xC0000000));
        }
    }

    public override void _Input(InputEvent happened)
    {
        if (_waits && _heard.Count == _seen.Count && happened is InputEventKey { Pressed: true, Echo: false }) _heard.Add(Since());
    }

    private double Since() => Stopwatch.GetElapsedTime(Interlocked.Read(ref _posted)).TotalMilliseconds;

    public override void _Process(double delta)
    {
        Body body = _scene.Player!.Body;
        if (_waits)
        {
            if (_heard.Count > _seen.Count && !body.OnGround) _answered = true;
            return;
        }
        _rest = body.OnGround && body.Down <= 0f ? _rest + (float)delta : 0f;
        if (_rest < 0.35f) return;
        _rest = 0f;
        _waits = true;
        _next.Set();
    }

    private void AfterDraw()
    {
        if (!_answered) return;
        _seen.Add(Since());
        _graphics.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()));
        (_waits, _answered) = (false, false);
        if (_seen.Count < _times) return;
        static string Spread(List<double> all) => string.Create(CultureInfo.InvariantCulture, $"mean {all.Average():F1}, worst {all.Max():F1} ms");
        GD.Print($"at {_rates[_rate]} pictures a second, {_seen.Count} presses: heard after {Spread(_heard)}; answered in a finished picture after {Spread(_seen)}; the graphics chip needs {Spread(_graphics)} more");
        _heard.Clear();
        _seen.Clear();
        _graphics.Clear();
        if (++_rate >= _rates.Length) Main.Finish(GetTree());
        else Engine.MaxFps = _rates[_rate];
    }
}
