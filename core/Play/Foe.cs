using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Util;

namespace SecretGame.Core.Play;

/// <summary>Who they are. The first four belong to Half, the others to Quarter. Saved by number, so new ones come last.</summary>
public enum Kind { Ewer, Toller, Moult, Sounder, Swarf, Gemel, Ladle, Quern, Orrery }

/// <summary>What one of them is about.</summary>
public enum Mood
{
    /// <summary>It lies in the ground, and nobody knows of it.</summary>
    Sleeps,
    Rises,
    /// <summary>It goes for what it wants, or looks about for it.</summary>
    Seeks,
    Drinks,
    /// <summary>It is about to strike, and everybody can see that. Then it strikes, and then it can do nothing for a while.</summary>
    Gathers, Strikes, Rests,
    /// <summary>A blow has gone in, or it was cheated of one.</summary>
    Reels, Open,
    /// <summary>There is too little in it to keep it on the ground.</summary>
    Adrift,
    /// <summary>It falls upwards, and will not come back.</summary>
    Cast,
    Gone,
}

/// <summary>A blow, before anybody knows what it does.</summary>
/// <param name="Way">Where it goes, as long as 1.</param>
/// <param name="Loss">What it knocks out of somebody if all of it goes in, in m³.</param>
/// <param name="Behind">How much is behind it, in m³. See <see cref="FightTuning.Bites"/>.</param>
/// <param name="Stops">For how long both stand still, in seconds.</param>
public readonly record struct Blow(Vector3 Way, float Loss, float Push, float Lift, float Behind, float Stops, bool Heavy);

/// <summary>
/// Something that lost its weight, and wants anybody's. It lies in the ground until some comes near. All of them are made of the same clay as whoever is played, so how full they are shows,
/// and all follow the same rule (<see cref="FightTuning"/>). None of them wants blood: whoever carries nothing is let be.
/// </summary>
public abstract partial class Foe
{
    protected const float Dt = Body.StepSeconds;
    protected Rng Rng;
    private readonly HashSet<int> _found = [];
    private float _reels;

    protected FightTuning Fight { get; }
    public FoeTuning Tuning { get; }
    public Kind Kind { get; }
    public int Which { get; }
    public Exchange Exchange { get; }
    public Footing Ground { get; }
    public Bulk Bulk { get; } = new();
    /// <summary>Where it lay.</summary>
    public Vector3 Home { get; protected set; }

    public Mood Mood { get; private set; }
    /// <summary>For how long, in seconds.</summary>
    public float Since { get; private set; }
    /// <summary>How full it is, 0 to 1, as it shows.</summary>
    public float Weight { get; private set; }
    /// <summary>For how much longer it stands still in the middle of a movement, cannot be made to reel, remembers whoever struck it, and is pinned to the ground.</summary>
    public float Halts { get; private set; }
    public float Steady { get; private set; }
    public float Angry { get; private set; }
    /// <summary>For how much longer nothing that flies about can find it again.</summary>
    internal float Bruised { get; set; }
    public float Pinned { get; private set; }
    /// <summary>For how much longer it leaves others alone.</summary>
    protected float Calm;
    /// <summary>How far it is with getting ready to strike, 0 to 1.</summary>
    public float Tell => Mood == Mood.Gathers ? Math.Clamp(Since / Gathering, 0f, 1f) : Mood == Mood.Strikes ? 1f : 0f;
    /// <summary>How far it has got up out of the ground, 0 to 1.</summary>
    public float Up => Mood == Mood.Sleeps ? 0f : Mood == Mood.Rises ? Math.Clamp(Since / Fight.Rises, 0f, 1f) : 1f;
    /// <summary>Seconds until its blow can find anybody, if it is about to strike.</summary>
    public float Until => Mood == Mood.Gathers ? MathF.Max(Gathering - Since, 0f) : 0f;
    /// <summary>It strikes in its other way.</summary>
    public bool Other { get; protected set; }

