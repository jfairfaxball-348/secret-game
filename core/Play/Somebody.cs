using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// Somebody on a land, with all that they do to it: they move, pour and draw, strike, run into what stands there, and leave a mark wherever they come down. Whoever is played
/// is one of these, and so is every bot, so neither can do anything that the other could not. Whom a strike finds is for the <see cref="Fray"/> to say.
/// </summary>
public sealed partial class Somebody
{
    private const float Dt = Body.StepSeconds;
    /// <summary>How wide and tall they are to whatever flies at them, in metres.</summary>
    public const float Wide = 0.30f, Tall = 1.75f;

    private readonly FightTuning _fight;
    private readonly Aim _aim;
    /// <summary>How much their arms show that they pour and draw, 0 to 1, and how far they bend down for it.</summary>
    private float _pours, _draws, _low;

    /// <summary>Where they last ploughed the ground up.</summary>
    private Vector2 _ploughed;
    /// <summary>What was asked for while they could not do it, and for how much longer that counts.</summary>
    private Deeds _kept;
    private float _keptFor;
    /// <summary>Whom a sweep goes to, or -1, and which way it goes since it flies.</summary>
    private int _means = -1;
    private Vector2 _way;

    public Practice Practice { get; }
    public Slope Slope => Practice.Slope;
    public Body Body { get; }
    public Bearing Bearing { get; } = new();
    public Exchange Exchange { get; }
    /// <summary>Whether they are one of the many who are one (<see cref="Choir"/>). It goes with them from land to land, and leaves with the last of their weight.</summary>
    public bool Sings { get; set; }
    /// <summary>The land as they find it, with whatever stands on it.</summary>
    public Footing Ground { get; }
    public Aim Aim => _aim;
    /// <summary>The number of the sinker that they stand on, or -1.</summary>
    public int Rides { get; private set; } = -1;
    /// <summary>What they pour now, 0 to 1, and what they draw.</summary>
    public float Pouring { get; private set; }
    public float Drawing { get; private set; }
    /// <summary>How hard they are pulled up now because they let go of weight in the air, 0 to 1. Their cord shows it.</summary>
    public float Hoisted { get; private set; }

    /// <summary>What they strike with.</summary>
    public Swing Swing { get; }
    /// <summary>Everybody else near by. Whoever steps them all says so before each step.</summary>
    public List<Other> Others { get; } = [];
    /// <summary>The number of the one that they have turned to on purpose, or -1.</summary>
    public int Heeds { get; private set; } = -1;
    /// <summary>For how much longer they stand still because a blow has found somebody, for how much longer they reel from one, and for how much longer none can find them.</summary>
    public float Halts { get; private set; }
    public float Reels { get; private set; }
    public float Mercy { get; internal set; }
    /// <summary>Where they left some of their weight behind when they last slipped, and for how much longer it stands there in their place.</summary>
    public Vector3 Left { get; private set; }
    public float Stays { get; private set; }

    public Somebody(SeenLand land, Exchange exchange, FightTuning? fight = null, ulong seed = 1)
    {
        Practice = new Practice(seed);
        Body = new Body { Practice = Practice };
        Exchange = exchange;
        Ground = new Footing(land);
        _fight = fight ?? FightTuning.Default;
        _aim = new Aim(Ground, Others, _fight);
        Swing = new Swing(_fight);
    }

    /// <summary>From one step to the next they are somewhere else.</summary>
    public void Begin(Vector3 at, Vector3 speed = default, float facing = 0f)
    {
        Body.Weight = Exchange.Weight;
        Body.Drop(at, speed, facing);
        ResetFittings();
        Ground.Look(at);
        Bearing.Begin(Body, Ground);
        _aim.Begin();
        Swing.Begin();
        (_pours, _draws, _low, Rides) = (0f, 0f, 0f, -1);
        (Halts, Reels, Mercy, Stays, Heeds, _means, _kept, _keptFor) = (0f, 0f, 0f, 0f, -1, -1, Deeds.None, 0f);
    }

