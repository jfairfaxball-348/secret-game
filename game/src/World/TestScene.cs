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
    /// <summary>The height from which the script pours. It stays the same while the ground below is cut away.</summary>
    private float? _pourFrom;

    public Land Land { get; private set; } = null!;
    public LandView View { get; private set; } = null!;
    public Heavens Heavens { get; private set; } = null!;
    public DirectionalLight3D Sun => Heavens.Sun;
    public Environment Environment => Heavens.Environment;

    /// <summary>
    /// Options: --land=hill|hollow|dam, --cells=256, --seed=1, --do="pour:x,y,radius,rate@from-to; ..." (see <see cref="LandScript"/>),
    /// --set="Name=value;..." for any <see cref="FlowSettings"/>, --load=file to start from a saved land instead, --turn=speed of the circling camera,
    /// --view=eye x,y,z,target x,y,z for a fixed one, --fov=how wide it sees in degrees, --near=x,z,turn,distance,rise/... for the distance the game is played
    /// at: it looks at that place on the ground, where a figure of a person's height stands. Several places take turns of half a second,
    /// the first of them until half a second after --near-from=seconds. --quality=high|middle|low (see <see cref="Quality"/>),
    /// --unseen (see <see cref="Shaders"/>).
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
        Shaders.Unseen = _options.Has("unseen");
        int cells = _options.Whole("cells", 256);
        FlowSettings settings = new FlowSettings().Changed(_options.Text("set", ""));
        string name = _options.Text("land", "hollow");
        string saved = _options.Text("load", "");
        Land = saved.Length > 0 ? LandFile.Read(System.IO.File.ReadAllBytes(saved), settings)
            : TestLand.Named(name, cells, _options.Seed, settings);
        var script = LandScript.Parse(_options.Text("do", saved.Length > 0 ? "" : name switch { "hill" => "pour:-3,1,3.5,10@0-22", "dam" => "pour:0,-28,3,30@0-30", _ => "" }));
        AddChild(Heavens = new Heavens(Palette.Half));
        AddChild(View = new LandView(Land, Heavens)
        {
            Exact = _options.Has("out") && _options.Number("play", 0f) <= 0f,
            BeforeStep = land =>
            {
                if (script.PouringNow(land) is (var x, var y, var flow))
                {
                    int i = land.Grid.At(Mathf.RoundToInt(land.CellX(x)), Mathf.RoundToInt(land.CellY(y)));
                    View.Pour(new Vector3(x, _pourFrom ??= land.Grid.Ground[i] + 11f, y), new Vector3(0, -2.5f, 0), flow, new Vector2(x, y));
                }
                else _pourFrom = null;
                script.Act(land);
            },
        });
        if (_near.Length > 0 && !_options.Has("nobody"))
            AddChild(_figure = new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.34f, Height = 1.8f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.06f), Roughness = 0.7f },
            });
        _camera = new Camera3D { Fov = _options.Number("fov", 42f), Far = 1200f };
        AddChild(_camera);
        PlaceCamera();
        _camera.MakeCurrent();
        Quality.Named(_options.Text("quality", "high")).Apply(GetViewport(), View, Heavens);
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
            float[] n = _near[Mathf.Clamp((int)((_time - _options.Number("near-from", 0f)) / 0.5), 0, _near.Length - 1)];
            var feet = new Vector3(n[0], View.Seen.GroundAt(n[0], n[1]), n[1]);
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
