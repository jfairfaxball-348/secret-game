using System;
using Godot;
using SecretGame.Core.Play;
using SecretGame.Core.Util;
using SecretGame.Game.World;
using Num2 = System.Numerics.Vector2;

namespace SecretGame.Game.Play;

/// <summary>
/// The air in the frame of a falling body. Nearest, mists of loose weight outline the wind. Only the broken
/// stones between the great banks can be struck. The enormous ruined rims beyond are much further away.
/// </summary>
internal sealed partial class FallField : Node3D
{
    private readonly ShaderMaterial _sky = new() { Shader = Shaders.Load("res://shaders/clouds.gdshader") };
    private readonly ShaderMaterial _stones = new() { Shader = Shaders.Load("res://shaders/fall.gdshader") };
    private static readonly StringName Travel = "travel", Strength = "strength";
    private static readonly Aabb Bounds = new(-5000f, -9000f, -5000f, 10000f, 18000f, 10000f);
    private readonly Many _rims, _near, _plumb;
    private readonly Vector3[] _motes = new Vector3[540];
    private float _time;
    private Num2 _drift;

    public void Keep(Core.Saving.Fields s)
    {
        _time = s.Value(_time);
        _drift = s.Value(_drift);
    }

    // Twelve numbers for a transform and four for the material. One send covers everything in a layer.
    internal sealed class Many
    {
        public MultiMeshInstance3D View { get; }
        private readonly MultiMesh _mesh;
        private readonly float[] _data;
        private int _count;

        public Many(FallField field, int room, Mesh mesh) : this(field, field._stones, room, mesh) { }

