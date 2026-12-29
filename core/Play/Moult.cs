using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// The empty skin of somebody, hanging upside down from a thread, with pieces missing. It is almost not there, and wants to be something. It comes from above, puts its arms round whoever has
/// weight, and takes some.
///
/// What it teaches: weight can be given. A blow only wafts it aside, but with something in it, it comes down, has to walk on its hands, and can be struck like anybody else.
/// </summary>
public sealed partial class Moult(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(Kind.Moult, which, land, seen, fight, seed)
{
    /// <summary>As light as that it hangs, and with more it is on the ground.</summary>
    private const float Hangs = 0.16f;

    private Vector3 _from;
    private float _idle, _wafted;
    private bool _down;

    /// <summary>Whether it has to walk.</summary>
    public bool Down => _down;

    protected override void Think(Fray fray)
    {
        bool hunts = fray.Hunts(this, out Vector2 to, out float far);
        _down = Exchange.Weight > (_down ? Hangs - 0.05f : Hangs);
        _wafted = MathF.Max(0f, _wafted - Dt);
        switch (Mood)
        {
            case Mood.Seeks:
                if (hunts && Calm <= 0f && _wafted <= 0f && far < (_down ? 0.7f : 1.25f) * Tuning.Reach && fray.Lets(this)) { Gather(fray); Hover(default, 2.2f); break; }
                if (!hunts) { Idle(); break; }
                _idle = 0f;
                Vector2 way = to / MathF.Max(far, 0.1f), round = new Vector2(way.Y, -way.X) * (Which % 2 == 0 ? 1f : -1f);
                Bulk.Turn(way, Tuning.Turns.At(Weight));
                float keeps = Calm > 0f ? (_down ? 3f : 5f) : _down ? 1.5f : 3.2f, share = _wafted > 0f ? 0f : 1f;
                // Whoever is down in a gorge is not waited for up at its edge, right before the eye. It comes down to them.
                if (Bulk.Floor - fray.Who.Body.At.Y > 2f) keeps *= 0.35f;
                Vector2 goes = way * Math.Clamp((far - keeps) * 0.8f, -0.8f, 1f) + round * (0.45f * MathF.Sin(Since * 0.9f + Which) + 0.35f);
                Hover(goes * share, 1.25f + 0.35f * MathF.Sin(Since * 1.4f + 2f * Which));
                break;
            case Mood.Gathers:
                Vector3 at = Soon(fray, MathF.Max(Gathering - Since, 0f) + 0.5f * Flying);
                // Not after somebody who has just fallen over the edge: to where they were.
                if (Since < 0.82f * Gathering && !fray.Dropped)
                {
                    Bulk.Turn(new Vector2(at.X - Bulk.At.X, at.Z - Bulk.At.Z), Tuning.Turns.At(Weight));
                    // Right through them.
                    var off = new Vector2(at.X - Bulk.At.X, at.Z - Bulk.At.Z);
                    float away = MathF.Max(off.Length(), 0.2f);
                    off *= MathF.Min(away + 0.9f, Tuning.Reach + 2.5f) / away;
                    Aimed = new Vector3(Bulk.At.X + off.X, at.Y + 0.15f, Bulk.At.Z + off.Y);
                }
                // Back and up first, like anything that hangs from a line and is about to swing.
                Hover(Since < 0.75f * Gathering ? -0.30f * Bulk.Ahead : default, 2.9f);
                _from = Bulk.At;
                if (Since >= Gathering) Become(Mood.Strikes);
                break;
            case Mood.Strikes:
                float all = Flying, t = Math.Clamp(Since / all, 0f, 1f);
                Vector3 way3 = (Aimed - _from) / all * (1.35f - 0.7f * t);
                Bulk.Shove(way3 - Bulk.Speed);
                Bulk.Step(new Vector2(way3.X, way3.Z), _down ? null : MathF.Max(0.2f, Bulk.At.Y - Bulk.Floor), 200f, Weight, Ground);
                if (Since >= all) Become(Mood.Rests);
                break;
            default:
                Hover(-0.3f * Bulk.Ahead, 1.5f);
                if (Since >= Tuning.Rests.At(Weight)) { Become(Mood.Seeks); Calm = Rng.Range(0.3f, 1.1f); }
                break;
        }
    }

    /// <summary>Goes along as it can: in the air as long as there is nothing in it.</summary>
    private void Hover(Vector2 goes, float high)
    {
        float quick = Tuning.Walks.At(Weight);
        if (_down) Go(goes, MathF.Min(goes.Length(), 1f), Bulk.Ahead);
        else Bulk.Step(goes * quick, high, _wafted > 0f ? 5f : 12f, 0f, Ground);
    }

    private void Idle()
    {
        _idle += Dt;
        var home = new Vector2(Home.X - Bulk.At.X, Home.Z - Bulk.At.Z);
        if (_idle > 6f && home.Length() < 2f) { _idle = 0f; LieDown(); return; }
        Hover(_idle < 2f || home.Length() < 1f ? default : Vector2.Normalize(home) * 0.35f, 1.3f);
        Bulk.Turn(home, 1f);
    }

    /// <summary>The air of a blow takes it along.</summary>
    internal void Waft(Vector3 way, float fast)
    {
        Bulk.Shove(way * fast + new Vector3(0f, 1.5f, 0f) - 0.5f * Bulk.Speed);
        _wafted = 0.7f;
        if (Mood is Mood.Gathers or Mood.Strikes or Mood.Rests) { Become(Mood.Seeks); Calm = MathF.Max(Calm, 0.5f); }
    }

    protected override void Hold(float dt)
    {
        // Its hands are the lowest of it.
        Lead(Bulk.At + new Vector3(0f, 0.7f, 0f), 0.02f, dt);
        Size = 0.72f;
    }
}
