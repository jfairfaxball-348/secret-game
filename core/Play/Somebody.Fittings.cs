using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

public sealed partial class Somebody
{
    public Find Find { get; set; }
    public const int Hold = 48;
    private int _choosing, _tap, _cool;
    private bool _release;
    private Vector2 _furrow;
    public int Choice => _choosing;
    public Vector3? Knot { get; private set; }
    public Vector3 Taut { get; private set; }
    public float Pull { get; private set; }
    public Piece Last { get; private set; }
    public int SinceFit { get; private set; }
    public bool Absorbed { get; private set; }
    public bool Hidden { get; internal set; }
    public bool Nearby => !Hidden && Find.Piece != Piece.None && Body.OnGround && Reels <= 0 && !Swing.Busy &&
        Vector2.DistanceSquared(Find.At, new(Body.At.X, Body.At.Z)) < 3.6f * 3.6f &&
        Math.Abs(Ground.Land.GroundAt(Find.At.X, Find.At.Y) - Body.At.Y) <= 3.5f;

    internal void Leave()
    {
        Find = default;
        Practice.Leave();
        Knot = null;
        Last = Piece.None;
    }

    private void ResetFittings()
    {
        (_choosing, _tap, _cool, _release, Pull) = (0, 0, 0, false, 0f);
        Knot = null;
        _furrow = new(Body.At.X, Body.At.Z);
    }

    // A held shoulder with either hand decides. Suppress the rest of that chord
    // until released. No stray first pour from a new piece or tug on an old line.
    private Wish Choose(Wish wish)
    {
        if (Last != Piece.None && SinceFit < 1200) SinceFit++;
        if (_cool > 0) _cool--;
        Pull = Math.Max(0, Pull - Dt);
        bool gear = (wish.Held & Deeds.Gear) != 0;
        bool pressed = (wish.Pressed & Deeds.Gear) != 0;
        if (_release)
        {
            if (!gear && wish.Pour < 0.1f && wish.Draw < 0.1f) _release = false;
            return wish with { Pour = 0, Draw = 0 };
        }
        if ((gear || pressed) && Nearby && Body.Level.LengthSquared() < 2.25f)
        {
            _tap = 0;
            int sign = wish.Pour > 0.5f && wish.Draw < 0.2f ? 1 : wish.Draw > 0.5f && wish.Pour < 0.2f ? -1 : 0;
            _choosing = Math.Sign(_choosing) == sign ? _choosing + sign : sign;
            if (Math.Abs(_choosing) == Hold)
            {
                (Last, Absorbed, SinceFit) = (Find.Piece, sign < 0, 0);
                Practice.Take(Last, Absorbed);
                if (Practice.Line != Piece.Knot) Knot = null;
                Find = default;
                (_release, _choosing) = (true, 0);
            }
            return wish with { Pour = 0, Draw = 0 };
        }
        _choosing = 0;
        if (pressed) _tap = 1;
        if (wish.Pour > 0 || wish.Draw > 0 || Reels > 0 || Body.Stance == Stance.Cast || Swing.Busy) _tap = 0;
        if (_tap > 0 && (!gear || ++_tap > 42))
        {
            if (!gear && _cool == 0) CastLine();
            _tap = 0;
        }
        return wish;
    }

