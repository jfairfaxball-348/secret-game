using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Util;

namespace SecretGame.Core.Play;

/// <summary>
/// A body's travel between the two rims. The axes in the air are across the picture, ahead into it and down,
/// in metres. The nearer of three lands draws the bob. At the last bend the thread catches and leads one in.
/// Until then one can cross to another side, even after having gone the whole way to the first.
/// </summary>
public sealed partial class Dive
{
    public readonly record struct Stone(Vector2 At, float Down, float Radius);
    public const float Apart = 123f, Catch = 286f;
    public const float Shortest = 1200f;
    private const float Dt = Body.StepSeconds;
    private static readonly ByWeight Steer = new(31f, 24f, 17f), Drag = new(5f, 13f, 40f);
    private readonly float _phase;
    private readonly long _capacity;
    private double _down;
    private int _steps, _next;
    private Vector2 _speed, _atCatch, _swing;
    private float _since = 10f;

    public ulong Seed { get; }
    public float Distance { get; }
    public float Down => (float)_down;
    public float Left => Distance - Down;
    public float Time => _steps * Dt;
    public int StepsHeld { get; private set; }
    public float Speed { get; private set; }
    public Vector2 At { get; private set; }
    public Vector2 Wind { get; private set; }
    public Vector2 Lean { get; private set; }
    public float Hangs { get; private set; }
    public float Pours { get; private set; }
    public float Draws { get; private set; }
    public int Blows { get; private set; }
    public int Broken { get; private set; } = -1;
    public float Since => _since;
    public Stone[] Stones { get; }
    public int First => _next;
    public int Near { get; private set; } = 1;
    public bool Caught { get; private set; }
    public bool Done => Left <= 0f;
    public float Guided => Caught ? Smooth(1f - Left / Catch) : 0f;

    public long Carried { get; private set; }
    public long Thread { get; private set; }
    public long Rain { get; private set; }
    public long Lost { get; private set; }
    public float Weight => (float)((double)Carried / _capacity);
    public float String => (float)((double)Thread / _capacity);

    public Dive(ulong seed, float metres, Exchange who)
    {
        if (metres < Shortest || metres > 6000f || !float.IsFinite(metres)) throw new ArgumentOutOfRangeException(nameof(metres));
        (Seed, Distance, _capacity, Carried) = (seed, metres, who.Capacity, who.Carried);
        Speed = BodyTuning.Default.Fastest.At(Weight);
        Rain = _capacity;
        _phase = Rng.For(seed, "air").Range(0f, MathF.Tau);
        Stones = Scatter(seed, metres);
    }

    /// <summary>Where the three lands lie. There is a little depth between them too.</summary>
    public Vector2 Below(int side) => new((side - 1) * Apart, side == 1 ? 30f : side == 0 ? -14f : -25f);

    // A stone is here only once. They come in shoals with great stretches of quiet between them.
    private static Stone[] Scatter(ulong seed, float metres)
    {
        Rng rng = Rng.For(seed, "flints");
        List<Stone> stones = [];
        for (float bed = rng.Range(180f, 335f); bed < metres - Catch - 120f; bed += rng.Range(250f, 495f))
        {
            float tilt = rng.Range(-0.45f, 0.45f), at = rng.Range(-46f, 46f);
            for (int i = -8; i <= 8; i++)
            {
                float x = i * 17f + rng.Range(-6f, 6f);
                stones.Add(new(new(x, at + tilt * x + rng.Range(-22f, 22f)), bed + rng.Range(-60f, 60f), rng.Range(1.5f, 5.6f)));
            }
        }
        stones.Sort((a, b) => a.Down.CompareTo(b.Down));
        return [.. stones];
    }

    /// <summary>Each wind is strongest in a thin sloping layer. The lightest are carried furthest.</summary>
    public Vector2 Current(Vector2 at, float down)
    {
        float t = down * 0.014f + _phase + at.Y * 0.006f;
        float band = MathF.Cos(t + 0.6f * MathF.Sin(0.007f * down + _phase));
        return new Vector2(9f * band * band * band, 5f * MathF.Sin(1.7f * t + 0.013f * at.X));
    }

