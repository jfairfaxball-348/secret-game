using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>Something that has changed on a land while nobody was there.</summary>
/// <param name="House">Who has done it, by number.</param>
/// <param name="At">Where it is, on the ground.</param>
/// <param name="Wide">How far it reaches from there, in metres.</param>
/// <param name="Worth">How much there is to see in it. People where nobody has lived before are 1.</param>
public readonly record struct Sight(int House, Vector3 At, float Wide, float Worth);

/// <summary>
/// Somebody has been away, and before anything else the eye rests on what has changed most since: from close by, with a clear view, as it was when they left. Then all the time in between goes by there in
/// a few moments. After that it comes round to whoever is played, who stands where they always stood. Whoever presses anything is there at once, and whoever does nothing soon after.
///
/// Steps with the body, 120 times a second.
/// </summary>
public sealed class Greeting
{
    /// <summary>For how long it looks, at most and at least, and how long it takes to come back, if nobody does anything and if somebody does, in seconds.</summary>
    public const float Looks = 3.5f, Glances = 2.2f, Comes = 1.2f, Hurries = 0.5f;
    /// <summary>When the time in between begins to go by faster, and how long before it turns away that has caught up.</summary>
    private const float Begins = 0.5f, Rests = 0.3f;
    /// <summary>Whatever is worth less than this is not shown.</summary>
    public const float Least = 0.12f;
    private const float Dt = Body.StepSeconds, Degree = MathF.PI / 180f;
    /// <summary>How wide it sees, and how far it goes round meanwhile, in all.</summary>
    private const float Wide = 37f, Round = 13f * Degree;

    public Sight Sight { get; }
    private readonly float _yaw, _pitch, _far;
    private float _time, _share, _looks = Looks;
    private bool _hurries;

    public bool Over => _share >= 1f;
    /// <summary>How much of the time in between should have gone by now, 0 to 1. It goes slowly at first and at the end, and all of it is over at once for somebody in a hurry.</summary>
    public float Gone => _hurries ? 1f : Through is var t ? t * t * (3f - 2f * t) : 0f;
    /// <summary>How fast the time in between goes by just now, 0 to 1. It can be heard.</summary>
    public float Rush => _hurries ? 1f - Back : Through is var t ? 4f * t * (1f - t) : 0f;
    private float Through => Math.Clamp((_time - Begins) / (_looks - Rests - Begins), 0f, 1f);
    /// <summary>How much of the way back is behind it, 0 to 1.</summary>
    public float Back => Math.Clamp(_share, 0f, 1f);

    private Greeting(Sight sight, float yaw, float pitch, float far) => (Sight, _yaw, _pitch, _far) = (sight, yaw, pitch, far);

    /// <summary>Everything took long until now, and whoever waits wants to be there in so many seconds. So it does not look for as long, but never shorter than it takes to see what it is.</summary>
    public void Within(float seconds) => _looks = Math.Clamp(seconds - Comes, Glances, Looks);

    /// <summary>Of everything that has changed, the best that there is a clear view of from somewhere, or null.</summary>
    /// <param name="before">The land as it was, and as it is now.</param>
    /// <param name="yaw">Which way the eye looks later on, in radians from z towards x.</param>
    /// <param name="sun">Towards the light.</param>
    public static Greeting? Of(SeenLand before, SeenLand land, IEnumerable<Sight> sights, Vector3 feet, float yaw, Vector3 sun)
    {
        // What lies far away has to be worth the way.
        float Worth(Sight s) => s.Worth * (1.2f - MathF.Min(Vector3.Distance(s.At, feet), 110f) / 110f);
        foreach (Sight s in sights.Where(s => s.Worth >= Least).OrderByDescending(Worth))
        {
            Greeting? best = null;
            float most = 0f, far = Math.Clamp(6.5f + 1.35f * s.Wide, 11f, 21f), light = MathF.Atan2(sun.X, sun.Z);
            foreach (float pitch in (ReadOnlySpan<float>)[19f, 27f, 36f, 46f])
                for (int k = 0; k < 24; k++)
                {
                    float turn = k * MathF.Tau / 24f;
                    var one = new Greeting(s, turn, pitch * Degree, far);
                    if (!one.Sees(land, -0.5f) || !one.Sees(land, 0.5f) || !one.Sees(before, -0.5f)) continue;
                    float worth = 3f * one.Open(land, before);
                    // Not far round from where it looks afterwards, with the light from the side, rather from below than from above, and with whoever is played somewhere behind it.
                    worth += 0.45f * MathF.Cos(turn - yaw) + 0.3f * MathF.Abs(MathF.Sin(turn - light)) - 0.012f * pitch;
                    Vector2 to = new(feet.X - s.At.X, feet.Z - s.At.Z);
                    if (to.Length() > 2f && Vector2.Dot(Vector2.Normalize(to), new(MathF.Sin(turn), MathF.Cos(turn))) > 0.8f) worth += 0.35f;
                    if (worth > most) (most, best) = (worth, one);
                }
            if (best != null) return best;
        }
        return null;
    }

