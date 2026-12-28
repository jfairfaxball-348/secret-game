using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using SecretGame.Core.Util;

namespace SecretGame.Game.Harness;

/// <summary>Collects frame, processor and graphics times for one stretch of play.</summary>
public sealed class FrameLog
{
    private readonly List<double> _frame = [], _cpu = [], _gpu = [];
    /// <summary>One number for each part of each frame, frame after frame.</summary>
    private readonly List<double> _parts = [];
    private readonly Laps[] _laps;
    private readonly Rid _viewport;
    private long _last, _bytes;
    private double _slowest;
    private int _long;
    private int _collections, _large;
    private TimeSpan _paused;

    /// <summary>What goes on besides, as a number for each frame, and the names of these numbers. The report then says for each of them how long the frames were.</summary>
    public (Func<int> Now, string[] Names)? Doings { get; init; }
    private readonly List<int> _doing = [];
    /// <summary>What of this frame was spent on something that is not there when somebody plays, in milliseconds, such as a bot that looks for its way. It is left out of the length of the frame.</summary>
    public Func<double>? Apart { get; init; }

    /// <summary>
    /// What makes the graphics driver prepare something new. It does so when a material is first drawn in some way, and on a machine that has
    /// never seen it, that frame may take ten times as long. The count is the same on every machine, whether the frame was slow here or not.
    /// </summary>
    private static readonly (string For, RenderingServer.RenderingInfo Count)[] Preparing =
    [
        ("a mesh", RenderingServer.RenderingInfo.PipelineCompilationsMesh),
        ("a surface", RenderingServer.RenderingInfo.PipelineCompilationsSurface),
        ("what was being drawn", RenderingServer.RenderingInfo.PipelineCompilationsDraw),
        ("something flat", RenderingServer.RenderingInfo.PipelineCompilationsCanvas),
    ];
    private readonly ulong[] _prepared = new ulong[Preparing.Length];
    private readonly Godot.Collections.Array<string> _late = [];

    /// <param name="laps">Those who know where the time goes, to be written down with every frame. Only the first is part of the frame itself.</param>
    public FrameLog(Viewport viewport, params Laps[] laps)
    {
        _laps = laps;
        _viewport = viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
    }

    public int Count => _frame.Count;

    public void Clear()
    {
        _frame.Clear();
        _cpu.Clear();
        _gpu.Clear();
        _parts.Clear();
        _late.Clear();
        _doing.Clear();
        _last = 0;
        (_slowest, _long) = (0, 0);
    }

    /// <summary>Managed memory allocated on this thread per frame. Should stay near zero in play: rubbish makes pauses.</summary>
    private double KilobytesPerFrame => _frame.Count == 0 ? 0 : (GC.GetAllocatedBytesForCurrentThread() - _bytes) / 1024.0 / _frame.Count;

    /// <summary>Call once a frame.</summary>
    public void Tick()
    {
        long now = Stopwatch.GetTimestamp();
        for (int k = 0; k < Preparing.Length; k++)
        {
            ulong count = RenderingServer.GetRenderingInfo(Preparing[k].Count);
            if (_last != 0 && count > _prepared[k]) _late.Add($"frame {_frame.Count}: {count - _prepared[k]} for {Preparing[k].For}");
            _prepared[k] = count;
        }
        if (_last != 0)
        {
            double raw = Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds;
            _slowest = Math.Max(_slowest, raw);
            if (raw > 50) _long++;
            _frame.Add(raw - (Apart?.Invoke() ?? 0));
            _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport) + RenderingServer.GetFrameSetupTimeCpu());
            _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport));
            foreach (Laps laps in _laps) foreach (double taken in laps.Taken) _parts.Add(taken);
            _doing.Add(Doings?.Now() ?? 0);
        }
        else
        {
            _bytes = GC.GetAllocatedBytesForCurrentThread();
            (_collections, _large, _paused) = (GC.CollectionCount(0), GC.CollectionCount(2), GC.GetTotalPauseDuration());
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
        ["slowest_including_bot_ms"] = Math.Round(_slowest, 3),
        ["over_50_including_bot"] = _long,
        ["managed_kb_per_frame"] = Math.Round(KilobytesPerFrame, 2),
        ["collections"] = GC.CollectionCount(0) - _collections,
        ["large_collections"] = GC.CollectionCount(2) - _large,
        ["paused_ms"] = Math.Round((GC.GetTotalPauseDuration() - _paused).TotalMilliseconds, 1),
        ["doings"] = Told(),
        ["prepared_late"] = _late,
        ["parts"] = Parts(),
        ["slowest"] = Slowest(),
    };

    /// <summary>For each thing that went on besides: a line of text.</summary>
    private Godot.Collections.Array<string> Told()
    {
        var lines = new Godot.Collections.Array<string>();
        for (int k = 0; k < (Doings?.Names.Length ?? 0); k++)
        {
            List<double> some = Enumerable.Range(0, _frame.Count).Where(i => _doing[i] == k).Select(i => _frame[i]).ToList();
            if (some.Count > 0) lines.Add(FormattableString.Invariant($"while {Doings!.Value.Names[k]}: {some.Count} frames, median {Percentile(some, 0.5):F2} ms, 99% under {Percentile(some, 0.99):F2} ms, worst {some.Max():F1} ms"));
        }
        return lines;
    }

    /// <summary>For each part, over the frames that had any of it: a line of text.</summary>
    private Godot.Collections.Array<string> Parts()
    {
        var lines = new Godot.Collections.Array<string>();
        string[] names = _laps.SelectMany(l => l.Names).ToArray();
        for (int k = 0; k < names.Length; k++)
        {
            List<double> some = Enumerable.Range(0, _frame.Count).Select(i => _parts[i * names.Length + k]).Where(t => t > 0).ToList();
            lines.Add(FormattableString.Invariant($"{names[k]}: median {Percentile(some, 0.5):F2} ms, 99% under {Percentile(some, 0.99):F2} ms, in {some.Count} frames"));
        }
        return lines;
    }

    /// <summary>The five slowest frames and what they were busy with.</summary>
    private Godot.Collections.Array<string> Slowest()
    {
        var lines = new Godot.Collections.Array<string>();
        int parts = _laps.Sum(l => l.Names.Length);
        foreach (int i in Enumerable.Range(0, _frame.Count).OrderByDescending(i => _frame[i]).Take(5))
            lines.Add(FormattableString.Invariant($"frame {i}: {_frame[i]:F1} ms, preparing to draw {_cpu[i]:F1}, graphics {_gpu[i]:F1}, parts as above {string.Join(" + ", _parts.Skip(i * parts).Take(parts).Select(t => t.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)))}"));
        return lines;
    }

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
