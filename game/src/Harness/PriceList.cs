using System;
using System.Collections.Generic;
using Godot;
using SecretGame.Game.Play;
using SecretGame.Game.World;
using Environment = Godot.Environment;

namespace SecretGame.Game.Harness;

/// <summary>
/// Measures what each rendering feature costs on this machine, one at a time, on top of a plain scene.
/// Prints graphics-chip milliseconds, so that later sessions can choose features by price.
/// The chip changes its clock speed all the time, so each feature is compared with the plain scene
/// measured immediately before and after it, never with one baseline from the start.
/// </summary>
public sealed partial class PriceList : Node
{
    private const int Settle = 14, Measure = 36, WarmUp = 120;

    private sealed record Item(string Name, Action On, Action Off);

    private readonly PlayScene _scene;
    private readonly List<Item> _items = [];
    private readonly Vector2I _size;
    private FrameLog _log = null!;
    private int _index = -1, _frame;
    private bool _on;
    private double _before, _with, _frameTime;
    private Node3D? _extra;

    private readonly string _only;

    /// <param name="only">Measure only features whose name contains this. Empty for all.</param>
    public PriceList(PlayScene scene, Vector2I size, string only)
    {
        _scene = scene;
        _size = size;
        _only = only;
    }

    public override void _Ready()
    {
        Window window = GetWindow();
        window.Borderless = true;
        window.Size = _size;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        _log = new FrameLog(GetViewport());
        BuildList();
        Plain();
        RenderingServer.FramePostDraw += AfterDraw;
    }

    public override void _ExitTree() => RenderingServer.FramePostDraw -= AfterDraw;

    private void Plain()
    {
        Environment e = _scene.Environment;
        e.SsaoEnabled = e.GlowEnabled = false;
        _scene.Sun.ShadowEnabled = false;
    }

    private void AfterDraw()
    {
        if (_index >= _items.Count) return;
        // The first pictures after a change include one-off work, such as compiling its shaders.
        int settle = _index < 0 ? WarmUp : Settle;
        _frame++;
        if (_frame == settle) _log.Clear();
        if (_frame > settle) _log.Tick();
        if (_frame <= settle || _log.Count < Measure) return;
        double gpu = _log.MedianGpu;
        _frame = 0;

        if (_index < 0)
        {
            Vector2I picture = DisplayServer.WindowGetSize();
            GD.Print($"{RenderingServer.GetVideoAdapterName()}, {RenderingServer.GetCurrentRenderingDriverName()}, {picture.X}x{picture.Y}");
            GD.Print($"{"plain scene: land, fluid, one light, sky",-52} {gpu,6:F2} ms   (whole frame {_log.MedianFrame:F1} ms)");
            _before = gpu;
            Next();
        }
        else if (_on)
        {
            _with = gpu;
            _frameTime = _log.MedianFrame;
            _items[_index].Off();
            Plain();
            _on = false;
        }
        else
        {
            GD.Print($"{_items[_index].Name,-52} {_with - (_before + gpu) / 2,+6:F2} ms   (whole frame {_frameTime:F1} ms)");
            _before = gpu;
            Next();
        }
    }

    private void Next()
    {
        if (++_index < _items.Count)
        {
            _items[_index].On();
            _on = true;
            return;
        }
        GD.Print($"video memory {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB");
        Main.Finish(GetTree());
    }

