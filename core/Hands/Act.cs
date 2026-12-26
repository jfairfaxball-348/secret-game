namespace SecretGame.Core.Hands;

/// <summary>Everything a player can ask for with a finger or a thumb.</summary>
public enum Act
{
    Left, Right, Up, Down,
    Jump, Strike, Heavy, Slip, Pour, Draw, Focus, Gear, Depths, Pause,
    /// <summary>Nudges to the camera. It never needs them.</summary>
    EyeLeft, EyeRight, EyeUp, EyeDown,
}

public enum Device { Keys, Pad }

public enum Part { Key, Button, Axis }

/// <summary>One thing to press or push: a key, a button, or one direction of a stick or a trigger. The codes are the engine's.</summary>
/// <param name="Back">Of a stick: the direction in which its value goes below zero.</param>
public readonly record struct Source(Part Part, int Code, bool Back = false)
{
    public Device Device => Part == Part.Key ? Device.Keys : Device.Pad;

    /// <summary>"Key 87", "Button 0", "Axis 1-".</summary>
    public override string ToString() => $"{Part} {Code}{(Part == Part.Axis ? Back ? "-" : "+" : "")}";

    public static bool TryRead(string text, out Source source)
    {
        source = default;
        string[] parts = text.Split(' ');
        if (parts.Length != 2 || !Enum.TryParse(parts[0], out Part part) || !Enum.IsDefined(part)) return false;
        bool axis = part == Part.Axis, back = axis && parts[1].EndsWith('-');
        if (!int.TryParse(parts[1].TrimEnd('+', '-'), out int code)) return false;
        source = new Source(part, code, back);
        return true;
    }
}