    /// <summary>And they stand there already, if there is ground right under them. Nobody notices, and nothing is touched.</summary>
    public void Alight()
    {
        for (int i = 0; i < 12 && !Body.OnGround; i++) Body.Step(default, Ground);
        Body.Quiet();
        Bearing.Begin(Body, Ground);
    }

    // ---- what a blow does to them ----------------------------------------------------------------------

    /// <summary>They stand still for a moment, in the middle of whatever they are doing. What is asked for meanwhile is done afterwards.</summary>
    public void Halt(float seconds) => Halts = MathF.Max(Halts, seconds);

    /// <summary>A blow has found them, and throws them this fast.</summary>
    public void Reel(Vector3 speed, float seconds, float mercy)
    {
        Swing.Stop();
        Body.Stumble(speed);
        Bearing.Flinch(speed);
        (Reels, Mercy, _kept, _keptFor) = (seconds, mercy, Deeds.None, 0f);
    }

    /// <summary>There was nothing in them that could have held them down.</summary>
    public void CastOff()
    {
        Swing.Stop();
        Body.CastOff();
        (Reels, Heeds, _means) = (0f, -1, -1);
    }

    /// <summary>Remembers what cannot be done now, for a little while.</summary>
    private void Keep(Deeds deeds)
    {
        if (deeds == Deeds.None) return;
        _kept |= deeds;
        _keptFor = 0.2f;
    }

    // ---- one step --------------------------------------------------------------------------------------

    /// <summary>They only stand there and breathe, and touch nothing.</summary>
    public void Stand() => Bearing.Step(Body, Ground);

    /// <summary>One step of <see cref="Body.StepSeconds"/>.</summary>
    public void Step(in Wish asked)
    {
        if (Halts > 0f)
        {
            Halts -= Dt;
            Keep(asked.Pressed);
            Body.Quiet();
            Bearing.Quiet();
            Swing.Quiet();
            return;
        }
        Wish wish = Fight(Choose(asked));
        float lost = (Body.Weight - Exchange.Weight) * 0.12f;
        Body.Weight -= lost;
        Ground.Look(Body.At);
        Hang(lost);
        Lean();
        int stood = Rides;
        Body.Step(wish, Ground);
        Learn(wish);
        if ((Body.Tidings & Tidings.Stamped) != 0) { Mean(wish.Move, Sweep.Over); Swing.Start(Sweep.Over, Body.Weight); }
        if ((Body.Tidings & Tidings.Slipped) != 0) Shed();
        Swing.Step(Body.At, Body.Facing, Under(Swing.Bob));
        Meet();
        Rides = Body.OnGround ? Ground.On(Body.At.X, Body.At.Z) : -1;
        if (Rides >= 0 && (Body.Tidings & Tidings.Landed) != 0) Exchange.Push(Rides, new Vector3(0f, -0.6f * Mass * MathF.Min(Body.Impact, 45f), 0f));
        // Whoever jumps off kicks it down and away.
        else if (stood >= 0 && Rides < 0 && (Body.Tidings & Tidings.Jumped) != 0) Exchange.Push(stood, Body.Own * new Vector3(-0.5f, -0.5f, -0.5f) * Mass);
        Bearing.Step(Body, Ground);
        Marks();
        Arms(wish);
        Hands(wish);
        Tie(wish);
        Back(wish);
    }

    // ---- striking --------------------------------------------------------------------------------------

