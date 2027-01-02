using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Core.Bots;

/// <summary>How well somebody fights.</summary>
/// <param name="Reacts">Seconds until they answer to anything they see.</param>
/// <param name="Reads">How often they notice that a blow is coming, 0 to 1.</param>
/// <param name="Off">By how much they misjudge when it lands, in seconds.</param>
/// <param name="Knows">How often they do what suits whoever they face, instead of only striking, 0 to 1.</param>
/// <param name="Fetches">With less in them than this share they go and get some back.</param>
/// <param name="Hurries">How often in a second they press for a strike.</param>
public sealed record Skill(string Name, float Reacts, float Reads, float Off, float Knows, float Fetches, float Hurries)
{
    public static readonly Skill Careless = new("careless", 0.45f, 0.30f, 0.15f, 0.15f, 0.10f, 2.5f), Average = new("average", 0.28f, 0.65f, 0.08f, 0.60f, 0.22f, 3.5f), Skilled = new("skilled", 0.17f, 0.94f, 0.035f, 1f, 0.35f, 5f);
}

/// <summary>The one thing that somebody does over and over, whoever they face.</summary>
public enum Habit
{
    /// <summary>None: they do what they think best.</summary>
    None,
    Strikes, Heavies,
    /// <summary>From above, out of a jump.</summary>
    Slams,
    /// <summary>First draws everything out of somebody, then strikes.</summary>
    Drains,
    /// <summary>First pours on somebody, then strikes from above.</summary>
    Drenches,
    /// <summary>Only lets blows go into what is left behind.</summary>
    Slips,
    /// <summary>What most people do in most games: strikes, and slips when something comes.</summary>
    StrikesAndSlips,
}

/// <summary>
/// Fights with the hands of whoever plays, and sees no more than they could: who is there, how full they look, and when one of them winds up for a blow. That it learns only after a while,
/// and sometimes not at all.
///
/// On a level yard it needs nothing else. On a land with walls and holes in it, it is given a <see cref="Scout"/>, and goes from one place to the next by whatever way there is.
/// </summary>
public sealed class Fighter(Skill skill, Habit habit, ulong seed)
{
    private const float Dt = Body.StepSeconds;

    /// <summary>Who knows the ways on this land, if anybody does.</summary>
    public Scout? Scout { get; init; }
    /// <summary>It has seen enough of this land and goes over the nearest edge, whoever is still there. For that it needs a <see cref="Scout"/>.</summary>
    public bool Leaves { get; set; }

    private readonly Crosser _legs = new(seed);
    private Vector2? _bound, _well, _brim;
    private Rng _rng = Rng.For(seed, "fighter");
    private int _steps, _target = -1, _slipFor, _jumpFor;
    private float _time, _presses, _airborne, _dry, _gaveUp = -99f, _looked = -99f;
    /// <summary>For each of the others: what it was about a step ago, and when its blow lands, as far as this one can tell.</summary>
    private readonly Dictionary<int, (Mood Mood, float Noticed, float Off, bool Reads, bool Done)> _seen = [];
    private readonly Dictionary<int, bool> _knows = [];
    private Vector2 _slipWay;
    private Plan _plan;

    private enum Plan { Wait, Strike, Heavy, Slam, Drain, Drench, Fetch, Shed, Fell }

    /// <summary>What it is about, for whoever wants to know why it does what it does.</summary>
    public string Now => Leaves ? $"leaves by {_brim}" : _target < 0 ? "nobody" : _bound is { } to ? $"goes to {(_plan == Plan.Fetch ? "drink" : _target)} at {to.X:F0}, {to.Y:F0}" : $"{_plan} at {_target}";

    public Wish Decide(Fray fray)
    {
        _time += Dt;
        _presses -= Dt;
        Somebody who = fray.Who;
        Body body = who.Body;
        if (fray.Lost) return default;
        if (Leaves && Scout != null) return Departs(fray);
        Watch(fray);
        if (Dodge(fray) is { } dodge) return Safe(dodge, who);
        if (_steps++ % 12 == 0) Choose(fray);
        if (_target < 0) return Safe(Home(body), who);
        Foe foe = fray.Foes[_target];
        if (Scout != null && (_plan == Plan.Fetch ? Fetches(fray) : Walks(fray, foe)) is { } walk) return walk;
        return Safe(Do(fray, foe), who);
    }

