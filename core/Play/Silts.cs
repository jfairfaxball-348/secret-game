using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

public enum Life { Wells, Mills, Reeds, Watch }
public enum Gesture { None, Pour, Draw, Leap, Stamp }

/// <summary>A bank where somebody lives, as it is seen from far away: the tower and how many courses it has, and the pool beside it.</summary>
public readonly record struct Hearth(Vector2 Home, Vector2 Pool, int Built, bool Sings);

/// <summary>What the land remembers. Only the main thread works here. Use the same two
/// pictures as the traveller, including on a quit during a step on the other thread.</summary>
public sealed class Silts
{
    public const int Most = 12;
    private const int Side = 81, Wait = 10;
    private const float Spacing = 1.25f;
    private readonly List<House> _banks = [];
    private readonly List<(Vector2 At, Gesture Did)> _recent = [];
    /// <summary>In play one of them has a turn in so many steps of the land, and does so much at once of what is still to be done, as a share of all of it.</summary>
    private const int Turns = 2;
    private const float Little = 0.02f;
    private Groundwork.Stroke? _stroke;
    private byte[]? _rest;
    private int _row, _until, _ticks;
    private Vector2? _best;
    private float _cost = float.MaxValue;

    public IReadOnlyList<House> Banks => _banks;
    public Hearth[] Hearths() => [.. _banks.Select(b => new Hearth(b.Home, b.Pool, b.Built, b.Sings))];
    /// <summary>What has become of those who were flooded.</summary>
    public Choir Choir { get; private set; } = new();
    public int Count { get; private set; }
    public bool Awake => _rest != null;
    /// <summary>Somebody is going to come down here, so nobody settles right there.</summary>
    internal Vector2? Free { get; set; }
    public int Ticks => _ticks;
    /// <summary>Whether anybody looks at whoever has just come, and has not seen enough yet.</summary>
    public bool Gaze => _banks.Exists(b => b.Gazes);
    public void Wake() => _rest ??= new byte[Side * Side];

    internal void Remember(Vector3 at, Gesture did)
    {
        if (did == Gesture.None) return;
        Vector2 here = new(at.X, at.Z);
        // A record of actual acts can be older than the people who copy them.
        for (int i = _recent.Count - 1; i >= 0; i--)
        {
            if (Vector2.DistanceSquared(_recent[i].At, here) >= 16) continue;
            _recent.RemoveAt(i);
            break;
        }
        if (_recent.Count == 24) _recent.RemoveAt(0);
        _recent.Add((here, did));
        Choir.See(did, _ticks);
        foreach (var b in _banks)
            if (Vector2.DistanceSquared(b.Home, here) < 144) b.Saw(did);
    }

    /// <param name="falls">What comes down here all the time. It may bring somebody along.</param>
    /// <param name="lure">Whoever comes to live there wants company, if anybody is there. Otherwise this is 0 to 1 if they would rather live high up, and 0 to -1 if they would rather live low down.</param>
    internal void Step(SeenLand land, Somebody who, bool freshOrder, IReadOnlyList<Fall>? falls = null, float lure = 0f)
    {
        Body body = who.Body;
        if ((body.Tidings & Tidings.Slammed) != 0) Remember(body.At, Gesture.Stamp);
        else if ((body.Tidings & Tidings.Jumped) != 0) Remember(body.At, Gesture.Leap);
        if (!Awake) return;
        _ticks++;
        Vector2 feet = new(body.At.X, body.At.Z);
        if (_banks.Count < Most) Search(land, feet, lure);
        int count = 0;
        foreach (var bank in _banks)
        {
            bank.Step(land, who, feet, _ticks, freshOrder, Choir);
            count += bank.Count;
        }
        Count = count;
        Choir.Step(land, who, feet, _banks, falls ?? [], _ticks, freshOrder);
        Choir.Join(who);
    }

