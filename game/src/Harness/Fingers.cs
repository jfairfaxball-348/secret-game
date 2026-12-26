using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using SecretGame.Core.Hands;
using SecretGame.Game.Play;

namespace SecretGame.Game.Harness;

/// <summary>
/// Plays by a script, for captures and tests. It does not reach into the game: it sends the same events that a keyboard or a controller would, so
/// whatever works for it works for hands.
///
///   move:0,1@0.5-3; jump@1.2-1.6; pour:0.5@2-4
///
/// Times are seconds since the start. Moves are right and up, "eye" is the same for the camera, and all others are names of <see cref="Act"/>. Something
/// that is not bound to any act can be pressed too: key:P, button:3, axis:5+ (names and numbers are the engine's).
/// </summary>
public sealed partial class Fingers : Node
{
    /// <param name="Exactly">What to press, whatever it is bound to.</param>
    private readonly record struct Doing(Act Act, float Value, double From, double To, Source? Exactly = null);

    private readonly Controls _controls;
    private readonly Device _by;
    private readonly List<Doing> _parts = [];
    private readonly Dictionary<Source, float> _now = [], _next = [];
    private double _time;

    public Fingers(Controls controls, string script, Device by)
    {
        (_controls, _by) = (controls, by);
        // Before the controls are asked for anything in the same frame, as if it had come from Windows.
        ProcessPriority = -200;
        ProcessMode = ProcessModeEnum.Always;
        foreach (string entry in script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] at = entry.Split('@');
            string[] what = at[0].Split(':'), times = at.Length == 2 ? at[1].Split('-') : [];
            if (times.Length != 2) throw new ArgumentException($"Not something to do: {entry}");
            double from = Number(times[0]), to = Number(times[1]);
            if (what is [("key" or "button" or "axis") and var part, var code])
            {
                string text = $"{char.ToUpperInvariant(part[0])}{part[1..]} {(part == "key" && Enum.TryParse(code, true, out Key key) ? ((long)key).ToString(CultureInfo.InvariantCulture) : code)}";
                _parts.Add(new Doing(default, 1f, from, to, Source.TryRead(text, out Source source) ? source : throw new ArgumentException($"Nothing that can be pressed: {entry}")));
                continue;
            }
            float[] values = what.Length > 1 ? what[1].Split(',').Select(Number).ToArray() : [1f];
            if (what[0] is "move" or "eye")
            {
                bool eye = what[0] == "eye";
                float x = values[0], y = values.Length > 1 ? values[1] : 0f;
                if (x != 0f) _parts.Add(new Doing(x > 0f ? eye ? Act.EyeRight : Act.Right : eye ? Act.EyeLeft : Act.Left, MathF.Abs(x), from, to));
                if (y != 0f) _parts.Add(new Doing(y > 0f ? eye ? Act.EyeUp : Act.Up : eye ? Act.EyeDown : Act.Down, MathF.Abs(y), from, to));
            }
            else _parts.Add(new Doing(Enum.Parse<Act>(what[0], true), values[0], from, to));
        }
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    public override void _Process(double delta)
    {
        // The scene stands still until the window has its size.
        if (GetTree().Paused && _time == 0) return;
        _next.Clear();
        foreach (Doing part in _parts)
        {
            if (_time < part.From || _time >= part.To || (part.Exactly ?? _controls.Preferences.Bindings.Shown(part.Act, _by)) is not { } source) continue;
            _next.TryGetValue(source, out float value);
            _next[source] = MathF.Max(value, source.Part == Part.Axis ? part.Value : 1f);
        }
        foreach (Source source in _now.Keys.Union(_next.Keys).ToArray())
        {
            _now.TryGetValue(source, out float before);
            _next.TryGetValue(source, out float after);
            if (before != after) Send(source, after);
            _now[source] = after;
        }
        _time += delta;
    }

    private static void Send(Source source, float value)
    {
        InputEvent sent = source.Part switch
        {
            Part.Key => new InputEventKey { PhysicalKeycode = (Key)source.Code, Keycode = (Key)source.Code, Pressed = value > 0f },
            Part.Button => new InputEventJoypadButton { ButtonIndex = (JoyButton)source.Code, Pressed = value > 0f },
            _ => new InputEventJoypadMotion { Axis = (JoyAxis)source.Code, AxisValue = source.Back ? -value : value },
        };
        Input.ParseInputEvent(sent);
        Input.FlushBufferedEvents();
    }
}
