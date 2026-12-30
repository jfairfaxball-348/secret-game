using System;
using Godot;
using SecretGame.Core.Figure;
using SecretGame.Core.Look;
using SecretGame.Game.World;
using Joint = SecretGame.Core.Figure.Joint;

namespace SecretGame.Game.Play;

public sealed partial class Player
{
    private Figurine _loose = null!;
    private FallField.Many _thread = null!;
    private readonly Pose _rest = Build.Default.Rest();

    private void PrepareFittings(Heavens heavens)
    {
        AddChild(_loose = new Figurine(_figure, heavens, _view));
        _loose.Unworn();
        var look = new ShaderMaterial { Shader = Shaders.Load("res://shaders/fall.gdshader") };
        heavens.Dress(look);
        _thread = new FallField.Many(this, look, 140, new SphereMesh { Radius = 1, Height = 2, RadialSegments = 9, Rings = 6 });
        _thread.Put(Vector3.Zero, Vector3.One, 0, 0, 3);
        _thread.Send();
    }

    // An end hanging in the rain. No separate picture for the find. It is
    // the thing itself, already at the angle it will have at the wrist.
    private void FittingsAt()
    {
        Piece piece = _who.Find.Piece;
        bool here = piece != Piece.None && !_fray.Origin.Alone;
        _loose.Visible = here;
        bool caught = _who.Last != Piece.None && _who.SinceFit < 72;
        bool stretched = _who.Pull > 0 || _who.Knot.HasValue;
        _thread.View.Visible = here || caught || stretched;
        if (!_thread.View.Visible) return;
        float time = Body.Steps * Body.StepSeconds;
        Vector3 hand = _drawn[Joint.FingersR].Out(), heart = _drawn[Joint.Waist].Out();
        if (here)
        {
            Slot slot = Patina.Place(piece);
            float t = Math.Abs(_who.Choice) / (float)Core.Play.Somebody.Hold;
            float scale = (slot == Slot.Back ? 1.07f : 3.2f) * (1f - t * 0.58f);
            var basis = new Basis(Vector3.Up, 0.62f * time) * Basis.FromScale(Vector3.One * scale);
            var foot = Over(_who.Find.At);
            Vector3 middle = foot + Vector3.Up * (1.45f + 0.09f * MathF.Sin(2.1f * time));
            middle = middle.Lerp(_who.Choice < 0 ? heart : hand, t * t);
            _loose.Dress(new Patina((ulong)piece << (20 + 6 * (int)slot)));
            _loose.Transform = new Transform3D(basis, middle - basis * Fittings.Centre(_rest, slot).Out());
            for (int i = 0; i < 44; i++)
            {
                float u = Mathf.PosMod(i / 44f + time * 0.28f, 1f);
                float a = time + u * 3.9f, r = 0.34f * u * u;
                float size = 0.052f * (1f - u * u) * (1 - t);
                Vector3 p = middle + new Vector3(r * MathF.Cos(a), 7.4f * u, r * MathF.Sin(a));
                _thread.Put(p, new(size, size * 2.7f, size), a, u, i % 7 == 0 ? 1 : 3);
            }
            for (int i = 0; i < 14; i++)
            {
                float u = Mathf.PosMod(i / 14f + time * 0.58f, 1f);
                float size = (1 - t) * 0.041f * (1 - 0.74f * u);
                _thread.Put(middle.Lerp(foot, u * u), new(size, size * 1.9f, size), 0, u, 3);
            }
        }
        if (caught)
        {
            float t = _who.SinceFit / 72f;
            var to = _who.Absorbed ? heart : Patina.Place(_who.Last) switch
            {
                Slot.Hand => hand, Slot.Back => _drawn[Joint.Neck].Out(), _ => _drawn[Joint.HipL].Out()
            };
            for (int i = 0; i < 26; i++)
            {
                float a = t * 6 + i * 2.4f, r = (1 - t) * (_who.Absorbed ? 0.4f : 0.19f);
                Vector3 p = to + r * new Vector3(MathF.Cos(a), i / 13f - 1, MathF.Sin(a));
                _thread.Put(p, Vector3.One * ((1 - t) * 0.041f), a, t, 3);
            }
        }
        if (stretched)
        {
            var end = (_who.Knot ?? _who.Taut).Out();
            _thread.Put(end, new(0.10f, 0.23f, 0.10f), time, 0, 3);
            for (int i = 1; i <= 50; i++)
            {
                float u = i / 51f;
                Vector3 p = hand.Lerp(end, u) - Vector3.Up * (u * (1 - u) * (_who.Knot.HasValue ? 1.3f : 0.38f));
                _thread.Put(p, Vector3.One * (0.025f + 0.009f * MathF.Sin(15 * time + u * 13)), u, u, 3);
            }
        }
        _thread.Send();
    }
}
