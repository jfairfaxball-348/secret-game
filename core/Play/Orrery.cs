using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>Whom one of the moons goes round, or what else is happening to it.</summary>
public enum Bound
{
    /// <summary>Nobody has it. It does what such things do.</summary>
    Nobody,
    /// <summary>It goes round the one in the middle, or round whoever is played.</summary>
    Its, Yours,
    /// <summary>It has been slung, or struck back.</summary>
    Slung, Back,
}

/// <summary>What the one in the middle does with what goes round it, and what it does without.</summary>
public enum Round { Slings, Bursts, Shuts, Rolls }

/// <summary>
/// Hoops, one in another, and in the middle of them all the weight they could get. Light things go round it, for so it is down here: the lighter one comes.
///
/// So nobody has to take its moons away from it. Whoever holds more than it does has them. It can be drawn out of it, and knocked out of it, and a moon that is filled falls out of its way
/// by itself. Without any it is a wheel, and only as dangerous as what is in it.
/// </summary>
public sealed partial class Orrery(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Great(Kind.Orrery, which, land, seen, fight, seed)
{
    /// <summary>It can have so many at most. And with more in it than this share of what it could hold, one is too heavy to go round anything.</summary>
    public const int Many = 8;
    public const float Falls = 0.31f;
    /// <summary>How far out they go round it, and round somebody, how high over the ground, and how fast, in metres and m/s.</summary>
    private const float Usual = 5.6f, Closer = 3.1f, Low = 0.55f, Fast = 6.4f, Faster = 7.5f;
    /// <summary>How much more somebody has to have before they come over, in m³, and the time between one and the next.</summary>
    private const float Sways = 2.5f, Apart = 0.38f;
    /// <summary>How far it goes from where it lay, and from where on nobody is there any more.</summary>
    private const float Ward = 11f, Leaves = 46f;
    private const float Quick = 15f, Runs = 13.5f, Furthest = 17f, Darts = 7.5f;
    /// <summary>After so many seconds of it, whoever draws from it is somebody who holds on to it.</summary>
    private const float Holds = 0.5f;

    /// <summary>One of them: the number of the sinker, where on its way round it is, in radians, and for how much longer nobody can have it.</summary>
    public struct Moon
    {
        public int Which;
        public Bound Bound;
        public float Angle, Free;
    }

    private readonly Moon[] _moons = new Moon[Many];
    private int _many, _slung = -1, _again, _row;
    private float _out = Usual, _high = Low, _pace = Fast, _calls, _flight, _far, _roll, _idle, _time, _flees, _was = Usual, _grows, _drawn;
    private bool _yields, _engaged, _broke;
    private Round _last;
    private Vector2 _way, _between;

    /// <summary>All that it has ever had, whoever has them now.</summary>
    public ReadOnlySpan<Moon> Moons => _moons.AsSpan(0, _many);
    public Round Round { get; private set; }
    /// <summary>How far round it has rolled, in radians, and how fast it turns just now, in radians a second.</summary>
    public float Rolled => _roll;
    /// <summary>It goes over the ground on its hoops.</summary>
    public bool Rolls => Round == Round.Rolls && Mood is Mood.Gathers or Mood.Strikes;
    /// <summary>Somebody holds more than it does.</summary>
    public bool Gives => _yields;
    /// <summary>Somebody has hold of what is in it, and hangs on that as on a line. If it strikes them just then, the line runs the other way.</summary>
    public bool Tied => _drawn > 0.3f;
    /// <summary>The one that it slings, by its place in <see cref="Moons"/>, or -1.</summary>
    public int Slings => _slung;
    /// <summary>How firmly it still has what goes round it, 0 to 1, and from where somebody else would have that, if they did.</summary>
    public float Grip { get; private set; } = 1f;
    public Vector3 Yours { get; private set; }
    /// <summary>How long what it does is on its way, in seconds.</summary>
    public float Flight => Flying;

    public override bool Engaged => _engaged && There;
    public override bool Done => Mood is Mood.Cast or Mood.Gone;
    /// <summary>It has come apart here, and what is left of it lies there. Drawn out to the last drop it goes up like everybody, and nothing of it stays.</summary>
    public bool Lies => Mood == Mood.Gone && _broke;

    /// <summary>It stands for nothing but what gets into its hoops.</summary>
    internal override bool Minds => false;

    /// <summary>What goes round it holds it together. With every one of them that is gone it is easier to get at what is in it, and when its hoops stand still it is easiest.</summary>
    public override float Slack => Mood == Mood.Open ? 1.5f : 1.15f - 0.16f * Count(Bound.Its);
    internal override float Yields(float loss) => Mood == Mood.Open ? loss : MathF.Max(1f - 0.13f * Count(Bound.Its), 0.2f) * loss;

    /// <summary>How many of them go round it, or round whoever is played.</summary>
    public int Count(Bound bound)
    {
        int sum = 0;
        foreach (ref readonly Moon m in Moons) if (m.Bound == bound) sum++;
        return sum;
    }

    internal override bool Spares(int thing, int whom)
    {
        foreach (ref readonly Moon m in Moons)
            if (m.Which == thing) return whom == Fray.Player ? m.Bound is Bound.Yours or Bound.Back : m.Bound is Bound.Its or Bound.Slung or Bound.Nobody;
        return false;
    }

    protected override void Move(Fray fray)
    {
        Body body = fray.Who.Body;
        if (_engaged && (fray.Lost || fray.Dropped || new Vector2(body.At.X - Home.X, body.At.Z - Home.Z).Length() > Leaves)) _engaged = false;
        base.Move(fray);
        if (Mood == Mood.Rises && !_engaged) { _engaged = true; Gathers(fray); }
        _time += Dt;
        _roll = MathF.IEEERemainder(_roll + Dt * (Mood == Mood.Sleeps ? 0f : Rolls ? Runs / 1.35f * (Mood == Mood.Gathers ? Smooth(0.15f, 0.9f, Tell) : 1f) : 0.5f), MathF.Tau);
        if (There && Mood != Mood.Sleeps) Turns(fray);
        else if (_many > 0) Lets();
    }

    // ---- what it is about ------------------------------------------------------------------------------

    protected override void Think(Fray fray)
    {
        var to = new Vector2(fray.Who.Body.At.X - At.X, fray.Who.Body.At.Z - At.Z);
        float far = to.Length();
        Vector2 way = far > 0.05f ? to / far : Bulk.Ahead;
        if (!_engaged && Mood is not (Mood.Gathers or Mood.Strikes))
        {
            // Back to the middle. There it lies down again, and everything with it.
            var home = new Vector2(Home.X - At.X, Home.Z - At.Z);
            (_idle, _out, _high, _pace) = (_idle + Dt, Usual, Low, Fast);
            Hover(home.Length() > 0.5f ? home / home.Length() * 3f : default, 0.9f);
            if (fray.Worthy && !fray.Dropped && far < Fight.Wakes) _engaged = true;
            else if (_idle > 2f && home.Length() < 0.6f) { _idle = 0f; Become(Mood.Sleeps); }
            return;
        }
        _idle = 0f;
        // Nobody draws it out of it for long without an answer.
        _drawn = fray.Who.Drawing > 0f && fray.Who.Aim.Out == Which ? _drawn + Dt : MathF.Max(_drawn - Dt, 0f);
        int its = Count(Bound.Its), there = Gathered();
        switch (Mood)
        {
            case Mood.Seeks:
                Eases(1f);
                Gets();
                Bulk.Turn(way, Tuning.Turns.At(Weight));
                // After whoever is there, but not away from its place.
                Vector2 off = new(At.X - Home.X, At.Z - Home.Z), goes = Keeps(way, far);
                if (off.Length() > Ward && Vector2.Dot(off, goes) > 0f) goes = Along(off, goes);
                // While they go over to somebody else it can only get out of the way, and up.
                if (_yields && its > 0) { Hover(-1.6f * way, 2.5f); break; }
                Hover(goes, 0.9f);
                // Whoever carries nothing is let be, as by everybody else.
                if (Calm > 0f && (_drawn < 0.9f || Since < 0.2f) || !fray.Worthy && Angry <= 0f || !fray.Lets(this)) break;
                // By where somebody is, and what it has.
                if (its == 0) { if (far < Furthest - 2f && (_yields || !Waits())) Begins(fray, Round.Rolls); }
                else if (far < Tuning.Reach && there >= Math.Min(its, 3)) Begins(fray, Picks(far, there));
                break;
            case Mood.Gathers: Winds(fray, way, far); break;
            case Mood.Strikes: Strikes(fray); break;
            default:
                Eases(1.4f);
                if (Mood == Mood.Rests) Gets();
                if (Round == Round.Rolls) Stand();
                else if (_flees > 0f && Mood == Mood.Rests) Flees(way, far);
                else Hover(default, 0.9f);
                if (Since < Pauses) break;
                Become(Mood.Seeks);
                Calm = _again > 0 ? 0f : Rng.Range(0.1f, 0.5f) + 0.25f * Weight;
                // Close in as they are they go out again at once. But after somebody whom it has thrown off their feet it throws one more.
                if (_again > 0 && Count(Bound.Its) > 0) { _again--; Begins(fray, Round == Round.Shuts && !Landed ? Round.Bursts : Round.Slings, 0.66f); }
                break;
        }
    }

    /// <summary>What is knocked out of the heaviest one runs back to it, for everything does. To take it away from it one has to have it.</summary>
    private void Gets()
    {
        if (!_yields && Exchange.Weight < Tuning.Full && Ground.Has(At.X, At.Z) && Ground.DepthAt(At.X, At.Z) > 0.04f) Drinking = 0.2f;
    }

    private float Pauses => Round switch { Round.Slings => _again > 0 ? 0.05f : 0.5f, Round.Bursts => 1.6f, Round.Shuts => _again > 0 ? 0.05f : 0.6f, _ => 0.3f };

    protected override float Flying => _flight;

    /// <summary>It wants them where its moons can fly: neither out of reach, nor in the middle with it.</summary>
    private Vector2 Keeps(Vector2 way, float far) => way * (Tuning.Walks.At(Weight) * (far > 12f ? 1f : far < 7.5f ? -1f : 0f));

    /// <summary>At the end of its ground it goes along that, and not back to whoever drives it there.</summary>
    private static Vector2 Along(Vector2 off, Vector2 goes)
    {
        Vector2 o = Vector2.Normalize(off), side = new(o.Y, -o.X);
        return (side * (Vector2.Dot(side, goes) < 0f ? -1f : 1f) - 0.25f * o) * goes.Length();
    }

    /// <summary>After a blow with everything it had close by it gets away, and they after it.</summary>
    private void Flees(Vector2 way, float far)
    {
        _flees = far > 9.5f ? 0f : _flees - Dt;
        Vector2 off = new(At.X - Home.X, At.Z - Home.Z), goes = way * -Darts;
        if (off.Length() > Ward && Vector2.Dot(off, goes) > 0f) goes = Along(off, goes);
        Hover(goes, 1.3f);
    }

    /// <summary>Some of them will be back soon.</summary>
    private bool Waits()
    {
        foreach (ref readonly Moon m in Moons)
            if (m.Bound is Bound.Nobody or Bound.Back && Ground.Land.SinkerAt(m.Which) is var s && !s.Gone && s.Full < Falls - 0.04f && new Vector2(s.At.X - At.X, s.At.Z - At.Z).Length() < 30f) return true;
        return false;
    }

    /// <summary>How many of them are where they belong.</summary>
    private int Gathered()
    {
        int sum = 0;
        foreach (ref readonly Moon m in Moons)
            if (m.Bound == Bound.Its && Ground.Land.SinkerAt(m.Which) is var s && new Vector2(s.At.X - At.X - _between.X, s.At.Z - At.Z - _between.Y).Length() < _out + 1.3f) sum++;
        return sum;
    }

    /// <summary>What suits how far somebody is off, but never the same for a third time.</summary>
    private Round Picks(float far, int its)
    {
        bool near = far < 5.4f, bursts = its > 2 && far < 12.5f;
        // Whoever draws it out of it stands right there, and what flies outwards would find nobody and leave it alone with them.
        if (near && _drawn > Holds && its > 1) return _last == Round.Shuts && _row >= 2 ? Round.Slings : Round.Shuts;
        Round round = near && its > 1 ? bursts && Rng.Chance(0.35f) ? Round.Bursts : Round.Shuts : bursts && Rng.Chance(0.42f) ? Round.Bursts : Round.Slings;
        if (round != _last || _row < 2) return round;
        return round == Round.Slings ? bursts ? Round.Bursts : Round.Slings : near && round == Round.Bursts && its > 1 ? Round.Shuts : bursts && round == Round.Shuts ? Round.Bursts : Round.Slings;
    }

    private void Begins(Fray fray, Round round, float share = 1f)
    {
        Gather(fray);
        if (share == 1f) (_row, _last) = (round == _last ? _row + 1 : 1, round);
        Round = round;
        Gathering *= share * round switch { Round.Slings => 0.95f, Round.Bursts => 1.1f, Round.Shuts => 1f, _ => 1.05f };
        _flight = round switch { Round.Bursts => 0.85f, Round.Shuts => 0.62f, _ => 1f };
        // And out again at once, for there they all are.
        if (round == Round.Shuts) _again = Weight < 0.5f && Count(Bound.Its) > 2 ? 1 : 0;
        if (round != Round.Slings) return;
        // The one that is furthest from whoever it means has the longest way to gather speed.
        var (from, best) = (-1, -2f);
        float there = MathF.Atan2(fray.Who.Body.At.X - At.X, fray.Who.Body.At.Z - At.Z);
        for (int i = 0; i < _many; i++)
            if (_moons[i].Bound == Bound.Its && -MathF.Cos(_moons[i].Angle - there) is var good && good > best) (from, best) = (i, good);
        _slung = from;
        // With less in it it has less patience.
        if (share == 1f) _again = Count(Bound.Its) < 3 ? 0 : Weight < 0.55f ? 2 : Rng.Chance(0.5f) ? 1 : 0;
    }

    private void Winds(Fray fray, Vector2 way, float far)
    {
        if (Round != Round.Rolls) Gets();
        float t = Tell;
        Vector2 to = way * far;
        switch (Round)
        {
            case Round.Slings:
                Hover(default, 0.9f);
                Eases(1f);
                // Somebody has filled it, and it has come down. Nobody throws such a thing.
                if (_slung < 0 || _moons[_slung].Bound is not (Bound.Its or Bound.Slung)) { (_slung, _again) = (-1, 0); Opened(1.2f); return; }
                if (t > 0.12f) _moons[_slung].Bound = Bound.Slung;
                if (t < 0.84f)
                {
                    Aimed = Soon(fray, MathF.Max(Gathering - Since, 0f) + 0.9f * far / Quick) + new Vector3(0f, 0.9f, 0f);
                    Bulk.Turn(way, Tuning.Turns.At(Weight));
                }
                break;
            case Round.Bursts:
                // Close, low and fast. And then there is nothing that keeps them.
                Hover(default, 0.9f);
                (_out, _high, _pace) = (Usual + (2.5f - Usual) * Smooth(0f, 0.7f, t), Low * (1f - Smooth(0.2f, 0.8f, t)) + 0.06f, Fast + 5f * t);
                // One of them is meant for somebody, and the others go where that leaves them.
                if (t > 0.6f) _pace = _out * Meets(MathF.Atan2(way.X, way.Y), MathF.Max(Gathering - Since, 0.04f));
                Aimed = At;
                break;
            case Round.Shuts:
                // Wide, and for a moment they all hang there, as it is with everything that goes round something here.
                Hover(default, 0.9f);
                (_out, _high, _pace) = (Usual + 1.9f * Smooth(0f, 0.7f, t), Low + 0.25f * t, Fast * (1f - 0.9f * Smooth(0.35f, 0.9f, t)));
                if (t > 0.45f) _pace = _out * Meets(MathF.Atan2(to.X - _between.X, to.Y - _between.Y), MathF.Max(Gathering * 0.9f - Since, 0.04f));
                Aimed = At;
                break;
            default:
                Stand();
                if (t < 0.82f)
                {
                    Vector3 soon = Soon(fray, MathF.Max(Gathering - Since, 0f) + far / Runs);
                    Vector2 there = new(soon.X - At.X, soon.Z - At.Z);
                    Bulk.Turn(there, 5f);
                    // It does not stop where somebody is.
                    _far = Math.Clamp(there.Length() + 4.5f, 7f, Furthest);
                    _way = Bulk.Ahead;
                    Aimed = At + Ahead3 * _far;
                }
                break;
        }
        if (Since < Gathering) return;
        if (Round == Round.Slings)
        {
            SeenSinker s = Ground.Land.SinkerAt(_moons[_slung].Which);
            _flight = (Aimed - s.At).Length() / Quick;
        }
        else if (Round == Round.Rolls) _flight = _far / Runs;
        Become(Mood.Strikes);
    }

    private void Strikes(Fray fray)
    {
        switch (Round)
        {
            case Round.Slings:
                Hover(default, 0.9f);
                Eases(1f);
                SeenSinker s = Ground.Land.SinkerAt(_moons[Math.Max(_slung, 0)].Which);
                bool over = _slung < 0 || _moons[_slung].Bound != Bound.Slung;
                if (!over && Since < _flight + 0.22f && !(Since > 0.3f && new Vector2(s.Speed.X, s.Speed.Z).Length() < 0.4f * Quick)) return;
                if (!over) Loose(_slung, 2.6f);
                _slung = -1;
                break;
            case Round.Bursts:
                Hover(default, 0.9f);
                _out = 2.5f + 13.5f * Math.Clamp(Since / _flight, 0f, 1f);
                (_high, _pace) = (0.06f, 0f);
                if (Since < _flight) return;
                // For as long as they are out there it is alone.
                for (int i = 0; i < _many; i++) if (_moons[i].Bound == Bound.Its) Loose(i, 1.1f + 0.35f * i);
                break;
            case Round.Shuts:
                Hover(default, 0.9f);
                float s2 = Math.Clamp(Since / _flight, 0f, 1f);
                (_out, _pace) = (Usual + 1.9f + (1.7f - Usual - 1.9f) * MathF.Pow(s2, 1.6f), 1.5f);
                if (Since < _flight) return;
                fray.Shake(this, new Vector2(At.X, At.Z), 0.35f);
                Exchange.Press(new Vector2(At.X, At.Z), 2.6f, 4f, 5);
                fray.Tell(What.Fell, Which, Which, At, -Vector3.UnitY, 0.6f, 0f);
                break;
            default:
                // Over whatever is in its way, and through what lies there. It takes that up as it goes.
                Vector2 soon = new Vector2(At.X, At.Z) + _way * 1.5f;
                bool ends = Since >= _flight || !Ground.Has(soon.X, soon.Y) || Since > 0.2f && Bulk.Level.Length() < 0.35f * Runs;
                Bulk.Step(_way * Runs, null, 70f, 0.5f, Ground);
                if (Ground.DepthAt(At.X, At.Z) > 0.08f && Exchange.Weight < Tuning.Full) Drinking = 0.5f;
                if (!ends) return;
                // A wheel that stands still falls over.
                Opened(1.7f);
                return;
        }
        if (Landed && Round is Round.Shuts or Round.Slings && _again == 0) _again = 1;
        _flees = Round == Round.Rolls || _again > 0 ? 0f : 1.5f;
        Become(Mood.Rests);
    }

    /// <summary>How fast they have to turn, in radians a second, for the next of them to be in that direction so many seconds from now.</summary>
    private float Meets(float angle, float seconds)
    {
        float least = MathF.Tau;
        foreach (ref readonly Moon m in Moons)
            if (m.Bound == Bound.Its && angle - m.Angle is var off) least = MathF.Min(least, off - MathF.Tau * MathF.Floor(off / MathF.Tau));
        return MathF.Min(least / seconds, 5f);
    }

    private void Hover(Vector2 goes, float high) => Bulk.Step(goes, high + 0.08f * MathF.Sin(1.3f * _time), 9f, Weight, Ground);

    /// <summary>They find back to their usual way.</summary>
    private void Eases(float quick)
    {
        float s = 1f - MathF.Exp(-Dt * quick / 0.35f);
        (_out, _high, _pace) = (_out + (Usual - _out) * s, _high + (Low - _high) * s, _pace + (Fast - _pace) * s);
    }

    // ---- what goes round -------------------------------------------------------------------------------

    /// <summary>It takes up what lies about there and is light enough.</summary>
    private void Gathers(Fray fray)
    {
        if (_many > 0) return;
        SeenLand seen = Ground.Land;
        for (int k = 0; k < seen.Sinkers && _many < Many; k++)
        {
            SeenSinker s = seen.SinkerAt(k);
            if (s.Gone || s.Hung != null || s.Radius > 1.15f || new Vector2(s.At.X - Home.X, s.At.Z - Home.Z).Length() > 30f) continue;
            _moons[_many++] = new Moon { Which = k, Angle = MathF.Atan2(s.At.X - At.X, s.At.Z - At.Z), Free = 0.3f };
        }
        _calls = 0.4f;
    }

    /// <summary>It stays where it broke, and nothing goes round it any more.</summary>
    internal override void Break()
    {
        Lets();
        (Home, _broke) = (At with { Y = Floor(At) }, true);
        base.Break();
    }

    private void Loose(int i, float seconds) => (_moons[i].Bound, _moons[i].Free) = (Bound.Nobody, seconds);

    private void Lets()
    {
        for (int i = 0; i < _many; i++) if (_moons[i].Bound != Bound.Nobody) Loose(i, 0.5f);
        _slung = -1;
    }

    /// <summary>Somebody has struck one of them, and that is how it goes now.</summary>
    internal override bool Batted(int thing)
    {
        for (int i = 0; i < _many; i++)
        {
            ref Moon m = ref _moons[i];
            if (m.Which != thing || m.Bound != Bound.Slung || Mood != Mood.Strikes) continue;
            // It goes where it was struck to. But it is light, and the heaviest thing far and wide is over there.
            (m.Bound, m.Free) = (Bound.Back, 1.1f);
            return true;
        }
        return false;
    }

    internal override bool Grasps(int thing)
    {
        foreach (ref readonly Moon m in Moons) if (m.Which == thing) return m.Bound is Bound.Its or Bound.Slung;
        return false;
    }

    /// <summary>One of them has run into it.</summary>
    internal override void Flung(int thing)
    {
        for (int i = 0; i < _many; i++)
        {
            if (_moons[i].Which != thing || _moons[i].Bound != Bound.Back) continue;
            Loose(i, 1.6f);
            if (Steady > 0f) return;
            // Right into its hoops. They stand still, and everything that went round with them comes loose.
            for (int j = 0; j < _many; j++) if (_moons[j].Bound is Bound.Its or Bound.Slung) Loose(j, 1.4f + 0.25f * j);
            _slung = -1;
            Opened(1.5f, 2.5f);
            return;
        }
    }

    /// <summary>Everything that goes round somebody, and who that is.</summary>
    private void Turns(Fray fray)
    {
        (_grows, _was) = (Math.Clamp((_out - _was) / Dt, -Quick, Quick), _out);
        float its = Exchange.Content, yours = fray.Lost || fray.Dropped ? 0f : fray.Who.Exchange.Content;
        _yields = yours > its + (_yields ? -Sways : Sways);
        (Grip, Yours) = (Math.Clamp((its + Sways - yours) / 40f, 0f, 1f), fray.Who.Body.At + new Vector3(0f, 1f, 0f));
        // Two that are heavy have their middle somewhere between them, and it is that which everything goes round. So one sees it coming that they will change over.
        Vector2 to = new(fray.Who.Body.At.X - At.X, fray.Who.Body.At.Z - At.Z);
        float away = MathF.Max(to.Length(), 0.1f), share = yours / MathF.Max(its + yours, 1f);
        _between += (to / away * MathF.Min(away * share, 2.3f * Smooth(0.28f, 0.5f, share)) - _between) * (1f - MathF.Exp(-Dt / 0.3f));
        _calls -= Dt;
        SeenLand seen = Ground.Land;
        for (int i = 0; i < _many; i++)
        {
            ref Moon m = ref _moons[i];
            SeenSinker s = seen.SinkerAt(m.Which);
            if (s.Gone) { m.Bound = Bound.Nobody; m.Free = 1f; continue; }
            m.Free = MathF.Max(m.Free - Dt, 0f);
            // Filled it is nobody's moon.
            if (s.Full > Falls && m.Bound != Bound.Nobody) { Loose(i, 1f); continue; }
            Bound holds = _yields ? Bound.Yours : Bound.Its;
            switch (m.Bound)
            {
                case Bound.Nobody:
                    if (m.Free > 0f || _calls > 0f || s.Full > Falls - 0.04f) continue;
                    Vector3 middle = _yields ? fray.Who.Body.At : At;
                    if (new Vector2(s.At.X - middle.X, s.At.Z - middle.Z).Length() > 30f) continue;
                    (m.Bound, m.Angle, _calls) = (holds, MathF.Atan2(s.At.X - middle.X, s.At.Z - middle.Z), 0.22f);
                    break;
                case Bound.Its or Bound.Yours when m.Bound != holds && _calls <= 0f && Mood is not (Mood.Gathers or Mood.Strikes):
                    Vector3 other = _yields ? fray.Who.Body.At : At;
                    (m.Bound, m.Angle, _calls) = (holds, MathF.Atan2(s.At.X - other.X, s.At.Z - other.Z), Apart);
                    fray.Tell(What.Turned, _yields ? Fray.Player : Which, m.Which, s.At + new Vector3(0f, 0.5f * s.Tall, 0f), Vector3.UnitY, 0.5f, 0f);
                    break;
                case Bound.Back when m.Free <= 0f: Loose(i, 1f); continue;
            }
            Steer(fray, i, s);
        }
        Spread(Bound.Its, _pace / MathF.Max(_out, 1f));
        Spread(Bound.Yours, -Faster / Closer);
    }

    /// <summary>They go on round, and keep the same way off each other.</summary>
    private void Spread(Bound bound, float turns)
    {
        int many = Count(bound);
        float room = MathF.Tau / Math.Max(many, 1);
        for (int i = 0; i < _many; i++)
        {
            if (_moons[i].Bound != bound) continue;
            float by = turns;
            for (int j = 0; j < _many; j++)
            {
                if (j == i || _moons[j].Bound != bound) continue;
                float off = MathF.IEEERemainder(_moons[i].Angle - _moons[j].Angle, MathF.Tau);
                if (MathF.Abs(off) < room) by += (off == 0f ? i - j : MathF.Sign(off)) * (room - MathF.Abs(off)) * 1.6f;
            }
            _moons[i].Angle = MathF.IEEERemainder(_moons[i].Angle + by * Dt, MathF.Tau);
        }
    }

    /// <summary>Pushes one of them to where it belongs, as hard as such a thing can be pushed.</summary>
    private void Steer(Fray fray, int i, in SeenSinker s)
    {
        const float late = 0.07f;
        ref readonly Moon m = ref _moons[i];
        Vector3 to, goes, bends = Vector3.Zero;
        float firm = 26f, calms = 9.5f, most = Mood == Mood.Strikes ? 85f : 48f;
        switch (m.Bound)
        {
            case Bound.Slung when Mood == Mood.Strikes:
                // What it throws goes the way all weight goes here. Whoever is heavy has to be quicker.
                Vector3 chest = fray.Who.Body.At + new Vector3(0f, 0.7f, 0f), at = s.At + new Vector3(0f, 0.5f * s.Tall, 0f);
                Vector3 off = Aimed - at, way = Since < 0.8f * _flight && off.Length() > 0.5f ? Vector3.Normalize(off) : Vector3.Normalize(new Vector3(s.Speed.X, MathF.Min(s.Speed.Y, 0f), s.Speed.Z) + new Vector3(0f, 0f, 1e-3f));
                Aimed += Vector3.Normalize(chest - Aimed + new Vector3(0f, 1e-3f, 0f)) * MathF.Min((chest - Aimed).Length(), 3.2f * fray.Who.Exchange.Weight * Dt);
                Push(m.Which, s, (way * Quick - s.Speed) * 13f, 90f);
                return;
            case Bound.Slung:
                // It hangs beside it and above, as a hand goes back.
                Vector2 aims = new(Aimed.X - At.X, Aimed.Z - At.Z);
                aims = aims.Length() > 0.1f ? Vector2.Normalize(aims) : Bulk.Ahead;
                to = At + new Vector3(aims.Y * 2.7f - aims.X * 0.9f, 2.7f, -aims.X * 2.7f - aims.Y * 0.9f);
                goes = Vector3.Zero;
                (firm, calms) = (34f, 10.5f);
                break;
            case Bound.Back:
                Vector3 back = Middle - s.At - new Vector3(0f, 0.5f * s.Tall, 0f);
                Push(m.Which, s, Vector3.Normalize(back) * 16f - new Vector3(0f, 3f * s.Speed.Y, 0f), 40f);
                return;
            default:
                bool yours = m.Bound == Bound.Yours;
                Vector3 middle = yours ? fray.Who.Body.At : At + new Vector3(_between.X, 0f, _between.Y), moves = yours ? fray.Who.Body.Speed : Bulk.Speed;
                float grows = yours ? 0f : _grows, r = (yours ? Closer : _out) + grows * late, turns = yours ? -Faster / Closer : _pace / MathF.Max(_out, 1f);
                var (sin, cos) = MathF.SinCos(m.Angle + turns * late);
                to = middle + new Vector3(sin * r, 0f, cos * r);
                float floor = Ground.Land.Has(to.X, to.Z) ? Ground.Land.GroundAt(to.X, to.Z) + Ground.Land.DepthAt(to.X, to.Z) : middle.Y;
                to.Y = MathF.Max(floor + (yours ? 0.35f : _high), middle.Y - (yours ? 0.3f : 2.2f));
                goes = new Vector3(cos, 0f, -sin) * (turns * r) + new Vector3(sin, 0f, cos) * grows + moves * new Vector3(1f, 0.3f, 1f);
                bends = new Vector3(sin, 0f, cos) * (-turns * turns * r);
                break;
        }
        Vector3 from = s.At + s.Speed * late, gap = to - from;
        // From far away it comes as fast as it can, and no faster.
        float far = gap.Length(), fast = 11f;
        if (far > (Mood == Mood.Strikes ? 3f : 1.2f)) { goes += gap / far * MathF.Min(far * 3f, fast); gap *= 0.35f / far; bends = Vector3.Zero; }
        Push(m.Which, s, gap * firm + (goes - s.Speed) * calms + bends, most);
    }

    private void Push(int which, in SeenSinker s, Vector3 how, float most)
    {
        if (how.Length() is var hard && hard > most) how *= most / hard;
        Exchange.Push(which, how * (Dt * s.Mass));
    }

    // ---- what it strikes with --------------------------------------------------------------------------

    internal override bool Fooled(Vector3 there) => Round is Round.Shuts or Round.Rolls;

    internal override Blow Blow(Vector3 way)
    {
        Blow blow = base.Blow(way);
        return Round switch
        {
            Round.Slings => blow with { Loss = 0.82f * blow.Loss, Behind = 30f, Heavy = false },
            Round.Bursts => blow with { Loss = 0.9f * blow.Loss, Behind = 33f, Heavy = false },
            // Whoever is full to the brim breaks between them, as anybody does who is struck hard enough.
            Round.Shuts => blow with { Behind = 38f, Heavy = true },
            _ => blow with { Loss = 1.3f * blow.Loss, Push = 1.3f * blow.Push },
        };
    }

    internal override bool Hits(Vector3 tip, float size, Vector3 feet, float wide, float tall)
    {
        if (Round is Round.Slings or Round.Rolls) return base.Hits(tip, size, feet, wide, tall);
        foreach (ref readonly Moon m in Moons)
        {
            if (m.Bound != Bound.Its) continue;
            SeenSinker s = Ground.Land.SinkerAt(m.Which);
            if (new Vector2(s.At.X - feet.X, s.At.Z - feet.Z).Length() < s.Radius + wide + 0.12f && s.At.Y < feet.Y + tall && s.Top > feet.Y + 0.15f) return true;
        }
        return false;
    }

    protected override void Hold(float dt)
    {
        if (Round == Round.Slings && _slung >= 0 && Mood is Mood.Gathers or Mood.Strikes)
        {
            SeenSinker s = Ground.Land.SinkerAt(_moons[_slung].Which);
            (Tip, Size) = (s.At + new Vector3(0f, 0.5f * s.Tall, 0f), s.Radius + 0.05f);
            return;
        }
        Size = 1.45f;
        if (Rolls) Tip = At + new Vector3(0f, 0.9f, 0f);
        else if (Drinking > 0f) Tip = At with { Y = Floor(At) + 0.3f };
        else Lead(Middle, 0.05f, dt);
    }
}
