using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>Something that happened between some of them, for whoever shows it.</summary>
public enum What
{
    /// <summary>A blow went in, or most of it rang off.</summary>
    Struck, Rang,
    /// <summary>It went into what somebody had left behind when they slipped.</summary>
    Cheated,
    /// <summary>It only moved the air.</summary>
    Wafted,
    /// <summary>Weight was taken out of somebody and kept.</summary>
    Robbed,
    /// <summary>There was nothing in them, or somebody broke who was brimful.</summary>
    CastOff, Broke,
    Woke,
    /// <summary>Something heavy came down on the land.</summary>
    Fell,
    /// <summary>Weight was thrown at somebody and stayed with them, or they took it out of the air.</summary>
    Given, Caught,
    /// <summary>A vessel was struck and flies, or it has gone over to somebody who has more in them.</summary>
    Batted, Turned,
}

/// <param name="Who">Whom it happened to, by number, and through whom. See <see cref="Fray.Player"/>.</param>
/// <param name="Hard">How hard it was, 0 to 1.</param>
/// <param name="Much">How much was lost, in m³.</param>
public readonly record struct Tale(What What, int Who, int By, Vector3 At, Vector3 Way, float Hard, float Much);

/// <summary>
/// Everybody on a land, one step after the other, and what they do to each other. It is the same in play, for bots and in tests. With nobody but whoever is played on the land it does
/// nothing of its own.
///
/// Everybody has an <see cref="Exchange"/>. Those take their turns on the thread of the land, always in the same order, so what goes from one to another is never lost either.
/// </summary>
public sealed partial class Fray(Land land, SeenLand seen, Somebody who, FightTuning? tuning = null, ulong seed = 1)
{
    /// <summary>So many others there are on a land at most. Whoever draws them makes room for that many.</summary>
    public const int Most = 16;
    /// <summary>The number of whoever is played, and of nobody.</summary>
    public const int Player = -1, Nobody = -2;
    private const float Dt = Body.StepSeconds;

    private readonly FightTuning _t = tuning ?? FightTuning.Default;
    private readonly HashSet<int> _swept = [];
    private int _sweep = -1;
    private Remnant? _clay;
    private float _time, _began = -9f, _fallen;

    public Origin Origin { get; } = new();
    /// <summary>All that is heavy here, where weight leans towards weight.</summary>
    public Lodes Lodes { get; } = new();
    public Silts Silts { get; private set; } = new();
    public Somebody Who => who;
    public FightTuning Tuning => _t;
    public List<Foe> Foes { get; } = [];
    /// <summary>What happened in the last step.</summary>
    public List<Tale> News { get; } = [];
    /// <summary>Whoever is played has been cast off.</summary>
    public bool Lost => who.Body.Stance == Stance.Cast;
    /// <summary>The great one of a depth, if this is its land.</summary>
    public Great? Great { get; private set; }
    public Sounder? Guardian => Great as Sounder;
    public bool CanLook => Great?.Engaged != true && !Origin.Alone && !Origin.Aloft && who.Body.Stance == Stance.Stand &&
        who.Body.Lost <= 0 && who.Reels <= 0 && !who.Swing.Busy && who.Choice == 0 && Nearest > 9f;

    /// <summary>How far away the nearest of the others is who is awake, in metres. Very far if there is nobody.</summary>
    public float Nearest
    {
        get
        {
            float least = 999f;
            foreach (Foe foe in Foes) if (foe.Awake) least = MathF.Min(least, (foe.At - who.Body.At).Length());
            return least;
        }
    }

