using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using SecretGame.Core.Hands;

namespace SecretGame.Game.Play;

/// <summary>
/// Hears every key, button and stick, and keeps what the player has set for themselves. What they mean is worked out in <see cref="Holding"/>.
/// It goes by where a key is and not by what is printed on it, so the keys lie the same on every keyboard.
/// </summary>
public sealed partial class Controls : Node
{
    private static Source Key(Key key) => new(Part.Key, (int)key);
    private static Source Button(JoyButton button) => new(Part.Button, (int)button);
    private static Source Axis(JoyAxis axis, bool back = false) => new(Part.Axis, (int)axis, back);

    /// <summary>For each act what it is on a keyboard, and on any controller.</summary>
    public static readonly IReadOnlyDictionary<Act, Source[]> Usual = new Dictionary<Act, Source[]>
    {
        [Act.Left] = [Key(Godot.Key.A), Axis(JoyAxis.LeftX, true), Button(JoyButton.DpadLeft)],
        [Act.Right] = [Key(Godot.Key.D), Axis(JoyAxis.LeftX), Button(JoyButton.DpadRight)],
        [Act.Up] = [Key(Godot.Key.W), Axis(JoyAxis.LeftY, true), Button(JoyButton.DpadUp)],
        [Act.Down] = [Key(Godot.Key.S), Axis(JoyAxis.LeftY), Button(JoyButton.DpadDown)],
        [Act.Jump] = [Key(Godot.Key.Space), Button(JoyButton.A)],
        [Act.Strike] = [Key(Godot.Key.J), Button(JoyButton.X)],
        [Act.Heavy] = [Key(Godot.Key.K), Button(JoyButton.Y)],
        [Act.Slip] = [Key(Godot.Key.L), Button(JoyButton.B)],
        [Act.Pour] = [Key(Godot.Key.O), Axis(JoyAxis.TriggerRight)],
        [Act.Draw] = [Key(Godot.Key.I), Axis(JoyAxis.TriggerLeft)],
        [Act.Focus] = [Key(Godot.Key.U), Button(JoyButton.RightShoulder)],
        [Act.Gear] = [Key(Godot.Key.H), Button(JoyButton.LeftShoulder)],
        // Not every controller has a touchpad. Those without have a second small button instead.
        [Act.Depths] = [Key(Godot.Key.Tab), Button(JoyButton.Touchpad), Button(JoyButton.Back)],
        [Act.Pause] = [Key(Godot.Key.Escape), Button(JoyButton.Start)],
        [Act.EyeLeft] = [Key(Godot.Key.Left), Axis(JoyAxis.RightX, true)],
        [Act.EyeRight] = [Key(Godot.Key.Right), Axis(JoyAxis.RightX)],
        [Act.EyeUp] = [Key(Godot.Key.Up), Axis(JoyAxis.RightY, true)],
        [Act.EyeDown] = [Key(Godot.Key.Down), Axis(JoyAxis.RightY)],
    };

    private static readonly string File_ = ProjectSettings.GlobalizePath("user://settings.json");

    public Preferences Preferences { get; } = new(new Bindings(Usual));
    public Holding Hands { get; }

    /// <summary>The player can no longer steer: the window is behind another one, or the controller in use has gone.</summary>
    public Action? Lost { get; set; }

    /// <summary>What was pressed last, whether it is bound to anything or not. For whoever asks the player to press something.</summary>
    public Source? Newest { get; set; }

    private int _pad;
    private readonly bool _keeps;

    /// <param name="keeps">Whether what the player sets is kept in a file. A run that nobody plays begins as if there was none, and leaves none.</param>
    public Controls(bool keeps)
    {
        _keeps = keeps;
        // Start an ordinary new book within the measured frame budget.
        // Existing settings still win. Leave the comparison stage at high.
        if (keeps) Preferences.Quality = "middle";
        Hands = new Holding(Preferences.Bindings);
        ProcessMode = ProcessModeEnum.Always;
        // Before everything that wants to know.
        ProcessPriority = -100;
    }

    public override void _Ready()
    {
        try { if (_keeps && File.Exists(File_)) Preferences.Read(File.ReadAllText(File_)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.Print("The settings could not be read. They are as usual."); }
        Input.JoyConnectionChanged += Connected;
        if (!_keeps) return;
        // Whoever has a controller at hand will want to use it. If not, the first key says so.
        foreach (int pad in Input.GetConnectedJoypads())
        {
            if (!Input.IsJoyKnown(pad)) continue;
            Uses(pad);
            Hands.Assume(Device.Pad);
            break;
        }
    }

    public override void _ExitTree() => Input.JoyConnectionChanged -= Connected;

    /// <summary>Writes the settings so that a crash in the middle leaves the old ones.</summary>
    public void Save()
    {
        if (!_keeps) return;
        try
        {
            File.WriteAllText(File_ + ".new", Preferences.Write());
            File.Move(File_ + ".new", File_, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.Print("The settings could not be kept."); }
    }

    public override void _Input(InputEvent happened)
    {
        switch (happened)
        {
            case InputEventKey { Echo: false } key: Set(Part.Key, (int)key.PhysicalKeycode, key.Pressed ? 1f : 0f); break;
            case InputEventJoypadButton button:
                Uses(button.Device);
                Set(Part.Button, (int)button.ButtonIndex, button.Pressed ? 1f : 0f);
                break;
            case InputEventJoypadMotion motion:
                if (MathF.Abs(motion.AxisValue) > 0.5f) Uses(motion.Device);
                Set(Part.Axis, (int)motion.Axis, motion.AxisValue);
                break;
        }
    }

    private void Uses(int pad)
    {
        if (_pad == pad && PadName.Length > 0) return;
        (_pad, PadName) = (pad, _named ?? Input.GetJoyName(pad));
    }

    /// <summary>For pictures: a controller of this name is in use, whatever is really there.</summary>
    public void Pretend(string name) => (_named, PadName) = (name, name);
    private string? _named;

    private void Set(Part part, int code, float value)
    {
        int before = Hands.Presses;
        Hands.Set(part, code, value);
        if (Hands.Presses != before) Newest = new Source(part, code, value < 0f);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Save();
        if (what != NotificationApplicationFocusOut) return;
        // Nobody tells a window behind another one that a key was let go.
        Hands.Release();
        Lost?.Invoke();
    }

    private void Connected(long device, bool connected)
    {
        if (connected || device != _pad || Hands.Last != Device.Pad) return;
        Hands.Release();
        Lost?.Invoke();
    }

    /// <summary>Lets the controller be felt, if one is in use. Strengths from 0 to 1: a light buzz, and a heavy one.</summary>
    public void Rumble(float light, float heavy, float seconds)
    {
        if (Hands.Last == Device.Pad && Preferences.Rumble > 0f) Input.StartJoyVibration(_pad, light * Preferences.Rumble, heavy * Preferences.Rumble, seconds);
    }

    /// <summary>Nothing is to be felt any more.</summary>
    public void Still() => Input.StopJoyVibration(_pad);

    /// <summary>The name that the controller in use gives itself.</summary>
    public string PadName { get; private set; } = "";
}
