using System;
using Godot;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Game.World;

namespace SecretGame.Game.Play;

/// <summary>One mesh, one material and one upload for every shore. No engine
/// objects per person, no new shapes or pipelines when the first one appears.</summary>
public sealed partial class SiltView : MultiMeshInstance3D
{
    private const int Capacity = Silts.Most * (House.Many * 18 + 180 + 3 * Groundwork.Grown) + Pins + 60;
    private readonly float[] _data = new float[Capacity * 16];
    private readonly SeenLand _land;
    private int _count, _warm = 4;
    private readonly Raising[] _raising = new Raising[Silts.Most];
    private bool _small;
    private static readonly Vector3 Up = Vector3.Up;

    public SiltView(LandView view, Heavens sky)
    {
        _land = view.Seen;
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            InstanceCount = Capacity,
            Mesh = new CylinderMesh { RadialSegments = 8, Rings = 3, TopRadius = 1f, BottomRadius = 1f, Height = 1f },
            CustomAabb = new Aabb(-80, -60, -80, 160, 320, 160)
        };
        var look = new ShaderMaterial { Shader = Shaders.Load("res://shaders/silt.gdshader") };
        sky.Dress(look);
        view.Dress(look);
        MaterialOverride = look;
        Show(new Silts(), 1, default);
    }

    /// <param name="crown">The top of whoever is played, and where they stand.</param>
    /// <param name="sings">Whether they are one of the many.</param>
    public void Show(Silts all, float share, Vector3 eye, Vector3 crown = default, Vector3 feet = default, bool sings = false)
    {
        _count = 0;
        (_crown, _feet, _one) = (crown, feet, sings);
        if (all.Banks.Count == 0 && !sings && !all.Choir.Any)
        {
            // Keep one whole piece below ground in the first pictures.
            if (_warm <= 0) { if (Visible) Visible = false; return; }
            _warm--;
            Pot(Vector3.Down * 35, 0.02f, 0.04f, 1, 0);
        }
        if (IsInsideTree() && GetViewport().GetCamera3D() is { } camera)
            _grain = 2f * MathF.Tan(0.5f * Mathf.DegToRad(camera.Fov)) / (GetWindow().Size.Y * GetViewport().Scaling3DScale);
        Attend(all, share);
        Listen(all.Choir, eye);
        if (sings) Joined(eye);
        int index = 0;
        foreach (House b in all.Banks)
        {
            var crowd = b.People;
            _small = true;
            for (int i = 0; i < crowd.Length; i++)
            {
                float blend = ((all.Ticks + i + index) % House.Interval + share) / House.Interval;
                if (b.Sings) Sing(crowd[i], b, i, blend, eye, _risen[index]);
                else Show(crowd[i], b, i, blend, eye);
            }
            _small = false;
            if (_risen[index].Up > 0.02f) Knot(b, _risen[index], all.Choir, eye);
            Build(b, share, ref _raising[index]);
            if (!b.Sings && b.Works is { } works) Plants(works, all.Ticks + share, eye);
            index++;
        }
        if (!Visible) Visible = true;
        RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _data);
        Multimesh.VisibleInstanceCount = _count;
    }

    private void Piece(Vector3 at, Vector3 x, Vector3 y, Vector3 z, float pale, float taper, float seam = 0, float rim = 1)
    {
        if (_count == Capacity) return;
        int k = 16 * _count++;
        var a = _data;
        a[k] = x.X; a[k+1] = y.X; a[k+2] = z.X; a[k+3] = at.X;
        a[k+4] = x.Y; a[k+5] = y.Y; a[k+6] = z.Y; a[k+7] = at.Y;
        a[k+8] = x.Z; a[k+9] = y.Z; a[k+10] = z.Z; a[k+11] = at.Z;
        a[k+12] = pale; a[k+13] = taper; a[k+14] = seam; a[k+15] = _small ? -rim : rim;
    }

    private void Pot(Vector3 foot, float r, float h, float top, float pale, float seam = 0)
        => Piece(foot + Up * (0.5f * h), Vector3.Right * r, Up * h, Vector3.Back * r, pale, top, seam);

    private void Stem(Vector3 a, Vector3 b, float r, float top, float pale, float seam = 0)
    {
        var y = b - a;
        float length = y.Length();
        if (length < 0.0001f) return;
        var axis = y / length;
        var x = (MathF.Abs(axis.Y) > 0.9f ? Vector3.Back : Up).Cross(axis).Normalized() * r;
        Piece((a + b) * 0.5f, x, y, x.Cross(axis), pale, top, seam);
    }

    private static Vector3 Along(float turn)
    {
        var (s, c) = MathF.SinCos(turn);
        return new(s, 0, c);
    }

    private Vector3 Foot(float x, float z) =>
        new(x, _land.GroundAt(x, z) + Math.Max(0, _land.DepthAt(x, z) - 0.035f), z);

    private void Show(in Silt a, House b, int i, float blend, Vector3 eye)
    {
        var p = System.Numerics.Vector2.Lerp(a.Was, a.At, blend);
        var at = new Vector3(p.X, Mathf.Lerp(a.Before, a.Height, blend), p.Y);
        var front = Along(a.Facing);
        var right = Up.Cross(front);
        float time = a.Age + blend;
        float stride = Math.Clamp((a.At - a.Was).Length() * 12f, 0, 1);
        float swing = MathF.Sin(time * (a.Fright > 0 ? 1.87f : 1.11f) + i) * stride;
        float size = (0.84f + 0.058f * (i % 6)) * Math.Clamp(time * 0.098f, 0.04f, 1);
        var copy = (b.Repeats + i) % 3 == 0 || a.Fright > 0 ? Gesture.None : b.Copying;
        float phase = Math.Clamp((b.Echo - 0.03f * (i % 7)) * 1.24f, 0, 1);
        float reach = MathF.Sin(MathF.PI * phase);
        float bend = a.Fright > 0 ? 0.64f : copy switch
        {
            Gesture.Stamp => MathF.Max(0, 4 * phase - 2) * reach,
            Gesture.Draw => 1.2f * reach, Gesture.Pour => 0.65f * reach,
            _ => 0.15f * stride
        };
        float hop = copy switch
        {
            Gesture.Leap => 0.42f * reach * (2 - reach),
            Gesture.Stamp => 0.30f * Math.Max(0, MathF.Sin(5.9f * phase)),
            _ => 0
        };
        Vector3 step = at + Up * (size * (hop + MathF.Abs(swing) * 0.023f));
        var waist = step + Up * (size * (0.11f - 0.022f * bend));
        var chest = waist + (Up * (0.115f - 0.067f * bend) + front * (0.09f * bend)) * size;
        var head = chest + (Up * 0.042f + front * 0.011f) * size;
        float coat = b.Life switch { Life.Wells => 0.07f, Life.Mills => 0.38f, Life.Watch => 0.9f, _ => (i % 3) * 0.31f };
        // At this scale a hand is less than a pixel. Keep the headpiece,
        // moving coat, load and rhythm of the group all the way into the air.
        if (at.DistanceSquaredTo(eye) > 31 * 31)
        {
            Pot(step, 0.08f * size, 0.24f * size, 0.58f, coat);
            Pot(chest, 0.058f * size, 0.09f * size, 1.15f, 0.03f, copy == Gesture.None ? 0 : reach);
            Pot(foot: head + Up * (0.038f * size), r: (b.Life == Life.Reeds ? 0.115f : 0.064f) * size,
                h: (b.Life == Life.Watch ? 0.144f : 0.07f) * size, top: b.Life == Life.Wells ? 1.3f : 0.46f, pale: 0.9f);
            if (a.Carrying) Pot(waist - front * (size * 0.08f), size * 0.048f, size * 0.13f, 1.24f, 0.88f);
            return;
        }
        Stem(waist - Up * (0.05f * size), chest, size * 0.07f, 0.65f, coat);
        Pot(head - Up * (size * 0.036f), size * 0.059f, size * 0.097f, 0.88f, 0.01f);
        Pot(head + Up * (size * 0.012f), size * 0.058f, size * 0.017f, 1, 0.3f, 0.67f);
        var crown = head + Up * (0.046f * size);
        switch (b.Life)
        {
            case Life.Wells:
                Pot(crown, size * 0.045f, size * 0.081f, 1.63f, 0.91f);
                Pot(crown + Up * (size * 0.065f), size * 0.046f, size * 0.017f, 1, 0.02f);
                break;
            case Life.Mills:
                Stem(crown - right * (0.08f * size), crown + right * (0.08f * size), size * 0.041f, 1, 0.82f);
                break;
            case Life.Watch:
                var prong = (Up * 0.133f - front * 0.046f) * size;
                Stem(crown, crown + prong - right * (size * 0.04f), size * 0.021f, 0.34f, 0.78f);
                Stem(crown, crown + prong + right * (size * 0.04f), size * 0.021f, 0.34f, 0.78f);
                Pot(crown + prong * 0.72f, size * 0.02f, size * 0.032f, 1, 0.6f, 0.47f);
                break;
            default:
                Pot(crown, size * 0.104f, size * 0.05f, 0.31f, 0.69f);
                break;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var foot = step + (right * (side * 0.032f) + front * (swing * side * 0.071f)) * size;
            Stem(foot, waist + right * (0.018f * size * side), size * 0.021f, 0.75f, 0.05f);
            var shoulder = chest + right * (size * 0.053f * side);
            float lift = copy switch
            {
                Gesture.Pour => side == 1 ? 0.17f * reach : 0,
                Gesture.Draw => reach * (0.06f + phase * 0.11f),
                Gesture.Leap => 0.19f * reach,
                Gesture.Stamp => 0.2f * Math.Max(0, MathF.Sin(6.1f * phase)),
                _ => a.Carrying ? 0.088f : 0
            };
            var hand = shoulder + (Up * (lift - 0.093f) + front * (lift * 0.7f - side * swing * 0.057f) + right * (side * 0.028f)) * size;
            Stem(shoulder, hand, size * 0.019f, 0.84f, 0.67f);
            if (copy is Gesture.Pour or Gesture.Draw && lift > 0.04f)
                Pot(hand, size * 0.026f, size * 0.037f, 0.67f, 0.2f, 1.2f);
        }
        if (a.Carrying)
            Pot(chest - (front * 0.088f + Up * 0.09f) * size, size * 0.045f, size * 0.13f, 1.35f, 0.95f);
    }

    /// <summary>What they grow on their beds, in tufts of three. A wave goes over all of it now and then, it leans away from whoever walks through, and it does not stand in deep fluid.</summary>
    private void Plants(Groundwork works, float ticks, Vector3 eye)
    {
        Span<System.Numerics.Vector3> places = stackalloc System.Numerics.Vector3[Groundwork.Grown];
        _small = true;
        for (int i = works.Grows(places) - 1; i >= 0; i--)
        {
            float x = places[i].X, grown = places[i].Y, z = places[i].Z;
            if (!_land.Has(x, z)) continue;
            float ground = _land.GroundAt(x, z), deep = _land.DepthAt(x, z);
            if (!works.Bears(ground, deep)) continue;
            uint hash = (uint)(Mathf.FloorToInt(x * 37f) * 374761393 + Mathf.FloorToInt(z * 37f) * 668265263);
            hash = (hash ^ (hash >> 13)) * 1274126177;
            float own = (hash & 255) / 255f, tall = (0.55f + 0.45f * own) * (0.2f + 0.8f * grown) * (1f - deep / Groundwork.Sodden);
            float wave = MathF.Sin(ticks * 0.011f + 0.21f * x + 0.13f * z), turn = Mathf.Tau * (hash >> 8 & 255) / 255f;
            var foot = new Vector3(x + 0.2f * MathF.Sin(turn), ground - 0.05f, z + 0.2f * MathF.Cos(turn));
            Vector3 lean = new Vector3(0.24f, 0f, 0.15f) * (wave * wave * wave) + Vector3.Right * (0.03f * MathF.Sin(ticks * 0.031f + 6f * own));
            var off = new Vector3(foot.X - _feet.X, 0f, foot.Z - _feet.Z);
            if (off.LengthSquared() is > 0.0001f and < 1.2f and var near && MathF.Abs(_feet.Y - ground) < 1f) lean += off / MathF.Sqrt(near) * (1.1f - MathF.Sqrt(near));
            float r = Thin(foot, eye, 0.011f, 0.0006f), pale = 0.3f + 0.4f * own;
            // One of them bears something, and the others are leaves. Far away that one stands for all of it.
            Stem(foot, foot + (Up + lean).Normalized() * tall, r, 2.3f, pale);
            if (foot.DistanceSquaredTo(eye) > 31 * 31) continue;
            for (int k = -1; k <= 1; k += 2)
                Stem(foot, foot + (Up + lean + Along(turn + k * 1.25f) * (0.34f + 0.12f * own)).Normalized() * (tall * (0.72f + 0.1f * k)), 1.3f * r, 0.2f, pale + 0.14f);
        }
        _small = false;
    }

    private void Hoop(Vector3 middle, Vector3 across, Vector3 tall, float r, float pale, float seam = 0)
    {
        const int sides = 18;
        Vector3 last = middle + across;
        for (int i = 1; i <= sides; i++)
        {
            var (s, c) = MathF.SinCos(i * Mathf.Tau / sides);
            var next = middle + across * c + tall * s;
            Stem(last + (last - next) * 0.09f, next + (next - last) * 0.09f, r, 1, pale, seam);
            last = next;
        }
    }

    // Ease in the last course. On a change of life they take the old work
    // down before they raise the new. A loaded bank opens already standing.
    private struct Raising
    {
        public House? Owner;
        public Life Life;
        public float Time, Layers, Spin;
        public void Follow(House b, float time)
        {
            if (Owner != b)
            {
                (Owner, Life, Time, Layers, Spin) = (b, b.Life, time, b.Built, 0);
                return;
            }
            float dt = MathF.Max(0, time - Time);
            Time = time;
            if (Life != b.Life)
            {
                Layers = MathF.Max(0, Layers - dt * 7);
                if (Layers == 0) Life = b.Life;
            }
            else Layers = MathF.Min(b.Built, Layers + dt * 3);
            Spin = Mathf.PosMod(Spin + Math.Clamp(b.Current * 1.26f, 0, 3f) * dt, Mathf.Tau);
        }
    }

    private void Build(House b, float share, ref Raising raised)
    {
        float seconds = (b.Age + share) / 120f;
        raised.Follow(b, seconds);
        int n = (int)MathF.Ceiling(raised.Layers);
        if (n == 0) return;
        float last = Math.Max(0.004f, raised.Layers - n + 1);
        float pulse = b.Pulse;
        var at = Foot(b.Home.X, b.Home.Y);
        var along = Along(b.Turn);
        var right = Up.Cross(along);
        switch (raised.Life)
        {
            case Life.Wells:
                // A tower of lip to lip cups with a seam of water visible
                // through the unjoined sides. The salt rises before a draw.
                for (int j = 0; j < n; j++)
                {
                    float r = 0.51f - j * 0.033f;
                    var foot = at + Up * (0.39f * (j == n - 1 ? j - 1 + last : j));
                    Pot(foot, r * 0.85f, 0.16f, 0.54f, 0.07f);
                    Pot(foot + Up * 0.11f, r * 0.47f, 0.25f, 1.99f, 0.83f);
                    Pot(foot + Up * 0.33f, r, 0.055f, 1, 0.06f);
                    Pot(foot + Up * 0.373f, r * 0.75f, 0.055f, 1, 0.5f, 0.43f + pulse);
                    var outwards = Along(b.Turn + j * 2.4f);
                    var lip = foot + Up * 0.35f + outwards * (r + 0.28f);
                    Stem(foot + Up * 0.25f, lip, 0.1f, 0.42f, 0.72f);
                    float sways = MathF.Sin(seconds * 2.4f + j) * (0.035f + pulse * 0.12f);
                    Vector3 weight = lip + right * sways - Up * (0.12f + j * 0.14f);
                    Stem(lip, weight, 0.011f, 0.8f, 0.82f, 0.3f + pulse);
                    Pot(weight - Up * 0.09f, 0.059f, 0.17f, 0.37f, 0.02f);
                }
                break;
            case Life.Mills:
                // A free spindle driven by the stream and a train of scoops.
                var hub = at + Up * (0.32f + raised.Layers * 0.112f);
                float radius = raised.Layers * 0.12f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var end = hub + right * (side * 0.41f);
                    foreach (int sign in (ReadOnlySpan<int>)[-1, 1])
                        Stem(at + right * (0.52f * side) + along * (0.82f * sign), end, 0.16f, 0.62f, 0.77f);
                    Hoop(hub + right * (side * 0.19f), along * radius, Up * radius, 0.05f, 0.16f);
                }
                Stem(hub - right * 0.68f, hub + right * 0.68f, 0.125f, 1, 0.08f, pulse);
                for (int j = 0; j < n; j++)
                {
                    var (s, c) = MathF.SinCos(j * Mathf.Tau / Math.Max(1, raised.Layers) + raised.Spin);
                    Vector3 p = along * c + Up * s, tangent = Up * c - along * s;
                    var end = hub + p * radius;
                    Stem(hub, end, 0.046f, 1.26f, 0.52f);
                    Stem(end - tangent * 0.09f, end + tangent * 0.18f, 0.094f, 1.9f, 0.93f);
                    Stem(end + tangent * 0.17f, end + tangent * 0.19f, 0.13f, 1, 0.12f, s < 0 ? 0.7f + pulse : 0.02f);
                }
                break;
            case Life.Reeds:
                // Neighbouring bowls on unequal stilts, joined at the lip.
                var previous = at;
                for (int j = 0; j < n; j++)
                {
                    var here = at + Along(b.Turn + j * 2.4f) * (0.72f * MathF.Sqrt(j));
                    if (!_land.Has(here.X, here.Z)) continue;
                    var root = Foot(here.X, here.Z);
                    var dish = root + Up * (0.36f + j % 4 * 0.13f - (j == n - 1 ? 0.66f * (1 - last) : 0));
                    for (int s = 0; s < 3; s++)
                        Stem(root + Along(s * 2.09f) * 0.22f - Up * 0.15f, dish, 0.044f, 0.68f, 0.22f);
                    Pot(dish - Up * 0.11f, 0.19f, 0.25f, 1.92f, 0.08f);
                    Pot(dish + Up * 0.11f, 0.33f, 0.045f, 1, 0.22f, 0.6f + pulse);
                    Pot(dish + Up * 0.14f, 0.42f, 0.28f, 0.24f, 0.88f);
                    Stem(dish + Up * 0.3f, dish + Up * 0.63f + along * 0.12f, 0.047f, 0.3f, 0.01f);
                    if (j != 0) Stem(previous, dish, 0.031f, 0.8f, 0.58f);
                    previous = dish;
                }
                break;
            case Life.Watch:
                // One empty tilted sight on three spindles. A second circle
                // turns through the opening, with a drop that always hangs down.
                var fork = at + Up * (0.22f * raised.Layers);
                for (int j = 0; j < 3; j++)
                {
                    var baseAt = at + Along(b.Turn + 2.09f * j) * 0.65f;
                    Stem(Foot(baseAt.X, baseAt.Z) - Up * 0.18f, fork, 0.115f, 0.26f, 0.86f);
                }
                Pot(fork - Up * 0.15f, 0.21f, 0.32f, 0.55f, 0.03f);
                if (n < 4) break;
                float wide = raised.Layers * 0.099f;
                var axis = (Up + along * 0.42f).Normalized();
                var centre = fork + axis * wide;
                Hoop(centre, right * wide, axis * wide, 0.065f, 0.77f);
                var spin = right.Rotated(axis, seconds * 0.38f);
                Hoop(centre, spin * wide * 0.8f, axis * wide * 0.83f, 0.034f, 0.12f, 0.14f + pulse);
                Stem(centre + axis * wide, centre + axis * wide - Up * wide, 0.011f, 1, 1);
                Pot(centre + axis * wide - Up * (wide + 0.25f), 0.094f, 0.26f, 0.32f, 0.3f, 0.62f + pulse);
                break;
        }
    }
}