    /// <summary>The way to somebody who is far off, or behind a wall, one goes as anybody would who wants to get there. Nothing if they are near enough for all else.</summary>
    private Wish? Walks(Fray fray, Foe foe)
    {
        Body body = fray.Who.Body;
        Vector2 at = new(body.At.X, body.At.Z), to = new(foe.At.X, foe.At.Z);
        float far = Vector2.Distance(at, to), over = MathF.Abs(foe.At.Y - body.At.Y);
        bool near = _bound != null ? far < 5f && over < 2.5f : far < 8f && over < 3.5f;
        if (near || !fray.Who.Ground.Has(to.X, to.Y)) { _bound = null; return null; }
        // Somebody who moves is followed, but not with every step they take.
        return Goes(fray, to, 2f + 0.15f * far);
    }

    /// <summary>To the nearest edge, and over it.</summary>
    private Wish Departs(Fray fray)
    {
        Body body = fray.Who.Body;
        Vector2 at = new(body.At.X, body.At.Z);
        bool jumps = body.OnGround && _steps++ % 40 < 2;
        if (Scout!.Inside(at) < 3.5f) return new Wish(-fray.Who.Ground.Inwards(at.X, at.Y), jumps ? Deeds.Jump : Deeds.None, jumps ? Deeds.Jump : Deeds.None);
        if (_brim == null || _time - _looked > 4f) (_brim, _looked) = (Scout.Brim(at, body.Weight), _time);
        return _brim is { } brim ? Goes(fray, brim, 0.5f) : new Wish(-fray.Who.Ground.Inwards(at.X, at.Y), jumps ? Deeds.Jump : Deeds.None, jumps ? Deeds.Jump : Deeds.None);
    }

    private Wish Goes(Fray fray, Vector2 to, float leeway)
    {
        Body body = fray.Who.Body;
        if (_bound is not { } bound || Vector2.Distance(bound, to) > leeway) _legs.Begin((_bound = to).Value, Scout!.To(to, body.Weight));
        return _legs.Decide(body, fray.Who.Ground);
    }

    /// <summary>The same to where there is something to drink, however far that is. Nothing if one can draw it from here.</summary>
    private Wish? Fetches(Fray fray)
    {
        Body body = fray.Who.Body;
        if (Fills(fray) is not { } well || Vector2.Distance(new Vector2(body.At.X, body.At.Z), well) < 2.2f) { _bound = null; return null; }
        return Goes(fray, well, 0.5f);
    }

    /// <summary>Where one can get something back. It keeps to what it has found as long as something is left there.</summary>
    private Vector2? Fills(Fray fray)
    {
        if (Scout == null) return Puddle(fray, 11f);
        if (_well is { } had && fray.Who.Ground.Land.DepthAt(had.X, had.Y) > 0.15f || _time - _looked < 1f) return _well;
        _looked = _time;
        return _well = Scout.Well(new Vector2(fray.Who.Body.At.X, fray.Who.Body.At.Z), fray.Who.Exchange.Weight, 0.3f);
    }

    /// <summary>Nobody runs off the land after somebody who has flown over the rim.</summary>
    private static Wish Safe(Wish wish, Somebody who)
    {
        Vector2 at = new(who.Body.At.X, who.Body.At.Z), soon = at + 0.45f * who.Body.Level + 0.8f * wish.Move;
        return who.Ground.Has(soon.X, soon.Y) ? wish : wish with { Move = who.Ground.Inwards(soon.X, soon.Y), Pressed = wish.Pressed & ~(Deeds.Strike | Deeds.Slip) };
    }

    private static Vector2 To(Body body, Foe foe) => new(foe.At.X - body.At.X, foe.At.Z - body.At.Z);

    // ---- what comes at them ----------------------------------------------------------------------------

    /// <summary>How long after its tell each blow lands.</summary>
    private static float Flies(Foe foe, float far) => foe switch
    {
        Ewer => 0.10f, Toller => foe.Other ? 0.22f : 0.18f,
        Swarf => 0.20f, Gemel => foe.Other ? 0.33f : 0.17f, Quern => 0.14f, Ladle slings => 0.95f * slings.Flight,
        Orrery o => o.Round switch { Round.Slings => o.Mood == Mood.Strikes ? o.Flight : far / 15f, Round.Bursts => 0.85f * MathF.Max(far - 3f, 0f) / 13.5f, Round.Shuts => 0.22f, _ => MathF.Max(far - 1.5f, 0f) / 13.5f },
        _ => Math.Clamp(0.05f * far, 0.08f, 0.24f),
    };

    /// <summary>Whether somebody so far off has anything to do with it.</summary>
    private static bool Reaches(Foe foe, float far) => foe is Orrery o ? o.Round switch { Round.Shuts => far < 5f, Round.Bursts => far < 15f, _ => true } : far < foe.Tuning.Reach + 2.6f;

