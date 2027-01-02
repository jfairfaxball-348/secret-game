using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// A long pole with a bowl at one end and a stone at the other, on three thin legs. It fetches what lies on the ground and slings it, from far away. What it throws goes the way all weight goes
/// here: to whatever is heavy. And it does not knock anything out of anybody. It gives.
///
/// What it teaches: having more is not better. Whoever is full draws all of it, and brimful breaks. One can take it out of the air, and one can give it back: with too much in the bowl it
/// tips over.
/// </summary>
public sealed partial class Ladle(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(Kind.Ladle, which, land, seen, fight, seed)
{
    /// <summary>How far from its middle the bowl gets when it dips, where the pole turns, and how hard things fall that it has thrown.</summary>
    private const float Dips = 2.9f;
    public const float Pivot = 2.25f;
    private const float Falls = 21f, Least = 4f, Serving = 6.5f;
    /// <summary>With more in it than this it is top-heavy.</summary>
    private const float Tips = 0.93f;

    private Vector2? _pool;
    private Vector3 _shot, _speed;
    private float _looks, _dry, _idle, _load, _for = 0.8f, _vaults;
    private bool _flies;

    /// <summary>What it has thrown, as long as that flies, and how much that is, in m³.</summary>
    public Vector3 Shot => _shot;
    public bool Slung => _flies;
    public float Load => _load;
    /// <summary>How fast that goes, and where to.</summary>
    public Vector3 Goes => _speed;
    /// <summary>How long that is on its way, in seconds.</summary>
    public float Flight => _for;

    /// <summary>It is in the air because it has pushed itself off with its pole.</summary>
    public bool Vaults => _vaults > Fight.Vaults - 1.1f && !Bulk.OnGround && Mood == Mood.Seeks;

    protected override float Flying => _for;

    protected override void Think(Fray fray)
    {
        bool hunts = fray.Hunts(this, out Vector2 to, out float far);
        _vaults = MathF.Max(0f, _vaults - Dt);
        if (Exchange.Weight > Tips && Mood is not Mood.Strikes)
        {
            // All of it goes over its own feet.
            Cheated();
            Exchange.Lose(0.55f * Exchange.Content, At + Ahead3 * 1.6f + new Vector3(0f, 1.2f, 0f), Ahead3 * 2.5f, 1.3f);
            fray.Tell(What.Cheated, Which, Fray.Nobody, At + Ahead3 * 1.6f + Vector3.UnitY, Vector3.UnitY, 0.7f, 0f);
            return;
        }
        switch (Mood)
        {
            case Mood.Seeks:
                if (!Bulk.OnGround) { Stand(); break; }
                if (hunts && far < Fight.Shy && _vaults <= 0f && Weight < 0.85f && Vault(-to / MathF.Max(far, 0.1f))) break;
                bool thirsty = Exchange.Content < (_pool != null ? 0.62f * Tuning.Holds : Least + 1.5f);
                if ((_looks -= Dt) <= 0f) { _looks = 0.4f; _pool = thirsty ? Pool(hunts ? 16f : 9f) : null; }
                float pool = _pool is { } p ? (p - new Vector2(Bulk.At.X, Bulk.At.Z)).Length() : 99f;
                Vector2 way = to / MathF.Max(far, 0.1f);
                if (hunts && Exchange.Content > Least && far < Tuning.Reach && Calm <= 0f && Aside(to) < 0.35f && fray.Lets(this)) { Gather(fray); Stand(); break; }
                if (pool < 90f)
                {
                    if (pool < Dips) { Become(Mood.Drinks); _dry = 0f; Stand(); break; }
                    Go(_pool!.Value - new Vector2(Bulk.At.X, Bulk.At.Z), 1f);
                }
                else if (hunts) Near(way, far);
                else Idle();
                break;
            case Mood.Drinks:
                Stand();
                if (_pool is { } at) Bulk.Turn(at - new Vector2(Bulk.At.X, Bulk.At.Z), Tuning.Turns.At(Weight));
                Drinking = (Tip - Bowl()).Length() < 0.5f ? 0.55f : 0f;
                _dry = Drinking > 0f && Exchange.Came < 0.25f ? _dry + Dt : 0f;
                if (_dry > 0.35f || Exchange.Weight > 0.62f || Since > 4f || _pool == null) { Become(Mood.Seeks); (_looks, _pool) = (0.4f, null); }
                break;
            case Mood.Gathers:
                Stand();
                Vector3 there = Soon(fray, MathF.Max(Gathering - Since, 0f) + 0.9f * _for);
                _for = Math.Clamp(far / 15f, 0.55f, 1.2f);
                if (Tell < 0.85f) { Bulk.Turn(new Vector2(there.X - Bulk.At.X, there.Z - Bulk.At.Z), Tuning.Turns.At(Weight)); Aimed = there + new Vector3(0f, 0.9f, 0f); }
                if (Since >= Gathering) { Sling(); Become(Mood.Strikes); }
                break;
            case Mood.Strikes:
                Stand();
                if (_flies) Fly(fray);
                if (!_flies) Become(Mood.Rests);
                break;
            default:
                Stand();
                if (Since >= Tuning.Rests.At(Weight)) { Become(Mood.Seeks); Calm = Rng.Range(0.2f, 0.9f); }
                break;
        }
        if (Mood != Mood.Seeks || hunts || _pool != null) _idle = 0f;
    }

    /// <summary>Away from whoever comes too near, over its own pole.</summary>
    private bool Vault(Vector2 way)
    {
        for (int i = 0; i < 7; i++)
        {
            var (sin, cos) = MathF.SinCos((i + 1) / 2 * (i % 2 == 0 ? 0.5f : -0.5f));
            Vector2 goes = new(way.X * cos + way.Y * sin, way.Y * cos - way.X * sin), at = new Vector2(Bulk.At.X, Bulk.At.Z) + goes * 7.5f, on = at + goes * 2f;
            if (!Ground.Has(at.X, at.Y) || !Ground.Has(on.X, on.Y) || MathF.Abs(Ground.GroundAt(at.X, at.Y) - Bulk.At.Y) > 2.5f) continue;
            Bulk.Shove(new Vector3(goes.X * 10.5f, 10.5f, goes.Y * 10.5f) - Bulk.Speed);
            _vaults = Fight.Vaults;
            return true;
        }
        return false;
    }

    /// <summary>It keeps as far off as it can throw well, and backs away from whoever comes near.</summary>
    private void Near(Vector2 way, float far)
    {
        Vector2 round = new Vector2(way.Y, -way.X) * (Which % 2 == 0 ? 1f : -1f);
        if (far > 13f) Go(way, 0.9f, way);
        else if (far < 7.5f) Go(-way + 0.5f * round, 0.9f, way);
        else Go(round, 0.35f, way);
    }

    private void Idle()
    {
        _idle += Dt;
        var home = new Vector2(Home.X - Bulk.At.X, Home.Z - Bulk.At.Z);
        if (_idle < 3f) Stand();
        else if (home.Length() > 1.5f && _idle < 30f) Go(home, 0.5f);
        else { _idle = 0f; LieDown(); }
    }

    private void Sling()
    {
        _shot = Tip;
        _load = MathF.Min(Serving, Exchange.Content);
        _speed = (Aimed - _shot) / _for + new Vector3(0f, 0.5f * Falls * _for, 0f);
        _flies = true;
    }

    /// <summary>It falls like everything, and is drawn like everything. What is heavy gets it.</summary>
    private void Fly(Fray fray)
    {
        Vector3 pull = fray.Lodes.On(_shot, _speed, 4f, 0.4f, Which) * 2.4f;
        if (pull.Length() is var hard && hard > 20f) pull *= 20f / hard;
        _speed += (pull - new Vector3(0f, Falls, 0f)) * Dt;
        _shot += _speed * Dt;
        for (int k = 0; k < Ground.Land.Sinkers; k++)
        {
            SeenSinker s = Ground.Land.SinkerAt(k);
            if (s.Gone) continue;
            var off = new Vector2(s.At.X - _shot.X, s.At.Z - _shot.Z);
            if (off.Length() > s.Radius + 0.3f || _shot.Y > s.Top + 0.4f || _shot.Y < s.At.Y) continue;
            // Into something that holds it.
            Comes(s.At + new Vector3(0f, s.Tall + 0.5f, 0f), new Vector3(0f, -2f, 0f), 0.4f);
            fray.Tell(What.Fell, Which, Which, _shot, -Vector3.UnitY, 0.3f, 0f);
            return;
        }
        if (Since > _for + 1.6f || !Ground.Land.Has(_shot.X, _shot.Z) && _shot.Y < At.Y - 6f) { Comes(_shot, _speed * 0.5f, 0.5f); return; }
        if (!Ground.Land.Has(_shot.X, _shot.Z) || _shot.Y > Ground.Land.GroundAt(_shot.X, _shot.Z) + 0.25f) return;
        var at = new Vector2(_shot.X, _shot.Z);
        Exchange.Press(at, 1.3f, 2.2f, 4);
        Comes(_shot + new Vector3(0f, 0.5f, 0f), new Vector3(0.2f * _speed.X, 2.4f, 0.2f * _speed.Z), 1f);
        fray.Tell(What.Fell, Which, Which, _shot, -Vector3.UnitY, 0.4f, 0f);
    }

    /// <summary>What it threw is where it is now, and belongs to whoever finds it.</summary>
    private void Comes(Vector3 at, Vector3 speed, float spreads)
    {
        Exchange.Lose(_load, at, speed, spreads);
        Spent();
    }

    /// <summary>It has gone into somebody.</summary>
    internal float Serve(Exchange into, Vector3 at, Vector3 way)
    {
        float much = _load;
        Exchange.Lose(much, at, way * 2f + new Vector3(0f, 2f, 0f), 0.9f, into);
        Spent();
        return much;
    }

    internal override bool Fooled(Vector3 there)
    {
        if (_flies) Comes(there, new Vector3(0f, 1.5f, 0f), 1f);
        return true;
    }

    private void Spent() => (_flies, _load) = (false, 0f);

    /// <summary>The best place to fetch something within so many metres.</summary>
    private Vector2? Pool(float within)
    {
        Vector2? best = null;
        float most = 0.14f, turn = Rng.Range(0f, MathF.Tau);
        for (int i = 0; i < 48; i++)
        {
            float r = within * MathF.Sqrt((i + 0.5f) / 48f);
            var (sin, cos) = MathF.SinCos(turn + i * 2.39996f);
            float x = Bulk.At.X + r * cos, z = Bulk.At.Z + r * sin;
            if (!Ground.Land.Has(x, z) || MathF.Abs(Ground.Land.GroundAt(x, z) - Bulk.At.Y) > 3f) continue;
            float good = MathF.Min(Ground.Land.DepthAt(x, z), 0.9f) * (1f - 0.7f * r / within);
            if (good > most) (most, best) = (good, new Vector2(x, z));
        }
        return best;
    }

    /// <summary>Where the bowl is when it dips.</summary>
    private Vector3 Bowl()
    {
        var at = new Vector2(Bulk.At.X, Bulk.At.Z);
        Vector2 to = (_pool ?? at + Bulk.Ahead) - at;
        to = Bulk.Ahead * Math.Clamp(to.Length(), 1.9f, Dips);
        return new Vector3(at.X + to.X, Floor(new Vector3(at.X + to.X, 0f, at.Y + to.Y)) + 0.12f, at.Y + to.Y);
    }

    protected override void Hold(float dt)
    {
        Vector3 at = Bulk.At, ahead = Ahead3, top = at + new Vector3(0f, Pivot, 0f);
        Size = 0.55f;
        float sway = MathF.Sin(Since * 1.6f + Which), t;
        switch (Mood)
        {
            case Mood.Sleeps: Lead(at + ahead * 1.9f + new Vector3(0f, 0.1f, 0f), 0.4f, dt); break;
            case Mood.Drinks: Lead(Bowl(), 0.10f, dt); break;
            case Mood.Gathers:
                // Back a little, and then round itself, faster and faster. It lets go where the bowl flies ahead.
                t = Tell;
                var (sin, cos) = MathF.SinCos(Round(t));
                Lead(top + (ahead * cos + new Vector3(ahead.Z, 0f, -ahead.X) * sin) * 2.6f + new Vector3(0f, 0.35f * Smooth(0.1f, 0.5f, t), 0f), 0.025f, dt);
                break;
            case Mood.Strikes when _flies: Tip = _shot; break;
            case Mood.Rests: Lead(Pole(top, ahead, -0.55f + 0.1f * MathF.Sin(Since * 14f) * MathF.Exp(-Since * 4f)), 0.07f, dt); break;
            case Mood.Reels: Lead(Pole(top, ahead, 0.3f + 0.5f * MathF.Sin(Since * 11f)), 0.06f, dt); break;
            case Mood.Open: Lead(at + ahead * 2.3f + new Vector3(0f, 0.25f, 0f), 0.08f, dt); break;
            case Mood.Adrift or Mood.Cast: Lead(at + ahead * 1.2f + new Vector3(0f, 0.3f + 0.2f * sway, 0f), 0.25f, dt); break;
            default: Lead(Pole(top, ahead, 0.30f - 0.55f * Weight + 0.05f * sway), 0.12f, dt); break;
        }
        if (Mood != Mood.Strikes) Spent();
    }

    /// <summary>How far round it is when it has wound up so far, in radians from the front to its left.</summary>
    public static float Round(float tell)
    {
        float goes = MathF.Max(tell - 0.15f, 0f) / 0.85f;
        return -0.5f * Smooth(0f, 0.22f, tell) + 5.21f * MathF.Pow(goes, 1.5f);
    }

    /// <summary>Where the bowl is if the pole points so far up from level, in radians.</summary>
    private static Vector3 Pole(Vector3 top, Vector3 ahead, float up)
    {
        var (sin, cos) = MathF.SinCos(up);
        return top + ahead * (2.6f * cos) + new Vector3(0f, 2.6f * sin, 0f);
    }
}
