using System;
using Godot;
using Godot.Collections;

namespace SecretGame.Game.World;

/// <summary>
/// Hands the engine a shape or a picture, and keeps hold of it until the engine has taken it in. The engine's own C# layer does not: it passes on where a thing is and forgets it. If rubbish is
/// cleared away at that moment, the engine goes on reading what is no longer there, which ends the program, or leaves out a shape without a word.
/// While a scene is being built <see cref="Rubbish"/> sees to it that this cannot happen, unless there is too little memory for that. What is made during play has only this.
/// See "Handing things to the engine" in TECH.md, and "--collect" for finding a place that does without.
/// </summary>
internal static class Handing
{
    /// <summary>Adds triangles to a mesh.</summary>
    /// <param name="arrays">As long as <see cref="Mesh.ArrayType.Max"/>.</param>
    public static ArrayMesh Take(this ArrayMesh mesh, Godot.Collections.Array arrays, Mesh.ArrayFormat format = 0)
    {
        // Left out, these two would be made inside the call and forgotten there.
        var blends = new Array<Godot.Collections.Array>();
        var lods = new Dictionary();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, blends, lods, format);
        GC.KeepAlive(arrays);
        GC.KeepAlive(blends);
        GC.KeepAlive(lods);
        return mesh;
    }

    public static ImageTexture Picture(Image image)
    {
        ImageTexture made = ImageTexture.CreateFromImage(image);
        GC.KeepAlive(image);
        return made;
    }
}
