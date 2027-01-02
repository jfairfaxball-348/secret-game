using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>What somebody wants of a land from now on, until they want something else.</summary>
public struct Order
{
    public Piece Hand;
    public int Stage;
    /// <summary>How hard they pour, 0 to 1, from where, how fast it leaves, and how long it flies until something catches it.</summary>
    public float Pour;
    public Vector3 From, Speed;
    public float Seconds;
    /// <summary>How hard something heavy draws the stream aside on its way, along x and z, in m/s². Nothing above.</summary>
    public Vector2 Bent;
    /// <summary>How hard they draw, 0 to 1, from which place or out of which sinker (-1 for none), and where their hands are.</summary>
    public float Draw;
    public Vector3 Source;
    public int Of;
    public Vector3 HandL, HandR;
    /// <summary>Somebody else out of whom they draw, instead of out of the land or a sinker.</summary>
    public Exchange? Out;
    /// <summary>The sinker that they stand on, or -1, and how far from its middle.</summary>
    public int Rides;
    public Vector2 Off;
    /// <summary>Whether what flies at them goes into them, where they are then, and how wide and tall. Without that it goes past.</summary>
    public bool Catches;
    public Vector3 At;
    public float Wide, Tall;

    // The ribbons, their reflections and the actual parcels must take the
    // same paths. Split is a velocity added on one side, subtracted on the other.
    public readonly (Vector3 Speed, Vector3 Split) Streams()
    {
        if (Hand == Piece.Spout) return (-Vector3.UnitY * (11f + Stage * 3f), default);
        if (Hand != Piece.Fork) return (Speed, default);
        Vector3 across = new(Speed.Z, 0, -Speed.X);
        return (Speed, across * ((4f + Stage) / Math.Max(0.1f, across.Length())));
    }
}

/// <summary>Some of what somebody carried, as it leaves them, for whoever shows that.</summary>
/// <param name="Much">In m³.</param>
/// <param name="Taken">Somebody else has it now, and it never comes down.</param>
public readonly record struct Gout(Vector3 From, Vector3 Speed, float Much, bool Taken);

/// <summary>
/// What passes between somebody and a land: what they pour and draw, and how they press on it, dent it, and push what stands on it. The land may run on a
/// thread of its own, so everything is set down here first, handed over between two steps (<see cref="HandOver"/>), and carried out before each step
/// (<see cref="Act"/>). What is carried is counted in the land's own units, so that nothing is ever lost on the way.
/// </summary>
/// <param name="most">How much they could carry, in m³.</param>
public sealed partial class Exchange(Land land, IShows? shows = null, float most = Vessel.Most) : ICatches
{
    /// <summary>The pour, the two hands that draw, and the other tine of the fork.</summary>
    public const int Ropes = 4;
    /// <summary>What runs to and from a hand is drawn as if it were only this much of what it is, or it would be thicker than whoever pours it.</summary>
    public const float Shown = 0.17f;
    /// <summary>From how far around fluid comes when it is called.</summary>
    public const float Reach = 6f;
    /// <summary>How wide a pour spreads where it comes down.</summary>
    private const float Spreads = 1.4f;
    /// <summary>How much whatever somebody stands on is pushed back by what they pour.</summary>
    private const float Recoil = 0.35f;

    private enum What { Press, Dent, Splash }
    private record struct Blow(What What, Vector2 At, float Radius, float Much, int Steps, int Droplets = 0);

    private Order _next = new() { Of = -1, Rides = -1 }, _now = new() { Of = -1, Rides = -1 };
    private readonly List<Blow> _blows = [], _coming = [];
    private readonly List<(int Which, Vector3 How)> _pushes = [], _pushing = [];
    /// <summary>What was knocked out of them, or taken: so much, from where, how fast, how wide it spreads, and into whom, if not into the air.</summary>
    private record struct Loss(long Units, Vector3 From, Vector3 Speed, float Spreads, Exchange? Into);
    private readonly List<Loss> _losses = [], _losing = [];
    private long _carried, _seen, _owed;
    /// <summary>For how many more steps nothing goes into them. What was just knocked out of somebody would otherwise fall back into them, for they are thrown the same way.</summary>
    private int _shuts;
    private const int Shuts = 20;
    private long _most = land.Grid.UnitsOf(most);
    private float _poured, _drawn, _rush;
    // A completed movement of weight, never a press against an empty bank.
    internal Gesture SeenAtHandOver => _poured > 0 ? Gesture.Pour : _drawn > 0 ? Gesture.Draw : Gesture.None;
    internal void Size(float value)
    {
        if (value == most) return;
        most = value;
        _most = land.Grid.UnitsOf(value);
        Weigh();
    }