    /// <summary>
    /// One 120th of a second. A late generation can only lengthen the open sky. Even then one keeps steering,
    /// and nobody can choose a land they have not seen. Captures always have all three in time.
    /// </summary>
    public void Step(Wish wish, bool seen = true, bool ready = true)
    {
        if (Done) return;
        _steps++;
        _since += Dt;
        Wind = Current(At, Down);
        Pass(wish);
        float w = Weight;
        Hangs += (((wish.Held & Deeds.Jump) != 0 ? 1f : 0f) - Hangs) * 6f * Dt;
        float fast = BodyTuning.Default.Fastest.At(w);
        float want = float.Lerp(fast, Drag.At(w), Hangs) * (1f - 0.55f * Pours);
        Speed += (want - Speed) * 3.6f * Dt;
        float until = !seen ? Catch + 360f : !ready ? 140f : 0f;
        if (until > 0f && _down + Speed / 120.0 > Distance - until) StepsHeld++;
        _down = Math.Max(_down, Math.Min(Distance - until, _down + Speed / 120.0));

        Vector2 move = wish.Move;
        if (move.LengthSquared() > 1f) move = Vector2.Normalize(move);
        Lean += (move * (1f - Guided) - Lean) * (Dt * 7f);
        if (!Caught)
        {
            Vector2 towards = Steer.At(w) * move + (1f - 0.86f * w) * Wind;
            // The outer air curls in on itself. Let go at a side and drift back in, without hitting a wall.
            towards -= (At - Vector2.Clamp(At, new(-117f, -48f), new(117f, 48f))) * 1.35f;
            _speed += (towards - _speed) * (Dt * (4.9f - 2.4f * w));
            At += _speed * Dt;
            Strike();
            Near = 1;
            for (int i = 0; i < 3; i += 2)
                if (Vector2.DistanceSquared(At, Below(i)) < Vector2.DistanceSquared(At, Below(Near))) Near = i;
            if (Left <= Catch) (Caught, _atCatch) = (true, At);
        }
        // One can still swing from side to side all the way down the line. It shortens at the very end.
        if (Caught)
        {
            _swing += (move * 18f + 0.4f * Wind - _swing) * (1.6f * Dt);
            At = Vector2.Lerp(_atCatch, Below(Near), Guided) + _swing * (4f * Guided * (1f - Guided));
        }
    }

    // A pour strings itself out on the line. Drawing takes that back first, then wrings out the mist.
    // Each reach of sky has only one vessel's worth to give. A blow scatters some beyond reach.
    private void Pass(Wish wish)
    {
        long Amount(float rate) => (long)Math.Round(rate * _capacity / (120.0 * Vessel.Most));
        float pour = Math.Clamp(wish.Pour - wish.Draw, 0f, 1f), draw = Math.Clamp(wish.Draw - wish.Pour, 0f, 1f);
        long out_ = Math.Min(Carried, Amount(pour * Vessel.PourRate));
        Thread += out_;
        long back = Math.Min(Thread, Amount(draw * Vessel.DrawRate));
        Thread -= back;
        long more = back > 0 ? 0 : Math.Min(Math.Min(_capacity - Carried, Rain), Amount(draw * (2.2f + Wind.Length() * 0.6f)));
        Rain -= more;
        Carried += back + more - out_;
        Pours += ((out_ > 0 ? pour : 0f) - Pours) * Dt * 12f;
        Draws += ((back + more > 0 ? draw : 0f) - Draws) * Dt * 12f;
    }

    private void Strike()
    {
        while (_next < Stones.Length && Stones[_next].Down < Down - 8f) _next++;
        if (_since < 0.65f) return;
        for (int i = _next; i < Stones.Length && Stones[i].Down < Down + 8f; i++)
        {
            Stone stone = Stones[i];
            Vector2 off = At - stone.At;
            float dy = Down - stone.Down, reach = stone.Radius + 0.48f;
            if (i == Broken || off.LengthSquared() + dy * dy > reach * reach) continue;
            long lost = Math.Min(Carried, (long)(_capacity * (0.035f + 0.055f * Speed / 60f)));
            Vector2 away = off.LengthSquared() > 0.001f ? Vector2.Normalize(off) : Vector2.UnitX;
            _speed += away * (38f - 27f * Weight);
            Speed *= 0.55f + 0.33f * Weight;
            (Carried, Lost, Broken, _since) = (Carried - lost, Lost + lost, i, 0f);
            Blows++;
            break;
        }
    }

    /// <summary>As the land takes over. What was left on the line rains down a little ahead, in real fluid.</summary>
    public void Arrive(Exchange who, Land land, Vector3 above, Vector2 ahead)
    {
        if (!Done || who.Capacity != _capacity) throw new InvalidOperationException("Still in the air or another vessel.");
        who.Bring(Carried);
        for (int i = 0; i < 18 && Thread > 0; i++)
        {
            long units = Thread / (18 - i);
            Thread -= units;
            Vector2 off = ahead * (2f + 0.32f * i) + new Vector2(ahead.Y, -ahead.X) * (MathF.Sin(i * 1.8f) * 1.4f);
            land.Flights.Throw(above + new Vector3(off.X, 2f + i * 0.29f, off.Y), new(0f, -Speed, 0f), 1.45f, units);
        }
    }

    private static float Smooth(float a) => a * a * (3f - 2f * a);
}