    /// <summary>
    /// What becomes of a wish while they strike or reel. Nobody has to aim: a sweep turns to whoever is most in front, and takes a step towards them if they are a little too far away.
    /// </summary>
    private Wish Fight(Wish wish)
    {
        (Mercy, Stays) = (MathF.Max(0f, Mercy - Dt), MathF.Max(0f, Stays - Dt));
        _keptFor = MathF.Max(0f, _keptFor - Dt);
        if (_keptFor <= 0f) _kept = Deeds.None;
        if (Body.Stance == Stance.Cast) return default;
        Turn((wish.Pressed & Deeds.Focus) != 0, wish.Move);
        if (Reels > 0f)
        {
            Reels -= Dt;
            Keep(wish.Pressed & ~Deeds.Focus);
            Body.Faces = null;
            return default;
        }
        Deeds pressed = wish.Pressed | _kept;
        _kept = Deeds.None;
        if ((pressed & Deeds.Strike) != 0) Swing.Ask();
        const Deeds cuts = Deeds.Jump | Deeds.Slip | Deeds.Heavy;
        if ((pressed & cuts) != 0)
        {
            if (Swing.Yields) Swing.Stop();
            // Not yet, but soon.
            else { Keep(pressed & cuts); pressed &= ~cuts; }
        }
        else if (Swing.Takes(Body)) { Swing.Strike(Body); Mean(wish.Move, Swing.Now); }
        wish = wish with { Pressed = pressed };
        return Swing.Busy ? Swings(wish) : wish;
    }

    /// <summary>Turns to somebody on purpose, or away from them again.</summary>
    private void Turn(bool pressed, Vector2 move)
    {
        // Also to whoever is behind them, if there is nobody else. Pressing it for nothing is worse than turning round.
        if (pressed) Heeds = Heeds >= 0 ? -1 : Facing(move, _fight.Heeds, 3.2f, 0.09f);
        Body.Faces = null;
        if (Heeds < 0) return;
        if (Known(Heeds, out Other one) && one.From(Body.At).Length() < _fight.Forgets)
        {
            if (one.From(Body.At) is var to && to.LengthSquared() > 0.04f) Body.Faces = Vector2.Normalize(to);
        }
        // Whoever is gone gives way to the next.
        else Heeds = Facing(move, 13f, MathF.PI, 0.2f);
    }

    /// <summary>What they know of somebody by number.</summary>
    public bool Known(int which, out Other one)
    {
        foreach (Other o in Others) if (o.Which == which) { one = o; return true; }
        one = default;
        return false;
    }

    /// <summary>The number of whoever is most in front of them, or where they are going, or -1.</summary>
    /// <param name="aside">How far aside that may be, in radians, and how much a metre of distance counts against all of that.</param>
    private int Facing(Vector2 move, float far, float aside, float perMetre)
    {
        Vector2 ahead = move.LengthSquared() > 0.09f ? Vector2.Normalize(move) : Body.Ahead;
        int best = -1;
        float least = float.MaxValue;
        foreach (Other one in Others)
        {
            Vector2 to = one.From(Body.At);
            float away = to.Length() - one.Wide, off = MathF.Abs(MathF.Atan2(to.X * ahead.Y - to.Y * ahead.X, Vector2.Dot(to, ahead)));
            float cost = off / aside + MathF.Max(away, 0f) * perMetre + (one.Awake ? 0f : 0.3f);
            if (away < far && off < aside && cost < least) (best, least) = (one.Which, cost);
        }
        return best;
    }

    private void Mean(Vector2 move, Sweep sweep)
    {
        SweepTuning t = _fight.Of(sweep);
        float far = t.Reach.At(Body.Weight) + _fight.Minds;
        _means = Known(Heeds, out Other one) && one.From(Body.At).Length() - one.Wide < far ? Heeds : Facing(move, far, _fight.Aside, 0.2f);
        _way = move.LengthSquared() > 0.04f ? Vector2.Normalize(move) : Body.Faces ?? Body.Ahead;
    }

