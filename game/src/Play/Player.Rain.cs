using System;
using Godot;
using SecretGame.Core.Play;
using SecretGame.Core.Figure;
using SecretGame.Core.Bots;
using SecretGame.Game.World;
using Num2 = System.Numerics.Vector2;

namespace SecretGame.Game.Play;

public sealed partial class Player
{
    private FallField.Many? _rain;

    private void Clouds(Heavens heavens)
    {
        var look = new ShaderMaterial { Shader = Shaders.Load("res://shaders/fall.gdshader") };
        heavens.Dress(look);
        _rain = new FallField.Many(this, look, 360, new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 9, Rings = 6 });
        _rain.Put(Vector3.Zero, Vector3.One, 0, 0, 3);
        _rain.Send();
    }

    private Vector3 Over(Num2 at)
    {
        var seen = _view.Seen;
        return new(at.X, seen.GroundAt(at.X, at.Y) + seen.DepthAt(at.X, at.Y), at.Y);
    }

    // Only offer the staged observer something that falls inside this picture.
    // Sample a ray to reject a bank or a hanging pot in front of it. The bot
    // sees neither the occluders nor any point that failed these tests.
    private Num2? VisibleOffset(Vector3 point)
    {
        if (!_camera.IsPositionInFrustum(point)) return null;
        Vector3 eye = _camera.Position;
        var seen = _view.Seen;
        int n = Mathf.CeilToInt(eye.DistanceTo(point) / 0.45f);
        for (int i = 1; i < n; i++)
        {
            var p = eye.Lerp(point, i / (float)n);
            if (seen.Has(p.X, p.Z) && p.Y < seen.GroundAt(p.X, p.Z) + seen.DepthAt(p.X, p.Z)) return null;
            for (int k = 0; k < seen.Sinkers; k++)
            {
                var pot = seen.SinkerAt(k);
                if (pot.Gone || p.Y < pot.At.Y || p.Y > pot.Top) continue;
                float x = p.X - pot.At.X, z = p.Z - pot.At.Z;
                if (x*x + z*z < pot.Radius * pot.Radius) return null;
            }
        }
        var delta = new Num2(point.X - _drawn[Core.Figure.Joint.Pelvis].X, point.Z - _drawn[Core.Figure.Joint.Pelvis].Z);
        return new Num2(MathF.Round(Num2.Dot(delta, Eye.Right) * 0.5f), MathF.Round(Num2.Dot(delta, Eye.Ahead) * 0.5f));
    }

    public Wish Follow(Stranger bot)
    {
        Origin o = _fray.Origin;
        Num2? drops = null, ring = null;
        if (_rain?.View.Visible == true && o.Left > 0f)
        {
            drops = VisibleOffset(Over(o.Trickle) + Vector3.Up * 0.8f);
            ring = VisibleOffset(Over(o.High) + Vector3.Up * (1.4f + 8.7f * MathF.Cbrt(o.Left)));
        }
        bool up = false;
        foreach (var foe in _fray.Foes)
            if (foe.Awake && foe.Up > 0.45f && VisibleOffset(foe.Middle.Out()) != null) up = true;
        Wish wish = bot.Try(new(_hints.VisibleAct, Body.OnGround, Mathf.RoundToInt(Body.Weight * 5f), drops, ring, up));
        return wish with { Move = Eye.Meant(wish.Move) };
    }

    private void Rain()
    {
        Origin o = _fray.Origin;
        if (_rain == null) return;
        _rain.View.Visible = o.Quiet;
        if (!o.Quiet) return;

        float t = o.Time;
        Vector3 high = Over(o.High), low = Over(o.Trickle);
        float full = MathF.Cbrt(o.Left);
        Vector3 well = high + Vector3.Up * (1.4f + full * 8.7f);
        // A hanging mouth is all that is left of a great vessel. It tips as it
        // empties. Look through it at the sky from directly underneath.
        for (int i = 0; i < 84; i++)
        {
            float f = i / 84f, a = f * MathF.Tau + t * 0.12f;
            float radius = (3.7f + 0.28f * MathF.Sin(a * 4f + t)) * full;
            var ring = new Vector3(radius * MathF.Cos(a), radius * 0.48f * MathF.Sin(a + 0.43f), radius * MathF.Sin(a));
            float width = 0.36f * full * (0.72f + 0.32f * MathF.Sin(3f * a - 2.3f * t));
            _rain.Put(well + ring, new Vector3(width, width * 1.36f, width), a, f, 3);
            if (i % 3 != 0) continue;
            float h = (1.55f + 1.08f * MathF.Sin(49f * f)) * full;
            _rain.Put(well + ring + Vector3.Up * h, new(0.47f * full, h, 0.45f * full), a, f, 1);
        }
        // The heavier, lower lip feeds the spring at the summit. Its other
        // strand beads up and blows out over the bank.
        for (int i = 0; i < 128; i++)
        {
            float f = Mathf.PosMod(i / 128f + t * 0.19f, 1f);
            float r = 3.6f * full * (1 - f);
            float a = f * 3.3f - 1.93f;
            Vector3 p = well.Lerp(high, f * f) + new Vector3(r * MathF.Cos(a), -r * 0.48f, r * MathF.Sin(a));
            float width = (0.085f + 0.07f * MathF.Sin((f - t * 0.18f) * 24)) * full;
            _rain.Put(p, new(width, 1.7f * width, width), a, f, 3);
        }

        float beat = Mathf.SmoothStep(0.1f, 0.72f, o.Beat) * (1f - Mathf.SmoothStep(3.2f, 4.5f, o.Beat));
        Vector3 breeze = (well - low).LimitLength(6f);
        for (int i = 0; i < 64; i++)
        {
            float f = Mathf.PosMod(i / 64f - t * 0.58f, 1f);
            float a = t * 1.33f + f * 8f;
            float r = (0.15f + f * 0.63f) * (0.65f + o.Swell);
            Vector3 point = low + new Vector3(r * MathF.Cos(a), f * 7.2f, r * MathF.Sin(a)) + breeze * (f * f);
            float s = (0.025f + 0.045f * beat + 0.05f * o.Swell) * (1f - f * f) * (1f + 0.43f * MathF.Sin(i * 0.28f));
            _rain.Put(point, new(s, s * 1.86f, s), a, f, 3);
        }
        _rain.Send();
    }
}