    // Only at the fence, after the worker has finished with these orders.
    internal Vector3 Settle(Practice practice, Vector3 feet)
    {
        float poured = practice.Learn(feet, Use.Pour, _poured * 0.22f);
        // A high bell pays by a direct transfer as well as by the stream.
        // Spend the same local allowance, even for the part that came in a rush.
        float rush = practice.Learn(feet, Use.Draw, _rush * 0.45f);
        float drawn = practice.Learn(feet, Use.Draw, _drawn * (_now.Out == null ? 0.22f : 0.45f));
        practice.Slope.Earn(poured + 2f * rush + drawn * (_now.Out != null ? 1.5f : _now.Of >= 0 ? 1.25f : 1f));
        if (_now.Hand is Piece.Fork or Piece.Spout) practice.Open(feet, _now.Hand, _poured * 0.25f);
        if (_now.Hand == Piece.Wick || _now.Hand == Piece.Auger && _now.Out == null && _now.Of < 0)
            practice.Open(feet, _now.Hand, _drawn * 0.25f);
        Vector3 kick = default;
        if (_poured > 0 && practice.Slope.Has(Gift.Recoil))
        {
            var speed = _now.Streams().Speed;
            kick = -speed * (_poured * 0.055f);
        }
        _poured = _drawn = _rush = 0f;
        Size(practice.Capacity);
        return kick;
    }
    private float _soaked;
    private Vector3 _hosed;

    /// <summary>How much is carried, as a share of the most, as of the last step that is over, and without what was lost since.</summary>
    public float Weight { get; private set; }
    /// <summary>How much they could carry, and how much they do, in m³.</summary>
    public float Most => most;
    public float Content => Weight * most;

    /// <summary>How much flew into them since the last time, in m³, and how fast, in m/s times m³.</summary>
    public float Soaked { get; private set; }
    public Vector3 Hosed { get; private set; }

    /// <summary>What is carried, in the land's units. Only between two steps.</summary>
    public long Carried => _carried;
    public long Capacity => _most;

    /// <summary>What returns from a dive. Use only between steps, as the new land is entered. No rounding through a float.</summary>
    public void Bring(long units)
    {
        if (units < 0 || units > _most) throw new ArgumentOutOfRangeException(nameof(units));
        _seen = _carried = units;
        _owed = 0;
        Weigh();
    }

    /// <summary>So much goes into a knot, or comes out of one. Only while nobody steps the land.</summary>
    internal void Pass(long units)
    {
        if (_carried + units < 0 || _carried + units > _most) throw new ArgumentOutOfRangeException(nameof(units));
        _seen = _carried += units;
        Weigh();
    }

    /// <summary>How much came with the last step's drawing, as a share of what was wanted. Nothing, if there was nothing to draw.</summary>
    public float Came { get; private set; }
    private float _came;

    /// <summary>At the start: out of nowhere.</summary>
    public void Carry(float weight)
    {
        _carried = _seen = (long)(_most * Math.Clamp((double)weight, 0, 1));
        _owed = 0;
        Weight = weight;
    }

    /// <summary>They are on another land from now on, with all that they carry. Whatever they still wanted of the last one is forgotten.</summary>
    public void Enter(Land other)
    {
        if (other.Grid.UnitsOf(most) != _most) throw new ArgumentException("There something else counts as a unit.");
        land = other;
        Rest();
    }

    /// <summary>Nothing that was wanted or struck before counts any more. What has been carried still is.</summary>
    internal void Rest()
    {
        _next = _now = new Order { Of = -1, Rides = -1 };
        _blows.Clear();
        _coming.Clear();
        _pushes.Clear();
        _pushing.Clear();
        _losses.Clear();
        _losing.Clear();
        Gouts.Clear();
        _poured = _drawn = _rush = 0f;
        (_seen, _owed, _shuts, _came, Came, _soaked, Soaked, _hosed, Hosed) = (_carried, 0, 0, 0f, 0f, 0f, 0f, default, default);
        Weigh();
    }

    /// <summary>What is wanted from now on.</summary>
    public void Want(in Order order) => _next = order;
    public Order Requested => _next;

    /// <summary>Something has come down there: pushes the fluid away as if this many metres of it stood on top, for so many steps.</summary>
    public void Press(Vector2 at, float radius, float metres, int steps) => _coming.Add(new Blow(What.Press, at, radius, metres, steps));

    /// <summary>Something has come down there and breaks the ground, this deep where it is soft, in so many steps.</summary>
    public void Dent(Vector2 at, float radius, float metres, int steps) => _coming.Add(new Blow(What.Dent, at, radius, metres / steps, steps));

    /// <summary>Something has hit the fluid there, and droplets fly, so fast and so many.</summary>
    public void Splash(Vector2 at, float radius, float hard, int many) => _coming.Add(new Blow(What.Splash, at, radius, hard, 1, many));