    private Wish Swings(Wish wish)
    {
        if (Swing.Stage == Stage.Rests) return Swing.Yields ? wish : wish with { Move = wish.Move * 0.5f };
        float w = Body.Weight, runs = _fight.Runs.At(w);
        Vector2 move = wish.Move * runs;
        if (Known(_means, out Other one))
        {
            Vector2 to = one.From(Body.At);
            float away = to.Length(), least = Swing.Now == Sweep.Over ? 1.75f : 0.55f * Swing.Tuning.Reach.At(Swing.Weight) + one.Wide;
            if (away > 0.2f)
            {
                // Once it flies it goes where it was meant to go.
                if (Swing.Stage == Stage.Gathers) _way = to / away;
                if (away > least && Vector2.Dot(wish.Move, to / away) > -0.3f)
                {
                    // One long step, and quicker than anybody gets going by running.
                    float quick = MathF.Min(_fight.Steps.At(w), (away - least) * 14f);
                    move = to / away * MathF.Min(1f, quick / (Body.OnGround ? Body.Tuning.Run : Body.Tuning.AirSpeed).At(w));
                    Vector2 lacks = to / away * quick - Body.Level;
                    if (Body.OnGround && !Body.Afloat && Vector2.Dot(lacks, to) > 0f) Body.Shove(Vector3.Zero, new Vector3(lacks.X, 0f, lacks.Y) * 0.25f);
                }
            }
        }
        if (_way != Vector2.Zero) Body.Faces = _way;
        return wish with { Move = move, Pour = 0f, Draw = 0f };
    }

    /// <summary>Whoever slips leaves some of their weight where they were.</summary>
    private void Shed()
    {
        (Left, Stays) = (Body.At, _fight.Cheats);
        if (Slope.Has(Gift.Decoy)) Stays += 0.18f;
        Vector2 way = Body.Ahead;
        Exchange.Lose(MathF.Min(_fight.Sheds, _fight.ShedsShare * Exchange.Content), Body.At + new Vector3(0f, 0.9f, 0f), new Vector3(-way.X, 1.2f, -way.Y), 0.7f);
    }

    private float Under(Vector3 at) => Ground.Has(at.X, at.Z) ? Ground.GroundAt(at.X, at.Z) : Body.At.Y - 2f;

    // --------------------------------------------------------------------------------------------------------

    /// <summary>How hard they are to push, in the measure of <see cref="Sinker.Mass"/>.</summary>
    public float Mass => 0.15f + Heavy * Body.Weight;
    private const float Heavy = 3.2f;

    /// <summary>
    /// They hang from above, like everything here. Whoever lets go of weight in the air is hoisted, the more the less there is left of them. Whoever takes some on is dragged
    /// down by it.
    /// </summary>
    private void Hang(float lost)
    {
        const float hoist = 5f, plain = 9f;
        Hoisted = 0f;
        if (Body.OnGround || Body.Stance == Stance.Slam || lost == 0f) return;
        float up = hoist * Heavy * lost / Mass;
        if (up > 0 && Pouring > 0 && Slope.Has(Gift.Hoist)) up *= 1.36f;
        Body.Shove(Vector3.Zero, new Vector3(0f, up, 0f));
        Hoisted = Math.Clamp(up / (plain * Body.StepSeconds), 0f, 1f);
    }

    /// <summary>All that is heavy round about, where that matters.</summary>
    internal Lodes? Lodes { get; set; }

    /// <summary>Lower down weight leans towards weight. In the air whoever is light flies to whatever is heavy, and on the ground their feet slide a little.</summary>
    private void Lean()
    {
        (Body.Drifts, Body.Draws) = (Vector2.Zero, Vector3.Zero);
        if (Lodes is not { Any: true } lodes || Body.Stance == Stance.Cast) return;
        Vector3 middle = Body.At + new Vector3(0f, 0.9f, 0f);
        Body.Draws = lodes.On(middle, Vector3.Zero, 0f, Wide, Fray.Player);
        Vector3 pull = lodes.On(middle, Body.Speed, Exchange.Content, Wide, Fray.Player);
        if (Body.OnGround) Body.Drifts = Lodes.Drift(pull, Body.Weight, Ground, Body.At);
        // Less of it down than along, or nobody could jump any more.
        else Body.Shove(Vector3.Zero, pull * new Vector3(1f, 0.55f, 1f) * Dt);
    }

