using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Core.Bots;

/// <summary>
/// Goes the whole way down with the hands of whoever plays. There is one of these for each land. It fights whoever is there, and goes over the nearest edge once nobody is left or it has had enough. With a
/// great one it stays until that has let go. Where somebody lives it goes to the nearest of them, shows them something, looks on for a while, and then goes on as well.
/// </summary>
/// <param name="enough">So many seconds on a land are enough, unless somebody great is there.</param>
public sealed class Traveller(Skill skill, ulong seed, Land land, float enough = 75f)
{
    private const float Dt = Body.StepSeconds;
    /// <summary>After so long without finding a way over an edge it runs straight at the next one.</summary>
    private const float Patience = 40f;
    /// <summary>And so long it stands still where it finds somebody.</summary>
    private const float Looks = 6f;

    private readonly Scout _scout = new(land);
    private readonly Fighter _fights = new(skill, Habit.None, seed) { Scout = new Scout(land) };
    private readonly SoundingHand _listens = new(true, Hearing.Practised(), seed);
    private readonly Crosser _legs = new(seed);
    private readonly Func<Fray, Wish> _runs = Diver.Leave(0f);
    private House? _goes;
    private float _calm, _near, _left;
    private bool _lost, _went;

    /// <summary>For how long it has been here, in seconds, and how often it was cast off in that time.</summary>
    public float Seconds { get; private set; }
    public int Cast { get; private set; }
    /// <summary>How long it took until the great one that is here let go, or 0.</summary>
    public float Won { get; private set; }
    /// <summary>What it has seen where somebody lives: how many they were when it came, and how often somebody did after it what it had done.</summary>
    public int Met { get; private set; }
    public int Copied { get; private set; }

    public Wish Decide(Fray fray)
    {
        Seconds += Dt;
        if (fray.Lost && !_lost) Cast++;
        _lost = fray.Lost;
        bool great = fray.Great is { Done: false };
        if (fray.Great is { Done: true } && Won == 0f) Won = Seconds;
        if (great) return fray.Guardian != null ? _listens.Decide(fray) : _fights.Decide(fray);
        _calm = fray.Foes.Any(f => f.There && f is not Orrery and not Sounder) ? 0f : _calm + Dt;
        bool quiet = !fray.Foes.Any(f => f.Awake && Vector3.Distance(f.At, fray.Who.Body.At) < 14f);
        // Anybody would stop and look first.
        if (quiet && fray.Silts.Count > 0 && Seconds < Looks) return default;
        if (!_went && quiet && !fray.Lost && fray.Silts.Count > 0 && Visits(fray) is { } visit) return visit;
        if (_left > 0f || _calm > 3f || Seconds > enough) _left += Dt;
        _fights.Leaves = _left > 0f;
        return _left > Patience ? _runs(fray) : _fights.Decide(fray);
    }

    /// <summary>To whoever lives nearest. There it stands for a moment, pours something out beside them, and waits for what they make of that. Nothing once it has seen enough.</summary>
    private Wish? Visits(Fray fray)
    {
        Body body = fray.Who.Body;
        Vector2 at = new(body.At.X, body.At.Z);
        if (_goes == null)
        {
            Met = fray.Silts.Count;
            _goes = fray.Silts.Banks.Where(b => b.Count > 2).MinBy(b => _scout.Far(at, b.Home, body.Weight));
            if (_goes == null) return null;
            _legs.Begin(_goes.Home, _scout.To(_goes.Home, body.Weight));
        }
        Vector2 to = _goes.Home - at;
        if (_near == 0f && to.Length() > 4f) return Seconds > enough ? Done() : _legs.Decide(body, fray.Who.Ground);
        _near += Dt;
        Copied = Math.Max(Copied, _goes.Repeats);
        if (_near > 16f || Copied > 2) return Done();
        // Beside them, and not on top of them.
        Vector2 aside = Vector2.Normalize(_goes.Pool - at + new Vector2(0.01f, 0f));
        return _near is > 3f and < 4.4f ? new Wish(aside * 0.1f, Pour: 1f) : default;

        Wish? Done()
        {
            _went = true;
            return null;
        }
    }

    public override string ToString() => FormattableString.Invariant($"{Seconds:F0} s") + (Won > 0f ? FormattableString.Invariant($", the great one let go after {Won:F0} s") : "")
        + (Cast > 0 ? $", cast off {Cast} times" : "") + (Met > 0 ? $", met {Met}, copied {Copied} times" : "");
}