    // One line a step. Ten successive quiet readings on the very same patch,
    // even for millers, who begin in the still eddy beside a fast current.
    private void Search(SeenLand land, Vector2 feet, float lure)
    {
        float z = (_row - Side / 2) * Spacing;
        for (int i = 0; i < Side; i++)
        {
            float x = (i - Side / 2) * Spacing;
            if (!land.Has(x, z)) continue;
            ref byte n = ref _rest![_row * Side + i];
            if (land.DepthAt(x, z) < 0.045f || land.SpeedAt(x, z) > 0.52f) { n = 0; continue; }
            if (n < Wait) n++;
            if (n < Wait || _until > 0) continue;
            Vector2 at = new(x, z);
            float cost = lure == 0f ? Vector2.DistanceSquared(at, feet) : -lure * land.GroundAt(x, z);
            if (cost >= _cost || !Room(at, 9f)) continue;
            (_cost, _best) = (cost, at);
        }
        if (_until > 0) _until--;
        if (++_row != Side) return;
        _row = 0;
        if (_best is not { } pool) return;
        _best = null;
        _cost = float.MaxValue;
        if (land.DepthAt(pool.X, pool.Y) < 0.035f || land.SpeedAt(pool.X, pool.Y) > 0.52f) return;
        // Leave room on a populous land for a stream somebody has yet to cut.
        if (lure == 0f && _banks.Count >= 7 && Vector2.DistanceSquared(pool, feet) > 22 * 22) return;
        var home = House.Shore(land, pool);
        if (!Room(home, 7.5f) || Free is { } free && Vector2.DistanceSquared(home, free) < 5f * 5f)
        {
            int col = (int)MathF.Round(pool.X / Spacing) + Side / 2;
            int row = (int)MathF.Round(pool.Y / Spacing) + Side / 2;
            _rest![row * Side + col] = 0;
            return;
        }
        var b = new House(home, pool, _banks.Count);
        for (int i = _recent.Count - 1; i >= 0; i--)
            if (Vector2.DistanceSquared(home, _recent[i].At) < 144) { b.Saw(_recent[i].Did); break; }
        _banks.Add(b);
        _until = 155;
    }

    /// <summary>Whether what goes over the rim there takes somebody with it.</summary>
    public bool Sings(Vector2 rim) => Choir.Sings(rim);

    /// <summary>Nobody was there for so many hours. What all of them have had the time for since is done by <see cref="Lay"/>. Whoever has come since this was last said gets the same, and the others nothing more.</summary>
    public void Ripen(double hours)
    {
        foreach (House b in _banks) b.Ripen(hours);
    }

    /// <summary>They work on the ground that they live on. Only between two steps of the land. Returns how many units were moved.</summary>
    /// <param name="part">How much they do of what they have had the time for and not done yet, 0 to 1.</param>
    /// <param name="guest">Somebody who is there and does not want the ground to go from under them.</param>
    /// <param name="which">Only the one with this number does anything, if there is one. Otherwise all of them.</param>
    public long Lay(Land land, float part, Spare? guest = null, int which = -1)
    {
        long moved = 0;
        Soil? known = null;
        List<Spare>? keeps = null;
        for (int i = Math.Max(which, 0); i < (which < 0 ? _banks.Count : Math.Min(which + 1, _banks.Count)); i++)
        {
            House b = _banks[i];
            if (b.Age < 240 || b.Ripe <= 0f) continue;
            Soil soil = known ??= Soil.Of(land);
            b.Plan(land, _banks, soil, keeps ??= Keeps(land, guest));
            moved += b.Next(part, 1f, soil, keeps)?.Do(land) ?? 0;
        }
        return moved;
    }

    /// <summary>Whoever has gone down into a hollow of their own and stands in the fluid there steps up again. Only between two steps of the land, and only while nobody is there who may want it that way.</summary>
    public void Mend(Land land, int which, Spare? guest = null)
    {
        if (which < _banks.Count && _banks[which].Mends(land)) _banks[which].Works!.Again(Keeps(land, guest).Where(k => k.At != _banks[which].Home)).Do(land);
    }

    /// <summary>Between two steps of the land, while somebody is there: whoever has the next turn goes on with what they have begun, a little at a time. So whoever comes soon enough sees it finished.</summary>
    internal void HandOver(Land land, Vector2 guest)
    {
        _stroke = null;
        long step = land.Grid.Steps;
        if (step % Turns != 0 || (int)(step / Turns % Most) is var turn && turn >= _banks.Count) return;
        House b = _banks[turn];
        if (b.Works == null || b.Ripe <= 0f || Soil.Of(land) is var soil && !b.Wants(soil)) return;
        Spare? feet = land.Has(guest.X, guest.Y) ? new(guest, land.GroundAt(guest.X, guest.Y), 1.5f) : null;
        _stroke = b.Next(1f, Little, soil, Keeps(land, feet));
        // And when that is done there is a little more on top of where they live.
        if (!b.Wants(soil)) b.Load();
    }

    /// <summary>On the thread of the land, before its next step.</summary>
    internal void Act(Land land) => _stroke?.Do(land);