    /// <summary>A sinker is pushed, in m/s times its mass.</summary>
    public void Push(int which, Vector3 how) => _pushing.Add((which, how));

    /// <summary>So much is knocked out of them, in m³, and flies off from there. It counts as gone at once.</summary>
    /// <param name="into">Whoever takes it, if it does not fly. What they have no room for does.</param>
    public void Lose(float metres, Vector3 from, Vector3 speed, float spreads = 0.9f, Exchange? into = null)
    {
        long units = land.Grid.UnitsOf(MathF.Max(metres, 0f));
        if (units <= 0) return;
        if (Content > 0f) Gouts.Add(new Gout(from, speed, MathF.Min(metres, Content), into != null));
        _losing.Add(new Loss(units, from, speed, spreads, into));
        _owed += units;
        Weigh();
    }

    /// <summary>All that they still have is let go of there, to the last unit.</summary>
    public void LoseAll(Vector3 from, Vector3 speed, float spreads = 0.9f)
    {
        if (Content > 0.05f) Gouts.Add(new Gout(from, speed, Content, false));
        _losing.Add(new Loss(long.MaxValue, from, speed, spreads, null));
        _owed = _seen;
        Weigh();
    }

    /// <summary>What has left them in this step of whoever steps everybody.</summary>
    public List<Gout> Gouts { get; } = [];

    private void Weigh() => Weight = (float)((double)Math.Max(_seen - _owed, 0) / _most);

    /// <summary>Between two steps of the land, by whoever wants all this.</summary>
    public void HandOver()
    {
        _poured = _drawn = _rush = 0f;
        _now = _next;
        _blows.AddRange(_coming);
        _coming.Clear();
        _pushes.AddRange(_pushing);
        _pushing.Clear();
        _seen = _carried;
        _owed = 0;
        foreach (Loss loss in _losing) _owed = Math.Min(_seen, loss.Units > _seen ? _seen : _owed + loss.Units);
        _losses.AddRange(_losing);
        _losing.Clear();
        Weigh();
        Came = _came;
        (Soaked, Hosed, _soaked, _hosed) = (_soaked, _hosed, 0f, Vector3.Zero);
    }

    Vector3 ICatches.At => _now.At;
    float ICatches.Wide => _now.Wide;
    float ICatches.Tall => _now.Tall;

    long ICatches.Catch(long units, Vector3 speed)
    {
        long room = Math.Clamp(units, 0, _most - _carried);
        float much = (float)land.Grid.CubicMetresOf(units);
        _carried += room;
        _soaked += (float)land.Grid.CubicMetresOf(room);
        _hosed += speed * much;
        return room;
    }

    /// <summary>What is knocked out of somebody flies in several pieces, one for so much of it, or it would stand as a hill where it comes down.</summary>
    private const float LumpSize = 0.7f;

    /// <summary>In how many pieces so much flies, in m³.</summary>
    public static int Pieces(float metres) => Math.Clamp((int)MathF.Ceiling(metres / LumpSize), 1, 9);

    /// <summary>How fast each of them goes, if all of it together goes that fast. The first one goes straight on, and the others round about it.</summary>
    public static Vector3 Strays(Vector3 speed, int which, int many)
    {
        if (which == 0) return speed;
        float off = MathF.Sqrt((float)which / many) * (1.2f + 0.26f * speed.Length());
        var (sin, cos) = MathF.SinCos(which * 2.39996f);
        return speed + new Vector3(cos * off, 0.4f * off * (which * 3 % 5 * 0.5f - 1f), sin * off);
    }

    /// <summary>What was lost leaves them: into the air, or into somebody else.</summary>
    private void Part()
    {
        foreach (Loss loss in _losses)
        {
            long units = Math.Min(loss.Units, _carried);
            if (units <= 0) continue;
            _carried -= units;
            _shuts = Shuts;
            if (loss.Into is { } other)
            {
                long room = Math.Min(units, other._most - other._carried);
                other._carried += room;
                other._rush += (float)land.Grid.CubicMetresOf(room);
                units -= room;
            }
            float metres = (float)land.Grid.CubicMetresOf(units);
            int many = Pieces(metres);
            float wide = MathF.Max(loss.Spreads, 1.35f * MathF.Sqrt(metres / many));
            for (int i = 0; i < many; i++)
            {
                long part = units / (many - i);
                units -= part;
                land.Flights.Throw(loss.From, Strays(loss.Speed, i, many), wide, part);
            }
        }
        _losses.Clear();
    }

    /// <summary>Gives up to this much to somebody who draws it out of them.</summary>
    private long Yield(long units)
    {
        long came = Math.Min(units, _carried);
        _carried -= came;
        return came;
    }