    private void BuildList()
    {
        Environment e = _scene.Environment;
        DirectionalLight3D sun = _scene.Sun;
        Viewport view = GetViewport();
        void Add(string name, Action on, Action off)
        {
            if (name.Contains(_only, StringComparison.OrdinalIgnoreCase)) _items.Add(new Item(name, on, off));
        }

        void Shadows(DirectionalLight3D.ShadowMode mode, int size, RenderingServer.ShadowQuality quality)
        {
            sun.ShadowEnabled = true;
            sun.DirectionalShadowMode = mode;
            RenderingServer.DirectionalShadowAtlasSetSize(size, true);
            RenderingServer.DirectionalSoftShadowFilterSetQuality(quality);
        }

        // What we made ourselves, by leaving it out. These come out below zero.
        LandView land = _scene.View;
        Add("our fluid, left out", () => land.Shown = (true, false, true), () => land.Shown = (true, true, true));
        Add("our ground, left out", () => land.Shown = (false, true, true), () => land.Shown = (true, true, true));
        Add("our broken side, left out", () => land.Shown = (true, true, false), () => land.Shown = (true, true, true));
        Add("our land and fluid, all left out", () => land.Shown = (false, false, false), () => land.Shown = (true, true, true));
        Add("our mirror, left out", () => land.Set("mirror_steps", 0), () => land.Set("mirror_steps", 10));
        Add("our sun shadow as it is", () => sun.ShadowEnabled = true, () => sun.ShadowEnabled = false);
        Add("our sun shadow, hard edges", () => { sun.ShadowEnabled = true; sun.LightAngularDistance = 0f; }, () => { sun.ShadowEnabled = false; sun.LightAngularDistance = 0.5f; });
        Add("our sun shadow, hard edges, 2 splits", () => { sun.ShadowEnabled = true; sun.LightAngularDistance = 0f; sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits; },
            () => { sun.ShadowEnabled = false; sun.LightAngularDistance = 1.2f; sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits; });
        Add("our contact shading as it is", () => e.SsaoEnabled = true, () => e.SsaoEnabled = false);
        Add("our glow as it is", () => e.GlowEnabled = true, () => e.GlowEnabled = false);
        Add("our everything", () => { sun.ShadowEnabled = true; e.SsaoEnabled = true; e.GlowEnabled = true; }, () => { sun.ShadowEnabled = false; e.SsaoEnabled = false; e.GlowEnabled = false; });
        foreach (Quality level in Quality.All)
            Add($"our picture at quality {level.Name}, with everything in it", () => level.Apply(view, land, _scene.Heavens), () => Quality.All[0].Apply(view, land, _scene.Heavens));
        Add("our mirror with 6 steps", () => land.Set("mirror_steps", 6), () => land.Set("mirror_steps", 10));

        Add("sun shadow, 2 splits, 2048, soft low", () => Shadows(DirectionalLight3D.ShadowMode.Parallel2Splits, 2048, RenderingServer.ShadowQuality.SoftLow), () => sun.ShadowEnabled = false);
        Add("sun shadow, 4 splits, 4096, soft medium", () => Shadows(DirectionalLight3D.ShadowMode.Parallel4Splits, 4096, RenderingServer.ShadowQuality.SoftMedium), () => sun.ShadowEnabled = false);
        Add("sun shadow, 4 splits, 8192, soft high", () => Shadows(DirectionalLight3D.ShadowMode.Parallel4Splits, 8192, RenderingServer.ShadowQuality.SoftHigh), () => sun.ShadowEnabled = false);
        Add("contact shading (ssao)", () => e.SsaoEnabled = true, () => e.SsaoEnabled = false);
        Add("bounce light in screen (ssil)", () => e.SsilEnabled = true, () => e.SsilEnabled = false);
        Add("reflections in screen (ssr), 48 steps", () => { e.SsrEnabled = true; e.SsrMaxSteps = 48; }, () => e.SsrEnabled = false);
        Add("glow", () => e.GlowEnabled = true, () => e.GlowEnabled = false);
        Add("height and depth fog", () => e.FogEnabled = true, () => e.FogEnabled = false);
        Add("volumetric fog", () => { e.VolumetricFogEnabled = true; e.VolumetricFogDensity = 0.01f; }, () => e.VolumetricFogEnabled = false);
        Add("global light field (sdfgi)", () => e.SdfgiEnabled = true, () => e.SdfgiEnabled = false);
        Add("smoothing: fxaa", () => view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Fxaa, () => view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled);
        Add("smoothing: smaa", () => view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa, () => view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled);
        Add("smoothing: msaa 2x", () => view.Msaa3D = Viewport.Msaa.Msaa2X, () => view.Msaa3D = Viewport.Msaa.Disabled);
        Add("smoothing: msaa 4x", () => view.Msaa3D = Viewport.Msaa.Msaa4X, () => view.Msaa3D = Viewport.Msaa.Disabled);
        Add("smoothing: taa", () => view.UseTaa = true, () => view.UseTaa = false);

        foreach ((Viewport.Scaling3DModeEnum mode, float scale, string name) in ((Viewport.Scaling3DModeEnum, float, string)[])[
            (Viewport.Scaling3DModeEnum.Fsr, 0.77f, "drawn at 77%, sharpened (fsr 1)"),
            (Viewport.Scaling3DModeEnum.Fsr2, 1.0f, "fsr 2 at full size"),
            (Viewport.Scaling3DModeEnum.Fsr2, 0.67f, "fsr 2 from 67%"),
            (Viewport.Scaling3DModeEnum.Bilinear, 0.5f, "drawn at 50%, plain")])
            Add(name, () => { view.Scaling3DMode = mode; view.Scaling3DScale = scale; },
                () => { view.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear; view.Scaling3DScale = 1f; });

        foreach (int cells in (int[])[384, 768])
            Add($"both surfaces drawn with {cells} x {cells} squares", () => _scene.View.SetMeshSquares(cells), () => _scene.View.SetMeshSquares(510));

        foreach (int count in (int[])[1_000, 10_000, 40_000])
            Add($"{count} small solids of 200 triangles", () => Put(Solids(count)), Clear);
        Add("10000 small solids, with sun shadow", () => { Shadows(DirectionalLight3D.ShadowMode.Parallel4Splits, 4096, RenderingServer.ShadowQuality.SoftMedium); Put(Solids(10_000)); }, () => { Clear(); sun.ShadowEnabled = false; });
        foreach (int count in (int[])[8, 64])
            Add($"{count} point lights, no shadow", () => Put(Lights(count, false)), Clear);
        Add("4 point lights with shadow", () => Put(Lights(4, true)), Clear);
        Add("50000 particles", () => Put(Particles(50_000)), Clear);
        Add("10 full-screen see-through layers", () => Put(Layers(10)), Clear);
        foreach (int steps in (int[])[16, 48, 128])
            Add($"full-screen cloud march, {steps} steps of 2 octaves", () => Put(March(steps)), Clear);
        Add("a sensible bundle (shadow, ssao, glow, fog, smaa)", () =>
        {
            Shadows(DirectionalLight3D.ShadowMode.Parallel4Splits, 4096, RenderingServer.ShadowQuality.SoftMedium);
            e.SsaoEnabled = e.GlowEnabled = e.FogEnabled = true;
            view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa;
        }, () =>
        {
            e.FogEnabled = false;
            view.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
        });
    }