    /// <summary>What it strikes with: where that is, where it was a step ago, and how large.</summary>
    public Vector3 Tip { get; protected set; }
    public Vector3 Before { get; private set; }
    public float Size { get; protected set; } = 0.35f;
    /// <summary>Where the blow goes.</summary>
    public Vector3 Aimed { get; protected set; }
    /// <summary>How hard it drinks, 0 to 1.</summary>
    public float Drinking { get; protected set; }
    /// <summary>Something heavy has come down in this step, at <see cref="Tip"/>.</summary>
    public bool Fell { get; protected set; }

    /// <summary>It is gone because it fell past the land, with whatever it carried.</summary>
    public bool FellOff { get; private set; }

    /// <summary>It falls past the land. Then it can do nothing but that.</summary>
    public bool Drops => !Bulk.OnGround && Bulk.At.Y - Bulk.Floor > 50f;

    public bool Awake => Mood is not (Mood.Sleeps or Mood.Cast or Mood.Gone);
    public bool There => Mood is not (Mood.Cast or Mood.Gone);
    /// <summary>The lowest point of it, and its middle.</summary>
    public Vector3 At => Bulk.At;
    public Vector3 Middle => Bulk.At + new Vector3(0f, 0.55f * Tall, 0f);
    public float Tall => Mood == Mood.Sleeps ? 0.6f : Tuning.Tall;
    public float Wide => Tuning.Wide;
    public float Mass => 0.15f + 3.2f * Exchange.Content / Vessel.Most;
    /// <summary>There is so little of it that a blow only moves the air it hangs in.</summary>
    public bool Slight => Kind == Kind.Moult && Exchange.Content < Fight.Feather;
    /// <summary>A blow finds nothing now that would hold it up, and all of it goes in.</summary>
    public virtual bool Bare => false;
    /// <summary>How many times as hard as by what is in it it draws others just now, where weight draws weight.</summary>
    public virtual float Draws => 1f;
    /// <summary>How much such a blow knocks out of it at the least, in m³, because it finds the place where it is open.</summary>
    internal virtual float Opens(Somebody who, in Blow blow, float content) => 0f;
    /// <summary>How readily what is in it can be drawn out of it, as a share of how it is with most.</summary>
    public virtual float Slack => 1f;
    /// <summary>How much of what a blow would knock out of it can be found there now, in m³.</summary>
    internal virtual float Yields(float loss) => loss;
    /// <summary>A blow can stop it in what it is about, and push it.</summary>
    internal virtual bool Minds => true;
    /// <summary>A blow has gone in that it could not hold up.</summary>
    /// <param name="bare">It was <see cref="Bare"/> then.</param>
    internal virtual void Found(bool bare) { }
    /// <summary>Its blow went into what somebody left there. Returns whether it is <see cref="Cheated"/> by that.</summary>
    internal virtual bool Fooled(Vector3 there) => true;

    /// <summary>Whether what it strikes with touches somebody who stands there.</summary>
    internal virtual bool Hits(Vector3 tip, float size, Vector3 feet, float wide, float tall)
    {
        Vector3 off = tip - feet;
        off.Y -= Math.Clamp(off.Y, 0f, tall);
        float level = MathF.Max(new Vector2(off.X, off.Z).Length() - wide, 0f);
        return level * level + off.Y * off.Y < size * size;
    }

    protected Foe(Kind kind, int which, Land land, SeenLand seen, FightTuning fight, ulong seed)
    {
        (Kind, Which, Fight, Tuning) = (kind, which, fight, fight.Of(kind));
        Exchange = new Exchange(land, null, Tuning.Holds);
        Ground = new Footing(seen);
        Rng = Rng.For(seed + (ulong)which * 977, "foe");
    }

    internal void Begin(float x, float z, float full, float facing, bool awake)
    {
        Exchange.Carry(full);
        Weight = full;
        Ground.Look(new Vector3(x, 0f, z));
        Home = new Vector3(x, Ground.GroundAt(x, z), z);
        Bulk.Drop(Home, facing);
        Tip = Before = Home + new Vector3(0f, 0.4f, 0f);
        Become(awake ? Mood.Seeks : Mood.Sleeps);
        Calm = awake ? Rng.Range(0.3f, 1f) : 0f;
        if (awake) for (int i = 0; i < 30; i++) Hold(1f);
    }

