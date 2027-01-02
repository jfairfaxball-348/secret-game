using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// Two hoops on one line, and weight for only one of them. It gets along by throwing the empty one ahead and letting all it has run across. Where that arrives it comes down like a stamp.
///
/// What it teaches: whoever is heavy was light a moment ago. While it runs over there is nothing in either end, and it can be struck out of the line. An empty hoop also goes to whatever is
/// heavy, and if it falls round a full vessel it is caught there.
/// </summary>
public sealed partial class Gemel(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(Kind.Gemel, which, land, seen, fight, seed)
{
    /// <summary>How long the line is, how long a throw takes, and how large a part of getting ready that is.</summary>
    public const float Long = 4.7f;
    private const float Throws = 0.40f, First = 0.42f;
    /// <summary>To whoever stands right beside it the full one goes by itself, as soon as that, and it is so long in the air.</summary>
    private const float Near = 2.5f, Crouches = 0.66f, Hops = 0.34f;

    private Vector3 _end, _from, _to, _began;
    /// <summary>How far the empty end has flown and how far the weight has run over, 0 to 1. Less than 0 while it does not.</summary>
    private float _flies = -1f, _runs = -1f, _idle;
    private bool _placed, _caught;

    /// <summary>Where the end is that has nothing in it.</summary>
    public Vector3 End => _end;
    /// <summary>How far the weight is from the one to the other, 0 to 1, or less than 0 if it does not run.</summary>
    public float Runs => _runs;
    /// <summary>Where it ran from.</summary>
    public Vector3 Left => _began;
    public Vector3 Goes => _to;
    public bool Throwing => _flies >= 0f;
    public bool Caught => _caught;
    public override bool Bare => _runs is > 0.18f and < 0.82f && Mood is Mood.Seeks or Mood.Gathers;

    /// <summary>Standing it has all its weight in one place, and nothing moves it from there.</summary>
    internal override bool Minds => Bare || Mood is Mood.Open or Mood.Adrift;

    internal override void Found(bool bare)
    {
        // Out of the line: now it has neither the one hoop nor the other.
        if (bare && There && Steady <= Fight.FoeReels + Fight.Steady) Opened(1.1f, 2.6f);
    }

    protected override void Think(Fray fray)
    {
        bool hunts = fray.Hunts(this, out Vector2 to, out float far);
        switch (Mood)
        {
            case Mood.Seeks:
                if (_runs >= 0f) { Run(_runs + Dt / (0.30f + 0.34f * Weight)); break; }
                Stand();
                if (_flies >= 0f) { if (Flight(_flies + Dt / Throws)) Land(fray); break; }
                if (!hunts) { Idle(fray); break; }
                _idle = 0f;
                Vector2 way = to / MathF.Max(far, 0.1f);
                Bulk.Turn(way, Tuning.Turns.At(Weight));
                if (far < Tuning.Reach && Calm <= 0f && MathF.Abs(fray.Who.Body.At.Y - At.Y) < 2.6f && fray.Lets(this))
                {
                    Gather(fray, far < Near && Rng.Chance(0.7f));
                    if (Other) Gathering *= Crouches;
                    else Throw(fray, fray.Who.Body.At);
                    break;
                }
                if (Since < 0.16f + 0.2f * Weight) break;
                // It stays about as far off as it can throw, and goes round whoever it is about until it is its turn.
                float keeps = Calm > 0f ? 4.4f : 2.6f;
                Vector2 round = new Vector2(way.Y, -way.X) * (Which % 2 == 0 ? 1f : -1f), goes = far > keeps + 1f ? way + 0.25f * round : 0.35f * way + round;
                Stride(fray, goes, far > keeps + 1f ? MathF.Min(far - keeps + 1f, Long) : 3f);
                break;
            case Mood.Gathers when Other:
                Stand();
                if (Tell < 0.8f) { Bulk.Turn(to, Tuning.Turns.At(Weight)); Aimed = Soon(fray, 0.8f * Hops); }
                if (Since >= Gathering) Become(Mood.Strikes);
                break;
            case Mood.Gathers:
                float t = Tell;
                if (t < First)
                {
                    Stand();
                    // As long as it flies it can still be drawn to where somebody goes.
                    if (t < 0.55f * First) Throw(fray, Soon(fray, 0.5f * Gathering));
                    Flight(t / First);
                    break;
                }
                if (_flies >= 0f) { Flight(1f); Land(fray); if (Mood != Mood.Gathers) break; }
                Run((t - First) / (1f - First));
                if (Since >= Gathering) { Run(1f); Become(Mood.Strikes); }
                break;
            case Mood.Strikes:
                if (Other) Hop();
                else Stand();
                if (Since >= Flying) { Lands(fray); Become(Mood.Rests); }
                break;
            default:
                Stand();
                if (Since >= Tuning.Rests.At(Weight)) { Become(Mood.Seeks); Calm = Rng.Range(0.1f, 0.7f); }
                break;
        }
    }

    protected override float Flying => Other ? Hops : Tuning.Flies;

    /// <summary>Up, a little way towards whoever it means, and down.</summary>
    private void Hop()
    {
        var off = new Vector2(Aimed.X - Bulk.At.X, Aimed.Z - Bulk.At.Z);
        float far = off.Length(), s = Math.Clamp(Since / Hops, 0f, 1f);
        if (far > 0.05f) off *= MathF.Min(far / MathF.Max(Hops - Since, Dt), 6.5f) / far;
        if (!Ground.Has(Bulk.At.X + 0.3f * off.X, Bulk.At.Z + 0.3f * off.Y)) off = default;
        Bulk.Shove(new Vector3(off.X - Bulk.Speed.X, 0f, off.Y - Bulk.Speed.Z));
        Bulk.Step(off, 1.3f * 4f * s * (1f - s), 300f, Weight, Ground);
    }

    /// <summary>The empty end goes there, or to something heavy that lies beside it.</summary>
    private void Throw(Fray fray, Vector3 at)
    {
        var off = new Vector2(at.X - Bulk.At.X, at.Z - Bulk.At.Z);
        float far = MathF.Max(off.Length(), 0.1f);
        off *= Math.Clamp(far, 1.9f, Long) / far;
        var there = new Vector3(Bulk.At.X + off.X, 0f, Bulk.At.Z + off.Y);
        if (!Ground.Has(there.X, there.Z)) { Vector2 back = Ground.Inwards(there.X, there.Z); there += new Vector3(back.X, 0f, back.Y) * 2f; }
        _caught = false;
        if (fray.Lodes.Heaviest(there with { Y = Floor(there) + 0.8f }, 4f, Which, Fray.Player, 2.1f) is { Who: >= Lodes.Vessels } lode && lode.Much > 8f)
        {
            there = new Vector3(lode.At.X, 0f, lode.At.Z);
            _caught = true;
        }
        if (_flies < 0f) (_from, _flies) = (_end, 0f);
        _to = Aimed = there with { Y = Floor(there) };
    }

    /// <summary>Another step ahead, if there is anywhere to step to.</summary>
    private void Stride(Fray fray, Vector2 way, float far)
    {
        way = way.LengthSquared() > 1e-4f ? Vector2.Normalize(way) : Bulk.Ahead;
        for (int i = 0; i < 9; i++)
        {
            var (sin, cos) = MathF.SinCos((i + 1) / 2 * (i % 2 == 0 ? 0.42f : -0.42f));
            Vector2 goes = new(way.X * cos + way.Y * sin, way.Y * cos - way.X * sin), at = new Vector2(Bulk.At.X, Bulk.At.Z) + goes * MathF.Max(far, 1.9f);
            Vector2 on = at + goes * 1.3f;
            if (!Ground.Has(at.X, at.Y) || !Ground.Has(on.X, on.Y) || MathF.Abs(Ground.GroundAt(at.X, at.Y) - Bulk.At.Y) > 3.4f) continue;
            Throw(fray, new Vector3(at.X, 0f, at.Y));
            return;
        }
        Become(Mood.Seeks);
    }

    /// <summary>The empty end in the air. Returns whether it has come down.</summary>
    private bool Flight(float share)
    {
        _flies = Math.Clamp(share, 0f, 1f);
        float high = 1.5f + 0.28f * (_to - _from).Length();
        _end = Vector3.Lerp(_from, _to, _flies) + new Vector3(0f, high * 4f * _flies * (1f - _flies), 0f);
        return share >= 1f;
    }

    private void Land(Fray fray)
    {
        (_flies, _end) = (-1f, _to);
        if (!_caught) { (_began, _runs) = (Bulk.At, 0f); return; }
        // Round the neck of something that holds more than it does. There it is stuck.
        _runs = -1f;
        Cheated();
        fray.Tell(What.Cheated, Which, Fray.Nobody, _to + new Vector3(0f, 0.8f, 0f), Vector3.UnitY, 0.5f, 0f);
    }

    /// <summary>All it has goes along the line. It is where that is.</summary>
    private void Run(float share)
    {
        _runs = Math.Clamp(share, 0f, 1f);
        Vector3 at = On(_runs), goes = (at - Bulk.At) / Dt;
        var level = new Vector2(goes.X, goes.Z);
        if (level.Length() is var fast && fast > 24f) level *= 24f / fast;
        Bulk.Shove(new Vector3(level.X - Bulk.Speed.X, 0f, level.Y - Bulk.Speed.Z));
        Bulk.Step(level, MathF.Max(at.Y - Bulk.Floor, 0.05f), 400f, Weight, Ground);
        if (share < 1f) return;
        (_runs, _end) = (-1f, _began);
        if (Mood == Mood.Seeks) Become(Mood.Seeks);
    }

    /// <summary>A place on the line between the two ends.</summary>
    public Vector3 On(float share) => Vector3.Lerp(_began, _to, share) + new Vector3(0f, 0.95f * 4f * share * (1f - share), 0f);

    private void Idle(Fray fray)
    {
        _idle += Dt;
        var home = new Vector2(Home.X - Bulk.At.X, Home.Z - Bulk.At.Z);
        if (_idle < 2.5f) return;
        if (home.Length() > 2.5f && _idle < 40f) { if (Since > 0.5f) Stride(fray, home, MathF.Min(home.Length(), 3.6f)); }
        else { _idle = 0f; LieDown(); }
    }

    /// <summary>The full hoop comes down.</summary>
    protected override void Lands(Fray fray)
    {
        Fell = true;
        float w = Exchange.Weight;
        var at = new Vector2(Bulk.At.X, Bulk.At.Z);
        Tip = Bulk.At;
        if (!Ground.Land.Has(at.X, at.Y)) return;
        Exchange.Press(at, 1.3f + 0.9f * w, 1.5f + 5f * w, 4);
        Exchange.Dent(at, 0.7f + 0.5f * w, 0.12f + 0.5f * w, 3);
        fray.Shake(this, at, 0.2f + 0.45f * w);
        fray.Tell(What.Fell, Which, Which, Tip, -Vector3.UnitY, 0.3f + 0.5f * w, 0f);
    }

    /// <summary>It does nothing to anybody until it comes down.</summary>
    internal override bool Hits(Vector3 tip, float size, Vector3 feet, float wide, float tall) => Fell && base.Hits(tip, size, feet, wide, tall);

    protected override void Hold(float dt)
    {
        Size = 0.5f;
        if (!_placed) (_end, _placed) = (At - Ahead3 * 1.7f, true);
        if (Mood is not (Mood.Seeks or Mood.Gathers))
        {
            // Stopped on its way: the end that it is nearer to has it, and the other one is empty.
            if (_runs >= 0.5f) _end = _began;
            (_flies, _runs) = (-1f, -1f);
        }
        if (_flies < 0f && _runs < 0f && !(Mood == Mood.Open && _caught))
        {
            // It lies where it was left, as far as the line goes.
            Vector3 off = _end - At;
            float far = off.Length(), most = Mood is Mood.Adrift or Mood.Cast ? 2.2f : Mood == Mood.Sleeps ? 1.8f : Long;
            if (far > most) off *= most / far;
            Vector3 to = At + off;
            float floor = Floor(to);
            to.Y = Mood is Mood.Cast or Mood.Adrift ? At.Y - 0.8f : MathF.Max(floor, to.Y - 9f * dt);
            _end += (to - _end) * (1f - MathF.Exp(-dt / 0.05f));
        }
        switch (Mood)
        {
            case Mood.Gathers when !Other: Lead(_to + new Vector3(0f, 0.5f, 0f), 0.05f, dt); break;
            case Mood.Strikes:
                float s = Math.Clamp(Since / Flying, 0f, 1f);
                Tip = At + new Vector3(0f, 1.1f * 4f * s * (1f - s) * (1f - 0.35f * s), 0f);
                break;
            default: Lead(At + new Vector3(0f, 0.5f, 0f), 0.05f, dt); break;
        }
    }
}
