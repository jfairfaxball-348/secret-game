using Godot;
using SecretGame.Core.Flow;

namespace SecretGame.Game.World;

/// <summary>
/// Draws the droplets of <see cref="Spray"/>. Each is one instance of a small square, and instead of a place it is given how it was
/// thrown: twelve plain numbers, which the shader reads out of the matrix that the engine makes of them. So nothing has to be
/// sent for droplets that are already in the air.
/// </summary>
public sealed partial class SprayView : MultiMeshInstance3D
{
    private Spray _spray;
    private readonly ShaderMaterial _material;
    private long _sent = -1;

    internal SprayView(Staged staged, ShaderMaterial material)
    {
        Land land = staged.Land;
        _spray = staged.Spray;
        _material = material;
        MaterialOverride = material;
        CastShadow = ShadowCastingSetting.Off;
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            InstanceCount = Spray.Most,
            CustomAabb = new Aabb(-0.7f * land.Wide, -60, -0.7f * land.Deep, 1.4f * land.Wide, 180, 1.4f * land.Deep),
        };
        material.SetShaderParameter("gravity", land.Grid.Settings.Gravity);
    }

    /// <summary>Goes on with another land.</summary>
    internal void Take(Staged staged) => (_spray, _sent) = (staged.Spray, -1);

    /// <summary>Call after every step of the land.</summary>
    public void Step() => _spray.Step();

    /// <summary>See <see cref="Spray.Splash"/>. On the thread of the land.</summary>
    public void Splash(Vector2 at, float radius, float hard, int many) => _spray.Splash(at.X, at.Y, radius, hard, many);

    public void Send()
    {
        if (_spray.Thrown == _sent) return;
        _sent = _spray.Thrown;
        RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _spray.Droplets);
    }

    /// <param name="now">Seconds of the land's clock.</param>
    public void Move(double now) => _material.SetShaderParameter(Now, (float)now);

    private static readonly StringName Now = "now";
}