    protected void Become(Mood mood)
    {
        (Mood, Since) = (mood, 0f);
        if (mood == Mood.Gathers) { _found.Clear(); Gathering = Tuning.Gathers.At(Exchange.Weight) * (1f + 0.5f * _ease); }
    }

    protected float Gathering { get; set; } = 1f;
    /// <summary>As <see cref="Fray.Ease"/> was in the last step.</summary>
    private float _ease;

    /// <summary>Whether this blow finds somebody now for the first time.</summary>
    internal bool Finds(int whom) => _found.Add(whom);
    /// <summary>It has found whoever is played.</summary>
    protected bool Landed => _found.Contains(Fray.Player);

    // ---- one step --------------------------------------------------------------------------------------

    internal void Step(Fray fray)
    {
        _ease = fray.Ease;
        if (Mood == Mood.Gone)
        {
            // Only a foot remains. The channel below it still wears away.
            if (this is Great)
            {
                Ground.Look(Home);
                Bulk.Drop(Home with { Y = Floor(Home) }, Bulk.Facing);
                Tip = Before = At;
                Halts = Weight = 0;
                Fell = false;
            }
            return;
        }
        Fell = false;
        Ground.Look(Bulk.At);
        if (Halts > 0f) { Halts -= Dt; Before = Tip; return; }
        Since += Dt;
        (Steady, Angry, Pinned, Calm, Bruised) = (MathF.Max(Steady - Dt, 0f), MathF.Max(Angry - Dt, 0f), MathF.Max(Pinned - Dt, 0f), MathF.Max(Calm - Dt, 0f), MathF.Max(Bruised - Dt, 0f));
        Weight += (Exchange.Weight - Weight) * 0.12f;
        Before = Tip;
        Drinking = 0f;
        if (fray.Lodes.Any) Lean(fray.Lodes);
        Move(fray);
        Hold(Dt);
        Want();
    }

    /// <summary>Lower down it is drawn to whatever is heavier than it is, like everybody there. Whoever empties it takes it in tow.</summary>
    private void Lean(Lodes lodes)
    {
        if (!There || Mood == Mood.Sleeps || Drops || Firm) return;
        Vector3 pull = lodes.On(Middle, Bulk.Speed, Exchange.Content, Wide, Which);
        if (Bulk.OnGround) Bulk.Aside(Lodes.Drift(pull, Weight, Ground, Bulk.At) * Dt);
        else Bulk.Shove(pull * new Vector3(1f, 0.3f, 1f) * Dt);
    }

    /// <summary>Nothing draws it away from where it is.</summary>
    protected virtual bool Firm => false;

    protected virtual void Move(Fray fray)
    {
        if (Awake && Mood != Mood.Adrift && Exchange.Weight < Tuning.Lifts) Become(Mood.Adrift);
        switch (Mood)
        {
            case Mood.Sleeps: Sleep(fray); break;
            case Mood.Rises:
                Stand();
                if (Since >= Fight.Rises) Become(Mood.Seeks);
                break;
            case Mood.Reels or Mood.Open:
                Bulk.Step(default, null, 16f, Weight, Ground);
                if (Since >= _reels && (Bulk.OnGround || Since > _reels + 2f)) { Become(Mood.Seeks); Calm = MathF.Max(Calm, 0.25f); }
                break;
            case Mood.Adrift: Drift(); break;
            case Mood.Cast:
                // Slowly at first, and then as fast as anything falls.
                if (Bulk.Speed.Y < 38f) Bulk.Shove(new Vector3(0f, (5f + 16f * MathF.Min(Since, 1f)) * Dt, 0f));
                Bulk.Step(Bulk.Level * 0.5f, Bulk.At.Y - Bulk.Floor + 0.36f * Bulk.Speed.Y, 0.5f, 0f, Ground);
                if (Since > 3.5f) Become(Mood.Gone);
                break;
            default:
                if (Drops && Mood != Mood.Seeks) Become(Mood.Seeks);
                if (Pinned > 0f || Drops) Stand();
                else Think(fray);
                break;
        }
        // Whatever it carried falls past the land with it.
        if (There && Bulk.At.Y < Home.Y - 34f && !Ground.Has(Bulk.At.X, Bulk.At.Z)) { Exchange.LoseAll(Bulk.At, default); FellOff = true; Become(Mood.Gone); }
    }