    /// <summary>
    /// For as long as something runs out of a sinker into their hands, that is a cord between the two. It draws them together, and the lighter one comes: a sinker that hangs or
    /// floats to whoever stands on the ground, and whoever is in the air to the sinker.
    /// </summary>
    private void Tie(in Wish wish)
    {
        const float pull = 5f, near = 1.4f, quick = 7f;
        if (_aim.Of < 0 || _aim.Of == Rides || Exchange.Came <= 0f || wish.Draw <= 0f) return;
        foreach (var (k, s) in Ground.Around)
        {
            if (k != _aim.Of) continue;
            Vector3 way = s.At + new Vector3(0f, s.Tall, 0f) - Body.At - new Vector3(0f, 1f, 0f);
            float far = way.Length(), room = far - s.Radius - near;
            if (room <= 0f) return;
            way /= far;
            float closing = Vector3.Dot(Body.Speed - s.Speed, way), much = pull * wish.Draw * MathF.Min(room, 1f) * Math.Clamp(1f - closing / quick, 0f, 1f) * Body.StepSeconds;
            if (Slope.Has(Gift.Tow)) much *= 1.7f;
            Exchange.Push(k, way * -much);
            if (!Body.OnGround) Body.Shove(Vector3.Zero, way * (much / Mass));
            return;
        }
    }

    // ---- what is in the way ----------------------------------------------------------------------------

    /// <summary>Runs into the sides of sinkers. Both give way, the lighter one more.</summary>
    private void Meet()
    {
        foreach (var (k, s) in Ground.Around)
        {
            Vector3 at = Body.At;
            float dx = at.X - s.At.X, dz = at.Z - s.At.Z;
            if (at.Y >= s.TopAt(dx, dz) - Footing.Step || at.Y + Tall < s.At.Y) continue;
            float room = s.WideAt(at.Y + 0.6f - s.At.Y) + Wide, away = MathF.Sqrt(dx * dx + dz * dz);
            if (away >= room) continue;
            Vector2 way = away > 1e-3f ? new Vector2(dx, dz) / away : Body.Ahead;
            float closing = -Vector2.Dot(Body.Level - new Vector2(s.Speed.X, s.Speed.Z), way), mine = Mass, its = s.Mass, hit = MathF.Max(closing, 0f) * mine * its / (mine + its);
            Vector2 back = way * MathF.Min(room - away, 0.15f), faster = way * (hit / mine);
            Body.Shove(new Vector3(back.X, 0f, back.Y), new Vector3(faster.X, 0f, faster.Y));
            if (hit > 0f) Exchange.Push(k, new Vector3(way.X, 0f, way.Y) * -hit);
        }
    }

    // ---- what they leave behind ------------------------------------------------------------------------

    /// <summary>How hard somebody comes down, 0 to 1, by the speed at which they meet the ground. A step down is nothing.</summary>
    public static float Landing(float impact, float weight) => Math.Clamp((impact - 4f) / 26f, 0f, 1f) * (0.30f + 0.70f * weight);
    /// <summary>The same for whoever comes down on purpose.</summary>
    public static float Slam(float impact, float weight) => Math.Clamp(impact / 57f, 0.3f, 1f) * (0.40f + 0.60f * weight);

