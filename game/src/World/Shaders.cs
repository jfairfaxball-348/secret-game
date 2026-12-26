using System;
using System.Collections.Generic;
using Godot;

namespace SecretGame.Game.World;

/// <summary>Where every material of ours gets its shader from.</summary>
public static class Shaders
{
    /// <summary>
    /// Makes every shader one that the graphics driver has never met, as on a machine that starts the program for the first time. It then
    /// has to prepare them all, which takes seconds. Set this before anything is loaded. A word does so only for those with this word in their name, to find out which of them are slow;
    /// "" is all of them.
    /// </summary>
    public static string? Unseen;

    private static readonly Dictionary<string, Shader> Strangers = [];

    public static Shader Load(string path)
    {
        if (Unseen is null || !path.Contains(Unseen)) return GD.Load<Shader>(path);
        // Two materials with the same shader share it, as they do otherwise.
        if (Strangers.TryGetValue(path, out Shader? known)) return known;
        // The driver goes by what a shader holds and not by its text, so a new name is not enough. These sizes differ every second for 17 hours.
        long second = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond;
        string code = Godot.FileAccess.GetFileAsString(path).Replace("#include \"", "#include \"res://shaders/");
        return Strangers[path] = new Shader { Code = $"{code}\nuniform vec4 unseen_a[{1 + second % 40}];\nuniform vec4 unseen_b[{1 + second / 40 % 40}];\nuniform vec4 unseen_c[{1 + second / 1600 % 40}];\n" };
    }
}
