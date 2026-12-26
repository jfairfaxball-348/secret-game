using System.Globalization;
using System.Linq;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Game.Harness;
using Environment = Godot.Environment;

namespace SecretGame.Game.World;

/// <summary>The first lit scene. It exists to prove the pipeline and will be replaced.</summary>
public sealed partial class TestScene : Node3D
{
    private readonly RunOptions _options;
    private readonly float[]? _view;
    private readonly float[][] _near;
    private MeshInstance3D? _figure;
    private Camera3D _camera = null!;
    private double _time;

    public Land Land { get; private set; } = null!;
    public LandView View { get; private set; } = null!;
    public DirectionalLight3D Sun { get; private set; } = null!;
    public Environment Environment { get; private set; } = null!;

    /// <summary>
    /// Options: --land=hill|hollow, --cells=256, --seed=1, --do="pour:x,y,radius,rate@from-to; ..." (see <see cref="LandScript"/>),
    /// --set="Name=value;..." for any <see cref="FlowSettings"/>, --load=file to start from a saved land instead, --turn=speed of the circling camera,
    /// --view=eye x,y,z,target x,y,z for a fixed one, --near=x,z,turn,distance,rise/... for the distance the game is played
    /// at: it looks at that place on the ground, where a figure of a person's height stands. Several places take turns of half a second.
    /// </summary>
    public TestScene(RunOptions options)
    {
        _options = options;
        _view = options.Numbers("view");
        _near = options.Text("near", "").Split('/', System.StringSplitOptions.RemoveEmptyEntries)
            .Select(v => v.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
    }

    public override void _Ready()
    {
        int cells = _options.Whole("cells", 256);
        FlowSettings settings = new FlowSettings().Changed(_options.Text("set", ""));
        bool hill = _options.Text("land", "hollow") == "hill";
        string saved = _options.Text("load", "");
        Land = saved.Length > 0 ? LandFile.Read(System.IO.File.ReadAllBytes(saved), settings)
            : hill ? TestLand.Hill(cells, _options.Seed, settings) : TestLand.HillAndHollow(cells, _options.Seed, settings);
        var script = LandScript.Parse(_options.Text("do", hill && saved.Length == 0 ? "pour:-3,1,3.5,10@0-22" : ""));
        AddChild(View = new LandView(Land, Land.Grid.Width) { BeforeStep = script.Act });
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
        if (_near.Length > 0 && !_options.Has("nobody"))
            AddChild(_figure = new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.34f, Height = 1.8f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.06f), Roughness = 0.7f },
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
        if (_near.Length > 0)
        {
            float[] n = _near[Mathf.Min((int)(_time / 0.5), _near.Length - 1)];
            FlowGrid grid = Land.Grid;
            int cell = grid.At(Mathf.Clamp(Mathf.RoundToInt(Land.CellX(n[0])), 0, grid.Width - 1), Mathf.Clamp(Mathf.RoundToInt(Land.CellY(n[1])), 0, grid.Height - 1));
            var feet = new Vector3(n[0], grid.Ground[cell], n[1]);
            float turn = Mathf.DegToRad(n[2]), rise = Mathf.DegToRad(n[4]);
            var away = new Vector3(Mathf.Sin(turn) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Cos(turn) * Mathf.Cos(rise));
            _camera.LookAtFromPosition(feet + Vector3.Up * 1.5f + away * n[3], feet + Vector3.Up * 1.5f);
            if (_figure != null) _figure.Position = feet + Vector3.Up * 0.9f;
            return;
        }
        float angle = 0.62f + (float)_time * _options.Number("turn", 0.05f);
        var target = new Vector3(0, 13, 0);
        _camera.LookAtFromPosition(target + new Vector3(Mathf.Sin(angle) * 104f, 62f, Mathf.Cos(angle) * 104f), target);
    }
}