    private void Watch(Fray fray)
    {
        foreach (Foe foe in fray.Foes)
        {
            Mood before = _seen.TryGetValue(foe.Which, out var had) ? had.Mood : Mood.Sleeps;
            if (foe.Mood == before) continue;
            // Off by so much, one way or the other.
            float off = (_rng.NextFloat() + _rng.NextFloat() - _rng.NextFloat() - _rng.NextFloat()) * 1.2f * skill.Off;
            _seen[foe.Which] = foe.Mood == Mood.Gathers ? (foe.Mood, _time + skill.Reacts, off, _rng.Chance(skill.Reads), false) : had with { Mood = foe.Mood };
        }
    }

    private bool Dodges => habit is Habit.None or Habit.Slips or Habit.StrikesAndSlips;

    /// <summary>When the next blow that they have noticed lands, in seconds, and whose it is.</summary>
    private float Due(Fray fray, out Foe? whose)
    {
        whose = null;
        float soonest = 9f;
        foreach (Foe foe in fray.Foes)
        {
            if (foe.Mood is not (Mood.Gathers or Mood.Strikes) || !_seen.TryGetValue(foe.Which, out var seen) || !seen.Reads || seen.Done || _time < seen.Noticed) continue;
            float far = To(fray.Who.Body, foe).Length(), due = foe.Until + Flies(foe, far) + seen.Off - (foe.Mood == Mood.Strikes ? foe.Since : 0f);
            if (!Reaches(foe, far) || due >= soonest) continue;
            (soonest, whose) = (due, foe);
        }
        return soonest;
    }

    private Wish? Dodge(Fray fray)
    {
        Body body = fray.Who.Body;
        if (_slipFor > 0) { _slipFor--; return new Wish(_slipWay); }
        if (!Dodges) return null;
        float due = Due(fray, out Foe? foe);
        if (foe == null || due > 0.13f) return null;
        _seen[foe.Which] = _seen[foe.Which] with { Done = true };
        Vector2 from = -To(body, foe) / MathF.Max(To(body, foe).Length(), 0.1f), side = new(from.Y, -from.X);
        // To the side on which there is more land.
        if (Room(fray, side) < Room(fray, -side)) side = -side;
        // Out of the ring, away from the stones, and only aside of what flies.
        _slipWay = Vector2.Normalize(side + (foe.Kind switch { Kind.Toller => 0.5f, Kind.Quern => 2.5f, Kind.Ladle => 0f, Kind.Orrery => foe is Orrery o ? o.Round switch { Round.Shuts => 2.5f, Round.Bursts => -1.5f, _ => 0f } : 0f, _ => 0.1f }) * from);
        if (!fray.Who.Ground.Has(body.At.X + 6f * _slipWay.X, body.At.Z + 6f * _slipWay.Y)) _slipWay = fray.Who.Ground.Inwards(body.At.X + 6f * _slipWay.X, body.At.Z + 6f * _slipWay.Y);
        _slipFor = 14;
        return new Wish(_slipWay, Deeds.Slip, Deeds.Slip);
    }

    /// <summary>How far there is land in that direction.</summary>
    private static float Room(Fray fray, Vector2 way)
    {
        Vector3 at = fray.Who.Body.At;
        for (float far = 2f; far < 24f; far += 2f) if (!fray.Who.Ground.Has(at.X + way.X * far, at.Z + way.Y * far)) return far;
        // As much as anybody needs. Of two such sides the one towards the middle.
        return 24f - 0.01f * Vector2.Dot(way, new Vector2(at.X, at.Z));
    }

    // ---- what to do ------------------------------------------------------------------------------------

