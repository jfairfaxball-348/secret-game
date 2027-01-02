using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace SecretGame.Game.Harness;

/// <summary>
/// What this run was asked to do. Options follow a bare "--" on the command line, as --name=value or --name.
/// With no options the program simply plays.
/// </summary>
public sealed class RunOptions
{
    /// <summary>Every option there is. A misspelt one must fail, or a run would show something else than was asked for without a word.</summary>
    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        // what to do: save pictures of these frames, play for so many seconds, time each rendering feature, or time how soon a press is answered
        "out", "frames", "columns", "size", "crop", "slit", "draw-all", "play", "prices", "only", "react", "rates",
        // the land
        "opening", "rise", "taste", "land", "cells", "seed", "set", "load", "do", "stay", "route", "drop", "landings", "sounding", "below", "banks", "strand", "on",
        // who is on it, and how they are played
        "at", "weight", "act", "by", "bot", "pad", "hints", "nobody", "foes", "pots", "find", "worn", "practice",
        // the camera
        "view", "fov", "near", "near-from", "side", "film", "turn",
        // how much drawing: high, middle or low, and what not to draw, by the names of classes
        "quality", "hide",
        // as on a machine that has never started the program
        "unseen",
        // clears rubbish away all the time while it is played, or with a pause of so many milliseconds, so that whatever is let go of too early fails at once
        "collect", "record", "pulse", "until", "watch",
        // as if the clock on the wall were so many hours ahead of what it says, or behind it
        "ahead",
    };

    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public static RunOptions FromCommandLine()
    {
        var options = new RunOptions();
        foreach (string raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--")) throw new ArgumentException($"Not an option: {raw}");
            string text = raw[2..];
            int split = text.IndexOf('=');
            string name = split < 0 ? text : text[..split];
            if (!Known.Contains(name)) throw new ArgumentException($"There is no option called {name}. New ones are listed in RunOptions.");
            options._values[name] = split < 0 ? "" : text[(split + 1)..];
        }
        return options;
    }

    public bool Opening => _values.Count == 0 || Has("opening") || Text("bot", "") == "new" || Text("bot", "").StartsWith("through");

    public bool Has(string name) => _values.ContainsKey(name);

    // Only ordinary play opens the player's book. Even --record in a staged trial
    // writes to a different numbered book under the stage's own user directory.
    public string? Book
    {
        get
        {
            if (_values.Count == 0) return ProjectSettings.GlobalizePath("user://0");
            if (!Has("record")) return null;
            if (Whole("record", 0) is not (> 0 and < 1000000) || Text("land", "voyage") != "voyage" || Has("load") || Has("nobody"))
                throw new ArgumentException("Use --record=1..999999 on a voyage with somebody.");
            return ProjectSettings.GlobalizePath($"user://{Whole("record", 0)}");
        }
    }

    public string Text(string name, string fallback) => _values.TryGetValue(name, out string? v) && v.Length > 0 ? v : fallback;

    public int Whole(string name, int fallback) => int.TryParse(Text(name, ""), out int v) ? v : fallback;

    public float Number(string name, float fallback) =>
        float.TryParse(Text(name, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

    /// <summary>"1,2.5,-3", or null when absent.</summary>
    public float[]? Numbers(string name) =>
        Text(name, "") is { Length: > 0 } text ? text.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray() : null;

    /// <summary>"1920x1080".</summary>
    public Vector2I Size(string name, Vector2I fallback)
    {
        string[] parts = Text(name, "").Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) ? new Vector2I(w, h) : fallback;
    }

    /// <summary>Everything that is made by chance follows from this. Whoever simply plays gets another one every time, and a run that was asked for something the same as ever.</summary>
    public ulong Seed => ulong.TryParse(Text("seed", ""), out ulong v) ? v : _values.Count > 0 ? 1UL : Now;
    private static readonly ulong Now = (ulong)DateTime.UtcNow.Ticks;

    /// <summary>"10,20,30" or "start:step:count".</summary>
    public int[] Frames(string name, int[] fallback)
    {
        string text = Text(name, "");
        if (text.Length == 0) return fallback;
        if (!text.Contains(':')) return text.Split(',').Select(int.Parse).ToArray();
        int[] p = text.Split(':').Select(int.Parse).ToArray();
        return Enumerable.Range(0, p[2]).Select(i => p[0] + i * p[1]).ToArray();
    }
}
