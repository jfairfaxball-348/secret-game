using System;
using System.Collections.Generic;
using Godot;
using SecretGame.Core.Hands;
using SecretGame.Core.Look;

namespace SecretGame.Game.Play;

/// <summary>What is printed on the buttons of a controller.</summary>
public enum Make
{
    /// <summary>Cross, circle, square and triangle.</summary>
    Shapes,
    /// <summary>A below, B to the right.</summary>
    Letters,
    /// <summary>B below, A to the right.</summary>
    Swapped,
    /// <summary>Nobody knows. Then a button is shown by where it is.</summary>
    Unknown,
}

/// <summary>Draws keys, buttons and sticks as the player has them in front of them.</summary>
public static class Signs
{
    public static Make MakeOf(string name)
    {
        bool Is(params ReadOnlySpan<string> words)
        {
            foreach (string word in words) if (name.Contains(word, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        if (Is("nintendo", "switch", "joy-con", "joycon", "pro controller")) return Make.Swapped;
        if (Is("xbox", "xinput", "x-box", "microsoft", "x360")) return Make.Letters;
        if (Is("dualsense", "dualshock", "playstation", "sony", "ps3", "ps4", "ps5", "wireless controller")) return Make.Shapes;
        return Make.Unknown;
    }

    private static readonly Dictionary<int, string> Names = [];

    /// <summary>The player may have changed to another keyboard, or to another layout. Then the keys have other names.</summary>
    public static void Forget() => Names.Clear();

    /// <summary>What a key is called on this keyboard, by where it is. Empty for those that have a drawing instead.</summary>
    private static string Name(int code) => Names.TryGetValue(code, out string? name) ? name : Names[code] = Look(code);

    private static string Look(int code)
    {
        var where = (Key)code;
        switch (where)
        {
            case Key.Space or Key.Enter or Key.KpEnter or Key.Tab or Key.Backspace or Key.Shift or Key.Up or Key.Down or Key.Left or Key.Right: return "";
            case Key.Escape: return "ESC";
            case Key.Ctrl: return "CTRL";
            case Key.Alt: return "ALT";
            case Key.Capslock: return "CAPS";
            case Key.Delete: return "DEL";
            case Key.Insert: return "INS";
            case Key.Pageup: return "PG+";
            case Key.Pagedown: return "PG-";
        }
        Key printed = DisplayServer.KeyboardGetLabelFromPhysical(where);
        foreach (Key key in (ReadOnlySpan<Key>)[printed, where])
        {
            // Letters and signs have their own number in Unicode.
            if ((int)key is > 32 and < 0x3000 && Letters.Of((char)key) != null) return ((char)key).ToString();
            string name = OS.GetKeycodeString(key).ToUpperInvariant().Replace("KP ", "");
            if (name.Length is > 0 and < 6 && Letters.Has(name)) return name;
        }
        return "?";
    }

    private static string Shoulder(Make make, bool left, bool trigger) => make switch
    {
        Make.Letters => (left ? "L" : "R") + (trigger ? "T" : "B"),
        Make.Swapped => (trigger ? "Z" : "") + (left ? "L" : "R"),
        _ => (left ? "L" : "R") + (trigger ? "2" : "1"),
    };

    /// <summary>How wide a sign of this height is.</summary>
    public static float Wide(Source source, Make make, float high)
    {
        if (source.Part == Part.Key)
        {
            if ((Key)source.Code == Key.Space) return high * 2.4f;
            string name = Name(source.Code);
            if (name.Length == 0) return high * ((Key)source.Code is Key.Up or Key.Down or Key.Left or Key.Right ? 1f : 1.5f);
            return MathF.Max(high, (name.Length == 1 ? 0f : Letters.Wide(name) * 0.40f * high / Letters.High) + high * 0.62f);
        }
        if (source.Part == Part.Button && (JoyButton)source.Code == JoyButton.Touchpad) return high * 1.6f;
        if (source.Part == Part.Button && (JoyButton)source.Code is JoyButton.LeftShoulder or JoyButton.RightShoulder || source.Part == Part.Axis && (JoyAxis)source.Code is JoyAxis.TriggerLeft or JoyAxis.TriggerRight) return high * 1.25f;
        return high;
    }

    /// <param name="down">How far it is pressed, 0 to 1.</param>
    public static void Draw(in Pen pen, Source source, Make make, Vector2 middle, float high, float down = 0f)
    {
        float line = high * 0.055f;
        switch (source.Part)
        {
            case Part.Key: DrawKey(pen, (Key)source.Code, middle, new Vector2(Wide(source, make, high), high), line, down); break;
            case Part.Button: DrawButton(pen, (JoyButton)source.Code, make, middle, high, line, down); break;
            case Part.Axis when (JoyAxis)source.Code is JoyAxis.TriggerLeft or JoyAxis.TriggerRight:
                // Wider below, as a trigger is seen from behind.
                Vector2 h = new Vector2(high * 1.25f, high) * 0.5f, low = new(0f, down * high * 0.10f);
                pen.Path([middle + low + new Vector2(-h.X * 0.62f, -h.Y), middle + low + new Vector2(h.X * 0.62f, -h.Y), middle + low + new Vector2(h.X, -h.Y * 0.2f), middle + new Vector2(h.X, h.Y), middle + new Vector2(-h.X, h.Y), middle + low + new Vector2(-h.X, -h.Y * 0.2f)], line, true);
                pen.WordAt(Shoulder(make, (JoyAxis)source.Code == JoyAxis.TriggerLeft, true), middle + low + new Vector2(0f, high * 0.08f), high * 0.36f, line);
                break;
            default:
                bool upright = (JoyAxis)source.Code is JoyAxis.LeftY or JoyAxis.RightY;
                DrawStick(pen, middle, high, line, (upright ? new Vector2(0f, 1f) : new Vector2(1f, 0f)) * (source.Back ? -1f : 1f));
                break;
        }
    }

    /// <summary>A stick from above, pushed somewhere.</summary>
    public static void DrawStick(in Pen pen, Vector2 middle, float high, float line, Vector2 pushed)
    {
        pen.Ring(middle, high * 0.47f, line);
        pen.Dot(middle + pushed * high * 0.17f, high * 0.22f);
    }

    private static void Arrow(in Pen pen, Vector2 tail, Vector2 head, float wing, float line)
    {
        Vector2 way = (head - tail).Normalized(), across = new(-way.Y, way.X);
        pen.Line(tail, head, line);
        pen.Line(head, head - (way - across) * wing, line);
        pen.Line(head, head - (way + across) * wing, line);
    }

    private static void DrawKey(in Pen pen, Key key, Vector2 middle, Vector2 size, float line, float down)
    {
        float h = size.Y, rest = h * 0.13f;
        // The cap, and what shows of its front below it. When it is pressed there is less of that.
        Vector2 face = new(size.X, h - rest), at = middle + new Vector2(0f, -rest * 0.5f + rest * down);
        pen.Box(at, face, h * 0.13f, line);
        float below = middle.Y + h * 0.5f;
        if (down < 0.95f) pen.Path([new Vector2(middle.X - size.X * 0.5f + h * 0.16f, below), new Vector2(middle.X + size.X * 0.5f - h * 0.16f, below)], line);
        float s = h * 0.17f;
        switch (key)
        {
            case Key.Space: pen.Path([at + new Vector2(-h * 0.55f, -s * 0.2f), at + new Vector2(-h * 0.55f, s * 0.9f), at + new Vector2(h * 0.55f, s * 0.9f), at + new Vector2(h * 0.55f, -s * 0.2f)], line); break;
            case Key.Up: Arrow(pen, at + new Vector2(0f, s * 1.3f), at + new Vector2(0f, -s * 1.3f), s * 0.9f, line); break;
            case Key.Down: Arrow(pen, at + new Vector2(0f, -s * 1.3f), at + new Vector2(0f, s * 1.3f), s * 0.9f, line); break;
            case Key.Left: Arrow(pen, at + new Vector2(s * 1.3f, 0f), at + new Vector2(-s * 1.3f, 0f), s * 0.9f, line); break;
            case Key.Right: Arrow(pen, at + new Vector2(-s * 1.3f, 0f), at + new Vector2(s * 1.3f, 0f), s * 0.9f, line); break;
            case Key.Backspace: Arrow(pen, at + new Vector2(s * 2f, 0f), at + new Vector2(-s * 2f, 0f), s, line); break;
            case Key.Tab:
                Arrow(pen, at + new Vector2(-s * 2f, 0f), at + new Vector2(s * 1.7f, 0f), s, line);
                pen.Line(at + new Vector2(s * 2.1f, -s), at + new Vector2(s * 2.1f, s), line);
                break;
            case Key.Enter or Key.KpEnter:
                pen.Line(at + new Vector2(s * 1.7f, -s * 1.1f), at + new Vector2(s * 1.7f, s * 0.4f), line);
                Arrow(pen, at + new Vector2(s * 1.7f, s * 0.4f), at + new Vector2(-s * 1.8f, s * 0.4f), s, line);
                break;
            case Key.Shift:
                pen.Path([at + new Vector2(0f, -s * 1.6f), at + new Vector2(s * 1.6f, 0f), at + new Vector2(s * 0.7f, 0f), at + new Vector2(s * 0.7f, s * 1.3f), at + new Vector2(-s * 0.7f, s * 1.3f), at + new Vector2(-s * 0.7f, 0f), at + new Vector2(-s * 1.6f, 0f)], line, true);
                break;
            default:
                string name = Name((int)key);
                pen.WordAt(name, at, h * (name.Length == 1 ? 0.44f : 0.36f), line);
                break;
        }
    }

    private static void DrawButton(in Pen pen, JoyButton button, Make make, Vector2 middle, float high, float line, float down)
    {
        float r = high * 0.47f, s = high * 0.19f;
        switch (button)
        {
            case JoyButton.A or JoyButton.B or JoyButton.X or JoyButton.Y:
                DrawFace(pen, button, make, middle, high, line, down);
                break;
            case JoyButton.LeftShoulder or JoyButton.RightShoulder:
                Vector2 h = new(high * 0.625f, high * 0.32f), low = new(0f, down * high * 0.08f);
                pen.Path([middle + low + new Vector2(-h.X, h.Y), middle + low + new Vector2(-h.X, -h.Y * 0.1f), middle + low + new Vector2(-h.X * 0.6f, -h.Y), middle + low + new Vector2(h.X * 0.6f, -h.Y), middle + low + new Vector2(h.X, -h.Y * 0.1f), middle + low + new Vector2(h.X, h.Y)], line, true);
                pen.WordAt(Shoulder(make, button == JoyButton.LeftShoulder, false), middle + low + new Vector2(0f, high * 0.02f), high * 0.34f, line);
                break;
            case JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight:
                float arm = high * 0.15f, long_ = high * 0.46f;
                pen.Path([middle + new Vector2(-arm, -long_), middle + new Vector2(arm, -long_), middle + new Vector2(arm, -arm), middle + new Vector2(long_, -arm), middle + new Vector2(long_, arm), middle + new Vector2(arm, arm),
                    middle + new Vector2(arm, long_), middle + new Vector2(-arm, long_), middle + new Vector2(-arm, arm), middle + new Vector2(-long_, arm), middle + new Vector2(-long_, -arm), middle + new Vector2(-arm, -arm)], line, true);
                Vector2 way = button switch { JoyButton.DpadUp => Vector2.Up, JoyButton.DpadDown => Vector2.Down, JoyButton.DpadLeft => Vector2.Left, _ => Vector2.Right };
                pen.Line(middle + way * arm * 1.5f, middle + way * long_ * 0.82f, arm * 1.1f);
                break;
            case JoyButton.LeftStick or JoyButton.RightStick:
                pen.Ring(middle, r, line);
                pen.Ring(middle, high * 0.24f, line);
                pen.WordAt(button == JoyButton.LeftStick ? "L" : "R", middle, high * 0.24f, line);
                break;
            case JoyButton.Start:
                for (int i = -1; i <= 1; i++) pen.Line(middle + new Vector2(-s, i * s * 0.75f), middle + new Vector2(s, i * s * 0.75f), line);
                pen.Ring(middle, r, line);
                break;
            case JoyButton.Back:
                pen.Box(middle + new Vector2(-s * 0.35f, -s * 0.3f), new Vector2(s * 1.4f, s * 1.1f), 0.5f, line);
                pen.Path([middle + new Vector2(s * 0.75f, -s * 0.2f), middle + new Vector2(s * 1.0f, -s * 0.2f), middle + new Vector2(s * 1.0f, s * 0.85f), middle + new Vector2(-s * 0.4f, s * 0.85f), middle + new Vector2(-s * 0.4f, s * 0.6f)], line);
                pen.Ring(middle, r, line);
                break;
            case JoyButton.Touchpad:
                pen.Box(middle, new Vector2(high * 1.6f, high * 0.9f), high * 0.10f, line);
                pen.Dot(middle + new Vector2(0f, high * 0.06f), high * 0.10f);
                break;
            default:
                pen.Ring(middle, r, line);
                pen.WordAt(((int)button).ToString(), middle, high * 0.34f, line);
                break;
        }
    }

    private static void DrawFace(in Pen pen, JoyButton button, Make make, Vector2 middle, float high, float line, float down)
    {
        Vector2 way = button switch { JoyButton.A => Vector2.Down, JoyButton.B => Vector2.Right, JoyButton.X => Vector2.Left, _ => Vector2.Up };
        if (make == Make.Unknown)
        {
            foreach (Vector2 other in (ReadOnlySpan<Vector2>)[Vector2.Down, Vector2.Right, Vector2.Left, Vector2.Up])
            {
                if (other == way) pen.Dot(middle + other * high * 0.31f, high * (0.17f - 0.03f * down));
                else pen.Ring(middle + other * high * 0.31f, high * 0.12f, line);
            }
            return;
        }
        float r = high * 0.47f * (1f - 0.06f * down), s = high * 0.19f;
        pen.Ring(middle, r, line);
        if (make == Make.Shapes)
        {
            switch (button)
            {
                case JoyButton.A:
                    pen.Line(middle + new Vector2(-s, -s), middle + new Vector2(s, s), line);
                    pen.Line(middle + new Vector2(-s, s), middle + new Vector2(s, -s), line);
                    break;
                case JoyButton.B: pen.Ring(middle, s * 1.2f, line); break;
                case JoyButton.X: pen.Path([middle + new Vector2(-s, -s), middle + new Vector2(s, -s), middle + new Vector2(s, s), middle + new Vector2(-s, s)], line, true); break;
                default: pen.Path([middle + new Vector2(0f, -s * 1.25f), middle + new Vector2(s * 1.2f, s * 0.8f), middle + new Vector2(-s * 1.2f, s * 0.8f)], line, true); break;
            }
            return;
        }
        bool swapped = make == Make.Swapped;
        pen.WordAt(button switch { JoyButton.A => swapped ? "B" : "A", JoyButton.B => swapped ? "A" : "B", JoyButton.X => swapped ? "Y" : "X", _ => swapped ? "X" : "Y" }, middle, high * 0.42f, line);
    }

    /// <summary>Four directions at once: a stick if they are all on one, and otherwise four keys as they lie.</summary>
    /// <param name="acts">Up, left, down, right.</param>
    /// <param name="round">Goes round and round, for the stick to be pushed about. Below zero it rests.</param>
    public static void DrawFour(in Pen pen, Bindings bindings, Device device, ReadOnlySpan<Act> acts, Make make, Vector2 middle, float high, float round)
    {
        Source? up = bindings.Shown(acts[0], device), left = bindings.Shown(acts[1], device), down = bindings.Shown(acts[2], device), right = bindings.Shown(acts[3], device);
        bool stick = up is { Part: Part.Axis } u && down is { Part: Part.Axis } d && left is { Part: Part.Axis } l && right is { Part: Part.Axis } r && u.Code == d.Code && l.Code == r.Code && u.Code / 2 == l.Code / 2 && u.Code < 4;
        if (stick)
        {
            float big = high * 1.35f, line = high * 0.055f;
            DrawStick(pen, middle, big, line, round < 0f ? Vector2.Zero : Vector2.FromAngle(round));
            pen.WordAt(up!.Value.Code < 2 ? "L" : "R", middle + new Vector2(-big * 0.62f, big * 0.40f), high * 0.28f, line);
            return;
        }
        float apart = high * 1.12f;
        ReadOnlySpan<(Source? Source, Vector2 At)> all = [(up, new(0f, -0.5f)), (left, new(-1f, 0.5f)), (down, new(0f, 0.5f)), (right, new(1f, 0.5f))];
        for (int i = 0; i < 4; i++)
            if (all[i].Source is { } source) Draw(pen, source, make, middle + all[i].At * apart, high, round >= 0f && (int)(round / Mathf.Tau * 4f) % 4 == i ? 1f : 0f);
    }
}
