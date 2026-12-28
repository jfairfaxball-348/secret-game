using System;
using System.Collections.Generic;
using Godot;
using SecretGame.Core.Hands;
using SecretGame.Core.Look;

namespace SecretGame.Game.Play;

/// <summary>
/// The world stands still, and before it stands everything that hands can do, side by side on one line, each with its button. There the buttons can be changed.
/// Below are the few things that need a word. What can be chosen is decided in <see cref="Choosing"/>.
/// </summary>
public sealed partial class Pausing : CanvasLayer
{
    private static Source Key(Key key) => new(Part.Key, (int)key);
    private static Source Button(JoyButton button) => new(Part.Button, (int)button);

    /// <summary>However things are bound, these always work here.</summary>
    private static readonly Dictionary<Source, Go> Always = new()
    {
        [Key(Godot.Key.Up)] = Go.Up, [Key(Godot.Key.Down)] = Go.Down, [Key(Godot.Key.Left)] = Go.Left, [Key(Godot.Key.Right)] = Go.Right,
        [Key(Godot.Key.Enter)] = Go.Choose, [Key(Godot.Key.KpEnter)] = Go.Choose, [Key(Godot.Key.Escape)] = Go.Back,
        [Button(JoyButton.DpadUp)] = Go.Up, [Button(JoyButton.DpadDown)] = Go.Down, [Button(JoyButton.DpadLeft)] = Go.Left, [Button(JoyButton.DpadRight)] = Go.Right,
        [Button(JoyButton.A)] = Go.Choose, [Button(JoyButton.B)] = Go.Back, [Button(JoyButton.Start)] = Go.Back,
    };

    private readonly Controls _controls;
    private readonly Sketch _sketch;
    private readonly Choosing _choosing;
    private readonly Sheet _sheet;
    /// <summary>What was drawn last.</summary>
    private (int, bool, int, Choosing.Word, Act?, int, Device, string, int) _last;
    private int _changes, _presses;
    private float _open, _time;

    /// <summary>Something was changed that others have to follow.</summary>
    public Action? Changed { get; init; }

    /// <summary>What is not to be seen while this is.</summary>
    public CanvasLayer? Hides { get; init; }

    /// <param name="stays">The last word only goes on, for runs that press things at random.</param>
    public Pausing(Controls controls, Sketch sketch, bool stays)
    {
        (_controls, _sketch, _choosing) = (controls, sketch, new Choosing(controls.Preferences, Always) { Stays = stays });
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
        // Before whoever is played, so that a press that opens or closes this does nothing else as well.
        ProcessPriority = -50;
        AddChild(_sheet = new Sheet(Draw));
    }

    public void Open()
    {
        if (_choosing.Open) return;
        _choosing.Begin();
        (_open, _time, _presses) = (0f, 0f, _controls.Hands.Presses);
        _controls.Newest = null;
        _controls.Still();
        Signs.Forget();
        GetTree().Paused = true;
        if (Hides != null) Hides.Visible = false;
        _sheet.QueueRedraw();
    }

