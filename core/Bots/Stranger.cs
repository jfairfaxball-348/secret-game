using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Hands;

namespace SecretGame.Core.Bots;

/// <summary>What can be made out below the falling figure, from left to right.</summary>
public readonly record struct Hollows(float Across, Imprint Left, Imprint Middle, Imprint Right);

/// <summary>A newcomer. Give it only visible choices. No access to a land, voyage,
/// timers, future positions, hidden opponents, goals or a path planner.</summary>
public sealed class Stranger
{
    private readonly Imprint _likes;
    public Stranger(int taste)
    {
        if (taste is < 0 or >= 243) throw new ArgumentOutOfRangeException(nameof(taste));
        int sort = (137 * taste + 22) % 243;
        for (int i = 0; i < Imprint.Parts; i++, sort /= 3) _likes = _likes.With(i, 1 + sort % 3);
    }

    /// <summary>Offsets estimated in body lengths along the screen axes. In the sky the
    /// ring can be seen from far off. On foot, follow the drops down to the ground.</summary>
    public readonly record struct Sight(Act? Sign, bool Standing, int Full, Vector2? Drops, Vector2? Ring, bool Up);

    private Act? _noticed;
    private int _read, _for, _watch, _tries;
    private Wish _held;
    private bool _walk, _jump, _pour, _draw;
    public int Walks { get; private set; }
    public int Pours { get; private set; }
    public int Draws { get; private set; }
    public int Leaps { get; private set; }
    public int Looked { get; private set; }
    public int FirstPour { get; private set; }
    public int FirstDraw { get; private set; }
    public int Signs { get; private set; }
    public bool SawRise { get; private set; }

    public Wish Try(Sight seen)
    {
        Looked++;
        if (seen.Up)
        {
            SawRise = true;
            return default;
        }
        if (seen.Sign != _noticed) (_noticed, _read) = (seen.Sign, 0);
        if (_noticed != null) _read++;
        if (_for > 0) { _for--; return _held; }
        if (!seen.Standing) return default;

        Wish Do(Wish w, int ticks)
        {
            (_held, _for) = (w.Again, ticks - 1);
            if (w.Move != default) Walks++;
            if (w.Pour > 0 && Pours++ == 0) FirstPour = Looked;
            if (w.Draw > 0 && Draws++ == 0) FirstDraw = Looked;
            if (w.Pressed == Deeds.Jump) Leaps++;
            _watch = 180 + _tries % 4 * 57;
            _tries++;
            return w;
        }

        // Read an unfamiliar drawing for a little over half a second. Try it
        // once, then experiment with the buttons actually seen.
        if (_read >= 78)
        {
            switch (_noticed)
            {
                case Act.Pour when !_pour:
                    _pour = true; Signs++;
                    return Do(new(default, Pour: 1), 147);
                case Act.Draw when !_draw:
                    _draw = true; Signs++;
                    return Do(new(default, Draw: 1), 144);
                case Act.Up when !_walk:
                    _walk = true; Signs++;
                    return Do(new(new Vector2(0, 0.77f)), 91);
                case Act.Jump when !_jump:
                    _jump = true; Signs++;
                    return Do(new(default, Deeds.Jump, Deeds.Jump), 68);
            }
        }
        if (!_walk || _watch-- > 0) return default;
        // Watch a runnel, put more into it or call it back. Walk up to the next
        // one. If at a wall try the jump, and sometimes go across the current.
        if (seen.Drops is { } drops && drops.Length() > 1.6f && _tries % 3 != 1)
        {
            Vector2 move = Vector2.Normalize(drops);
            bool leap = _jump && _tries % 4 == 0;
            Deeds deed = leap ? Deeds.Jump : Deeds.None;
            return Do(new(move * 0.62f, deed, deed), leap ? 52 : 73);
        }
        if (_draw && (seen.Full < 2 || seen.Full < 4 && _tries % 2 == 1))
            return Do(new(default, Draw: 1), 112 + _tries % 3 * 38);
        if (_pour && seen.Full >= 2)
            return Do(new(default, Pour: 1f), 91 + _tries % 4 * 21);
        if (seen.Ring is { } ring && ring.Length() > 2.8f)
            return Do(new(Vector2.Normalize(ring) * 0.58f), 74);
        if (_jump) return Do(new(default, Deeds.Jump, Deeds.Jump), 66);
        return default;
    }

    public Wish Steer(Hollows seen)
    {
        for (int i = 0; i < Imprint.Parts; i++)
        {
            if (seen.Left[i] == seen.Right[i]) continue;
            float want = seen.Left[i] == _likes[i] ? -1f : seen.Middle[i] == _likes[i] ? 0f : 1f;
            float direction = want - seen.Across;
            return Math.Abs(direction) < 0.095f ? default : new Wish(new Vector2(Math.Sign(direction), 0));
        }
        return default;
    }
}
