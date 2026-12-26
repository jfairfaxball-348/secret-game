using Godot;
using SecretGame.Core.Flow;
using Environment = Godot.Environment;

namespace SecretGame.Game.World;

/// <summary>The first lit scene. It exists to prove the pipeline and will be replaced.</summary>
public sealed partial class TestScene : Node3D
{
    private readonly ulong _seed;
    private readonly int _cells;
    private readonly float _turn;
    private readonly float[]? _view;
    private Camera3D _camera = null!;
    private double _time;

    public FlowGrid Grid { get; private set; } = null!;
    public LandView View { get; private set; } = null!;
    public DirectionalLight3D Sun { get; private set; } = null!;
    public Environment Environment { get; private set; } = null!;

    /// <param name="view">Optional fixed camera for close looks: eye x, y, z, then target x, y, z.</param>
    public TestScene(ulong seed, int cells, float turn, float[]? view)
    {
        _view = view;
        _seed = seed;
        _cells = cells;
        _turn = turn;
    }

    public override void _Ready()
    {
        Grid = TestLand.Create(_cells, _seed);
        AddChild(View = new LandView(Grid, _cells)
        {
            BeforeStep = g =>
            {
                float t = g.Steps * g.Settings.StepSeconds;
                if (t < 22f) g.Pour(_cells * 0.47f, _cells * 0.52f, _cells * 0.035f, 1.3f);
            },
        });
        AddChild(Sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-34, 142, 0),
            LightColor = new Color(1f, 0.93f, 0.82f),
            LightEnergy = 1.5f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 260f,
        });
        var sky = new Sky { SkyMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") } };
        AddChild(new WorldEnvironment
        {
            Environment = Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Sky,
                Sky = sky,
                AmbientLightSource = Environment.AmbientSource.Sky,
                AmbientLightEnergy = 0.9f,
                TonemapMode = Environment.ToneMapper.Agx,
                SsaoEnabled = true,
                GlowEnabled = true,
            },
        });
        _camera = new Camera3D { Fov = 42f, Far = 1200f };
        AddChild(_camera);
        PlaceCamera();
        _camera.MakeCurrent();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        PlaceCamera();
    }

    private void PlaceCamera()
    {
        if (_view is [var ex, var ey, var ez, var tx, var ty, var tz])
        {
            _camera.LookAtFromPosition(new Vector3(ex, ey, ez), new Vector3(tx, ty, tz));
            return;
        }
        float angle = 0.62f + (float)_time * _turn;
        var target = new Vector3(0, 13, 0);
        _camera.LookAtFromPosition(target + new Vector3(Mathf.Sin(angle) * 104f, 62f, Mathf.Cos(angle) * 104f), target);
    }
}