    /// <summary>What their coming and going does to the ground and to the fluid. What it looks like and how it feels is for others to show.</summary>
    private void Marks()
    {
        float w = Body.Weight;
        if (Bearing.Stepped >= 0) Tread(Bearing.SteppedAt, Bearing.SteppedHard, w);
        Tidings news = Body.Tidings;
        var at = new Vector2(Body.At.X, Body.At.Z);
        Plough(at, w);
        if (Swing.Fell && Swing.Now == Sweep.Over) Crack();
        if (news == Tidings.None) return;
        // Whoever comes down on deep fluid never gets to the ground, and whoever stands on something else does not touch it.
        bool wet = Wet(Body.At), bare = Rides < 0 && Ground.Has(at.X, at.Y) && Body.At.Y - Ground.GroundAt(at.X, at.Y) < 0.4f;
        if ((news & Tidings.Slammed) != 0)
        {
            float force = Slam(Body.Impact, w);
            // Fluid that stands near by is thrown back too, even if the place itself is dry.
            Exchange.Press(at, 1.5f + 2.6f * force, 1.6f + 9f * force, 5);
            if (bare) Exchange.Dent(at, 0.6f + 1.35f * force, (Slope.Has(Gift.Quarry) ? 3f : 2f) * MathF.Pow(force, 1.2f), 4);
            Shake(at, force);
        }
        else if ((news & Tidings.Landed) != 0 && Landing(Body.Impact, w) is var force && force > 0f)
        {
            if (wet) Exchange.Press(at, 0.8f + 1.1f * force, 0.3f + 3.2f * force, 3);
            if (bare && force > 0.12f) Exchange.Dent(at, 0.45f + 0.8f * force, 1.0f * MathF.Pow(force, 1.4f), 3);
        }
        if (wet && (news & (Tidings.Jumped | Tidings.Slipped)) != 0) Exchange.Press(at, 0.7f, 0.25f + 0.6f * w, 2);
    }

    /// <summary>What was swung over the head comes down, and cracks the land.</summary>
    private void Crack()
    {
        var at = new Vector2(Swing.Bob.X, Swing.Bob.Z);
        float w = Swing.Weight;
        Bearing.Give(2.2f + 1.4f * w);
        if (!Ground.Land.Has(at.X, at.Y) || Swing.Bob.Y - Ground.Land.GroundAt(at.X, at.Y) > 1.2f) return;
        Exchange.Press(at, 0.9f + 1.2f * w, 0.6f + 3.4f * w, 3);
        if (Ground.On(at.X, at.Y) is var on && on >= 0) Exchange.Push(on, new Vector3(0f, -4f - 9f * w, 0f) * Mass * 0.4f);
        else
        {
            Exchange.Dent(at, 0.45f + 0.6f * w, 0.10f + 0.65f * w * w, 2);
            if (Slope.Has(Gift.Split))
                for (int i = 1; i <= 4; i++)
                    Exchange.Dent(at + Body.Ahead * (0.65f * i), 0.55f, 0.17f + 0.3f * w, i);
        }
        Shake(at, 0.12f + 0.34f * w);
    }

    /// <summary>Whether they, or whatever else is at a place, stand in fluid.</summary>
    public bool Wet(Vector3 at) => Ground.Has(at.X, at.Z) && Ground.DepthAt(at.X, at.Z) > 0.035f;

    /// <summary>Only whoever is heavy leaves a step in the ground itself.</summary>
    private void Tread(Vector3 at, float hard, float w)
    {
        var there = new Vector2(at.X, at.Z);
        if (Wet(at)) Exchange.Press(there, 0.55f, 0.04f + 0.30f * hard * (0.3f + w), 2);
        if (w < 0.45f || Rides >= 0 || at.Y - Ground.GroundAt(at.X, at.Z) > 0.3f) return;
        float heavy = (w - 0.45f) / 0.55f;
        Exchange.Dent(there, 0.45f + 0.15f * heavy, 0.13f * hard * heavy * MathF.Sqrt(heavy), 1);
    }

    /// <summary>Whether they plough the ground up now: whoever is heavy and slides does. Fluid finds that furrow.</summary>
    public bool Ploughs => Body.Weight > 0.4f && Rides < 0 && Body.OnGround && (Body.Stance is Stance.Slip or Stance.Glide || Body.Losing && !Body.Scrambling) && !Body.Afloat;

