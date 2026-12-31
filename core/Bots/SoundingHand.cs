using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Core.Bots;

/// <summary>Remember the interval from each distinct wind-up to the first
/// contact. A new attempt can use only what an earlier one actually saw.</summary>
public sealed class Hearing
{
    private readonly int[] _ticks = new int[3];
    public int this[Cut cut] => _ticks[(int)cut];
    public void Heard(Cut cut, int ticks)
    {
        if (ticks > 0 && (_ticks[(int)cut] == 0 || _ticks[(int)cut] > ticks)) _ticks[(int)cut] = ticks;
    }
    public void Remember(Hearing last)
    {
        foreach (Cut c in Enum.GetValues<Cut>()) Heard(c, last[c]);
    }

    // A practised hand for captures and the single-attempt comparisons.
    public static Hearing Practised()
    {
        Hearing h = new();
        foreach (Cut c in Enum.GetValues<Cut>())
        {
            var times = FightTuning.Default.Stroke(c);
            h.Heard(c, (int)((times.Tell + times.Fly * (c == Cut.Score ? 0.36f : 0.80f)) / Body.StepSeconds));
        }
        return h;
    }
}

/// <summary>Two ways of getting the cup up. One plants the feet and strikes.
/// The other keeps emptying, and runs past the point with the weight it steals.</summary>
public sealed class SoundingHand(bool heavy, Hearing known, ulong seed, bool careless = false)
{
    private int _stroke = -1, _since, _avoided, _time;
    private bool _spilling, _filling;
    private Rng _rng = Rng.For(seed, "impatient hand");
    private Wish _held;
    private readonly int _direction = seed % 2 == 0 ? -1 : 1;
    private int _leap;
    public Hearing Heard { get; } = new();
    public int Since => _since;

    public Wish Decide(Fray fray)
    {
        if (fray.Guardian is not { } g) return default;
        var who = fray.Who;
        var b = who.Body;
        if (g.Strokes != _stroke)
        {
            _since = 0;
            _stroke = g.Strokes;
        }
        _since++;
        foreach (var t in fray.News)
            if (t.By == g.Which && (t.Who == Fray.Player || t.What == What.Fell && g.Fell))
                Heard.Heard(g.Cut, _since);
        if (fray.Lost || !g.There || b.At.Y - g.At.Y > 5f) return default;
        var off = new Vector2(g.At.X - b.At.X, g.At.Z - b.At.Z);
        float far = off.Length(), w = who.Exchange.Weight;
        Vector2 to = off / Math.Max(0.1f, far), side = _direction * new Vector2(to.Y, -to.X);
        bool faces = who.Heeds >= 0;
        Wish Action(Vector2 move, Deeds act = Deeds.None, float pour = 0, float draw = 0, bool face = true)
        {
            if (face != faces && g.Awake && who.Halts <= 0f) act |= Deeds.Focus;
            return new(move, act, act, pour, draw);
        }

        if (careless)
        {
            // Get in close, favour blows. Sometimes try either hand or a blind sidestep.
            if (far > 6.5f) return Action(to);
            if (--_time > 0) return _held;
            _time = 28 + _rng.Next(110);
            Vector2 step = far > 3.3f ? to : default;
            var wish = _rng.Next(9) switch
            {
                0 => Action(side, Deeds.Slip),
                1 => Action(step, Deeds.Jump),
                2 or 3 => Action(step, pour: 1),
                4 or 5 => Action(step, draw: 1),
                6 => Action(step, Deeds.Strike),
                _ => Action(step, Deeds.Heavy)
            };
            _held = wish.Again;
            return wish;
        }

        int due = known[g.Cut] - _since;
        bool danger = g.Mood is Mood.Gathers or Mood.Strikes && known[g.Cut] > 0;
        if (_leap > 0) { _leap--; return new(to * 0.24f, Deeds.Jump); }
        if (danger && _avoided != _stroke && due < (g.Cut == Cut.Score ? 35 : 17) && due >= -2 && who.Halts <= 0f)
        {
            _avoided = _stroke;
            if (g.Cut == Cut.Score)
            {
                _leap = 54;
                return Action(to * 0.24f, Deeds.Jump);
            }
            // A long light slip across the line can take us out of reach.
            // Cut back towards the foot when already on the far bank.
            float back = !heavy && far > 5.6f ? 1.7f : 0.42f;
            return Action(Vector2.Normalize(side + back * to), Deeds.Slip);
        }
        if (!g.Awake && w < 0.06f) return Action(to, draw: 1);
        if (g.Phase == Measure.Lifted)
        {
            _spilling = false;
            // A nearly empty hand has to go to the actual stream. Look both ways.
            if (w < 0.035f) _filling = true;
            if (w > (heavy ? 0.90f : 0.38f)) _filling = false;
            if (_filling)
            {
                Vector2 bank = default;
                float best = -1;
                for (int i = -8; i <= 8; i++)
                    for (int j = -7; j <= 7; j += 2)
                    {
                        Vector2 delta = off + new Vector2(i, j);
                        float score = Math.Min(0.85f, who.Ground.DepthAt(i, j)) - 0.042f * delta.Length();
                        if (score > best) (bank, best) = (delta, score);
                    }
                return Action(bank.Length() > 1.2f ? Vector2.Normalize(bank) : default, draw: 1, face: false);
            }
            return Action(far > 5.2f ? to : default, pour: far < 8 ? 1 : 0);
        }

        if (far > 6.35f) return Action(to);
        if (heavy)
        {
            if (w < 0.73f) return Action(far > 3.4f ? to : default, draw: 1);
            bool hit = far < 4.7f && !who.Swing.Busy && b.Stance == Stance.Stand && (!danger || due > 90);
            return Action(far > 3.2f ? to : default, hit ? Deeds.Heavy : Deeds.None, draw: hit ? 0 : 1);
        }

        if (w > 0.44f && g.Exchange.Content > 6) _spilling = true;
        if (w < 0.14f) _spilling = false;
        if (_spilling)
            return Action(-to * 0.16f, pour: Vector2.Dot(b.Ahead, to) < 0.05f ? 1 : 0, face: false);
        return Action(far > 4.6f ? to : default, draw: 1);
    }
}
