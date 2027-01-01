using System;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;

namespace SecretGame.Game.World;

/// <summary>
/// Draws what comes down on a land all the time from somewhere above it (<see cref="Land.Falls"/>). Each is a column with a beginning and an end, and both of those come down. There is room for twice
/// as many as there can be, for when one strand gives way to another.
/// </summary>
public sealed partial class Cataracts : MultiMeshInstance3D
{
    private const int Room = 2 * Strand.MostFalls;
    private const float Never = 1e6f, Long = -1e4f;

    private struct Column
    {
        public Fall What;
        public float Began, Ended;
        public bool Runs;
    }

    private readonly Column[] _all = new Column[Room];
    private readonly float[] _numbers = new float[Room * 12];
    private readonly ShaderMaterial _material;
    private Land _land;
    private Drift _drift;
    private Spray _spray;
    private bool _new, _fresh = true;

    internal Cataracts(Staged staged, ShaderMaterial material)
    {
        (_land, _drift, _spray) = (staged.Land, staged.Drift, staged.Spray);
        MaterialOverride = _material = material;
        CastShadow = ShadowCastingSetting.Off;
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new PlaneMesh { Size = Vector2.One, SubdivideWidth = 27, SubdivideDepth = 59 },
            InstanceCount = Room,
            CustomAabb = new Aabb(-0.7f * _land.Wide, -60, -0.7f * _land.Deep, 1.4f * _land.Wide, 240, 1.4f * _land.Deep),
        };
    }

    /// <summary>Goes on with another land. What comes down there has done so for a long time.</summary>
    internal void Take(Staged staged)
    {
        (_land, _drift, _spray, _fresh, _new) = (staged.Land, staged.Drift, staged.Spray, true, true);
        Array.Clear(_all);
        Look();
    }

    private float Now => _land.Grid.Watched * _land.Grid.Settings.StepSeconds;

    private void Look()
    {
        float now = Now;
        Span<bool> met = stackalloc bool[Room];
        foreach (Fall fall in _land.Falls)
        {
            int best = -1;
            float least = 2.5f * 2.5f;
            for (int i = 0; i < Room; i++)
            {
                if (!_all[i].Runs || met[i]) continue;
                float x = _all[i].What.X - fall.X, y = _all[i].What.Y - fall.Y;
                if (x * x + y * y < least) (least, best) = (x * x + y * y, i);
            }
            if (best < 0)
            {
                best = Array.FindIndex(_all, c => c.Began == 0f && c.Ended == 0f);
                if (best < 0) best = Array.FindIndex(_all, c => !c.Runs && c.Ended < now - 9f);
                if (best < 0) continue;
                _all[best] = new Column { Began = _fresh ? Long : now, Ended = Never, Runs = true };
                _new = true;
            }
            met[best] = true;
            if (_all[best].What != fall) _new = true;
            _all[best].What = fall;
        }
        for (int i = 0; i < Room; i++)
            if (_all[i].Runs && !met[i])
            {
                (_all[i].Runs, _all[i].Ended) = (false, now);
                _new = true;
            }
        _fresh = false;
    }

    /// <summary>After every step of the land, on its thread.</summary>
    public void Step()
    {
        Look();
        float cell = _land.Grid.Settings.CellSize, now = Now;
        for (int i = 0; i < Room; i++)
        {
            ref Column c = ref _all[i];
            if (!c.Runs || now - c.Began < 112f / Fall.Fast) continue;
            float flow = Flow(c.What);
            _drift.Churned(_land.CellX(c.What.X), _land.CellY(c.What.Y), c.What.Radius * 1.05f / cell, 0.40f);
            if (_land.Grid.Watched % 2 == i % 2) _spray.Splash(c.What.X, c.What.Y, c.What.Radius * 1.2f, 2.6f + 0.9f * MathF.Min(MathF.Sqrt(flow), 2.4f), 1 + (int)MathF.Min(1.4f * flow, 5f));
        }
    }

    private float Flow(in Fall fall) => (float)_land.Grid.CubicMetresOf(fall.Units) / (Fall.Turn * _land.Grid.Settings.StepSeconds);

    public void Send()
    {
        if (!_new) return;
        _new = false;
        int used = 0;
        for (int i = 0; i < Room; i++)
        {
            ref Column c = ref _all[i];
            if (c.Runs || c.Ended > 0f) used = i + 1;
            Span<float> to = _numbers.AsSpan(12 * i, 12);
            float own = i * 0.381966f % 1f;
            // Three columns of three numbers, and where it would be, which nobody asks for.
            (to[0], to[1], to[2], to[3]) = (c.What.X, c.Began, own, 0f);
            (to[4], to[5], to[6], to[7]) = (c.What.Y, c.Runs || c.Ended > 0f ? c.Ended : Long, c.What.Sings ? 1f : 0f, 0f);
            (to[8], to[9], to[10], to[11]) = (0.62f * c.What.Radius + 0.25f, Flow(c.What), 0f, 0f);
        }
        RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _numbers);
        Multimesh.VisibleInstanceCount = used;
    }

    /// <param name="now">Seconds of the land's clock.</param>
    public void Move(double now) => _material.SetShaderParameter(NowName, (float)now);

    /// <summary>One of them is drawn until the first step is taken over. See LandView.</summary>
    public void Rehearse()
    {
        ExtraCullMargin = 1000f;
        _numbers[5] = Never;
        _numbers[8] = 1f;
        _numbers[1] = Long;
        _numbers[0] = _numbers[4] = 0f;
        RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _numbers);
        _new = true;
    }

    private static readonly StringName NowName = "now";
}