    /// <summary>Everything whose ground has to stay as it is.</summary>
    private List<Spare> Keeps(Land land, Spare? guest)
    {
        List<Spare> keeps = [];
        void Leave(Vector2 at, float radius) { if (land.Has(at.X, at.Y)) keeps.Add(new(at, land.GroundAt(at.X, at.Y), radius)); }
        foreach (House other in _banks) if (!other.Sings) Leave(other.Home, 1.4f);
        foreach (Remnant site in land.Remains) Leave(new(site.At.X, site.At.Z), 1.6f);
        foreach (Sinker pot in land.Sinkers.All) if (!pot.Gone) Leave(new(pot.At.X, pot.At.Z), pot.Radius + 0.4f);
        if (guest is { } who) keeps.Add(who);
        return keeps;
    }

    private bool Room(Vector2 at, float radius)
    {
        foreach (var b in _banks)
            if (Vector2.DistanceSquared(at, b.Home) < radius * radius ||
                Vector2.DistanceSquared(at, b.Pool) < radius * radius) return false;
        return true;
    }

    /// <param name="choir">Whether this is from a time when there was one.</param>
    /// <param name="grows">And whether it is from a time when they made something of their ground.</param>
    /// <param name="looks">And whether from one when they looked at whoever came.</param>
    internal void Keep(Fields s, bool choir = true, bool grows = true, bool looks = true)
    {
        s.List(_recent, a => (s.Value(a.At), s.Value(a.Did)));
        if (_recent.Count > 24) throw new InvalidDataException("Too many memories.");
        if (!s.Value(Awake)) return;
        Wake();
        if (s.Reading) s.Reader.BaseStream.ReadExactly(_rest!);
        else s.Writer.Write(_rest!);
        _ticks = s.Value(_ticks); _row = s.Count(_row, Side - 1); _until = s.Count(_until, 155);
        _best = s.Value(_best); _cost = s.Value(_cost);
        int many = s.Count(_banks.Count, Most);
        for (int i = 0; i < many; i++)
        {
            if (s.Reading) _banks.Add(new(default, default, i));
            _banks[i].Keep(s, choir, grows, looks);
            if (s.Reading) Count += _banks[i].Count;
        }
        if (choir) Choir.Keep(s);
    }
}

/// <summary>A household lives between a place where fluid stood still and a piece
/// of shore. Each trip out and back with a grain adds to a single construction.</summary>
public sealed class House(Vector2 home, Vector2 pool, int index)
{
    public const int Many = 32, Courses = 9, Interval = 10;
    private const int Day = 120;
    private readonly Silt[] _all = new Silt[Many];
    private int _age, _change, _copy, _since, _echo;
    private Life _next;
    private float _height, _rush;
    /// <summary>For how many readings in a row it has been under deep fluid, or heard the others.</summary>
    private int _touch, _rests;
    private float _dug;
    private const int Soon = 10, Long = 20;
    private const float Drowns = 0.4f;
    /// <summary>For so many beats a heavy landing close by takes their voice away. They rest longer than that only by choice, so this is counted below 0.</summary>
    private const int Dumb = 9;
    /// <summary>For so many seconds whoever has come back to themselves like that hears nobody, however loud they are. This is counted in the same place.</summary>
    private const int Deaf = 40;
    /// <summary>
    /// Whether somebody has just come down hard beside them. Until it is over nobody hears them, they hear nobody, and how deep they lie makes no difference. Two of these in a row are as long
    /// as it takes to be what they were before. If deep fluid still lies over them later on, or others are still to be heard there, it all begins again.
    /// </summary>
    public bool Hushed => Sings && _rests < 0;
    /// <summary>Whether it is one with all others that are. Its own life goes on underneath.</summary>
    public bool Sings { get; private set; }
    /// <summary>For how many ticks.</summary>
    public int Sung { get; private set; }
    /// <summary>Where some of them dig for a way to the next bank, and which way that is.</summary>
    public Vector2? Digs { get; private set; }
    public Vector2 Along { get; private set; }
    public float Ground => _height;
    public Vector2 Home => home;
    public Vector2 Pool => pool;
    public int Count { get; private set; }
    public ReadOnlySpan<Silt> People => _all.AsSpan(0, Count);
    public int Loads { get; private set; }
    public int Built => Math.Min(Courses, Loads / 3);
    public Life Life { get; private set; }
    public int Age => _age;
    public Gesture Lesson { get; private set; }
    public Gesture Copying { get; private set; }
    public float Echo => Math.Clamp(_echo / 138f, 0, 1);
    public int Repeats { get; private set; }
    public float Pulse => MathF.Max(0, 1 - _since / 100f);
    public float Current { get; private set; }
    public float Deep { get; private set; }
    public float Turn { get; private set; }
    public int Scattered { get; private set; }
    /// <summary>
    /// Whoever comes near for the first time is looked at. They all stop, one after the other, turn round, and do nothing else until they have seen enough. Then they show what they have kept of what somebody once did here,
    /// if anything. So many ticks of that are over, or 0 if nobody has come yet.
    /// </summary>
    private int _gaze;
    private const int Gazed = 470;
    /// <summary>From how far they notice somebody, and how much higher or lower they may be, in metres.</summary>
    private const float Notices = 27f, Level = 11f;
    public bool Gazes => _gaze is > 0 and < Gazed;

