namespace SecretGame.Core.Hands;

/// <summary>An actual target in front of the hands, while it is within reach.</summary>
public enum Invitation { None, Fill, Lift, Drench, Drain, Spill, Drink }

/// <summary>What there is to be known about whoever is played, to choose a hint by.</summary>
/// <param name="Stands">It is on the ground, and nothing keeps it from doing things.</param>
/// <param name="Moves">It goes where the player wants.</param>
/// <param name="Wet">There is something at its feet to draw from.</param>
/// <param name="Near">How far away the nearest is who is up to something, in metres. Very far if nobody is.</param>
public readonly record struct Doings(bool Stands, bool Moves, bool Wet, float Weight, float Near = 999f, Invitation Ahead = Invitation.None, bool Quiet = false, bool Within = false);

/// <summary>
/// Decides when to show the player what a button is for. Whoever finds out by themselves is never told: a hint comes only after something could have been done
/// for a while and was not. It goes when it has been done, or after a time, and then it waits longer before it comes again.
/// </summary>
public sealed class Hinting(Preferences preferences)
{
    /// <summary>The acts that need a hint, in the order in which they are of use. Moving is <see cref="Act.Up"/> for all four.</summary>
    public static readonly Act[] Told = [Act.Up, Act.Strike, Act.Jump, Act.Slip, Act.Focus, Act.Draw, Act.Pour, Act.Heavy, Act.Depths];

    /// <summary>With somebody this near there is no time for anything that does not help against them.</summary>
    public const float Close = 9f;

    /// <summary>For how long a hint is shown to somebody who does not do it, and how long nothing is said between two.</summary>
    public const float Stays = 9f, Quiet = 2.5f;

    private readonly float[] _could = new float[Told.Length];
    private readonly int[] _shown = new int[Told.Length];
    private int _now = -1;
    private float _time, _quiet;
    private Invitation _waiting;
    private float _faced, _away;

    /// <summary>What to show, if anything.</summary>
    public Act? Now => _now < 0 ? null : Told[_now];
    public Invitation Target { get; private set; }

    /// <summary>Whether it was just done, so that the hint may show that before it goes.</summary>
    public bool Did { get; private set; }

    /// <summary>The player has done it. Nobody needs to tell them any more.</summary>
    /// <returns>True for the first time.</returns>
    public bool Learn(Act act)
    {
        if (act is Act.Down or Act.Left or Act.Right) act = Act.Up;
        if (!preferences.Known.Add(act) & !_rusty.Remove(act)) return false;
        if (Now == act) End(true);
        return true;
    }

    private void End(bool did) => (_now, _time, _quiet, Did, Target, _faced, _away) = (-1, 0f, Quiet, did, Invitation.None, 0f, 0f);

    public void Step(float seconds, in Doings who)
    {
        // A string of brief stops while travelling is not a rest. This
        // invitation belongs to a quiet stretch with both hands free.
        if (!Could(Act.Depths, who))
        {
            _could[Array.IndexOf(Told, Act.Depths)] = 0;
            if (Now == Act.Depths) End(false);
        }
        // In reach of something that will answer, let it speak before the general lessons.
        // Time looking elsewhere never counts towards it. Do not keep asking after it goes away.
        Invitation ahead = who.Stands ? who.Ahead : Invitation.None;
        Act hand = ahead is Invitation.Fill or Invitation.Drench or Invitation.Spill ? Act.Pour : Act.Draw;
        int at = Array.IndexOf(Told, hand);
        bool stream = ahead is Invitation.Spill or Invitation.Drink;
        if (Knows(hand) || _shown[at] > (stream ? 1 : 0)) ahead = Invitation.None;
        if (_waiting != ahead) (_waiting, _faced) = (ahead, 0f);
        if (ahead != Invitation.None) _faced += seconds;
        if (_now >= 0)
        {
            bool offered = Target != Invitation.None;
            bool could = offered ? ahead == Target : Could(Told[_now], who);
            _away = could ? 0f : _away + seconds;
            bool urgent = who.Near < Close && who.Stands && !could;
            bool combat = Target is Invitation.Drench or Invitation.Drain;
            bool trickle = Target is Invitation.Spill or Invitation.Drink;
            bool lostTarget = _away > (trickle ? 1.4f : combat ? 0.65f : 0.25f) || urgent && !combat;
            if (offered ? lostTarget : urgent || _faced > (stream ? 0.12f : 0.55f))
            {
                if (offered && _time > 1.5f) _shown[_now]++;
                End(false);
                if (!offered) _quiet = 0.5f;
                return;
            }
            _time += could ? seconds : seconds * 3f;
            if (_time < Stays) return;
            _could[_now] = 0f;
            _shown[_now]++;
            End(false);
            return;
        }
        _quiet -= seconds;
        if (ahead != Invitation.None)
        {
            float wait = stream ? 0.15f : ahead is Invitation.Drench or Invitation.Drain ? 0.48f : 1.45f;
            if (_quiet <= 0f && _faced >= wait) (_now, _time, Did, Target) = (at, 0f, false, ahead);
            return;
        }
        for (int i = 0; i < Told.Length; i++)
        {
            if (Knows(Told[i]) || !Could(Told[i], who)) continue;
            _could[i] += seconds;
            if (_quiet > 0f || _could[i] < Patience(Told[i]) * (1 + 2 * _shown[i])) continue;
            (_now, _time, Did) = (i, 0f, false);
            return;
        }
    }

    /// <summary>What they have known for long, but may have forgotten by now.</summary>
    private readonly HashSet<Act> _rusty = [];

    /// <summary>Somebody comes back after a long time. As before, whoever still knows how is never told.</summary>
    public void Remind()
    {
        _rusty.UnionWith(preferences.Known);
        Array.Clear(_could);
        Array.Clear(_shown);
    }

    public bool Knows(Act act) => preferences.Known.Contains(act) && !_rusty.Contains(act);

    /// <summary>Whether somebody could do it here, and has got far enough to have a use for it.</summary>
    private bool Could(Act act, in Doings who) => who.Stands && act switch
    {
        Act.Up => who.Near > Close,
        Act.Strike or Act.Focus or Act.Slip or Act.Heavy when who.Quiet => false,
        Act.Strike => who.Near < Close,
        Act.Focus => Knows(Act.Strike) && Knows(Act.Slip) && who.Near < Close + 3f,
        Act.Slip => who.Near < Close ? Knows(Act.Strike) : Knows(Act.Jump) && who.Moves,
        Act.Jump => Knows(Act.Up) && who.Near > Close,
        Act.Draw => Knows(Act.Up) && who.Wet && who.Weight < 0.85f && who.Near > Close,
        Act.Pour => Knows(Act.Jump) && !who.Wet && who.Weight > 0.3f && who.Near > Close,
        Act.Heavy => Knows(Act.Jump) && who.Weight > 0.3f,
        Act.Depths => who.Within && !who.Quiet && !who.Moves && who.Near > Close && who.Ahead == Invitation.None,
        _ => false,
    };

    /// <summary>For how many seconds the player is left to find it alone.</summary>
    private static float Patience(Act act) => act switch
    {
        Act.Up => 2f,
        Act.Strike => 0.8f,
        Act.Focus => 7f,
        Act.Jump => 6f,
        Act.Draw => 1.5f,
        Act.Pour => 8f,
        Act.Slip => 10f,
        Act.Depths => 2.1f,
        _ => 16f,
    };
}