    private void Plough(Vector2 at, float w)
    {
        if (!Ploughs) { _ploughed = at; return; }
        if ((at - _ploughed).Length() < 0.4f) return;
        float heavy = (w - 0.4f) / 0.6f;
        // Behind them, or they would run into what they heap up.
        Vector2 behind = at - Body.Level * 0.05f;
        if (Ground.Has(behind.X, behind.Y)) Exchange.Dent(behind, 0.5f + 0.3f * heavy, 0.05f + 0.24f * heavy, 1);
        _ploughed = at;
    }

    /// <summary>The ground shakes, and what stands on it near by is thrown up, the lighter it is the higher.</summary>
    private void Shake(Vector2 at, float force)
    {
        float reach = 2.5f + 7f * force;
        foreach (var (k, s) in Ground.Around)
        {
            Vector2 way = new Vector2(s.At.X, s.At.Z) - at;
            float far = way.Length(), share = 1f - far / reach;
            if (share <= 0f || k == Rides || !s.Rests) continue;
            way /= MathF.Max(far, 0.5f);
            Exchange.Push(k, new Vector3(way.X * 4.5f, 6.5f, way.Y * 4.5f) * (force * share));
        }
    }

    // ---- hands -----------------------------------------------------------------------------------------

    /// <summary>One arm holds out what they pour. Both go to what they draw: down to it if it is at their feet, and out towards it if it is not.</summary>
    private void Arms(in Wish wish)
    {
        const float quick = 1f / 12f;
        bool swings = Swing.Busy;
        _pours += ((Exchange.Weight > 0f ? MathF.Min(wish.Pour * 3f, 1f) : 0f) - _pours) * quick;
        _draws += (MathF.Min(wish.Draw * 3f, 1f) - _draws) * quick;
        if (_pours < 1e-3f) _pours = 0f;
        if (_draws < 1e-3f) _draws = 0f;
        Vector3 at = Body.At, ahead = new(Body.Ahead.X, 0f, Body.Ahead.Y), left = new(ahead.Z, 0f, -ahead.X), to = _aim.Source - at;
        float far = new Vector2(to.X, to.Z).Length();
        bool below = Body.OnGround && (!_aim.Found || far < 2f && to.Y < 1f);
        _low += ((below ? 1f : 0f) - _low) * quick;
        Bearing.Stooping = _draws * (1f - _pours) * _low;
        Vector3 low = at + ahead * 0.42f + new Vector3(0f, 0.42f, 0f);
        // Out towards it, but no further round than arms go.
        Vector3 way = far > 0.3f ? new Vector3(to.X, 0f, to.Z) / far : ahead;
        way = Vector3.Normalize(ahead * 1.2f + way + new Vector3(0f, Math.Clamp((to.Y - 1.2f) / MathF.Max(far, 1f), -1.2f, 0.8f), 0f));
        Vector3 chest = (Bearing.Pose[Joint.ShoulderL] + Bearing.Pose[Joint.ShoulderR]) * 0.5f, high = chest + way * 0.62f;
        Vector3 hands = Vector3.Lerp(high, low, _low);
        Bearing.Reaching[0] = (hands + left * 0.17f, _draws * (1f - 0.4f * _pours));
        Bearing.Reaching[1] = _pours > _draws ? (Bearing.Pose[Joint.ShoulderR] + ahead * 0.54f - left * 0.05f + new Vector3(0f, 0.10f, 0f), _pours) : (hands - left * 0.17f, _draws);
        Bearing.Reeling = MathF.Min(Reels * 8f, 1f);
        if (!swings) { Bearing.Wields = default; return; }
        // The hand goes ahead of what it swings, and the other arm the other way.
        Vector3 shoulder = Bearing.Pose[Joint.ShoulderR], line = Swing.Bob - shoulder;
        float share = Swing.Stage == Stage.Rests ? 1f - Swing.Share * Swing.Share : 1f, heavy = 0.6f + 0.6f * Swing.Weight;
        Bearing.Wields = Swing.Now switch
        {
            Sweep.Over => Swing.Stage == Stage.Gathers ? (-0.35f, -0.55f * Swing.Share * heavy, 0.02f, share) : (0.20f, 0.95f * heavy, 0.16f * heavy, share),
            Sweep.Wheel => (0f, -0.35f * MathF.Sin(Swing.Turn), 0f, share),
            Sweep.Out => (0.75f, 0.35f, 0.10f, share),
            Sweep.Round => (0.55f * MathF.Sin(Swing.Turn), 0.25f * MathF.Cos(Swing.Turn), 0.08f * heavy, share),
            _ => (Math.Clamp(Swing.Turn * 0.42f, -0.95f, 0.95f), 0.22f * heavy, 0.07f * heavy, share),
        };
        Bearing.Reaching[1] = (shoulder + Vector3.Normalize(line) * MathF.Min(0.52f, line.Length() * 0.8f), share);
        // All the way round it goes over the head, or the line would run through them.
        if (Swing.Now == Sweep.Round) Bearing.Reaching[1] = (Body.At + new Vector3(0f, 1.98f, 0f) + Vector3.Normalize(new Vector3(line.X, 0f, line.Z) + 1e-3f * ahead) * 0.16f, share);
        Vector3 other = Bearing.Pose[Joint.ShoulderL], against = Swing.Upright ? new Vector3(0f, -0.2f, 0f) - ahead * 0.25f + left * 0.35f : new Vector3(-line.X, 0f, -line.Z) * (0.42f / MathF.Max(line.Length(), 0.5f)) + new Vector3(0f, -0.12f, 0f) + left * 0.12f;
        Bearing.Reaching[0] = (other + against, 0.75f * share);
    }