    /// <summary>Puts one of them on the land. Only between two steps of it.</summary>
    /// <param name="full">How full it is, 0 to 1, if not as usual.</param>
    /// <param name="awake">Whether it knows already that there is somebody.</param>
    public Foe Add(Kind kind, float x, float z, float? full = null, bool awake = false, float facing = 0f)
    {
        int which = Foes.Count;
        Foe foe = kind switch
        {
            Kind.Ewer => new Ewer(which, land, seen, _t, seed),
            Kind.Toller => new Toller(which, land, seen, _t, seed),
            Kind.Moult => new Moult(which, land, seen, _t, seed),
            Kind.Sounder => new Sounder(which, land, seen, _t, seed),
            Kind.Swarf => new Swarf(which, land, seen, _t, seed),
            Kind.Gemel => new Gemel(which, land, seen, _t, seed),
            Kind.Ladle => new Ladle(which, land, seen, _t, seed),
            Kind.Quern => new Quern(which, land, seen, _t, seed),
            Kind.Orrery => new Orrery(which, land, seen, _t, seed),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        foe.Begin(x, z, full ?? foe.Tuning.Full, facing, awake);
        if (foe is Great great) Great = great;
        if (foe is Sounder sounder) who.Ground.Root = sounder;
        Foes.Add(foe);
        return foe;
    }

    /// <summary>
    /// Whoever is played goes on to another land, with all that they carry, and leaves the others behind. The land that is seen has to be that one already (<see cref="SeenLand.Become"/>), and
    /// whoever is played has to begin there after that. Only between two steps.
    /// </summary>
    public void Enter(Land other, ulong luck)
    {
        Origin.Leave();
        who.Leave();
        (land, seed) = (other, luck);
        Silts = new();
        ClearFoes();
        _clay = null;
        News.Clear();
        _swept.Clear();
        (_sweep, _began, _fallen) = (-1, _time - 9f, 0f);
        who.Others.Clear();
        if (Strand.All.Count > 0 || other.Falls.Count > 0) { Strand.Feed(other, luck); _fed = Strand.Changes; }
        Rim.Forget();
        Tackle.Arrive(Strand, luck);
        who.Exchange.Enter(other);
    }

    private void ClearFoes()
    {
        Great = null;
        who.Ground.Root = null;
        Foes.Clear();
    }

    // At the last completed step there may be a receipt without a next order.
    // Settle it before both the visit and the frozen vessel for the dive.
    private void SettleHands()
    {
        Silts.Remember(who.Body.At, who.Exchange.SeenAtHandOver);
        who.Settle();
    }

    public void Depart() => SettleHands();

    /// <summary>On the thread of whoever steps everybody, between two steps of the land.</summary>
    public void HandOver()
    {
        if (_clay != null)
        {
            // A waiting pose in an older save has exactly the same layout. Nobody can
            // change shape in the interval between the blow and this handover.
            land.Remains.Add(_clay.Settle(land) with { Owner = Origin.Now });
            _clay = null;
        }
        SettleHands();
        Feed();
        Rim.Look(land);
        Origin.Rain(land);
        who.Exchange.HandOver();
        foreach (Foe foe in Foes) foe.Exchange.HandOver();
        Silts.HandOver(land, new(who.Body.At.X, who.Body.At.Z));
    }

    /// <summary>On the thread of the land, before each of its steps.</summary>
    public void Act()
    {
        who.Exchange.Act();
        foreach (Foe foe in Foes) foe.Exchange.Act();
        Silts.Act(land);
    }

    /// <summary>All that the others carry, in units.</summary>
    public long Carried
    {
        get
        {
            long sum = 0;
            foreach (Foe foe in Foes) sum += foe.Exchange.Carried;
            return sum;
        }
    }

    /// <summary>One step of <see cref="Body.StepSeconds"/> for everybody.</summary>
    public void Step(in Wish wish, Onlooker? eye = null)
    {
        if (Inward(wish)) return;
        who.Slope.Step(default);
        News.Clear();
        who.Exchange.Gouts.Clear();
        foreach (Foe foe in Foes) foe.Exchange.Gouts.Clear();
        _time += Dt;
        who.Hidden = Origin.Alone;
        var outside = Tackle.Outside(who.Slope.Outside(wish));
        // With no foes, Showing can supply its own partner for a demonstration.
        if (Foes.Count != 0)
        {
            who.Others.Clear();
            foreach (Foe foe in Foes)
                if (foe.There && foe.Mood != Mood.Sleeps) who.Others.Add(new Other(foe.Which, foe.At, foe.Bulk.Speed, foe.Wide, foe.Tall, foe.Awake, foe.Exchange, foe.Slack));
        }
        // The last halted step clears the timer but keeps the preceding order.
        bool freshOrder = who.Halts <= 0;
        Lodes.Find(this, seen);
        who.Lodes = Lodes;
        who.Step(outside);
        Silts.Step(seen, who, freshOrder, land.Falls);
        if (Foes.Count == 0) return;
        Origin.Stir(this, seen, eye);
        foreach (Foe foe in Foes)
            if (!Buried(foe)) foe.Step(this);
        Tie();
        Apart();
        Sweeps();
        Blows();
        Falls();
        if (Lodes.Any) Flung();
        foreach (Foe foe in Foes) Soak(foe);
        if (Ease > 0f) Recall();
    }

    // ---- what the others want to know ------------------------------------------------------------------

    /// <summary>Whether there is enough in whoever is played to be worth anything.</summary>
    internal bool Worthy => !Lost && who.Exchange.Weight > _t.Worth;

    /// <summary>Whether whoever is played has fallen over the edge. Nobody goes after them, and whatever was aimed at them goes where they were.</summary>
    internal bool Dropped => who.Body.Lost > 0f;

    /// <summary>Whether one of them is after whoever is played, and which way and how far that is, from one edge to the other's middle.</summary>
    internal bool Hunts(Foe foe, out Vector2 to, out float far)
    {
        to = new Vector2(who.Body.At.X - foe.At.X, who.Body.At.Z - foe.At.Z);
        far = to.Length();
        bool hangs = who.Body.At.Y - foe.At.Y > 7f;
        return !Lost && !Dropped && !hangs && (Worthy || foe.Angry > 0f) && far < (foe.Angry > 0f ? _t.Follow : 0.75f * _t.Follow);
    }

    /// <summary>
    /// How gently they all go about it, 0 to 1. Whoever has not done this for days gets more time to see what is coming, has to do with one of them after the other, and loses less. That wears off
    /// while they fight, and not before, so it does not matter how long they walk about first.
    /// </summary>
    public float Ease { get; private set; }

    /// <summary>Whoever is played has been away for so many hours.</summary>
    public void Welcome(double hours)
    {
        if (hours >= Lands.Away.Long) Ease = 1f;
    }

    private void Recall()
    {
        bool busy = false;
        foreach (Foe foe in Foes) busy |= foe.Awake && (foe.At - who.Body.At).LengthSquared() < 196f;
        if (busy) Ease -= Dt / 100f;
        foreach (Tale tale in News) if (tale is { What: What.CastOff, Who: >= 0 }) Ease -= 0.25f;
        Ease = MathF.Max(Ease, 0f);
    }

    /// <summary>Whether it is its turn to strike. Not all of them may at once.</summary>
    internal bool Lets(Foe foe)
    {
        if (_time - _began < _t.After + 0.8f * Ease || who.Reels > 0f) return false;
        int busy = 0;
        foreach (Foe other in Foes) if (other != foe && other.Mood is Mood.Gathers or Mood.Strikes) busy++;
        return busy < (Ease > 0.5f ? 1 : _t.AtOnce);
    }

    internal void Began(Foe foe) => _began = _time;

    internal void Tell(What what, int whom, int by, Vector3 at, Vector3 way, float hard, float much) => News.Add(new Tale(what, whom, by, at, way, hard, much));

    /// <summary>The ground shakes, and what stands on it near by is thrown up, the lighter it is the higher.</summary>
    internal void Shake(Foe foe, Vector2 at, float force)
    {
        float reach = 2.5f + 7f * force;
        foreach (var (k, s) in foe.Ground.Around)
        {
            Vector2 way = new Vector2(s.At.X, s.At.Z) - at;
            float far = way.Length(), share = 1f - far / reach;
            if (share <= 0f || !s.Rests) continue;
            way /= MathF.Max(far, 0.5f);
            foe.Exchange.Push(k, new Vector3(way.X * 4.5f, 6.5f, way.Y * 4.5f) * (force * share));
        }
    }

    // ---- between two bodies ----------------------------------------------------------------------------

    /// <summary>What is drawn out of somebody is a cord between the two, as it is between somebody and a sinker (<see cref="Somebody"/>). The lighter one comes.</summary>
    private void Tie()
    {
        const float pull = 7f, near = 1.6f, quick = 6f;
        int out_ = who.Aim.Out;
        if (out_ < 0 || out_ >= Foes.Count || who.Drawing <= 0f || who.Exchange.Came <= 0f) return;
        Foe foe = Foes[out_];
        if (foe is Great) return;
        Vector3 way = foe.Middle - who.Body.At - new Vector3(0f, 1f, 0f);
        float far = way.Length(), room = far - foe.Wide - near;
        if (room <= 0f) return;
        way /= far;
        float closing = Vector3.Dot(who.Body.Speed - foe.Bulk.Speed, way), much = pull * who.Drawing * MathF.Min(room, 1f) * Math.Clamp(1f - closing / quick, 0f, 1f) * Dt;
        if (who.Practice.Back == Piece.Yoke && who.Body.OnGround && who.Body.Wanted.LengthSquared() < 0.01f)
        {
            // Stand and brace. Even a planted foot skids towards us. An impulse
            // alone would disappear into the other body's braking on the next step.
            float grade = who.Practice.Stage(Piece.Yoke);
            foe.Bulk.Aside(new Vector2(-way.X, -way.Z) * (much * (0.95f + grade * 0.2f) / Math.Max(1f, foe.Mass)));
            who.Practice.Open(who.Body.At, Piece.Yoke, 3f * Dt);
        }
        foe.Bulk.Shove(way * new Vector3(1f, 0f, 1f) * (-much / foe.Mass));
        if (!who.Body.OnGround) who.Body.Shove(Vector3.Zero, way * (much / who.Mass));
    }

    /// <summary>Nobody goes through anybody. The lighter one gives way.</summary>
    private void Apart()
    {
        for (int i = 0; i < Foes.Count; i++)
        {
            Foe a = Foes[i];
            if (!a.There || a.Mood == Mood.Sleeps) continue;
            if (!Lost && Over(a.At, a.Tall, who.Body.At, Somebody.Tall))
            {
                var off = new Vector2(who.Body.At.X - a.At.X, who.Body.At.Z - a.At.Z);
                float away = off.Length(), room = 0.8f * a.Wide + Somebody.Wide - away;
                // A slip gets through between two of them.
                if (room > 0f && who.Body.Stance != Stance.Slip && a is not Orrery { Rolls: true })
                {
                    Vector2 way = away > 1e-3f ? off / away : a.Bulk.Ahead;
                    float mine = a is Great ? 1f : a.Mass / (a.Mass + who.Mass), by = MathF.Min(room, 0.05f);
                    who.Body.Shove(new Vector3(way.X, 0f, way.Y) * (by * mine), Vector3.Zero);
                    a.Bulk.Aside(way * (-by * (1f - mine)));
                }
            }
            for (int j = i + 1; j < Foes.Count; j++)
            {
                Foe b = Foes[j];
                if (!b.There || b.Mood == Mood.Sleeps || !Over(a.At, a.Tall, b.At, b.Tall)) continue;
                var off = new Vector2(b.At.X - a.At.X, b.At.Z - a.At.Z);
                float away = off.Length(), room = 1.15f * (a.Wide + b.Wide) - away;
                if (room <= 0f) continue;
                Vector2 way = away > 1e-3f ? off / away : new Vector2(1f, 0f);
                float share = b.Mass / (a.Mass + b.Mass), by = MathF.Min(room, 0.03f);
                a.Bulk.Aside(way * (-by * share));
                b.Bulk.Aside(way * (by * (1f - share)));
            }
        }
    }

    private static bool Over(Vector3 a, float tallA, Vector3 b, float tallB) => a.Y < b.Y + tallB && b.Y < a.Y + tallA;

    /// <summary>What is poured on somebody also pushes them a little.</summary>
    private void Soak(Foe foe)
    {
        if (foe.Exchange.Hosed is var hosed && hosed == Vector3.Zero || !foe.There) return;
        foe.Bulk.Shove(hosed * new Vector3(1f, 0f, 1f) * ((who.Slope.Has(Gift.Drench) ? 0.033f : 0.012f) / foe.Mass));
    }

    // ---- blows -----------------------------------------------------------------------------------------

    /// <summary>What whoever is played swings, and what they come down with.</summary>
    private void Sweeps()
    {
        Swing swing = who.Swing;
        Vector3 at = who.Body.At;
        float w = swing.Weight, content = who.Exchange.Content;
        if (swing.Busy)
        {
            if (swing.Count != _sweep) { _sweep = swing.Count; _swept.Clear(); }
            SweepTuning t = swing.Tuning;
            bool cracks = swing.Fell && swing.Now == Sweep.Over;
            float wide = _t.Cracks.At(w), stops = 0f;
            bool rings = false;
            if (who.Halts <= 0f)
                foreach (Foe foe in Foes)
                {
                    if (!foe.There || _swept.Contains(foe.Which)) continue;
                    var to = new Vector2(foe.At.X - at.X, foe.At.Z - at.Z);
                    Vector3 way;
                    if (cracks)
                    {
                        var off = new Vector2(foe.At.X - swing.Bob.X, foe.At.Z - swing.Bob.Z);
                        if (off.Length() - foe.Wide > wide || !Over(foe.At, foe.Tall, swing.Bob - new Vector3(0f, 0.9f, 0f), 2.4f)) continue;
                        way = new Vector3(to.X, 0f, to.Y);
                    }
                    else
                    {
                        if (!swing.Finds(to, foe.Wide, foe.At.Y - at.Y, foe.At.Y - at.Y + foe.Tall, who.Body.Facing)) continue;
                        // Along with the sweep, and away.
                        float turned = who.Body.Facing + swing.Turn;
                        Vector3 along = swing.Upright || swing.Now == Sweep.Out ? Vector3.Zero : new Vector3(MathF.Cos(turned), 0f, -MathF.Sin(turned)) * MathF.Sign(swing.Turn - swing.Before);
                        way = Unit(new Vector3(to.X, 0f, to.Y)) * 1.2f + along * 0.8f;
                    }
                    _swept.Add(foe.Which);
                    var blow = new Blow(Unit(way), t.Loss.At(w), t.Push.At(w), t.Lift.At(w), _t.Lead + t.Weight * content, t.Stops.At(w), t.Heavy);
                    float bites = Strike(foe, blow, Player, cracks ? foe.Middle : Near(foe, swing.Bob));
                    stops = MathF.Max(stops, blow.Stops * (bites < 0f ? 0f : bites < _t.Rings ? 0.7f : 1f));
                    rings |= bites >= 0f && bites < _t.Rings;
                }
            if (Lodes.Any && who.Halts <= 0f) rings |= Bats(swing, w);
            if (stops > 0f) who.Halt(stops);
            if (rings && !swing.Upright && swing.Now != Sweep.Round) swing.Ring();
        }
        if ((who.Body.Tidings & Tidings.Slammed) != 0)
        {
            w = who.Body.Weight;
            float force = Somebody.Slam(who.Body.Impact, w), wide = _t.SlamWide.At(w) * (0.6f + 0.4f * force), stops = 0f;
            if (who.Slope.Has(Gift.Shock)) wide *= 1.25f;
            foreach (Foe foe in Foes)
            {
                var to = new Vector2(foe.At.X - at.X, foe.At.Z - at.Z);
                if (!foe.There || to.Length() - foe.Wide > wide || !Over(foe.At, foe.Tall, at - new Vector3(0f, 0.8f, 0f), 2.6f)) continue;
                float share = 1f - 0.5f * MathF.Max(to.Length() - foe.Wide, 0f) / wide;
                var blow = new Blow(Unit(new Vector3(to.X, 0f, to.Y)), _t.SlamLoss.At(w) * share * (0.5f + 0.5f * force), 7f * share, 4.5f * share, (_t.Lead + content) * (0.7f + 0.5f * force), 0.05f + 0.07f * w, true);
                if (Strike(foe, blow, Player, foe.Middle) >= 0f) stops = blow.Stops;
            }
            if (stops > 0f) who.Halt(stops);
        }
    }

    /// <summary>Where weight draws weight a vessel that is struck goes on, for there it has somewhere to go to. The lighter it is the faster.</summary>
    /// <returns>Whether the sweep rang off one that somebody else has.</returns>
    private bool Bats(Swing swing, float w)
    {
        bool rings = false;
        Vector3 at = who.Body.At;
        foreach (var (k, s) in who.Ground.Around)
        {
            if (k == who.Rides || s.Hung != null || _swept.Contains(Lodes.Vessels + k) || Great?.Spares(k, Player) == true) continue;
            var to = new Vector2(s.At.X - at.X, s.At.Z - at.Z);
            if (to.Length() > 7f || !swing.Finds(to, s.Radius, s.At.Y - at.Y, s.Top - at.Y, who.Body.Facing)) continue;
            _swept.Add(Lodes.Vessels + k);
            Vector3 way = Unit(new Vector3(to.X, 0f, to.Y));
            float fast = (6f + 1.1f * swing.Tuning.Push.At(w)) * MathF.Min(1f, 0.75f / s.Mass);
            bool back = Great?.Batted(k) == true;
            if (!back && Great?.Grasps(k) == true)
            {
                // It has hold of that one. All one gets from it is the blow back.
                who.Exchange.Push(k, way * (3f * s.Mass));
                who.Halt(swing.Tuning.Stops.At(w));
                Tell(What.Rang, Nobody, Player, s.At + new Vector3(0f, 0.5f * s.Tall, 0f) - way * s.Radius, way, 0.5f, 0f);
                rings = true;
                continue;
            }
            who.Exchange.Push(k, (way * fast + new Vector3(0f, 1.5f, 0f) - (back ? s.Speed : default)) * s.Mass);
            who.Halt(0.6f * swing.Tuning.Stops.At(w));
            Tell(What.Batted, Nobody, Player, s.At + new Vector3(0f, 0.5f * s.Tall, 0f) - way * s.Radius, way, MathF.Min(fast / 14f, 1f), 0f);
        }
        return rings;
    }

    private static Vector3 Unit(Vector3 v) => v.Length() is var far && far > 1e-4f ? v / far : Vector3.UnitZ;

    /// <summary>Where something that comes from there meets somebody.</summary>
    private static Vector3 Near(Foe foe, Vector3 from)
    {
        Vector3 at = foe.At, off = from - at;
        var level = new Vector3(off.X, 0f, off.Z);
        return at + Unit(level) * MathF.Min(level.Length(), foe.Wide) + new Vector3(0f, Math.Clamp(off.Y, 0.2f * foe.Tall, 0.9f * foe.Tall), 0f);
    }

    /// <summary>What the others strike with. It finds whoever is in the way, and that may be one of their own.</summary>
    private void Blows()
    {
        foreach (Foe foe in Foes)
        {
            bool strikes = foe.Mood == Mood.Strikes;
            if (!strikes && !foe.Fell || foe.Halts > 0f) continue;
            float size = foe.Fell && foe is not Sounder ? 1.35f + 0.8f * foe.Weight : foe.Size;
            Vector3 tip = foe.Kind == Kind.Moult ? foe.Middle : foe.Tip, moved = foe.Tip - foe.Before;
            if (who.Stays > 0f && foe.Hits(tip, size, who.Left, Somebody.Wide, Somebody.Tall) && foe.Finds(Player)) Cheat(foe);
            else if (foe.Hits(tip, size, who.Body.At, Somebody.Wide, Somebody.Tall) && foe.Finds(Player))
            {
                Vector3 away = who.Body.At - foe.At, way = Unit(new Vector3(moved.X, 0f, moved.Z) * 8f + Unit(new Vector3(away.X, 0f, away.Z)));
                Strike(foe, foe.Blow(way));
            }
            foreach (Foe other in Foes)
            {
                if (other == foe || !other.There || other.Mood == Mood.Sleeps || !foe.Hits(tip, size, other.At, other.Wide, other.Tall) || !foe.Finds(other.Which)) continue;
                Vector3 away = other.At - foe.At;
                Blow blow = foe.Blow(Unit(new Vector3(away.X, 0f, away.Z)));
                Strike(other, blow with { Loss = blow.Loss * 0.6f, Stops = 0f }, foe.Which, Near(other, tip));
            }
        }
    }

    /// <summary>What comes down out of the air on somebody is a blow like any other, and the hardest there is.</summary>
    private void Falls()
    {
        _fallen = MathF.Max(0f, _fallen - Dt);
        if (_fallen <= 0f && !Lost)
            foreach (var (k, s) in who.Ground.Around)
                if (k != who.Rides && !Held(k) && Crushes(s, who.Body.At, Somebody.Wide, Somebody.Tall, out Blow blow)) { _fallen = 0.8f; Strike(null, blow); break; }
        foreach (Foe foe in Foes)
        {
            if (!foe.There || foe.Steady > 0f || foe.Bruised > 0f) continue;
            foreach (var (k, s) in foe.Ground.Around)
            {
                if (Held(k) || s.Full <= Orrery.Falls && Great?.Spares(k, foe.Which) == true || !Crushes(s, foe.At, foe.Wide, foe.Tall, out Blow blow)) continue;
                if (Lodes.Any) foe.Bruised = 0.3f;
                Strike(foe, blow, Nobody, foe.Middle);
                break;
            }
        }
    }

    /// <summary>What somebody has hold of does not fall. It strikes as they want it to, and never them: what is thrown at somebody right beside it comes past the thrower's own head.</summary>
    private bool Held(int thing) => Great?.Grasps(thing) == true || Great?.Spares(thing, Player) == true;

    private bool Crushes(in SeenSinker s, Vector3 feet, float wide, float tall, out Blow blow)
    {
        blow = default;
        float dx = feet.X - s.At.X, dz = feet.Z - s.At.Z, near = s.Radius + 0.5f * wide;
        if (s.Speed.Y > -_t.Falls || dx * dx + dz * dz > near * near || s.At.Y > feet.Y + tall || s.Top < feet.Y + 0.3f) return false;
        // As heavy as somebody with so much in them.
        float behind = Vessel.Most * s.Mass / 3.2f;
        blow = new Blow(Unit(new Vector3(dx, 0f, dz)), _t.FallsLoss * behind, 9f, 1.5f, 1.5f * behind, 0.12f, true);
        return true;
    }

    /// <summary>Lower down vessels fly about, to whatever is heavy. One that runs into somebody is a blow as well.</summary>
    private void Flung()
    {
        if (_fallen <= 0f && !Lost)
            foreach (var (k, s) in who.Ground.Around)
                if (k != who.Rides && Great?.Spares(k, Player) != true && Flies(s, who.Body.Speed, who.Body.At, Somebody.Wide, Somebody.Tall, out Blow blow))
                {
                    _fallen = 0.5f;
                    Strike(Great?.Spares(k, Great.Which) == true ? Great : null, blow);
                    break;
                }
        foreach (Foe foe in Foes)
        {
            if (!foe.There || foe.Mood == Mood.Sleeps || foe.Bruised > 0f) continue;
            foreach (var (k, s) in foe.Ground.Around)
            {
                if (Great?.Spares(k, foe.Which) == true || !Flies(s, foe.Bulk.Speed, foe.At, foe.Wide, foe.Tall, out Blow blow)) continue;
                foe.Bruised = 0.3f;
                Strike(foe, blow, Great?.Spares(k, Player) == true ? Player : Nobody, Near(foe, s.At + new Vector3(0f, 0.5f * s.Tall, 0f)));
                foe.Exchange.Push(k, blow.Way * (-6f * s.Mass));
                if (foe is Great great) great.Flung(k);
                break;
            }
        }
    }

    private bool Flies(in SeenSinker s, Vector3 speed, Vector3 feet, float wide, float tall, out Blow blow)
    {
        blow = default;
        var off = new Vector2(feet.X - s.At.X, feet.Z - s.At.Z);
        float near = s.Radius + 0.85f * wide;
        if (s.Hung != null || off.LengthSquared() > near * near || s.At.Y > feet.Y + tall || s.Top < feet.Y + 0.25f) return false;
        var goes = new Vector2(s.Speed.X, s.Speed.Z);
        Vector2 closing = goes - new Vector2(speed.X, speed.Z);
        float fast = MathF.Min(closing.Length(), goes.Length());
        if (fast < _t.Flies || Vector2.Dot(closing, off) <= 0f) return false;
        // Fired clay counts for something even if there is nothing in it.
        float behind = Vessel.Most * s.Mass / 3.2f + 10f;
        blow = new Blow(Unit(new Vector3(off.X, 0f, off.Y) + 0.06f * new Vector3(goes.X, 0f, goes.Y)), _t.FliesLoss * fast * (0.7f + 0.3f * s.Mass), 2f + 0.4f * fast, 1.2f, behind, 0.03f, false);
        return true;
    }

    public bool Buried(Foe foe) => Origin.Alone && foe.Mood == Mood.Sleeps;

    /// <summary>A blow finds one of the others. Returns how much of it went in, 0 to 1, or less than 0 if there was nothing to go into.</summary>

    private float Strike(Foe foe, in Blow blow, int by, Vector3 at)
    {
        if (Buried(foe)) return -1f;
        if (by == Player)
        {
            foe.Anger();
            foreach (Foe near in Foes) if (near != foe && near.Awake && (near.At - foe.At).Length() < _t.Hears) near.Anger(0.6f);
        }
        if (foe.Mood == Mood.Sleeps) foe.Wake(this);
        float content = foe.Exchange.Content, full = foe.Exchange.Weight;
        if (foe is Moult moult && foe.Slight)
        {
            moult.Waft(blow.Way, _t.Wafts);
            Tell(What.Wafted, foe.Which, by, at, blow.Way, 0.3f, 0f);
            return -1f;
        }
        // Whoever stands open, or hangs there with no hold, takes all of it.
        if (by == Player) who.Practice.Learn(who.Body.At, Use.Strike, blow.Heavy ? 1.5f : 1f);
        float force = by == Player ? 1f + 0.24f * who.Practice.Ease(Use.Strike) : 1f;
        if (by == Player && who.Slope.Has(Gift.Strike)) force *= 1.12f;
        bool bare = foe.Bare;
        float bites = bare || foe.Mood is Mood.Open or Mood.Adrift ? 1f : _t.Bites(blow.Behind, content), least = by == Player ? foe.Opens(who, blow, content) : 0f;
        if (least > 0f) bites = 1f;
        float hard = MathF.Min(1f, MathF.Max(blow.Loss * bites, least) / 14f);
        Vector3 inside = foe.At with { Y = at.Y };
        if (foe is Sounder sounder)
        {
            // The foot is a piece of the land. A blow can empty its bowl,
            // but the only way to bring the empty bowl down is to fill it.
            if (sounder.Phase == Measure.Seated && blow.Heavy && full > _t.Brimful && blow.Behind >= _t.Breaks * content)
            {
                sounder.Settle(this);
                return 1f;
            }
            float knocked = MathF.Min(content, blow.Loss * bites * force);
            Burst(foe.Exchange, inside, blow.Way, knocked, 4, 5f, foe.Wide);
            Tell(knocked < 0.5f ? What.Rang : What.Struck, foe.Which, by, at, blow.Way, hard, knocked);
            return knocked < 0.5f ? 0f : bites;
        }
        if (blow.Heavy && full > _t.Brimful && blow.Behind >= _t.Breaks * content)
        {
            Burst(foe.Exchange, foe.Middle, blow.Way, content, 9, 6.5f, foe.Wide);
            foe.Exchange.LoseAll(foe.Middle, new Vector3(0f, 3f, 0f), 1.3f);
            foe.Break();
            Tell(What.Broke, foe.Which, by, foe.Middle, blow.Way, 1f, content);
            return 1f;
        }
        bool minds = foe.Minds;
        float whole = MathF.Max(blow.Loss * bites, least) * force, loss = foe.Yields(whole);
        // One hears it if something keeps a blow from getting at what is in there.
        if (foe is Great) bites *= loss / MathF.Max(whole, 0.01f);
        if (foe is Orrery && loss >= content - _t.Spent)
        {
            // Nothing holds it up any more, and nothing holds them together.
            Burst(foe.Exchange, foe.Middle, blow.Way, content, 6, 4f, foe.Wide);
            foe.Exchange.LoseAll(foe.Middle, blow.Way * 2f, 1f);
            foe.Halt(blow.Stops * 2f);
            foe.Break();
            Tell(What.Broke, foe.Which, by, foe.Middle, blow.Way, 1f, content);
            return 1f;
        }
        if (loss >= content - _t.Nothing)
        {
            // That was all there was.
            Burst(foe.Exchange, inside, blow.Way, content, 3, 4f, foe.Wide);
            foe.Exchange.LoseAll(foe.Middle, blow.Way * 2f, 1f);
            foe.CastOff();
            foe.Halt(blow.Stops * 1.5f);
            Tell(What.CastOff, foe.Which, by, at, blow.Way, 1f, content);
            return 1f;
        }
        Burst(foe.Exchange, inside, blow.Way, loss, loss > 5f ? 4 : 2, 3.5f + 3f * hard, foe.Wide);
        // Nobody wants to run after them across the whole land.
        float thrown = MathF.Min(_t.Thrown(content), foe.Mood == Mood.Adrift ? 0.7f : 1.7f) * MathF.Sqrt(bites);
        bool above = by == Player && blow.Heavy;
        float lift = blow.Lift * MathF.Min(thrown, 1.2f);
        if (by == Player && who.Slope.Has(Gift.Lift)) lift += 2.7f;
        if (minds) foe.Bulk.Shove(blow.Way * (blow.Push * thrown) + new Vector3(0f, foe.Pinned > 0f || above ? 0f : lift, 0f));
        foe.Halt(blow.Stops);
        // Nobody can be held down for good.
        if (bites >= _t.Rings && foe.Reel(_t.FoeReels) && above) foe.Pin(_t.Pins);
        if (bites >= _t.Rings) foe.Found(bare);
        Tell(bites < _t.Rings ? What.Rang : What.Struck, foe.Which, by, at, blow.Way, hard, loss);
        return bites;
    }

    /// <summary>It strikes what somebody has left behind, and stands there open.</summary>
    private void Cheat(Foe foe)
    {
        Vector3 there = who.Left + new Vector3(0f, 0.9f, 0f), way = Unit((there - foe.At) * new Vector3(1f, 0f, 1f));
        float costs = MathF.Min(_t.OpenLoss * foe.Tuning.Holds, foe.Exchange.Content);
        if (!foe.Fooled(there)) return;
        foe.Cheated();
        foe.Halt(0.10f);
        Burst(foe.Exchange, foe.Middle, way, costs, 2, 3f, foe.Wide);
        Tell(What.Cheated, foe.Which, Player, there, way, 0.5f, costs);
    }

    /// <summary>A blow finds whoever is played, from one of the others or from whatever came down.</summary>
    private void Strike(Foe? foe, in Blow blow)
    {
        Body body = who.Body;
        int by = foe?.Which ?? Nobody;
        Vector3 chest = body.At + new Vector3(0f, 1.05f, 0f);
        if (who.Mercy > 0f || body.Stance == Stance.Cast || body.Stance == Stance.Slip && body.Since < _t.Slips) return;
        float content = who.Exchange.Content, w = who.Exchange.Weight;
        if (content <= _t.Nothing)
        {
            // A first loss recorded before there were fittings keeps its bare
            // clay. A later loss still leaves the marks worn on that occasion.
            who.Practice.Lost(Origin.FirstLoss.HasValue);
            Origin.Lost();
            _clay = Remnant.Of(body, who.Bearing.Pose) with { Marks = who.Practice.Look };
            // Whatever the hands had called for must cease, even if the blow interrupted a draw.
            who.Exchange.Want(new Order { Of = -1, Rides = -1 });
            who.Exchange.LoseAll(chest, Vector3.Zero);
            who.CastOff();
            who.Halt(0.14f);
            // Nobody holds anything against somebody who comes back with nothing.
            foreach (Foe one in Foes) one.Forget();
            Tell(What.CastOff, Player, by, chest, blow.Way, 1f, content);
            return;
        }
        bool breaks = blow.Heavy && w > _t.Brimful && blow.Behind >= _t.Breaks * content;
        float bites = breaks ? 1f : _t.Bites(blow.Behind, content);
        float loss = breaks ? content : MathF.Min(content, blow.Loss * bites * (who.Slope.Has(Gift.Shell) ? 0.89f : 1f));
        float hard = MathF.Min(1f, 0.15f + loss / 14f);
        // On the way up the buried point takes the spill with it. When
        // lifted it only scores the bed. What passes capacity falls back.
        if (foe is Ladle { Slung: true } ladle && !breaks)
        {
            // What comes here is weight, and it stays. Hands that reach out for it take it, and whoever does not has it thrown at them.
            bool takes = who.Drawing > 0.35f;
            float much = ladle.Serve(who.Exchange, chest, blow.Way);
            if (takes) who.Mercy = MathF.Max(who.Mercy, 0.15f);
            else
            {
                float flung = _t.Thrown(content) * MathF.Sqrt(bites) * (who.Slope.Has(Gift.Root) ? 0.78f : 1f);
                who.Reel(blow.Way * (blow.Push * flung) + new Vector3(0f, blow.Lift, 0f), _t.Reels.At(w) * (who.Slope.Has(Gift.Recover) ? 0.74f : 1f), _t.Mercy);
            }
            who.Halt(takes ? 0.03f : blow.Stops);
            Tell(takes ? What.Caught : What.Given, Player, by, chest, blow.Way, takes ? 0.3f : 0.6f, much);
            return;
        }
        bool robs = foe is Moult or Quern or Sounder { Phase: not Measure.Lifted } or Orrery { Tied: true };
        // Whoever is struck by it with their hands on that line has it run back there, all the way.
        if (robs) who.Exchange.Lose(loss, chest, foe is Orrery ? (foe.Middle - chest) / 0.24f : blow.Way * 3f, 0.9f, foe!.Exchange);
        else Burst(who.Exchange, chest, blow.Way, loss, breaks ? 10 : loss > 4f ? 4 : 2, 4f + 3f * hard, 0.3f);
        who.Practice.Learn(body.At, Use.Withstand, Math.Min(2f, loss * 0.3f));
        float thrown = _t.Thrown(content) * MathF.Sqrt(bites) * (1f - 0.28f * who.Practice.Ease(Use.Withstand));
        // It pulls the spill in as it strikes. Keep the empty traveller on
        // the bank rather than launching them through either of the two holes.
        if (foe is Sounder) thrown = MathF.Min(thrown, 1.48f);
        if (who.Slope.Has(Gift.Root)) thrown *= 0.78f;
        float reel = _t.Reels.At(w) * (0.4f + 0.6f * bites);
        if (who.Slope.Has(Gift.Recover)) reel *= 0.74f;
        who.Reel(blow.Way * (blow.Push * thrown) + new Vector3(0f, blow.Lift * MathF.Min(thrown, 1.6f) + (content < 6f ? 2f : 0f), 0f), reel, _t.Mercy);
        who.Halt(blow.Stops);
        foe?.Halt(blow.Stops);
        Tell(breaks ? What.Broke : robs ? What.Robbed : What.Struck, Player, by, chest, blow.Way, hard, loss);
    }

    /// <summary>What was knocked out of somebody flies on the way the blow went, spread out like a fan. It leaves them on the far side, or it would only fall back into them.</summary>
    /// <param name="at">The middle of them, at the height at which it was.</param>
    private static void Burst(Exchange of, Vector3 at, Vector3 way, float much, int lumps, float fast, float wide)
    {
        if (much <= 0f) return;
        var side = new Vector3(way.Z, 0f, -way.X);
        for (int i = 0; i < lumps; i++)
        {
            float off = lumps == 1 ? 0f : 2f * i / (lumps - 1) - 1f, flat = 1f - 0.35f * off * off;
            Vector3 goes = Unit(way + side * (off * 0.9f));
            of.Lose(much / lumps, at + goes * (wide + 0.35f), goes * (fast * flat * (0.75f + 0.25f * ((i * 7) % 3))) + new Vector3(0f, 2.6f + 1.1f * ((i * 5) % 3), 0f), 0.75f);
        }
    }
}