    /// <summary>What it does while nothing keeps it from it.</summary>
    protected abstract void Think(Fray fray);

    /// <summary>Holds what it strikes with where that belongs now.</summary>
    protected abstract void Hold(float dt);

    protected void Stand() => Bulk.Step(default, null, 40f, Weight, Ground);

    /// <summary>Goes there, this fast as a share of what it can.</summary>
    protected void Go(Vector2 way, float share, Vector2? faces = null)
    {
        float turns = Tuning.Turns.At(Weight), walks = Tuning.Walks.At(Weight);
        if (way.LengthSquared() > 1e-4f) way = Vector2.Normalize(way);
        // It does not walk off the land.
        Vector2 soon = new Vector2(Bulk.At.X, Bulk.At.Z) + way * 1.6f;
        if (!Ground.Has(soon.X, soon.Y)) way = Ground.Inwards(soon.X, soon.Y);
        Bulk.Turn(faces ?? way, turns);
        // Whoever has to turn round first does not run off to the side.
        float ahead = faces == null ? Math.Clamp(0.35f + 0.65f * Vector2.Dot(way, Bulk.Ahead), 0.15f, 1f) : 1f;
        Bulk.Step(way * (walks * share * ahead), null, 22f - 10f * Weight, Weight, Ground);
    }

    /// <summary>It sinks back into the ground, or lies there already. Weight that comes near wakes it, and fluid that runs over it.</summary>
    private void Sleep(Fray fray)
    {
        Bulk.Step(default, null, 40f, 1f, Ground);
        if (Since < 0.5f) return;
        bool near = fray.Worthy && (fray.Who.Body.At - Bulk.At).Length() < Fight.Wakes, wet = Ground.DepthAt(Bulk.At.X, Bulk.At.Z) > 0.18f;
        if (near || wet || Angry > 0f) Wake(fray);
    }

    internal void Emerge(Fray fray, Vector2 at, float facing)
    {
        Ground.Look(new Vector3(at.X, 0, at.Y));
        Home = new(at.X, Ground.GroundAt(at.X, at.Y), at.Y);
        Bulk.Drop(Home, facing);
        Before = Tip = Home;
        Wake(fray);
    }

    internal void Wake(Fray fray)
    {
        if (Mood != Mood.Sleeps) return;
        Become(Mood.Rises);
        Calm = Rng.Range(0.1f, 0.6f);
        fray.Tell(What.Woke, Which, Fray.Nobody, Bulk.At, Vector3.UnitY, Weight, 0f);
    }

    protected void LieDown()
    {
        Home = Bulk.At;
        Become(Mood.Sleeps);
    }