    /// <summary>Before each step of the land, by whoever steps it.</summary>
    public void Act()
    {
        Sinkers sinkers = land.Sinkers;
        if (_losses.Count > 0) Part();
        // Whoever is somewhere draws what is light, by what is in them.
        if (_now.Tall > 0f) land.Weigh(_now.At, (float)land.Grid.CubicMetresOf(_carried));
        if (_shuts > 0) _shuts--;
        else if (_now.Catches) land.Flights.Catchers.Add(this);
        if (_now.Rides >= 0) sinkers.Ride(_now.Rides, _carried, _now.Off);
        if (_now.Pour > 0f && _carried > 0)
        {
            long units = Math.Min(land.PerStep(_now.Pour * Vessel.PourRate), _carried);
            var (speed, split) = _now.Streams();
            float seconds = _now.Hand is Piece.Fork or Piece.Spout ? 2f : _now.Seconds;
            Vector2 bent = _now.Hand == Piece.Spout ? default : _now.Bent;
            void Stream(int rope, Vector3 along, long part)
            {
                land.Flights.Throw(_now.From, along, Spreads, part, bent: bent);
                shows?.Rope(rope, _now.From, along, _now.Pour * Vessel.PourRate * Shown * ((float)part / Math.Max(1L, units)), seconds, bent);
            }
            long second = split == default ? 0 : units / 2;
            Stream(0, speed + split, units - second);
            if (second > 0) Stream(3, speed - split, second);
            _carried -= units;
            _poured += (float)land.Grid.CubicMetresOf(units);
            if (_now.Rides >= 0) sinkers.Push(_now.Rides, new Vector3(speed.X, 0f, speed.Z) * (float)((double)units / sinkers.All[_now.Rides].Most * -2.0 * Recoil));
        }
        _came = 0f;
        if (_now.Draw > 0f && _carried < _most)
        {
            long most = land.PerStep(_now.Draw * Vessel.DrawRate), wanted = Math.Min(most, _most - _carried);
            float reach = _now.Hand == Piece.Wick ? 9f + _now.Stage : Reach;
            long came = _now.Out is { } other ? other.Yield(wanted) : _now.Of >= 0 ? sinkers.Empty(_now.Of, wanted) : land.Draw(_now.Source.X, _now.Source.Z, reach, wanted);
            _carried += came;
            float drawn = (float)land.Grid.CubicMetresOf(came);
            _drawn += drawn;
            if (came > 0 && _now.Hand == Piece.Auger && _now.Out == null && _now.Of < 0)
                land.Dent(_now.Source.X, _now.Source.Z, 1.25f + 0.12f * _now.Stage, drawn * 0.08f);
            _came = (float)((double)came / most);
            if (came > 0) Rises(_came * _now.Draw);
        }
        for (int i = _blows.Count - 1; i >= 0; i--)
        {
            Blow blow = _blows[i];
            switch (blow.What)
            {
                case What.Splash: shows?.Splash(blow.At, blow.Radius, blow.Much, blow.Droplets); break;
                case What.Dent: land.Dent(blow.At.X, blow.At.Y, blow.Radius, blow.Much); break;
                default: land.Press(blow.At.X, blow.At.Y, blow.Radius, blow.Much); break;
            }
            if (blow.Steps <= 1) _blows.RemoveAt(i);
            else _blows[i] = blow with { Steps = blow.Steps - 1, Much = blow.What == What.Press ? blow.Much * 0.6f : blow.Much };
        }
        foreach (var (which, how) in _pushes) sinkers.Push(which, how);
        _pushes.Clear();
    }

    /// <summary>What is drawn rises into both hands in two ropes that wind about each other.</summary>
    private void Rises(float much)
    {
        if (shows == null) return;
        float turn = land.Grid.Steps * land.Grid.Settings.StepSeconds * 3.1f;
        for (int side = 0; side < 2; side++)
        {
            var (sin, cos) = MathF.SinCos(turn + side * MathF.PI);
            Vector3 hand = side == 0 ? _now.HandL : _now.HandR, from = _now.Source;
            bool vessel = _now.Of >= 0 || _now.Out != null;
            float off = vessel ? 0.12f : 0.55f;
            from += new Vector3(cos * off, 0f, sin * off);
            if (!vessel) from.Y = land.GroundAt(from.X, from.Z) + land.DepthAt(from.X, from.Z) - 0.05f;
            Vector3 way = hand - from;
            float takes = Takes(way.Length());
            shows.Rope(1 + side, from, way / takes + new Vector3(0f, 0.5f * Flights.Pull * takes, 0f), 0.5f * much * Vessel.DrawRate * Shown, takes);
        }
    }

    /// <summary>For how long what is drawn is on its way, in seconds.</summary>
    private static float Takes(float far) => 0.20f + 0.035f * far;
}