    /// <summary>How much of what they can make of their ground they have had the time for, 0 to 1. It only goes on while nobody is there.</summary>
    public float Ripe { get; private set; }
    /// <summary>What they have made of it so far. Whoever lives in another way after all leaves it as it is and begins something else.</summary>
    public Groundwork? Works { get; private set; }

    /// <summary>What they would make of it by the way they live now.</summary>
    /// <param name="soil">Nobody builds high where the ground is soaked. And the many make a field only where enough of it stands. Otherwise they gather it in one deep pool.</param>
    internal Shape Shapes(Soil soil) => !Sings ? Life == Life.Watch && !soil.Holds ? Shape.Yard : (Shape)Life : _rush >= 2f ? Shape.Race : soil.Stands ? Shape.Mirror : Shape.Basin;
    /// <summary>Whether that is what they have begun. Whoever is one of the many goes on with any of theirs, and whoever has nothing but a mound or a hollow stays there.</summary>
    private bool Goes(Groundwork works) => Sings ? works.Kind is Shape.Race or Shape.Mirror or Shape.Basin : works.Kind == (Shape)Life || works.Kind is Shape.Yard or Shape.Hollow;
    /// <summary>Whether they have had their share of the time that nobody was there, and whether they have looked in it for something that suits the land better.</summary>
    private bool _aged, _looked;

    internal void Ripen(double hours)
    {
        if (_aged || hours <= 0) return;
        (_aged, _looked) = (true, false);
        if (Works is { } works && !Goes(works)) (Works, Ripe) = (null, 0f);
        Ripe = Lands.Away.Ripen(Ripe, hours);
        Loads = Math.Max(Loads, (int)Math.Min(3 * Courses, Loads + 30 * hours));
    }

    /// <summary>Only what is there already is gone on with in play. So a place for it is looked for while nobody is there.</summary>
    internal void Plan(Land land, IReadOnlyList<House> banks, Soil soil, IReadOnlyList<Spare> keeps)
    {
        // Where it all runs through they go down, as soon as nothing is heaped up under them any more. And once the ground is firm again nobody stays down there.
        if (soil.Runs && !Sings && !_looked && Works is not { Heaped: > 0.02f } and not { Kind: Shape.Hollow })
        {
            _looked = true;
            if (Groundwork.Sink(land, this, banks, keeps) is { } hollow) Works = hollow;
        }
        else if (soil.Holds && Works is { Kind: Shape.Hollow }) Works = null;
        // The many may have begun with a pool before it had run full there. Once enough of it stands they make a field of it after all.
        if (Sings && !_looked && Works is { Kind: Shape.Basin } && Shapes(soil) == Shape.Mirror)
        {
            _looked = true;
            if (Groundwork.Of(land, this, banks, soil) is { } field) Works = field;
        }
        Works ??= Groundwork.Of(land, this, banks, soil);
        Works?.Tend(land, this, banks, soil);
    }

    /// <summary>The many live in the fluid, and have nothing heaped up under them.</summary>
    private float High(Soil soil) => Sings ? 0f : soil.Firm;
    internal bool Wants(Soil soil) => Ripe > 0f && Works is { } works && Goes(works) && works.Wants(Ripe, soil, High(soil));

    internal bool Mends(Land land) => !Sings && Works is { Kind: Shape.Hollow, Laid: > 0f } && land.DepthAt(home.X, home.Y) > Groundwork.Wet;