    private void Choose(Fray fray)
    {
        Somebody who = fray.Who;
        Body body = who.Body;
        float best = float.MaxValue, w = who.Exchange.Weight;
        int before = _target;
        _target = -1;
        foreach (Foe foe in fray.Foes)
        {
            if (!foe.There || foe.At.Y - body.At.Y > 9f && foe.Mood != Mood.Sleeps) continue;
            float cost = (foe.Mood == Mood.Sleeps && Scout != null ? Scout.Far(new Vector2(body.At.X, body.At.Z), new Vector2(foe.Home.X, foe.Home.Z), 0.5f) : To(body, foe).Length()) - (foe.Which == before ? 2f : 0f) + (foe.Mood == Mood.Sleeps ? 25f : 0f) + (who.Ground.Has(foe.At.X, foe.At.Z) ? 0f : 40f);
            if (skill.Knows > 0.5f) cost -= foe.Mood is Mood.Adrift or Mood.Open or Mood.Reels ? 4f : 0f;
            if (cost < best) (best, _target) = (cost, foe.Which);
        }
        if (_target < 0) { _plan = Plan.Wait; return; }
        Foe one = fray.Foes[_target];
        if (!_knows.TryGetValue(_target, out bool knows) || _steps % 480 == 1) _knows[_target] = knows = _rng.Chance(skill.Knows);
        float full = one.Weight, content = full * one.Tuning.Holds;
        bool soft = one.Mood is Mood.Open or Mood.Adrift;
        // Somebody with nothing in them goes and gets some, if there is any.
        // Whoever knows a great one gets it from there.
        bool dry = habit == Habit.None && _time - _gaveUp > 5f && w < (_plan == Plan.Fetch ? skill.Fetches + 0.25f : skill.Fetches) && Fills(fray) != null && !(soft && best < 4f) && !(knows && one is Orrery { Engaged: true });
        _plan = habit switch
        {
            Habit.Strikes or Habit.StrikesAndSlips => Plan.Strike,
            Habit.Heavies => Plan.Heavy,
            Habit.Slams => Plan.Slam,
            Habit.Drains => content > 1f && !soft ? w > 0.97f ? Plan.Strike : Plan.Drain : Plan.Strike,
            Habit.Drenches => full < 0.93f && w > 0.04f ? Plan.Drench : Plan.Heavy,
            Habit.Slips => Plan.Wait,
            _ when dry => Plan.Fetch,
            _ when !knows => Plan.Strike,
            _ => one.Kind switch
            {
                // What does it take?
                Kind.Ewer => full > fray.Tuning.Brimful - 0.02f ? Plan.Heavy : Plan.Strike,
                Kind.Toller when soft => w > 0.6f && one.Mood == Mood.Open ? Plan.Heavy : Plan.Strike,
                Kind.Toller => w > (_plan == Plan.Heavy ? 0.6f : 0.94f) ? Plan.Heavy : Plan.Drain,
                // Those of Quarter. Blades are struck as they come by, hoops out of the line, and whoever slings has to be got at.
                Kind.Swarf or Kind.Gemel or Kind.Ladle => Plan.Strike,
                // It is open at the top, and draws one there.
                Kind.Quern => soft && one.Mood == Mood.Adrift ? Plan.Strike : Plan.Slam,
                // What it has can be had, and then what goes round it as well.
                Kind.Orrery => soft || one is Orrery { Gives: true } ? w > 0.5f ? Plan.Heavy : Plan.Strike : w > 0.25f && Hangs(one) ? Plan.Fell : w > (_plan == Plan.Heavy ? 0.6f : 0.92f) ? Plan.Heavy : Plan.Drain,
                _ => content < (_plan == Plan.Drench ? 5f : 1.8f) && w > 0.06f ? Plan.Drench : Plan.Strike,
            },
        };
    }

    /// <summary>Where the most lies near by, if it is worth going there.</summary>
    private static Vector2? Puddle(Fray fray, float within)
    {
        Body body = fray.Who.Body;
        SeenLand land = fray.Who.Ground.Land;
        Vector2? where = null;
        float most = 0.12f;
        for (int i = 0; i < 48; i++)
        {
            float r = within * MathF.Sqrt((i + 0.5f) / 48f);
            var (sin, cos) = MathF.SinCos(i * 2.39996f);
            float x = body.At.X + r * cos, z = body.At.Z + r * sin;
            if (!land.Has(x, z)) continue;
            float good = MathF.Min(land.DepthAt(x, z), 1f) * (1f - 0.5f * r / within);
            if (good > most) (most, where) = (good, new Vector2(x, z));
        }
        return where;
    }

    // ---- doing it --------------------------------------------------------------------------------------

    /// <summary>Back to the middle, where there is room.</summary>
    private static Wish Home(Body body)
    {
        var at = new Vector2(body.At.X, body.At.Z);
        return at.Length() > 3f ? new Wish(Vector2.Normalize(-at) * 0.7f) : default;
    }

    /// <summary>It is about to throw one, and there that one hangs.</summary>
    private static bool Hangs(Foe foe) => foe is Orrery { Mood: Mood.Gathers, Round: Round.Slings, Slings: >= 0 } && foe.Since > 0.15f;

