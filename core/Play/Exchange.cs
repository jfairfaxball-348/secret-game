using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>What somebody wants of a land from now on, until they want something else.</summary>
public struct Order
{
    /// <summary>How hard they pour, 0 to 1, from where, how fast it leaves, and how long it flies until something catches it.</summary>
    public float Pour;
    public Vector3 From, Speed;
    public float Seconds;
    /// <summary>How hard they draw, 0 to 1, from which place or out of which sinker (-1 for none), and where their hands are.</summary>
    public float Draw;
    public Vector3 Source;
    public int Of;
    public Vector3 HandL, HandR;
    /// <summary>The sinker that they stand on, or -1, and how far from its middle.</summary>
    public int Rides;
    public Vector2 Off;
}

/// <summary>
/// What passes between somebody and a land: what they pour and draw, and how they press on it, dent it, and push what stands on it. The land may run on a
/// thread of its own, so everything is set down here first, handed over between two steps (<see cref="HandOver"/>), and carried out before each step
/// (<see cref="Act"/>). What is carried is counted in the land's own units, so that nothing is ever lost on the way.
/// </summary>
public sealed class Exchange(Land land, IShows? shows = null)
{
    /// <summary>How many ropes of fluid can be in the air at once: one that is poured, and one drawn into each hand.</summary>
    public const int Ropes = 3;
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
    private long _carried;
    private readonly long _most = land.Grid.UnitsOf(Vessel.Most);

    /// <summary>How much is carried, as a share of the most, as of the last step that is over.</summary>
    public float Weight { get; private set; }

    /// <summary>What is carried, in the land's units. Only between two steps.</summary>
    public long Carried => _carried;

    /// <summary>How much came with the last step's drawing, as a share of what was wanted. Nothing, if there was nothing to draw.</summary>
    public float Came { get; private set; }
    private float _came;

    /// <summary>At the start: out of nowhere.</summary>
    public void Carry(float weight)
    {
        _carried = (long)(_most * Math.Clamp((double)weight, 0, 1));
        Weight = weight;
    }

    /// <summary>What is wanted from now on.</summary>
    public void Want(in Order order) => _next = order;

    /// <summary>Something has come down there: pushes the fluid away as if this many metres of it stood on top, for so many steps.</summary>
    public void Press(Vector2 at, float radius, float metres, int steps) => _coming.Add(new Blow(What.Press, at, radius, metres, steps));

    /// <summary>Something has come down there and breaks the ground, this deep where it is soft, in so many steps.</summary>
    public void Dent(Vector2 at, float radius, float metres, int steps) => _coming.Add(new Blow(What.Dent, at, radius, metres / steps, steps));

    /// <summary>Something has hit the fluid there, and droplets fly, so fast and so many.</summary>
    public void Splash(Vector2 at, float radius, float hard, int many) => _coming.Add(new Blow(What.Splash, at, radius, hard, 1, many));

    /// <summary>A sinker is pushed, in m/s times its mass.</summary>
    public void Push(int which, Vector3 how) => _pushing.Add((which, how));

    /// <summary>Between two steps of the land, by whoever wants all this.</summary>
    public void HandOver()
    {
        _now = _next;
        _blows.AddRange(_coming);
        _coming.Clear();
        _pushes.AddRange(_pushing);
        _pushing.Clear();
        Weight = (float)((double)_carried / _most);
        Came = _came;
    }

    /// <summary>Before each step of the land, by whoever steps it.</summary>
    public void Act()
    {
        Sinkers sinkers = land.Sinkers;
        if (_now.Rides >= 0) sinkers.Ride(_now.Rides, _carried, _now.Off);
        if (_now.Pour > 0f && _carried > 0)
        {
            long units = land.Flights.Throw(_now.From, _now.Speed, Spreads, Math.Min(land.PerStep(_now.Pour * Vessel.PourRate), _carried));
            _carried -= units;
            shows?.Rope(0, _now.From, _now.Speed, _now.Pour * Vessel.PourRate * Shown, _now.Seconds);
            if (_now.Rides >= 0) sinkers.Push(_now.Rides, new Vector3(_now.Speed.X, 0f, _now.Speed.Z) * (float)((double)units / sinkers.All[_now.Rides].Most * -2.0 * Recoil));
        }
        _came = 0f;
        if (_now.Draw > 0f && _carried < _most)
        {
            long most = land.PerStep(_now.Draw * Vessel.DrawRate), wanted = Math.Min(most, _most - _carried);
            long came = _now.Of >= 0 ? sinkers.Empty(_now.Of, wanted) : land.Draw(_now.Source.X, _now.Source.Z, Reach, wanted);
            _carried += came;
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
            float off = _now.Of >= 0 ? 0.12f : 0.55f;
            from += new Vector3(cos * off, 0f, sin * off);
            if (_now.Of < 0) from.Y = land.GroundAt(from.X, from.Z) + land.DepthAt(from.X, from.Z) - 0.05f;
            Vector3 way = hand - from;
            float takes = Takes(way.Length());
            shows.Rope(1 + side, from, way / takes + new Vector3(0f, 0.5f * Flights.Pull * takes, 0f), 0.5f * much * Vessel.DrawRate * Shown, takes);
        }
    }

    /// <summary>For how long what is drawn is on its way, in seconds.</summary>
    private static float Takes(float far) => 0.20f + 0.035f * far;
}