    /// <summary>The next piece of their work, if there is anything left to do.</summary>
    internal Groundwork.Stroke? Next(float part, float most, Soil soil, IReadOnlyList<Spare> keeps)
    {
        if (!Wants(soil) || Works is not { } works) return null;
        float high = High(soil);
        // Their own place they may change as they like, only not into a stream.
        return works.Next(Ripe, part, most, soil, high, keeps.Where(k => k.At != home || works.Kind == Shape.Race && high <= 0f && works.Heaped <= 0f));
    }

    internal void Load() => Loads = Math.Min(Loads + 1, Math.Max(Loads, 3 * Courses));

    internal static Vector2 Direction(float turn)
    {
        var (s, c) = MathF.SinCos(turn);
        return new(s, c);
    }

    internal static Vector2 Shore(SeenLand land, Vector2 pool)
    {
        Vector2 best = pool;
        float cost = float.MaxValue;
        for (int k = 0; k < 72; k++)
        {
            float r = 0.65f + 0.055f * k;
            var p = pool + Direction(k * 2.39996f) * r;
            if (!land.Has(p.X, p.Y)) continue;
            float d = land.DepthAt(p.X, p.Y);
            var (x, z) = land.SlopeAt(p.X, p.Y);
            float c = MathF.Abs(d - 0.04f) * 3 + 0.33f * (x * x + z * z) + r * 0.08f;
            foreach (var site in land.Remains)
                if (Vector2.DistanceSquared(p, new(site.At.X, site.At.Z)) < 1.6f) c += 10;
            for (int i = 0; i < land.Sinkers; i++)
            {
                var pot = land.SinkerAt(i);
                float wide = pot.Radius + 1.2f;
                if (!pot.Gone && Vector2.DistanceSquared(p, new(pot.At.X, pot.At.Z)) < wide * wide) c += 10;
            }
            if (c < cost) (cost, best) = (c, p);
        }
        return best;
    }

    // Look at the reach, not just the damp speck where they first stood up.
    // A sustained change can give the same people another way of living.
    private void ReadBank(SeenLand land)
    {
        float deepest = 0, high = 0, fast = 0;
        int wet = 0;
        Vector2 stream = default;
        _height = land.GroundAt(home.X, home.Y);
        for (int k = 0; k < 65; k++)
        {
            var p = pool + Direction(k * 2.39996f) * (k * 0.075f);
            if (!land.Has(p.X, p.Y)) continue;
            float depth = land.DepthAt(p.X, p.Y);
            deepest = Math.Max(deepest, depth);
            if (depth < 0.04f)
            {
                high = Math.Max(high, land.GroundAt(p.X, p.Y) - _height);
                continue;
            }
            wet++;
            Vector2 flow = land.FlowAt(p.X, p.Y);
            float speed = flow.Length();
            if (speed > fast) (fast, stream) = (speed, flow);
        }
        Deep = deepest;
        Current = fast;
        _rush = _age == 1 ? fast : 0.67f * _rush + 0.33f * MathF.Min(3f, fast);
        Life now = _rush >= 0.76f ? Life.Mills : deepest >= 0.78f ? Life.Wells :
            wet < 3 || high > 2.2f && wet < 29 ? Life.Watch : Life.Reeds;
        // Whoever makes the ground what they need stays with it for as long as it is good for that, once they have done enough of it.
        if (Works is { Laid: > 0.25f, Kind: <= Shape.Hill } works && works.Serves(land)) now = (Life)works.Kind;
        // What they were before they were flooded is not forgotten.
        if (Sings || _age > 1 && _touch > 0) return;
        if (now != _next) (_change, _next) = (0, now);
        if (_age > 1 && (++_change < 10 || Life == now)) return;
        Life = now;
        Vector2 way = now == Life.Mills ? stream : pool - home;
        Turn = MathF.Atan2(way.X, way.Y);
    }

    /// <summary>Somebody has done something near by. Whoever is one of the many no longer learns anything, so they still know what was done last before that.</summary>
    internal void Saw(Gesture what)
    {
        if (Sings) return;
        if (_copy <= 0 || (_echo > 300 || Lesson != what) && _copy > 128) _copy = 110 + index;
        Lesson = what;
    }

