using Godot;
using SecretGame.Core.Look;
using Environment = Godot.Environment;

namespace SecretGame.Game.World;

/// <summary>Everything that is not land: the light, the sky with its far shapes, the air, and how the picture is developed.</summary>
public sealed partial class Heavens : Node3D
{
    private readonly FarShapes _shapes = new();
    private double _clock;

    public DirectionalLight3D Sun { get; }
    private static readonly Vector3 Turned = new(-33, 142, 0);
    /// <summary>To where the light comes from.</summary>
    public static readonly Vector3 Towards = Basis.FromEuler(new Vector3(Mathf.DegToRad(Turned.X), Mathf.DegToRad(Turned.Y), 0f)).Z.Normalized();
    public Environment Environment { get; }

    /// <summary>The patterns that all surfaces share.</summary>
    private readonly ImageTexture _silk, _matter;

    public Heavens(Palette palette)
    {
        _silk = Picture(Ahead.Patterns, Ahead.Silk.Result);
        _matter = Picture(Ahead.Patterns, Ahead.Matter.Result);

        Sun = new DirectionalLight3D
        {
            RotationDegrees = Turned,
            ShadowEnabled = true,
            // Only for things that stand on the land. What the land casts on itself comes from Shade.
            // The near half has to hold what is played, 20 to 30 m away, or its arms and legs come out as rows of dots.
            DirectionalShadowMaxDistance = 80f,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowSplit1 = 0.40f,
            ShadowBias = 0.03f,
            ShadowNormalBias = 0.9f,
            // Softened by the same amount everywhere. Shadows that grow softer with distance come out as loose dots without a filter over time.
            LightAngularDistance = 0f,
            ShadowBlur = 1.6f,
        };
        float most = Mathf.Max(palette.Sun.X, Mathf.Max(palette.Sun.Y, palette.Sun.Z));
        Sun.LightColor = new Color(palette.Sun.X / most, palette.Sun.Y / most, palette.Sun.Z / most).LinearToSrgb();
        Sun.LightEnergy = most;
        RenderingServer.GlobalShaderParameterSet("sun_towards", Towards);
        palette.Apply();
        _shapes.Draw(155f, 60f, Towards, 0f);

        var sky = new ShaderMaterial { Shader = Shaders.Load("res://shaders/sky.gdshader") };
        Dress(sky);
        Environment = new Environment
        {
            BackgroundMode = Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky, ProcessMode = Sky.ProcessModeEnum.Quality, RadianceSize = Sky.RadianceSizeEnum.Size128 },
            AmbientLightSource = Environment.AmbientSource.Sky,
            AmbientLightEnergy = 1.3f,
            TonemapMode = Environment.ToneMapper.Agx,
            TonemapAgxContrast = 1.45f,
            TonemapAgxWhite = 9f,
            GlowEnabled = true,
            GlowHdrThreshold = 1.1f,
            GlowIntensity = 0.55f,
        };
        AddChild(_shapes);
        AddChild(Sun);
        AddChild(new WorldEnvironment { Environment = Environment });
    }

    private static ImageTexture Picture(int size, byte[] pixels)
    {
        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return Handing.Picture(image);
    }

    /// <summary>Gives a material what the shared parts of every shader look up.</summary>
    public void Dress(ShaderMaterial material)
    {
        material.SetShaderParameter("matter", _matter);
        material.SetShaderParameter("silk", _silk);
        material.SetShaderParameter("far_shapes", _shapes.GetTexture());
    }

    /// <summary>Seconds of the scene's own clock, as the shaders know it.</summary>
    public float Now => (float)_clock;

    public override void _Process(double delta)
    {
        _clock += delta;
        RenderingServer.GlobalShaderParameterSet(Moment, Now);
    }

    private static readonly StringName Moment = "moment";
}