    /// <summary>What they want of the land now.</summary>
    private void Hands(in Wish wish)
    {
        Vector3 left = Bearing.Pose[Joint.FingersL], right = Bearing.Pose[Joint.FingersR];
        // Out of the hand, as soon as that is raised.
        Piece hand = (wish.Held & Deeds.Gear) != 0 ? Practice.Hand : Piece.None;
        int stage = Practice.Stage(hand);
        _aim.Lodes = Lodes;
        _aim.Pour(Body, right, _pours > 0.5f && Exchange.Weight > 0f ? wish.Pour : 0f, Rides, Heeds);
        float asked = _draws > 0.35f ? wish.Draw : 0f;
        if (hand == Piece.Wick && asked > 0f) _aim.Behind(Body, stage);
        else _aim.Draw(Body, (left + right) * 0.5f, asked, Rides, Heeds);
        Pouring = _aim.Strength;
        Drawing = _aim.Found ? wish.Draw : 0f;
        Exchange.Want(new Order
        {
            Hand = hand, Stage = stage,
            Pour = Pouring * (1f + 0.17f * Practice.Ease(Use.Pour) + (Slope.Has(Gift.Pour) ? 0.21f : 0)),
            From = right, Speed = _aim.Speed, Seconds = _aim.Seconds, Bent = _aim.Bent, At = Body.At, Tall = Tall,
            Draw = (_aim.Out >= 0 ? Drawing * _fight.Drains * (Known(_aim.Out, out Other lets) ? lets.Slack : 1f) * (Slope.Has(Gift.Siphon) ? 1.22f : 1f) : Drawing)
                * (1f + 0.18f * Practice.Ease(Use.Draw) + (Slope.Has(Gift.Draw) ? 0.15f : 0)),
            Source = _aim.Source, Of = _aim.Of, HandL = left, HandR = right,
            Out = Known(_aim.Out, out Other one) ? one.Exchange : null,
            Rides = Rides, Off = Rides < 0 ? default : Off(Rides),
        });
    }

    private Vector2 Off(int which)
    {
        foreach (var (k, s) in Ground.Around) if (k == which) return new Vector2(Body.At.X - s.At.X, Body.At.Z - s.At.Z);
        return default;
    }
}
