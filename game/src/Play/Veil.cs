using Godot;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>Haze that closes in on the eye and opens again. It hides how somebody gets from one place to another.</summary>
public sealed partial class Veil : MeshInstance3D
{
    private static readonly StringName Name_ = "thick";
    private readonly ShaderMaterial _look = new() { Shader = Shaders.Load("res://shaders/veil.gdshader"), RenderPriority = 100 };
    /// <summary>It has to be drawn in the first pictures even if it cannot be seen, or the graphics driver would prepare it in the middle of a fall.</summary>
    private int _rehearses = 4;

    public Veil(Heavens heavens)
    {
        heavens.Dress(_look);
        Mesh = new QuadMesh { Size = new Vector2(1f, 1f) };
        MaterialOverride = _look;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f);
    }

    /// <param name="thick">0: clear. 1: nothing else can be seen.</param>
    public void Show(float thick)
    {
        if (_rehearses > 0) _rehearses--;
        Visible = thick > 0f || _rehearses > 0;
        if (Visible) _look.SetShaderParameter(Name_, thick);
    }
}