    /// <summary>How much of it can be seen, 0 to 1: all of what has changed, and nothing big right in front of it anywhere in the picture.</summary>
    private float Open(SeenLand land, SeenLand before)
    {
        Vector3 eye = Eye(0f), ahead = Vector3.Normalize(Middle - eye), side = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY)), up = Vector3.Cross(side, ahead);
        int all = 0, clear = 0;
        for (int i = -2; i <= 2; i++)
            for (int k = -1; k <= 1; k++)
            {
                Vector3 p = Sight.At + side * (0.4f * i * Sight.Wide) + new Vector3(ahead.X, 0f, ahead.Z) * (0.6f * k * Sight.Wide);
                all++;
                if (land.Has(p.X, p.Z) && land.ClearTo(eye, p with { Y = land.GroundAt(p.X, p.Z) + land.DepthAt(p.X, p.Z) + 0.4f })) clear++;
            }
        float tall = MathF.Tan(0.5f * Wide * Degree);
        for (int i = -3; i <= 3; i++)
            for (int k = -2; k <= 1; k++)
            {
                Vector3 to = eye + (ahead + side * (0.3f * i * 16f / 9f * tall) + up * (0.42f * k * tall)) * (0.62f * _far);
                all++;
                if (land.ClearTo(eye, to) && before.ClearTo(eye, to)) clear++;
            }
        return (float)clear / all;
    }

    private Vector3 Middle => Sight.At + new Vector3(0f, 0.9f, 0f);

    /// <param name="when">-0.5 when it begins, and 0.5 when it goes.</param>
    private Vector3 Eye(float when)
    {
        float turn = _yaw + Round * when, far = _far * (1f - 0.1f * when);
        return Middle - new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn)) * (far * MathF.Cos(_pitch)) + new Vector3(0f, far * MathF.Sin(_pitch), 0f);
    }

    private bool Sees(SeenLand land, float when)
    {
        Vector3 eye = Eye(when);
        return (!land.Has(eye.X, eye.Z) || eye.Y > land.GroundAt(eye.X, eye.Z) + land.DepthAt(eye.X, eye.Z) + 1.5f) && land.ClearTo(eye, Middle + new Vector3(0f, 0.3f, 0f));
    }

    /// <param name="wish">What whoever is played is told to do meanwhile. They do it.</param>
    /// <param name="nudge">And the eye.</param>
    public void Step(in Wish wish, Vector2 nudge)
    {
        _hurries |= wish.Move.LengthSquared() > 0.04f || wish.Pressed != Deeds.None || wish.Pour > 0.2f || wish.Draw > 0.2f || nudge.LengthSquared() > 0.25f;
        _time += Dt;
        if (_hurries || _time >= _looks) _share += Dt / (_hurries ? Hurries : Comes);
    }

    /// <summary>Where it looks from now, and what at, and how wide, if it would look on like that otherwise.</summary>
    /// <param name="ahead">What share of the next step is over.</param>
    public (Vector3 Eye, Vector3 Target, float Fov) Look(SeenLand land, Vector3 eye, Vector3 target, float fov, float ahead)
    {
        float when = MathF.Min((_time + ahead * Dt) / _looks, 1f) - 0.5f, s = Math.Clamp(_share, 0f, 1f);
        s = s * s * s * (s * (6f * s - 15f) + 10f);
        // In a low arc, and never through a hill.
        Vector3 from = Eye(when), at = Vector3.Lerp(from, eye, s);
        at.Y += 4f * s * (1f - s) * MathF.Min(0.16f * Vector3.Distance(from, eye), 7f);
        if (s < 1f && land.Has(at.X, at.Z)) at.Y = MathF.Max(at.Y, land.GroundAt(at.X, at.Z) + land.DepthAt(at.X, at.Z) + 1f * MathF.Min(1f, 4f * (1f - s)));
        return (at, Vector3.Lerp(Middle, target, s), Wide + (fov - Wide) * s);
    }
}