    /// <summary>Hours have gone by, and nobody was there. Whatever it was about is forgotten, and it lies where it lay before, but not too near to whoever comes back.</summary>
    /// <param name="free">Where else it must not lie.</param>
    internal void Rest(Vector2 guest, float apart, Func<Vector2, bool>? free = null)
    {
        if (this is Great || Mood == Mood.Gone) return;
        if (Mood == Mood.Cast) { Become(Mood.Gone); return; }
        Vector2 Place(Vector3 p) => new(p.X, p.Z);
        bool Good(Vector2 p)
        {
            Ground.Look(new Vector3(p.X, 0f, p.Y));
            return Vector2.DistanceSquared(p, guest) >= apart * apart && Ground.Has(p.X - 2f, p.Y - 2f) && Ground.Has(p.X + 2f, p.Y + 2f) && Ground.DepthAt(p.X, p.Y) < 0.12f && free?.Invoke(p) != false;
        }
        // Where weight leans towards weight, fluid that is near comes and wakes whoever is heavy.
        float dry = Ground.Land.Leans > 0f ? 0.8f * Lairs.Shuns(Kind) : 0f;
        bool Off(Vector2 p)
        {
            for (float r = 1.5f; r < dry; r += 1.5f)
                for (int n = 0; n < 8; n++)
                {
                    var (s, c) = MathF.SinCos((n + 0.3f * r) * MathF.Tau / 8f);
                    if (Ground.Has(p.X + r * s, p.Y + r * c) && Ground.DepthAt(p.X + r * s, p.Y + r * c) > 0.12f) return false;
                }
            return true;
        }
        Vector2? Near(Func<Vector2, bool> good)
        {
            if (good(Place(Home))) return Place(Home);
            for (int k = 0; k < 400; k++)
            {
                var (s, c) = MathF.SinCos(k * 2.399963f);
                if (Place(Home) + new Vector2(s, c) * (1.6f * MathF.Sqrt(k + 1f)) is var p && good(p)) return p;
            }
            return null;
        }
        Vector2 at = (dry > 0f ? Near(p => Good(p) && Off(p)) : null) ?? Near(Good) ?? Place(Home);
        Ground.Look(new Vector3(at.X, 0f, at.Y));
        Home = new Vector3(at.X, Ground.GroundAt(at.X, at.Y), at.Y);
        Bulk.Drop(Home, Bulk.Facing);
        Tip = Before = Home + new Vector3(0f, 0.4f, 0f);
        Exchange.Rest();
        Become(Mood.Sleeps);
        (_reels, Steady, Angry, Pinned, Calm, Halts, Drinking, Fell) = (0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
    }

    /// <summary>It hangs in the air like everything here that has nothing in it, and stretches down for whatever lies below it.</summary>
    private void Drift()
    {
        float sway = MathF.Sin(Since * 1.7f + Which);
        Bulk.Step(new Vector2(MathF.Sin(Since * 0.6f + Which), MathF.Cos(Since * 0.5f)) * 0.35f, Fight.Floats + 0.18f * sway, 7f, 0f, Ground);
        if (Exchange.Weight > Tuning.Lifts + 0.05f) { _reels = 0.3f; Become(Mood.Reels); return; }
        if (Since > 0.8f && Ground.Has(Bulk.At.X, Bulk.At.Z) && Ground.DepthAt(Bulk.At.X, Bulk.At.Z) > 0.10f) Drinking = 0.16f;
    }

    private void Want()
    {
        bool stands = There && Bulk.OnGround;
        int rides = stands ? Ground.On(Bulk.At.X, Bulk.At.Z) : -1;
        Vector3 source = Mood == Mood.Adrift ? Bulk.At : Tip;
        Exchange.Want(new Order
        {
            Draw = Drinking, Source = source, Of = -1, HandL = Tip, HandR = Tip, Rides = rides, Off = default,
            Catches = There && Mood != Mood.Sleeps, At = Bulk.At, Wide = Tuning.Wide + 0.25f, Tall = Tuning.Tall + 0.2f,
        });
    }

    // ---- what a blow does to it ------------------------------------------------------------------------

    /// <summary>It stands still in the middle of whatever it does.</summary>
    public void Halt(float seconds) => Halts = MathF.Max(Halts, seconds);

    /// <summary>Somebody has struck it, or one of those near by, and it will not forget that for a while.</summary>
    internal void Anger(float share = 1f) => Angry = MathF.Max(Angry, Fight.Angry * share);

    /// <summary>Whoever it was angry with is gone.</summary>
    internal void Forget() => Angry = 0f;

    /// <summary>Where whoever is played will be when a blow gets there, if they go on as they do. So running is not enough: they have to do something else.</summary>
    protected Vector3 Soon(Fray fray, float seconds)
    {
        Vector3 speed = fray.Who.Body.Speed;
        var level = new Vector2(speed.X, speed.Z);
        if (level.Length() is var quick && quick > 9f) level *= 9f / quick;
        return fray.Who.Body.At + new Vector3(level.X, 0f, level.Y) * (seconds * Fight.Leads);
    }

    /// <summary>It loses its footing, and whatever it was about to do, unless it has only just got over the last time.</summary>
    internal bool Reel(float seconds)
    {
        if (Steady > 0f || !There || !Minds) return false;
        _reels = seconds;
        Steady = seconds + Fight.Steady;
        Become(Mood.Reels);
        return true;
    }

    /// <summary>Its blow went into nothing, and it stands there open.</summary>
    internal void Cheated() => Opened(Fight.Open);

    /// <param name="steady">For how long after that nothing can do the same to it.</param>
    protected void Opened(float seconds, float steady = 0f)
    {
        _reels = seconds;
        Steady = steady > 0f ? seconds + steady : 0f;
        Become(Mood.Open);
    }

    internal void Pin(float seconds)
    {
        Pinned = MathF.Max(Pinned, seconds);
        Steady = MathF.Max(Steady, seconds + 1.6f);
        if (Mood is Mood.Gathers or Mood.Strikes or Mood.Drinks) Become(Mood.Rests);
    }

    internal void CastOff()
    {
        Bulk.Shove(new Vector3(-0.5f * Bulk.Speed.X, 2.5f, -0.5f * Bulk.Speed.Z));
        Become(Mood.Cast);
    }

    internal virtual void Break() => Become(Mood.Gone);

    /// <summary>What it strikes with, and what is behind it.</summary>
    internal virtual Blow Blow(Vector3 way)
    {
        float w = Weight;
        return new Blow(way, Tuning.Loss.At(w) * (1f - 0.4f * _ease), Tuning.Push.At(w) * (1f - 0.3f * _ease), Tuning.Lift, Tuning.Iron + Exchange.Content, 0.06f + 0.05f * w, Tuning.Heavy && Exchange.Weight > 0.4f);
    }

    // ---- what they have in common ----------------------------------------------------------------------

    protected Vector3 Ahead3 => new(Bulk.Ahead.X, 0f, Bulk.Ahead.Y);

    /// <summary>A place on the land, at the height of what is there.</summary>
    protected float Floor(Vector3 at) => Ground.Has(at.X, at.Z) ? Ground.GroundAt(at.X, at.Z) : Bulk.At.Y;

    /// <summary>How far aside of where it is turned that is, in radians.</summary>
    protected float Aside(Vector2 to) => MathF.Abs(MathF.Atan2(to.X * Bulk.Ahead.Y - to.Y * Bulk.Ahead.X, Vector2.Dot(to, Bulk.Ahead)));

    protected void Lead(Vector3 to, float seconds, float dt) => Tip += (to - Tip) * (1f - MathF.Exp(-dt / seconds));

    protected static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Begins to strike. The others have to wait a little.</summary>
    protected void Gather(Fray fray, bool other = false)
    {
        Other = other;
        Aimed = fray.Who.Body.At;
        Become(Mood.Gathers);
        fray.Began(this);
    }

    /// <summary>Getting ready, striking, and resting: it turns to whoever it means until shortly before the blow, and not after that. So whoever moves late enough is not where it strikes.</summary>
    protected void Blows(Fray fray, float locks, Func<Vector3, Vector3> aims)
    {
        switch (Mood)
        {
            case Mood.Gathers:
                Vector3 at = Soon(fray, MathF.Max(Gathering - Since, 0f) + 0.8f * Flying);
                if (Since < locks * Gathering)
                {
                    Bulk.Turn(new Vector2(at.X - Bulk.At.X, at.Z - Bulk.At.Z), Tuning.Turns.At(Weight) * 0.9f);
                    Aimed = aims(at);
                }
                Stand();
                if (Since >= Gathering) Become(Mood.Strikes);
                break;
            case Mood.Strikes:
                Stand();
                if (Since >= Flying) { Lands(fray); Become(Mood.Rests); }
                break;
            default:
                Stand();
                if (Since >= Tuning.Rests.At(Weight)) { Become(Mood.Seeks); Calm = Rng.Range(0.1f, 0.6f); }
                break;
        }
    }

    protected virtual float Flying => Tuning.Flies;

    /// <summary>The blow has got where it was going.</summary>
    protected virtual void Lands(Fray fray) { }
}
