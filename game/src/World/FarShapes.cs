using System;
using Godot;

namespace SecretGame.Game.World;

/// <summary>
/// The five enormous shapes that hang overhead, too far away ever to come nearer. They are drawn once, into a picture that the
/// sky and everything that mirrors it look up, so they cost nothing afterwards. Each depth may draw them anew, a little plainer
/// and in another light. What they are is in the brief, and nothing in the game may say it.
/// </summary>
public sealed partial class FarShapes : SubViewport
{
    private const int Pixels = 2048;
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://shaders/shapes.gdshader") };

    /// <summary>Root, how far it leans to the side in degrees, length, thickness, and how far each joint bends down.</summary>
    private readonly record struct Shape(float X, float Y, float Lean, float Length, float Thick, float Bend);

    private static readonly Shape[] All =
    [
        new(-0.36f, 0.40f, -13f, 0.80f, 0.098f, 11f),
        new(-0.12f, 0.47f, -3f, 0.92f, 0.104f, 9f),
        new(0.13f, 0.44f, 6f, 0.84f, 0.098f, 13f),
        new(0.35f, 0.32f, 19f, 0.66f, 0.084f, 12f),
        new(-0.42f, -0.20f, -56f, 0.72f, 0.122f, 8f),
    ];

    public FarShapes()
    {
        Size = new Vector2I(Pixels, Pixels);
        UseHdr2D = true;
        Disable3D = true;
        RenderTargetUpdateMode = UpdateMode.Once;
        AddChild(new ColorRect { Size = Size, Material = _material });
        var joints = new Vector4[25];
        for (int f = 0; f < All.Length; f++)
        {
            Shape s = All[f];
            bool apart = f == 4;
            joints[f * 5] = apart ? new Vector4(-0.10f, -0.50f, 0f, 0.15f) : new Vector4(s.X * 0.45f, -0.55f, 0f, 0.15f);
            var at = new Vector3(s.X, s.Y, 0.02f);
            float lean = Mathf.DegToRad(s.Lean), bend = Mathf.DegToRad(4f);
            joints[f * 5 + 1] = new Vector4(at.X, at.Y, at.Z, s.Thick * 1.12f);
            float[] parts = [0.46f, 0.30f, 0.24f];
            for (int j = 0; j < 3; j++)
            {
                bend += Mathf.DegToRad(s.Bend);
                var along = new Vector3(Mathf.Sin(lean) * Mathf.Cos(bend), Mathf.Cos(lean) * Mathf.Cos(bend), Mathf.Sin(bend));
                at += along * (s.Length * parts[j]);
                joints[f * 5 + 2 + j] = new Vector4(at.X, at.Y, at.Z, s.Thick * (0.98f - 0.11f * j));
            }
        }
        _material.SetShaderParameter("joints", joints);
    }

    /// <param name="turn">The side of the sky towards which they reach down, in degrees from x towards z.</param>
    /// <param name="height">How high their middle stands, in degrees.</param>
    /// <param name="sun">Towards the light.</param>
    /// <param name="plain">0 to 1: how plainly they can be made out.</param>
    public void Draw(float turn, float height, Vector3 sun, float plain)
    {
        float a = Mathf.DegToRad(turn), h = Mathf.DegToRad(height);
        var middle = new Vector3(Mathf.Cos(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Sin(a) * Mathf.Cos(h));
        var down = new Vector3(Mathf.Cos(a) * Mathf.Sin(h), -Mathf.Cos(h), Mathf.Sin(a) * Mathf.Sin(h));
        Vector3 towards = -middle;
        _material.SetShaderParameter("axis_x", down.Cross(towards));
        _material.SetShaderParameter("axis_y", down);
        _material.SetShaderParameter("axis_z", towards);
        _material.SetShaderParameter("sun", sun);
        _material.SetShaderParameter("plain", plain);
        RenderTargetUpdateMode = UpdateMode.Once;
    }
}