    /// <summary>Once a second: whether it is under deep fluid, or hears those who are one.</summary>
    private void Hear(SeenLand land, Choir choir)
    {
        bool deaf = _rests < 0, hears = !deaf && (choir.Reaches(home) || choir.Reaches(pool));
        if (deaf && !Sings) _rests++;
        // Somebody who comes up in the middle of them knows nothing else.
        if (_age == 1 && hears) _touch = Soon - 1;
        _touch = hears || !deaf && land.DepthAt(home.X, home.Y) >= Drowns ? Math.Min(_touch + 1, Sings ? Long : Soon) : Math.Max(_touch - 1, 0);
        if (!Sings && _touch >= Soon) (Sings, Sung, _touch, _dug, _rests) = (true, 0, Long, 0f, 3);
        else if (Sings && _touch == 0) (Sings, Digs, _change, _rests) = (false, null, 0, deaf ? -Deaf : 0);
    }

    /// <summary>With each beat of all of them. They build, and where no fluid leads to the next bank some of them dig a way.</summary>
    internal void Work(SeenLand land, Somebody who, IReadOnlyList<House> banks, Choir choir)
    {
        if (Hushed) { _rests++; return; }
        if (Loads < 3 * Courses) Loads += 2;
        // One beat to get there, and one to strike.
        if (Digs is { } at)
        {
            if (_rests == 0) who.Exchange.Dent(at, 1.25f, 0.26f, 3);
            (Digs, _rests) = (null, Math.Max(_rests, 1));
        }
        if (_rests > 0 && --_rests > 0) return;
        House? to = null;
        float least = 27f * 27f;
        foreach (House b in banks)
            if (!b.Sings && !choir.Reaches(b.Pool) && Vector2.DistanceSquared(b.Pool, pool) is var d && d < least) (least, to) = (d, b);
        if (to == null) return;
        Vector2 way = to.Pool - pool;
        float far = way.Length(), level = land.GroundAt(pool.X, pool.Y) + land.DepthAt(pool.X, pool.Y);
        way /= far;
        // On to the next place that keeps the fluid back. From the other end they begin again.
        for (int k = 0; k < 30; k++)
        {
            _dug += 1f;
            if (_dug >= far) { _dug = 0f; return; }
            Vector2 next = pool + way * _dug;
            if (!land.Has(next.X, next.Y) || land.GroundAt(next.X, next.Y) is var ground && ground < level - 0.3f) continue;
            // Too high for hands like theirs.
            if (ground > level + 3.4f) { (_dug, _rests) = (0f, 20); return; }
            (Digs, Along) = (next, way);
            return;
        }
    }

    internal void Step(SeenLand land, Somebody who, Vector2 feet, int ticks, bool freshOrder, Choir choir)
    {
        _age++;
        _since++;
        _echo++;
        if (Sings) Sung++;
        if (_age == 1 || _age % Day == 0)
        {
            ReadBank(land);
            Hear(land, choir);
        }
        // Grow out of the edge a few at a time. A lookout lives farther
        // from its neighbours, and the marsh is busy almost at once.
        int spacing = Sings ? 30 : Life switch { Life.Watch => 240, Life.Reeds => 50, _ => 83 };
        if (Count < Many && (_age == 1 || _age % spacing == 0))
        {
            var p = Vector2.Lerp(pool, home, (Count * 17 % 31) / 31f);
            if (!land.Has(p.X, p.Y)) p = home;
            _all[Count++] = new(p, Height(land, p));
        }
        if (Sings) Copying = Gesture.None;
        else if (Lesson != Gesture.None && --_copy <= 0)
        {
            Copying = Lesson;
            _copy = 760 + index * 37;
            Repeats++;
            _echo = _since = 0;
            // Echo the two hands in the real surface. No new source or sink.
            if (Lesson != Gesture.Leap)
                who.Exchange.Press(pool, 1.35f, Lesson == Gesture.Draw ? -0.42f : 0.42f, 4);
        }
        if (_echo > 138) Copying = Gesture.None;

        float distance = Vector2.DistanceSquared(home, feet);
        if (_gaze == 0 && !Sings && !who.Sings && distance < Notices * Notices && who.Body.OnGround && MathF.Abs(who.Body.At.Y - _height) < Level) _gaze = 1;
        else if (Gazes && ++_gaze == Gazed && Lesson != Gesture.None) _copy = Math.Min(_copy, 20 + 11 * index);
        bool near = distance < 16 && MathF.Abs(who.Body.At.Y - _height) < 4;
        // Whoever is one of the many gets nothing from anybody else.
        if (near && !Sings && !who.Sings && Built >= 4 && who.Body.Stance != Stance.Cast && freshOrder) Help(who);
        bool shock = !who.Sings && (who.Body.Tidings & Tidings.Slammed) != 0 && (Sings ? choir.Hushes(who, new(home.X, _height, home.Y)) : distance < 49f);
        if (shock) Scattered++;
        if (shock && Sings) (_rests, Digs) = (-Dumb, null);
        float turned = Sings ? Choir.Turned(ticks) : 0f;
        for (int i = 0; i < Count; i++)
        {
            ref Silt a = ref _all[i];
            if (shock) a.Fright = 15;
            if ((i + index + ticks) % Interval != 0) continue;
            if (Sings) { a.March(land, this, i, turned); continue; }
            if (who.Sings && Vector2.DistanceSquared(a.At, feet) < 36f && MathF.Abs(who.Body.At.Y - a.Height) < 4f) a.Fright = 12;
            // Whoever is nearest first, and not all of them at once.
            bool gazes = Gazes && _gaze > 4f * Vector2.Distance(a.At, feet) + 7 * (i * 5 % 9) && _gaze < Gazed - 9 * (i * 7 % 13);
            if (a.Walk(land, this, i, feet, near, gazes)) Loads++;
        }
    }