    // All four spend real weight into the world. The returning knot is already paid for.
    private void CastLine()
    {
        Piece line = Practice.Line;
        float grade = Practice.Stage(line);
        Vector3 at = Body.At, chest = at + Vector3.UnitY, ahead = new(Body.Ahead.X, 0f, Body.Ahead.Y);
        Vector3 end = chest + ahead * 5;
        bool back = line == Piece.Knot && Knot.HasValue;
        const float cost = 2.4f;
        if (line == Piece.None || (!back && Exchange.Content < cost)) return;
        switch (line)
        {
            case Piece.Fan:
                // Opposite to a directed drenching. A whole ring of flying silver.
                int many = 8 + 2 * (int)grade;
                for (int i = 0; i < many; i++)
                {
                    var (x, z) = MathF.SinCos(Body.Facing + MathF.Tau * i / many);
                    Exchange.Lose(cost / many, chest, new(x * 9, 4, z * 9), 0.65f);
                }
                end = chest + Vector3.UnitY;
                break;
            case Piece.Well:
                // A hollow with its own high rim. The next pour can stay in it.
                Vector3 p = at + ahead * 4f;
                if (!Ground.Land.Has(p.X, p.Z)) return;
                end = p with { Y = Ground.Land.GroundAt(p.X, p.Z) };
                if (Math.Abs(end.Y - at.Y) > 5f) return;
                Exchange.Dent(new(p.X, p.Z), 2f + grade * 0.22f, 1.25f + grade * 0.3f, 5);
                Exchange.Press(new(p.X, p.Z), 3f, -1.8f, 5);
                Exchange.Lose(cost, chest, (end - chest) / 0.55f + Vector3.UnitY * (0.275f * Flow.Flights.Pull), 0.2f);
                break;
            case Piece.Hook:
                // The knot in front of us must already exist. Catch the hanging
                // weight, or a body, and launch towards it even on the ground.
                float least = 12f + grade;
                bool hooked = false;
                void Try(Vector3 there)
                {
                    Vector3 off = there - chest;
                    float far = off.Length();
                    if (far >= least || far < 2.5f || Vector3.Dot(ahead, off) < far * 0.56f) return;
                    (end, least, hooked) = (there, far, true);
                }
                foreach (var (_, s) in Ground.Around) Try(s.At + Vector3.UnitY * s.Tall);
                foreach (var one in Others) Try(one.Middle);
                if (!hooked) return;
                Exchange.Lose(cost, chest, -ahead * 6f);
                Go(end);
                break;
            case Piece.Knot:
                if (Knot is { } point)
                {
                    Knot = null;
                    if (Vector3.Distance(point, chest) > 24f + grade * 5f) return;
                    Go(end = point);
                }
                else
                {
                    Knot = end = chest;
                    Exchange.Lose(cost, chest, -Vector3.UnitY * 4f);
                }
                break;
        }
        Practice.Open(at, line, 1f);
        (Taut, Pull, _cool) = (end, 0.38f, 90);
        void Go(Vector3 to)
        {
            Vector3 off = to - chest;
            Vector3 speed = off / Math.Max(0.52f, off.Length() / (14f + 2f * grade));
            speed.Y = Math.Clamp(speed.Y + 6f, 3f, 15f);
            Body.Stumble(speed);
        }
    }

    private void Back(in Wish wish)
    {
        Piece back = Practice.Back;
        if (back == Piece.None || Body.Stance == Stance.Cast || Reels > 0) return;
        Vector3 at = Body.At;
        float stage = Practice.Stage(back);
        switch (back)
        {
            case Piece.Sail when Body.Hanging && Pouring > 0 && Body.Speed.Y < 0:
                Vector3 drift = new(Body.Ahead.X, 0, Body.Ahead.Y);
                float faster = Math.Clamp(14 + stage * 2 - Vector3.Dot(drift, Body.Speed), 0f, 3f);
                Body.Shove(default, (drift * (6f * faster) + Vector3.UnitY * (12 + stage * 2)) * Dt);
                Practice.Open(at, back, 2 * Dt);
                break;
            case Piece.Keel when Body.Stance is Stance.Slip or Stance.Glide && Body.OnGround && Rides < 0:
                Vector2 here = new(at.X, at.Z);
                if (Vector2.DistanceSquared(here, _furrow) < 0.35f * 0.35f || !Ground.Has(at.X, at.Z)) break;
                _furrow = here;
                Exchange.Dent(here - Body.Level * 0.04f, 0.95f + stage * 0.15f, 0.44f, 2);
                Practice.Open(at, back, 0.12f);
                break;
            case Piece.Spring when (Body.Tidings & Tidings.Slammed) != 0 && (wish.Held & Deeds.Jump) != 0:
                if (Exchange.Content < 1.2f) break;
                Exchange.Lose(1.2f, at + Vector3.UnitY, -Vector3.UnitY * 5f);
                Body.Stumble(new(Body.Speed.X, 13f + 1.5f * stage, Body.Speed.Z));
                Practice.Open(at, back, 1);
                break;
        }
    }

    internal void KeepFittings(Fields s, bool traveller)
    {
        Find = new(s.Value(Find.Piece), s.Value(Find.At));
        if (!Enum.IsDefined(Find.Piece)) throw new InvalidDataException("Unknown fitting.");
        if (!traveller) return;
        _choosing = s.Value(_choosing); _tap = s.Count(_tap, 42); _cool = s.Count(_cool, 90);
        _furrow = s.Value(_furrow); _release = s.Value(_release);
        Knot = s.Value(Knot.HasValue) ? s.Value(Knot.GetValueOrDefault()) : null;
        Taut = s.Value(Taut); Pull = s.Value(Pull);
        Last = s.Value(Last); SinceFit = s.Count(SinceFit, 1200); Absorbed = s.Value(Absorbed);
    }
}
