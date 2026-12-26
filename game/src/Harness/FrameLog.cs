using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace SecretGame.Game.Harness;

/// <summary>Collects frame, processor and graphics times for one stretch of play.</summary>
public sealed class FrameLog
{
    private readonly List<double> _frame = [], _cpu = [], _gpu = [];
    private readonly Rid _viewport;
    private long _last, _bytes;
    private int _collections;

    public FrameLog(Viewport viewport)
    {
        _viewport = viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
    }

    public int Count => _frame.Count;

    public void Clear()
    {
        _frame.Clear();
        _cpu.Clear();
        _gpu.Clear();
        _last = 0;
    }

    /// <summary>Managed memory allocated on this thread per frame. Should stay near zero in play: rubbish makes pauses.</summary>
    private double KilobytesPerFrame => _frame.Count == 0 ? 0 : (GC.GetAllocatedBytesForCurrentThread() - _bytes) / 1024.0 / _frame.Count;

    /// <summary>Call once a frame.</summary>
    public void Tick()
    {
        long now = Stopwatch.GetTimestamp();
        if (_last != 0)
        {
            _frame.Add(Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds);
            _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport) + RenderingServer.GetFrameSetupTimeCpu());
            _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport));
        }
        else
        {
            _bytes = GC.GetAllocatedBytesForCurrentThread();
            _collections = GC.CollectionCount(0);
        }
        _last = now;
    }

    public Godot.Collections.Dictionary Summary() => new()
    {
        ["frames"] = _frame.Count,
        ["frame_ms"] = Spread(_frame),
        ["render_cpu_ms"] = Spread(_cpu),
        ["render_gpu_ms"] = Spread(_gpu),
        ["over_16_7_ms"] = _frame.FindAll(t => t > 16.8).Count,
        ["over_50_ms"] = _frame.FindAll(t => t > 50).Count,
        ["managed_kb_per_frame"] = Math.Round(KilobytesPerFrame, 2),
        ["collections"] = GC.CollectionCount(0) - _collections,
    };

    public double MedianGpu => Percentile(_gpu, 0.5);
    public double MedianFrame => Percentile(_frame, 0.5);

    private static Godot.Collections.Dictionary Spread(List<double> values) => new()
    {
        ["median"] = Math.Round(Percentile(values, 0.5), 3),
        ["p99"] = Math.Round(Percentile(values, 0.99), 3),
        ["max"] = Math.Round(Percentile(values, 1.0), 3),
    };

    private static double Percentile(List<double> values, double p)
    {
        if (values.Count == 0) return 0;
        var sorted = new List<double>(values);
        sorted.Sort();
        return sorted[(int)Math.Min(sorted.Count - 1, p * sorted.Count)];
    }
}