    // Their work alters a real order, never the receipt. No extra inventory.
    private void Help(Somebody who)
    {
        Order order = who.Exchange.Requested;
        switch (Life)
        {
            case Life.Wells when order.Draw > 0 && order.Of < 0 && order.Out == null:
                order.Draw *= 1.65f;
                who.Exchange.Want(order);
                break;
            case Life.Mills when order.Pour > 0:
                order.Pour *= 1.48f;
                who.Exchange.Want(order);
                break;
            case Life.Reeds when (who.Body.Tidings & Tidings.Slammed) != 0:
                who.Exchange.Press(new(who.Body.At.X, who.Body.At.Z), 5f, 1.5f, 6);
                break;
            case Life.Watch when (who.Body.Tidings & Tidings.Jumped) != 0:
                who.Body.Shove(default, new(0, 4.6f, 0));
                break;
            default: return;
        }
        _since = 0;
    }

    internal static float Height(SeenLand land, Vector2 p) =>
        land.GroundAt(p.X, p.Y) + Math.Max(0, land.DepthAt(p.X, p.Y) - 0.035f);

    internal void Keep(Fields s, bool choir, bool grows, bool looks)
    {
        home = s.Value(home); pool = s.Value(pool);
        _age = s.Value(_age); _height = s.Value(_height); _change = s.Value(_change); _next = s.Value(_next);
        _copy = s.Value(_copy); _since = s.Value(_since); _echo = s.Value(_echo); _rush = s.Value(_rush);
        Count = s.Count(Count, Many); Loads = s.Value(Loads); Life = s.Value(Life);
        Lesson = s.Value(Lesson); Copying = s.Value(Copying); Repeats = s.Value(Repeats);
        Current = s.Value(Current); Deep = s.Value(Deep); Turn = s.Value(Turn); Scattered = s.Value(Scattered);
        if (!Enum.IsDefined(Life) || !Enum.IsDefined(Lesson) || !Enum.IsDefined(Copying) || !Enum.IsDefined(_next))
            throw new InvalidDataException("Unknown way of life.");
        for (int i = 0; i < Count; i++) _all[i].Keep(s);
        if (!choir) return;
        _touch = s.Count(_touch, Long); _rests = s.Value(_rests); _dug = s.Value(_dug);
        Sings = s.Value(Sings); Sung = s.Value(Sung); Along = s.Value(Along);
        bool digs = s.Value(Digs != null);
        Vector2 at = s.Value(Digs ?? default);
        Digs = digs ? at : null;
        if (!grows) return;
        Ripe = s.Value(Ripe);
        bool works = s.Value(Works != null);
        Works = works ? Groundwork.Keep(s, Works) : null;
        if (!(Ripe is >= 0f and <= 1f)) throw new InvalidDataException("Bad growth.");
        if (looks) _gaze = s.Count(_gaze, Gazed);
    }
}

/// <summary>Short trips on the changing surface. Step a tenth of them at once
/// and interpolate the feet in between. No path through a lip or up a cliff.</summary>
public struct Silt(Vector2 at, float height)
{
    public Vector2 At = at, Was = at;
    public float Height = height, Before = height;
    public bool Carrying;
    public int Fright;
    public float Facing;
    public int Age;
    private int _trip, _wait;