    /// <summary>Where one of its moons is that is easily filled from here, if there is one.</summary>
    private static Vector2? Moon(Orrery? great, Vector2 at, Vector2 ahead)
    {
        if (great == null) return null;
        Vector2? best = null;
        float least = 99f;
        foreach (ref readonly Orrery.Moon m in great.Moons)
        {
            if (m.Bound != Bound.Slung) continue;
            SeenSinker s = great.Ground.Land.SinkerAt(m.Which);
            // A little ahead of it, for it moves.
            Vector2 there = new(s.At.X + 0.25f * s.Speed.X, s.At.Z + 0.25f * s.Speed.Z), to = there - at;
            float cost = to.Length() - 2f * Vector2.Dot(to, ahead) / MathF.Max(to.Length(), 0.1f);
            if (cost < least) (least, best) = (cost, there);
        }
        return best;
    }

    private bool Presses()
    {
        if (_presses > 0f) return false;
        _presses = _rng.Range(0.7f, 1.3f) / skill.Hurries;
        return true;
    }

    private Wish Do(Fray fray, Foe foe)
    {
        Somebody who = fray.Who;
        Body body = who.Body;
        Vector2 to = To(body, foe), at = new(body.At.X, body.At.Z);
        float far = MathF.Max(to.Length(), 0.05f), w = body.Weight, due = Dodges ? Due(fray, out _) : 9f;
        Vector2 way = to / far, round = new(way.Y, -way.X);
        if (Room(fray, round) < Room(fray, -round)) round = -round;
        // Whoever knows that something comes does not begin anything long.
        bool hurry = due < 0.45f;
        switch (_plan)
        {
            case Plan.Strike:
                float reach = fray.Tuning.Across.Reach.At(w) + foe.Wide;
                bool over = foe.At.Y - body.At.Y > 1.9f;
                if (far < reach + 0.9f && !over && !(hurry && due < 0.25f) && Presses()) return new Wish(way * MathF.Min(far, 1f), Deeds.Strike, Deeds.Strike);
                if (over && far < 2.5f && body.OnGround && Presses()) return new Wish(way * 0.5f, Deeds.Jump, Deeds.Jump);
                return new Wish(far > 0.75f * reach ? way : way * 0.15f, body.OnGround ? Deeds.None : Deeds.Jump);
            case Plan.Heavy:
                if (far < 2.2f + foe.Wide && !hurry && Presses()) return new Wish(way * 0.3f, Deeds.Heavy, Deeds.Heavy);
                return new Wish(far > 1.6f + 0.5f * foe.Wide ? way : way * 0.1f);
            case Plan.Slam:
                _airborne = body.OnGround ? 0f : _airborne + Dt;
                if (body.OnGround && body.Down <= 0f && far < 4.5f && Presses()) { _jumpFor = 40; return new Wish(way, Deeds.Jump, Deeds.Jump); }
                if (_jumpFor > 0) _jumpFor--;
                if (_airborne > 0.22f && body.Stance == Stance.Air && Presses()) return new Wish(way, Deeds.Heavy, Deeds.Heavy);
                return new Wish(way * MathF.Min(1f, far), _jumpFor > 0 ? Deeds.Jump : Deeds.None);
            case Plan.Drain:
                float keeps = foe.Kind == Kind.Orrery ? 3.3f : foe.Wide + 0.8f * fray.Tuning.DrainsFrom;
                if (w > 0.97f) goto case Plan.Shed;
                if (far > keeps) return new Wish(way);
                return new Wish(way * 0.13f, Draw: 1f);
            case Plan.Fell:
                // A moon that is filled falls.
                if (Moon(foe as Orrery, at, body.Ahead) is not { } up) goto case Plan.Heavy;
                return new Wish(Vector2.Normalize(up - at) * 0.12f, Pour: 1f);
            case Plan.Shed:
                // Not at it, but to the other side.
                return new Wish(-way * 0.15f, Pour: 1f);
            case Plan.Drench:
                if (far > 5.5f) return new Wish(way);
                return new Wish(way * 0.13f, Pour: 1f);
            case Plan.Fetch:
                if (Fills(fray) is not { } there) return new Wish(way);
                Vector2 off = there - at;
                if (off.Length() >= 2.2f) return new Wish(Vector2.Normalize(off));
                // Nothing comes any more.
                _dry = who.Drawing > 0f && who.Exchange.Came < 0.2f ? _dry + Dt : 0f;
                if (_dry > 0.5f) (_dry, _gaveUp, _well) = (0f, _time, null);
                return new Wish(off * 0.05f, Draw: 1f);
            default:
                // Stays near enough to be struck at.
                return far > 3.2f ? new Wish(way * 0.7f) : new Wish(round * 0.12f);
        }
    }
}
