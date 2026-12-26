using System;
using Godot;

namespace SecretGame.Game.World;

/// <summary>Where every material of ours gets its shader from.</summary>
public static class Shaders
{
    /// <summary>
    /// Makes every shader one that the graphics driver has never met, as on a machine that starts the program for the first time. It then
    /// has to prepare them all, which takes seconds. Set this before anything is loaded.
    /// </summary>
    public static bool Unseen;

    public static Shader Load(string path)
    {
        if (!Unseen) return GD.Load<Shader>(path);
        // The driver goes by what a shader holds and not by its text, so a new name is not enough. These sizes differ every second for 17 hours.
        long second = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond;
        string code = Godot.FileAccess.GetFileAsString(path).Replace("#include \"", "#include \"res://shaders/");
        return new Shader { Code = $"{code}\nuniform vec4 unseen_a[{1 + second % 40}];\nuniform vec4 unseen_b[{1 + second / 40 % 40}];\nuniform vec4 unseen_c[{1 + second / 1600 % 40}];\n" };
    }
}
