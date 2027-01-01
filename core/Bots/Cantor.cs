using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Bots;

/// <summary>Does what it is shown, with its own hands and feet, and sees nothing that is not to be seen.</summary>
/// <param name="wrong">Whether it does something else each time.</param>
public sealed class Cantor(bool wrong = false)
{
    private Gesture _does;
    private int _for, _rests;

    /// <summary>How often it has begun to do something.</summary>
    public int Tries { get; private set; }

    public Wish Decide(Fray fray)
    {
        Choir choir = fray.Silts.Choir;
        if (_does == Gesture.None)
        {
            if (_rests > 0) _rests--;
            // A moment to see what it is.
            else if (choir.Does != Gesture.None && choir.Since > 72 && !fray.Who.Sings)
            {
                _does = !wrong ? choir.Does : choir.Does is Gesture.Leap or Gesture.Stamp ? Gesture.Pour : Gesture.Leap;
                _for = 0;
                Tries++;
            }
            return default;
        }
        int t = _for++;
        Wish wish = _does switch
        {
            Gesture.Pour when t < 24 => new(default, Pour: 0.35f),
            Gesture.Draw when t < 24 => new(default, Draw: 1f),
            Gesture.Leap when t < 12 => new(default, Deeds.Jump, t == 0 ? Deeds.Jump : 0),
            Gesture.Stamp when t < 36 => new(default, Deeds.Jump, t == 0 ? Deeds.Jump : 0),
            Gesture.Stamp when t is >= 42 and < 48 => new(default, Deeds.Heavy, t == 42 ? Deeds.Heavy : 0),
            _ => default,
        };
        if (t > 150 && fray.Who.Body.OnGround) (_does, _rests) = (Gesture.None, 20);
        return wish;
    }
}