    private void Close()
    {
        // What was pressed here is not for whoever is played.
        _controls.Hands.Forget();
        _controls.Save();
        GetTree().Paused = false;
        if (Hides != null) Hides.Visible = true;
        _sheet.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_choosing.Open)
        {
            if (GetTree().Paused || _controls.Hands.Take(Act.Pause) == 0) return;
            Open();
            return;
        }
        float seconds = (float)delta;
        _choosing.Step(seconds);
        _open = MathF.Min(1f, _open + seconds / 0.16f);
        _time += seconds;
        if (_controls.Hands.Presses != _presses && _controls.Newest is { } pressed)
        {
            _presses = _controls.Hands.Presses;
            (int deed, bool below, Choosing.Word at) = (_choosing.Deed, _choosing.Below, _choosing.At);
            _choosing.Press(pressed);
            if (deed != _choosing.Deed || below != _choosing.Below || at != _choosing.At) _time = 0f;
            if (_changes != _choosing.Changes)
            {
                _changes = _choosing.Changes;
                Changed?.Invoke();
                if (_choosing.Below && _choosing.At == Choosing.Word.Rumble) _controls.Rumble(0.5f, 0.8f, 0.25f);
            }
        }
        if (_choosing.Leaves)
        {
            SetProcess(false);
            _controls.Save();
            Main.Finish(GetTree());
            return;
        }
        if (!_choosing.Open)
        {
            Close();
            return;
        }
        Act first = Choosing.Deeds[_choosing.Deed][0];
        // Whatever moves here does so 30 times a second.
        int picture = _open < 1f || _choosing.Since < 0.5f || _choosing.Asks != null ? (int)(_time * 60f) + 100000 : _choosing.Below ? 0 : _sketch.Picture(first, _time);
        var next = (picture, _choosing.Below, _choosing.Deed, _choosing.At, _choosing.Asks, _choosing.Changes, _controls.Hands.Last, _controls.PadName, (int)_sheet.Room.X);
        if (next == _last) return;
        _last = next;
        _sheet.QueueRedraw();
    }

    private static string Said(Choosing.Word word) => word switch
    {
        Choosing.Word.On => "GO ON",
        Choosing.Word.Shake => "SHAKE",
        Choosing.Word.Rumble => "RUMBLE",
        Choosing.Word.Detail => "DETAIL",
        Choosing.Word.Usual => "RESET",
        _ => "LEAVE",
    };

    private void Draw(Sheet sheet)
    {
        if (!_choosing.Open && !sheet.Rehearses) return;
        Vector2 room = sheet.Room;
        float share = sheet.Rehearses ? 1f : _open;
        sheet.DrawRect(new Rect2(Vector2.Zero, room), new Color(Pen.Edge, 0.70f * _open));
        // For large signs and small ones alike, and for wide windows and narrow ones.
        int many = Choosing.Deeds.Length;
        float every = MathF.Min(232f, (room.X - 90f) / many), metre = every * 0.30f, high = every * 0.27f, ground = room.Y * 0.50f, left = room.X * 0.5f - every * (many - 1) * 0.5f;
        foreach (bool edge in (ReadOnlySpan<bool>)[true, false])
        {
            var pen = new Pen(sheet.Ink, edge, share, Pen.Dim);
            pen.Line(new Vector2(0f, ground), new Vector2(room.X, ground), 1.6f);
            for (int i = 0; i < many; i++) DrawDeed(pen, i, new Vector2(left + every * i, ground), metre, high);
            DrawWords(pen, room, every);
        }
    }

    private void DrawDeed(in Pen dim, int index, Vector2 foot, float metre, float high)
    {
        bool chosen = !_choosing.Below && _choosing.Deed == index;
        Act[] acts = Choosing.Deeds[index];
        Pen pen = dim.In(chosen ? Pen.Chalk : Pen.Dim);
        if (chosen) pen.Line(foot + new Vector2(-1.5f * metre, 0f), foot + new Vector2(1.5f * metre, 0f), 5f);
        _sketch.Draw(pen, acts[0], _sketch.Picture(acts[0], chosen ? _time : _sketch.Telling(acts[0])), foot, metre);

        // The buttons can be read whether they are chosen or not.
        Pen sign = dim.In(chosen ? Pen.Chalk : Pen.Chalk.Lerp(Pen.Dim, 0.45f));
        Device device = _controls.Hands.Last;
        Make make = Signs.MakeOf(_controls.PadName);
        Bindings bindings = _controls.Preferences.Bindings;
        var middle = new Vector2(foot.X, foot.Y + high * 1.75f);
        Act? asks = chosen ? _choosing.Asks : null;
        // What was pressed a moment ago is still down.
        float down = chosen && _choosing.Since < 0.18f && _changes > 0 ? 1f : 0f;
        if (acts.Length == 1)
        {
            if (asks != null) DrawEmpty(pen, middle, high, Vector2.Zero);
            else if (bindings.Shown(acts[0], device) is { } source) Signs.Draw(sign, source, make, middle, high, down);
            return;
        }
        if (asks is not { } asked)
        {
            Signs.DrawFour(sign, bindings, device, acts, make, middle, high * 0.80f, chosen ? Mathf.PosMod(_time * 2.2f, Mathf.Tau) : -1f);
            return;
        }
        // One after the other. Those that are done are there again, and those to come are not.
        float apart = high * 0.90f;
        for (int i = 0; i < acts.Length; i++)
        {
            Vector2 way = i switch { 0 => new(0f, -0.5f), 1 => new(-1f, 0.5f), 2 => new(0f, 0.5f), _ => new(1f, 0.5f) };
            if (acts[i] == asked) DrawEmpty(pen, middle + way * apart, high * 0.80f, i switch { 0 => Vector2.Up, 1 => Vector2.Left, 2 => Vector2.Down, _ => Vector2.Right });
            else if (i < Array.IndexOf(acts, asked) && bindings.Shown(acts[i], device) is { } source) Signs.Draw(sign, source, make, middle + way * apart, high * 0.80f);
        }
    }

    /// <summary>An empty place that waits for something to be pressed.</summary>
    /// <param name="way">Which way it is for, if it is for one.</param>
    private void DrawEmpty(in Pen pen, Vector2 middle, float high, Vector2 way)
    {
        float breath = 0.5f + 0.5f * MathF.Sin(_time * 7f), size = high * (0.86f + 0.14f * breath), line = high * 0.055f;
        // Four corners, as if around something that is not there yet.
        float half = size * 0.5f, long_ = size * 0.26f;
        foreach (float x in (ReadOnlySpan<float>)[-1f, 1f])
            foreach (float y in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Vector2 at = middle + new Vector2(x, y) * half;
                pen.Line(at, at - new Vector2(x * long_, 0f), line);
                pen.Line(at, at - new Vector2(0f, y * long_), line);
            }
        if (way == Vector2.Zero)
        {
            pen.Dot(middle, high * (0.05f + 0.03f * breath));
            return;
        }
        Vector2 across = new(-way.Y, way.X), head = middle + way * high * 0.20f;
        pen.Line(middle - way * high * 0.20f, head, line);
        pen.Line(head, head - (way + across) * high * 0.13f, line);
        pen.Line(head, head - (way - across) * high * 0.13f, line);
    }

    private void DrawWords(in Pen dim, Vector2 room, float every)
    {
        float capital = MathF.Min(30f, every * 0.13f), unit = capital / Letters.High, gap = capital * 2.7f, tick = capital * 0.34f, y = room.Y * 0.80f;
        float Level(Choosing.Word word) => _choosing.Level(word).Most is > 0 and var most ? capital * 0.7f + most * tick : 0f;
        float all = -gap;
        foreach (Choosing.Word word in Choosing.Words) all += Letters.Wide(Said(word)) * unit + Level(word) + gap;
        float x = (room.X - all) * 0.5f;
        foreach (Choosing.Word word in Choosing.Words)
        {
            bool chosen = _choosing.Below && _choosing.At == word, idle = word == Choosing.Word.Usual && !_controls.Preferences.Bindings.Changed;
            Pen pen = dim.In(chosen ? idle ? Pen.Chalk.Lerp(Pen.Dim, 0.6f) : Pen.Chalk : idle ? Pen.Dim.Lerp(Pen.Edge, 0.45f) : Pen.Dim);
            string name = Said(word);
            float wide = Letters.Wide(name) * unit;
            var from = new Vector2(x, y);
            // It shakes as much as it says.
            if (word == Choosing.Word.Shake && chosen && _choosing.Since < 0.35f && _changes > 0)
                from += new Vector2(MathF.Sin(_time * 71f), MathF.Cos(_time * 57f)) * 9f * _controls.Preferences.Shake * (1f - _choosing.Since / 0.35f);
            pen.Word(name, from, capital, MathF.Max(2.4f, capital * 0.10f));
            var (of, most) = _choosing.Level(word);
            for (int i = 0; i < most; i++)
            {
                float at = x + wide + capital * 0.7f + tick * (i + 0.5f);
                if (i < of) pen.Line(new Vector2(at, y - capital * 0.08f), new Vector2(at, y - capital * 0.92f), tick * 0.42f);
                else pen.Dot(new Vector2(at, y - capital * 0.10f), tick * 0.16f);
            }
            if (chosen) pen.Line(new Vector2(x, y + capital * 0.62f), new Vector2(x + wide + Level(word), y + capital * 0.62f), 5f);
            x += wide + Level(word) + gap;
        }
    }
}