        public Many(Node3D field, ShaderMaterial look, int room, Mesh mesh)
        {
            _data = new float[16 * room];
            _mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                Mesh = mesh,
                InstanceCount = room, CustomAabb = Bounds,
            };
            field.AddChild(View = new MultiMeshInstance3D { Multimesh = _mesh, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        public void Put(Vector3 at, Vector3 radii, float turn, float number, int kind)
        {
            int i = 16 * _count++;
            var (s, c) = MathF.SinCos(turn);
            _data[i] = c * radii.X;
            _data[i + 2] = s * radii.Z;
            _data[i + 3] = at.X;
            _data[i + 5] = radii.Y;
            _data[i + 7] = at.Y;
            _data[i + 8] = -s * radii.X;
            _data[i + 10] = c * radii.Z;
            _data[i + 11] = at.Z;
            _data[i + 12] = number;
            _data[i + 13] = kind;
            _data[i + 14] = radii.Y;
        }

        public void Send()
        {
            RenderingServer.MultimeshSetBuffer(_mesh.GetRid(), _data);
            _mesh.VisibleInstanceCount = _count;
            _count = 0;
        }
    }

    public FallField(Heavens heavens)
    {
        heavens.Dress(_sky);
        heavens.Dress(_stones);
        AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = _sky,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = Bounds,
        });
        _rims = new Many(this, 3200, new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 10, Rings = 5 });
        _near = new Many(this, 1100, new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 9, Rings = 6 });
        _plumb = new Many(this, 1, Tether.BobMesh(60));
        foreach (Many batch in (ReadOnlySpan<Many>)[_near, _rims, _plumb])
        {
            batch.Put(new(0, 0, 0), Vector3.One, 0f, 0f, 0);
            batch.Send();
        }
    }

    public void Begin(Dive dive) => Prepare(dive.Seed, dive.Distance);

    public void Prepare(ulong seed, float distance)
    {
        _time = 0f;
        _drift = default;
        var rng = Rng.For(seed, "mist");
        for (int i = 0; i < _motes.Length; i++) _motes[i] = new Vector3(rng.Range(0, 46), rng.Range(0, 73), rng.Range(0, 46));
        rng = Rng.For(seed, "broken circles");
        float turn = rng.Range(-1f, 1f);
        for (float level = 232f; level < distance + 280f; level += rng.Range(460f, 700f))
        {
            // Within each broken rim all the columns follow the same curve, even the ones coming loose.
            turn += rng.Range(1.6f, 4.5f);
            float radius = rng.Range(380f, 595f), slope = rng.Range(-86, 86), deep = rng.Range(61, 188);
            float arc = rng.Range(0.85f, 2.65f);
            int n = (int)(radius * arc / 16);
            for (int i = 0; i < n; i++)
            {
                if (rng.Chance(0.055f)) continue;
                float along = i / (float)n, a = turn + arc * along;
                Vector3 out_ = new(MathF.Sin(a), 0f, MathF.Cos(a));
                float h = level + slope * MathF.Sin(along * 5) + rng.Range(-3, 3);
                float tall = deep * (0.14f + 0.82f * MathF.Sin(along * MathF.PI)) * rng.Range(0.55f, 1.15f);
                Vector3 at = out_ * (radius + rng.Range(-14, 14)) - Vector3.Up * h;
                _rims.Put(at - Vector3.Up * (0.65f * tall), new(rng.Range(9, 20), tall, rng.Range(28, 56)), a, rng.NextFloat(), 0);
                if (rng.Chance(0.19f))
                {
                    // A strand trailing off an end, torn thinner and thinner below.
                    float length = rng.Range(103f, 417f);
                    _rims.Put(at - Vector3.Up * length - out_ * 16f, new(rng.Range(1.2f, 4.8f), length, 2.1f), a, rng.NextFloat(), 2);
                }
            }
        }
        for (int i = 0; i < 125; i++)
        {
            float a = rng.Range(0, MathF.Tau), radius = rng.Range(330f, 1210f), size = rng.Range(2f, 29f);
            _rims.Put(new Vector3(MathF.Sin(a) * radius, -rng.Range(-170f, distance + 340f), MathF.Cos(a) * radius),
                new Vector3(size, rng.Range(0.5f, 2.7f) * size, 1.45f * size), a + rng.NextFloat(), rng.NextFloat(), 0);
        }
        if (distance >= 1800f)
        {
            // On the long way down one goes by the very thing that hangs at one's hip, three thousand times as large.
            rng = Rng.For(seed, "the other line");
            Vector3 at = new(rng.Chance(0.5f) ? 183f : -183f, -0.34f * distance, -464f);
            _plumb.Put(at, Vector3.One * 3000f, 0f, rng.NextFloat(), 5);
            _rims.Put(at + Vector3.Up * 508f, new(4.5f, 430f, 4.5f), 0f, 0.3f, 6);
            _rims.Put(at - Vector3.Up * 276f, new(4.8f, 24f, 4.8f), 0f, 0.7f, 2);
        }
        _plumb.Send();
        _rims.Send();
    }

    private static float Wrap(float x, float width) => x - MathF.Floor(x / width) * width;

    /// <summary>The cut end above old clay looks like the traveller's own sounding line.
    /// It is rooted in the actual site, turning with the land as the eye comes round.</summary>
    public void Unwound(Vector3 root, float time, float share)
    {
        if (share <= 0f) return;
        for (int i = 0; i < 56; i++)
        {
            float t = (i + 0.5f) / 56f;
            float a = t * 5f + time * 0.39f;
            float width = (2.85f - 0.9f * t) * share;
            // Let the wind take the loose end out to one side. A vertical thread
            // disappears end-on precisely when somebody is looking right at it.
            Vector3 p = root + new Vector3((MathF.Cos(a) * 10f - 52f * t) * t, 145f * t, MathF.Sin(a) * 16f * t);
            _near.Put(p, new(width, 2.5f, width), 0f, t, 6);
            if (i % 8 == 7) _near.Put(p, new(width * 1.18f, 2.2f, width * 1.18f), 0f, t, 3);
        }
    }

    public void First(float seconds, float slide, float above, int side, float caught)
    {
        float down = 43f * seconds;
        _sky.SetShaderParameter(Travel, new Vector4(slide, down, 0, 0.68f));
        _sky.SetShaderParameter(Strength, 1f);
        _rims.View.Position = new Vector3(0f, down, 0f);
        _stones.SetShaderParameter(Strength, 1f);
        foreach (Vector3 m in _motes)
        {
            float y = Wrap(m.Y * 0.3f + seconds * (7f + 0.17f * m.Z), 21f) - 11f;
            float x = m.X * 0.47f - 11f, z = -0.4f * m.Z;
            float size = 0.009f + 0.00033f * m.X;
            _near.Put(new(x, y, z), new(size, size * 3.7f, size), 0f, 0.37f, m.X < 9f ? 3 : 4);
        }
        if (above < 30f)
        {
            // One drop finds the nearest hollow. The other two run on past.
            for (int i = -1; i <= 1; i++)
            {
                float x = 2.34f * i;
                _near.Put(new(x, above, -1.64f), new(0.011f, 6.6f, 0.011f), 0, 0, 6);
                if (side != i) continue;
                for (int j = 0; j < 36; j++)
                {
                    float f = j / 36f, a = 6f * f + seconds * 3.2f;
                    float r = MathF.Sin(f * MathF.PI) * (0.15f + caught * 0.4f);
                    Vector3 at = new Vector3(slide, 0.99f, 0f).Lerp(new(x, above + 1.05f, -1.64f), f);
                    float size = 0.01f + 0.024f * Wrap(f - seconds * 0.64f, 1f);
                    _near.Put(at + new Vector3(r * MathF.Cos(a), 0, r * MathF.Sin(a)), new(size, 0.032f, size), 0f, f, 3);
                }
            }
        }
        _near.Send();
    }

    public void Draw(Dive dive, Num2 at, float down, Vector3 hand, float open)
    {
        float t = dive.Time;
        _drift += (t - _time) * dive.Wind;
        _time = t;
        Vector3 away = new(-at.X, down, at.Y);
        _sky.SetShaderParameter(Travel, new Vector4(at.X, down, -at.Y, (dive.Seed % 251) * 0.1f));
        _sky.SetShaderParameter(Strength, open);
        _rims.View.Position = _plumb.View.Position = away;
        _stones.SetShaderParameter(Strength, open);
        for (int i = dive.First; i < dive.Stones.Length; i++)
        {
            var stone = dive.Stones[i];
            if (stone.Down > down + 600f) break;
            if (i == dive.Broken) continue;
            Vector3 pos = new(stone.At.X - at.X, down - stone.Down, at.Y - stone.At.Y);
            _near.Put(pos, Vector3.One * stone.Radius, i * 1.7f, 0.35f + MathF.Sin(i) * 0.3f, 1);
        }
        for (int i = 0; i < _motes.Length; i++)
        {
            Vector3 one = _motes[i];
            float x = Wrap(one.X - at.X + _drift.X, 46f) - 23f;
            float y = Wrap(one.Y + down - t * 2f, 73f) - 57f;
            float z = Wrap(one.Z + at.Y - _drift.Y, 46f) - 23f;
            float size = (0.009f + one.Z * 0.00071f) * Mathf.Clamp((34f - Math.Abs(y + 20f)) / 9f, 0, 1) * Mathf.Clamp((23f - Math.Max(Math.Abs(x), Math.Abs(z))) / 4f, 0, 1);
            if (size < 0.002f) continue;
            _near.Put(new(x, y, z), new(size, size * (1f + dive.Speed * 0.083f), size), 0f, one.Y * 0.013f, i % 5 == 0 ? 3 : 4);
        }

        // The line is blown into a spiral by the same draught as its owner. The loose end unwinds when called.
        float trail = MathF.Sqrt(dive.String), pull = dive.Draws;
        for (int i = 0; i < 92; i++)
        {
            float a = Wrap(i / 92f + t * (dive.Pours - pull) * 0.33f, 1f);
            float wide = trail * (1f - 0.52f * a) + pull * a;
            float size = wide * 0.081f;
            if (size < 0.001f) continue;
            float r = a * (1.6f + pull * 2.4f);
            float turn = a * 8.7f + t * 1.25f;
            Vector3 pos = hand + new Vector3(r * MathF.Cos(turn) + 0.11f * dive.Wind.X * a, a * 2.9f, r * MathF.Sin(turn) + 0.25f * a);
            _near.Put(pos, new(size, size * 1.25f, size), 0f, a, 3);
        }
        if (dive.Since < 1.1f)
        {
            for (int i = 0; i < 45; i++)
            {
                float a = i * 2.4f, r = 0.5f + dive.Since * (4f + i * 0.15f), size = (1.1f - dive.Since) * 0.14f;
                _near.Put(new(MathF.Cos(a) * r, r * 0.64f, MathF.Sin(a) * r), Vector3.One * size, a, i / 45f, i % 2 == 0 ? 3 : 1);
            }
        }
        _near.Send();
    }
}