    private void Put(Node3D node) => AddChild(_extra = node);

    private void Clear()
    {
        _extra?.QueueFree();
        _extra = null;
    }

    private static MultiMeshInstance3D Solids(int count)
    {
        var many = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 12, Rings = 8 },
            InstanceCount = count,
        };
        var rng = new SecretGame.Core.Util.Rng(1);
        for (int i = 0; i < count; i++)
            many.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3(rng.Range(-48, 48), rng.Range(18, 42), rng.Range(-48, 48))));
        return new MultiMeshInstance3D { Multimesh = many, MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.Gray } };
    }

    private static Node3D Lights(int count, bool shadow)
    {
        var parent = new Node3D();
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.399963f, r = 44f * Mathf.Sqrt((i + 0.5f) / count);
            parent.AddChild(new OmniLight3D { Position = new Vector3(Mathf.Cos(a) * r, 26, Mathf.Sin(a) * r), OmniRange = 18, LightEnergy = 3, ShadowEnabled = shadow });
        }
        return parent;
    }

    private static GpuParticles3D Particles(int count) => new()
    {
        Amount = count,
        Lifetime = 4,
        Preprocess = 4,
        VisibilityAabb = new Aabb(-60, -10, -60, 120, 80, 120),
        DrawPass1 = new QuadMesh { Size = new Vector2(0.12f, 0.12f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles } },
        ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(48, 20, 48), Gravity = new Vector3(0, -2, 0) },
        Position = new Vector3(0, 30, 0),
    };

    private static Node3D Layers(int count)
    {
        var parent = new Node3D();
        for (int i = 0; i < count; i++) parent.AddChild(Screen("ALBEDO = vec3(0.5); ALPHA = 0.02;", "", "blend_mix", i));
        return parent;
    }

    private static MeshInstance3D March(int steps) => Screen(
        $"vec3 dir = normalize(vec3(SCREEN_UV * 2.0 - 1.0, 1.0)); float sum = 0.0; for (int i = 0; i < {steps}; i++) {{ vec3 p = dir * (float(i) * 0.37 + 1.0) + TIME * 0.1; sum += n3(p) + 0.5 * n3(p * 2.1); }} ALBEDO = vec3(sum / {steps}.0); ALPHA = 0.3;",
        "float h(vec3 p) { p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); } " +
        "float n3(vec3 x) { vec3 i = floor(x), f = fract(x); f = f * f * (3.0 - 2.0 * f); return mix(mix(mix(h(i), h(i + vec3(1,0,0)), f.x), mix(h(i + vec3(0,1,0)), h(i + vec3(1,1,0)), f.x), f.y), mix(mix(h(i + vec3(0,0,1)), h(i + vec3(1,0,1)), f.x), mix(h(i + vec3(0,1,1)), h(i + vec3(1,1,1)), f.x), f.y), f.z); }",
        "blend_mix", 0);

    private static MeshInstance3D Screen(string fragment, string functions, string mode, int priority) => new()
    {
        Mesh = new QuadMesh { Size = new Vector2(2, 2), FlipFaces = true },
        ExtraCullMargin = 16384,
        MaterialOverride = new ShaderMaterial
        {
            RenderPriority = priority,
            Shader = new Shader { Code = $"shader_type spatial; render_mode unshaded, cull_disabled, depth_test_disabled, {mode}; {functions} void vertex() {{ POSITION = vec4(VERTEX.xy, 1.0, 1.0); }} void fragment() {{ {fragment} }}" },
        },
    };
}
