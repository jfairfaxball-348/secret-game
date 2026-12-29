using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// A jug on four legs whose knees stand higher than its back. At the end of its neck there is no head. It drinks whatever lies on the ground, and sooner that than anything else. If there is
/// nothing, it picks at whoever carries some, and drinks what falls out of them.
///
/// What it teaches: what lies on the ground belongs to whoever gets there first. The fuller it is the slower, and brimful it breaks.
/// </summary>
public sealed partial class Ewer(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(Kind.Ewer, which, land, seen, fight, seed)
{
    /// <summary>How far from its middle it can drink.</summary>
    private const float Neck = 1.75f;

    private Vector2? _pool;
    private float _looks, _dry, _idle;
    private Vector3 _from;

    protected override void Think(Fray fray)
    {
        bool hunts = fray.Hunts(this, out Vector2 to, out float far), thirsty = Exchange.Weight < 0.93f;
        switch (Mood)
        {
            case Mood.Seeks:
                if ((_looks -= Dt) <= 0f) { _looks = 0.25f; _pool = thirsty ? Pool(Angry > 0f ? 4f : hunts ? 7f : 13f) : null; }
                float pool = _pool is { } p ? (p - new Vector2(Bulk.At.X, Bulk.At.Z)).Length() : 99f;
                if (hunts && far < 0.88f * Tuning.Reach && (Angry > 0f || pool > 4f || far < 1.8f) && Calm <= 0f && Aside(to) < 0.5f && fray.Lets(this)) { Gather(fray); Stand(); break; }
                if (pool < 90f && (!hunts || Angry <= 0f || pool < 2.5f))
                {
                    if (pool < Neck) { Become(Mood.Drinks); _dry = 0f; Stand(); break; }
                    Go(_pool!.Value - new Vector2(Bulk.At.X, Bulk.At.Z), 1f);
                }
                else if (hunts) Near(to, far);
                else Idle();
                break;
            case Mood.Drinks:
                Stand();
                Drinking = (Tip - Mouth()).Length() < 0.45f ? 0.5f : 0f;
                _dry = Drinking > 0f && Exchange.Came < 0.25f ? _dry + Dt : 0f;
                if (_dry > 0.35f || !thirsty || Since > 6f || _pool == null) { Become(Mood.Seeks); _looks = 0f; }
                else if (hunts && Angry > 0f && far < 2.4f && Calm <= 0f && fray.Lets(this)) Gather(fray);
                break;
            default:
                // Like a heron: straight there, and down.
                Blows(fray, 0.80f, at =>
                {
                    Vector3 off = at + new Vector3(0f, 0.85f, 0f) - Bulk.At;
                    var level = new Vector2(off.X, off.Z);
                    float away = level.Length();
                    if (away > 0.1f) { level *= Math.Clamp(away + 0.35f, 1.2f, Tuning.Reach) / away; }
                    return Bulk.At + new Vector3(level.X, Math.Clamp(off.Y, 0.2f, 2.3f), level.Y);
                });
                if (Mood != Mood.Strikes || Since == 0f) _from = Tip;
                break;
        }
        if (Mood != Mood.Seeks || hunts || _pool != null) _idle = 0f;
    }

    /// <summary>It comes near enough to strike, and if it is not its turn, goes round whoever it is about.</summary>
    private void Near(Vector2 to, float far)
    {
        float keeps = Calm > 0f ? 4.2f : 0.7f * Tuning.Reach;
        Vector2 way = to / MathF.Max(far, 0.1f), round = new Vector2(way.Y, -way.X) * (Which % 2 == 0 ? 1f : -1f);
        if (far > keeps + 0.5f) Go(way, 1f, way);
        else if (far < keeps - 1.2f) Go(-way + 0.6f * round, 0.8f, way);
        else Go(round + 0.3f * (far - keeps) * way, 0.45f, way);
    }

    /// <summary>With nothing to do it goes home, and lies down there.</summary>
    private void Idle()
    {
        _idle += Dt;
        var home = new Vector2(Home.X - Bulk.At.X, Home.Z - Bulk.At.Z);
        if (_idle < 3f) Stand();
        else if (home.Length() > 1.5f && _idle < 30f) Go(home, 0.5f);
        else { _idle = 0f; LieDown(); }
    }

    /// <summary>The best place to drink within so many metres, if there is any.</summary>
    private Vector2? Pool(float within)
    {
        Vector2? best = null;
        float most = 0.10f, turn = Rng.Range(0f, MathF.Tau);
        for (int i = 0; i < 40; i++)
        {
            // Evenly over the circle, and different ones each time.
            float r = within * MathF.Sqrt((i + 0.5f) / 40f);
            var (sin, cos) = MathF.SinCos(turn + i * 2.39996f);
            float x = Bulk.At.X + r * cos, z = Bulk.At.Z + r * sin;
            if (!Ground.Land.Has(x, z) || MathF.Abs(Ground.Land.GroundAt(x, z) - Bulk.At.Y) > 2.5f) continue;
            float good = MathF.Min(Ground.Land.DepthAt(x, z), 0.8f) * (1f - 0.75f * r / within);
            if (good > most) (most, best) = (good, new Vector2(x, z));
        }
        // It does not change its mind for a little more.
        if (best != null && _pool is { } had && Ground.Land.DepthAt(had.X, had.Y) > 0.12f && (had - new Vector2(Bulk.At.X, Bulk.At.Z)).Length() < within) return had;
        return best;
    }

    /// <summary>Where it drinks.</summary>
    private Vector3 Mouth()
    {
        var at = new Vector2(Bulk.At.X, Bulk.At.Z);
        Vector2 to = (_pool ?? at + Bulk.Ahead) - at;
        float far = to.Length();
        to = far > 0.05f ? to * (Math.Clamp(far, 0.9f, Neck) / far) : Bulk.Ahead * 0.9f;
        return new Vector3(at.X + to.X, Floor(new Vector3(at.X + to.X, 0f, at.Y + to.Y)) + 0.08f, at.Y + to.Y);
    }

    /// <summary>How high its neck begins. It sags as it fills.</summary>
    public float Back => 1.28f - 0.30f * Weight;

    protected override void Hold(float dt)
    {
        Vector3 at = Bulk.At, ahead = Ahead3;
        float sway = MathF.Sin(Since * 2.1f + Which);
        switch (Mood)
        {
            case Mood.Sleeps: Lead(at + ahead * 0.55f + new Vector3(0f, 0.12f, 0f), 0.4f, dt); break;
            case Mood.Drinks: Lead(Mouth(), 0.09f, dt); break;
            case Mood.Gathers:
                float t = Tell, shakes = 0.03f * MathF.Sin(Since * 70f) * Smooth(0.6f, 1f, t);
                Lead(at - ahead * (0.25f + 0.35f * t) + new Vector3(ahead.Z * shakes, 2.15f + 0.45f * t, -ahead.X * shakes), 0.10f, dt);
                _from = Tip;
                break;
            case Mood.Strikes:
                float s = Math.Clamp(Since / Flying, 0f, 1f);
                Tip = Vector3.Lerp(_from, Aimed, s * s * (1.7f - 0.7f * s)) + new Vector3(0f, 0.35f * MathF.Sin(MathF.PI * s), 0f);
                break;
            case Mood.Rests:
                if (Since < 0.45f * Tuning.Rests.At(Weight)) Lead(Aimed with { Y = Floor(Aimed) + 0.15f }, 0.05f, dt);
                else Lead(at + ahead * 1.0f + new Vector3(0f, 1.3f, 0f), 0.16f, dt);
                break;
            case Mood.Reels or Mood.Open: Lead(at + ahead * (0.7f + 0.3f * MathF.Sin(Since * 9f)) + new Vector3(ahead.Z * 0.5f * MathF.Sin(Since * 7f), Mood == Mood.Open ? 0.35f : 1.2f, -ahead.X * 0.5f * MathF.Sin(Since * 7f)), 0.07f, dt); break;
            case Mood.Adrift or Mood.Cast: Lead(at + ahead * 0.55f + new Vector3(0.1f * sway, -0.55f, 0.1f * sway), 0.15f, dt); break;
            default: Lead(at + ahead * (0.95f + 0.08f * sway) + new Vector3(0f, 1.95f - 0.35f * Weight + 0.06f * sway, 0f), 0.12f, dt); break;
        }
        Size = 0.34f;
    }
}