    internal bool Walk(SeenLand land, House bank, int i, Vector2 feet, bool near, bool gazes)
    {
        Age++;
        (Was, Before) = (At, Height);
        float angle = i * 2.39996f + _trip * 1.41f;
        Vector2 off = At - feet;
        if (near && off.LengthSquared() < 0.58f) Fright = 8;
        float surface = House.Height(land, At);
        if (surface > Height + 0.16f && land.DepthAt(At.X, At.Y) > 0.2f)
        {
            Fright = 9;
            off = At - bank.Pool;
        }
        bool run = Fright > 0;
        if (run) Fright--;
        Height = surface;
        if (!run && _wait > 0) { _wait--; return false; }
        var dir = House.Direction(angle);
        Vector2 goal = bank.Home + dir * (Carrying ? 0.5f : bank.Life switch
        {
            Life.Watch => 3.6f, Life.Mills => 2.6f, Life.Reeds => 1.6f + (i % 5) * 0.48f, _ => 2.1f
        });
        if (bank.Life == Life.Mills && !Carrying) goal = bank.Home + House.Direction(bank.Turn) * (i % 2 == 0 ? 2.7f : -2.7f) + dir;
        if (bank.Life == Life.Wells && !Carrying) goal = Vector2.Lerp(goal, bank.Pool, 0.38f);
        if (run) goal = At + (off.LengthSquared() < 0.001f ? dir : Vector2.Normalize(off));
        else if (bank.Copying != Gesture.None && (bank.Repeats + i) % 3 != 0)
        {
            Vector2 look = bank.Pool - At;
            Facing = MathF.Atan2(look.X, look.Y);
            return false;
        }
        else if (gazes)
        {
            // Not all at once, or it would be a toy that turns.
            Facing += Math.Clamp(MathF.IEEERemainder(MathF.Atan2(-off.X, -off.Y) - Facing, MathF.Tau), -0.7f, 0.7f);
            return false;
        }
        var path = goal - At;
        float far = path.Length();
        Facing = MathF.Atan2(path.X, path.Y);
        if (far < 0.13f)
        {
            _wait = 3 + i % 9;
            Carrying = !Carrying;
            if (!Carrying) _trip++;
            return !Carrying;
        }
        float step = Math.Min(far, run ? 0.17f : bank.Life switch
        {
            Life.Wells => 0.062f, Life.Mills => 0.103f, Life.Watch => 0.07f, _ => 0.085f
        });
        Vector2 next = At + path * (step / far);
        if (land.Has(next.X, next.Y) && House.Height(land, next) is var y && MathF.Abs(y - Height) < 0.28f)
        {
            At = next;
            Height = y;
        }
        else { _trip++; Carrying = false; }
        return false;
    }

    /// <summary>As one of many who are one. Each has its place, and all of them turn together.</summary>
    internal void March(SeenLand land, House bank, int i, float turned)
    {
        Age++;
        (Was, Before, Carrying, _wait) = (At, Height, false, 0);
        Vector2 middle = Vector2.Lerp(bank.Home, bank.Pool, 0.5f), to = middle + Choir.Stand(i, turned);
        // Without the others none of them knows where to go. They stay wherever the blow has left them.
        if (bank.Hushed) to = At;
        else Facing = turned;
        if (i >= 20 && bank.Digs is { } digs)
        {
            // Two rows on either side of where the next blow falls.
            int k = i - 20;
            Vector2 side = new(-bank.Along.Y, bank.Along.X);
            to = digs + bank.Along * ((k / 2 - 2.5f) * 0.42f) + side * (k % 2 == 0 ? 0.85f : -0.85f);
            Facing = MathF.Atan2(bank.Along.X, bank.Along.Y) + (k % 2 == 0 ? -1.57f : 1.57f);
        }
        if (Fright > 0)
        {
            Fright--;
            to = At + (At - middle is var off && off.LengthSquared() > 0.01f ? Vector2.Normalize(off) : House.Direction(i)) * 0.3f;
        }
        Vector2 path = to - At;
        float far = path.Length(), step = far > 4f ? 0.5f : 0.24f;
        Vector2 next = far <= step ? to : At + path * (step / far);
        if (land.Has(next.X, next.Y)) At = next;
        Height = House.Height(land, At);
    }

    internal void Keep(Fields s)
    {
        At = s.Value(At); Was = s.Value(Was); Height = s.Value(Height); Before = s.Value(Before);
        Carrying = s.Value(Carrying); Fright = s.Value(Fright); Facing = s.Value(Facing);
        Age = s.Value(Age); _trip = s.Value(_trip); _wait = s.Value(_wait);
    }
}
