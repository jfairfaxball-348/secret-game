using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Hands;

namespace SecretGame.Core.Play;

/// <summary>
/// Where somebody pours to, and from where they draw. Nobody ever has to aim. How hard they pour says how far it goes, and their own speed takes it further. It leans towards a
/// sinker that is more or less in front of them. It never falls on a slope from which it would only run back to their feet, if the crest is near enough to reach
/// over. And drawing finds the deepest fluid ahead, unless they stand in some already.
/// </summary>
public sealed partial class Aim(Footing ground, List<Other> others, FightTuning fight)
{
    /// <summary>How far a pour goes at its weakest and at its strongest, in metres, from somebody who stands still.</summary>
    public const float Nearest = 2.6f, Farthest = 10.5f;
    /// <summary>A key is either down or not. So a pour begins this strong at most, and takes this long to become as strong as was asked.</summary>
    private const float Begins = 0.35f, Swells = 0.8f;
    /// <summary>How far off somebody can draw from, and how much lower that may lie.</summary>
    private const float Draws = 8f, Lower = 11f;

    private bool _pours, _draws;
    private float _swollen = Begins;
    /// <summary>How much higher than the higher end the arc goes, so that it clears whatever lies between.</summary>
    private float _arc;
    private int _steps;

    /// <summary>How hard it is poured, 0 to 1.</summary>
    public float Strength { get; private set; }
    /// <summary>Where it is meant to come down, in which sinker if in any (or -1), and how fast it has to leave the hand for that.</summary>
    public Vector3 Place { get; private set; }
    public int Into { get; private set; } = -1;
    /// <summary>Into whom, if that is somebody (or -1), and out of whom it is drawn.</summary>
    public int Onto { get; private set; } = -1;
    public int Out { get; private set; } = -1;
    public Vector3 Speed { get; private set; }
    /// <summary>How hard it is drawn aside on its way, along x and z, in m/s². It leaves straight ahead and bends to where it is meant to go. Nothing above, where nothing leans.</summary>
    public Vector2 Bent { get; private set; }
    /// <summary>All that is heavy round about, where that matters. Set it before every step.</summary>
    internal Lodes? Lodes { get; set; }
    /// <summary>When something in the air will catch it. More than it needs to come down, if nothing will.</summary>
    public float Seconds { get; private set; }

    /// <summary>From where it is drawn, out of which sinker if out of any (or -1), and whether there is anything to draw at all.</summary>
    public Vector3 Source { get; private set; }
    public int Of { get; private set; } = -1;
    public bool Found { get; private set; }

    public void Begin() => (_pours, _draws, _swollen, Strength, Into, Onto, Of, Out, Found) = (false, false, Begins, 0f, -1, -1, -1, -1, false);

    /// <summary>How far aside something may be, in radians. Where weight leans a stream finds what is heavy by itself, and much further round.</summary>
    private float Aside(float usual, float much) => Lodes is { Any: true } ? usual + 0.62f * Math.Clamp(much / 24f, 0f, 1f) : usual;

    /// <summary>Whoever is most in front of somebody and no further away than that, or -1. If they have turned to one on purpose it can only be that one.</summary>
    private int Toward(Vector2 at, Vector2 ahead, float usual, float far, int heeds, int before, bool full, out Other best)
    {
        best = default;
        int found = -1;
        float least = 1f;
        foreach (Other one in others)
        {
            if (heeds >= 0 && one.Which != heeds || full && one.Exchange.Content < fight.Nothing) continue;
            float aside = Aside(usual, one.Exchange.Content);
            Vector2 to = new Vector2(one.At.X, one.At.Z) - at;
            float away = to.Length();
            if (away > far + one.Wide) continue;
            float turn = MathF.Abs(MathF.Atan2(to.X * ahead.Y - to.Y * ahead.X, Vector2.Dot(to, ahead)));
            turn = MathF.Max(turn - MathF.Atan(one.Wide / MathF.Max(away, 0.5f)), 0f);
            float cost = turn / aside + 0.04f * away - (one.Which == before ? 0.3f : 0f);
            if (cost < least && turn < aside * (one.Which == before ? 1.3f : 1f)) (least, found, best) = (cost, one.Which, one);
        }
        return found;
    }

    /// <summary>What either hand could do here without turning or taking a step. Use the very
    /// same cones as a first press, without changing the target of a pour or draw in progress.</summary>
    public Invitation Invites(Somebody who, float near, bool knowsPour, bool knowsDraw)
    {
        Body body = who.Body;
        if (!body.OnGround || knowsPour && knowsDraw) return Invitation.None;
        var at = new Vector2(body.At.X, body.At.Z);
        Vector2 ahead = body.Ahead;
        float hand = body.At.Y + 1.25f;
        bool pour = !knowsPour && who.Exchange.Weight > 0.18f, draw = !knowsDraw && who.Exchange.Weight < 0.85f;
        float reach = Nearest + (Farthest - Nearest) * MathF.Pow(Begins, 1.25f) + 2.5f;
        if (near < Hinting.Close)
        {
            if (pour && Toward(at, ahead, 0.4f, reach, who.Heeds, -1, false, out Other light) >= 0 &&
                light.Awake && light.Exchange.Weight < 0.14f && MathF.Abs(light.Middle.Y - hand) < 3f) return Invitation.Drench;
            if (draw && (who.Heeds >= 0 || Deep(at) <= 0.2f) &&
                Toward(at, ahead, 0.5f, fight.DrainsFrom, who.Heeds, -1, true, out Other heavy) >= 0 &&
                heavy.Awake && heavy.Exchange.Weight > 0.6f && MathF.Abs(heavy.Middle.Y - hand) < 3f) return Invitation.Drain;
            return Invitation.None;
        }
        if (pour && Faced(at, ahead, 0.45f, reach, who.Rides, -1, hand, false, out var jar) >= 0 && jar.Full < 0.5f) return Invitation.Fill;
        if (draw && Faced(at, ahead, 0.6f, Draws, -1, -1, hand, true, out jar) >= 0 && jar.Full > 0.24f) return Invitation.Lift;
        return Invitation.None;
    }

    // ---- pouring ---------------------------------------------------------------------------------------

    /// <summary>Call in every step of the body.</summary>
    /// <param name="asked">How hard is asked for, 0 to 1.</param>
    /// <param name="rides">The sinker that they stand on, or -1.</param>
    /// <param name="heeds">Whom they have turned to on purpose, or -1.</param>
    public void Pour(Body body, Vector3 hand, float asked, int rides, int heeds)
    {
        _steps++;
        if (asked <= 0f) { (_pours, _swollen, Strength, Into, Onto, Bent) = (false, Begins, 0f, -1, -1, default); return; }
        _swollen = MathF.Min(1f, _swollen + (1f - Begins) * Body.StepSeconds / Swells);
        Strength = MathF.Min(asked, _swollen);
        if (!_pours || _steps % 4 == 0) Choose(body, hand, rides, heeds);
        Vector3 wanted = Launch(hand, Place, _arc);
        Vector2 bent = Lodes is { Any: true } lodes ? Bends(body, hand, lodes, ref wanted) : default;
        // It swings over from one place to the next.
        float swings = 1f - MathF.Exp(-Body.StepSeconds / 0.07f);
        Speed = _pours ? Vector3.Lerp(Speed, wanted, swings) : wanted;
        if (bent != default || Bent != default) Bent = _pours ? Vector2.Lerp(Bent, bent, swings) : bent;
        _pours = true;
        Seconds = Caught(hand);
    }

    /// <summary>
    /// Lower down it goes straight ahead at first, and then round to whatever it is meant for. If it is meant for nothing it leans towards what is heavy near the place where it would come down.
    /// </summary>
    private Vector2 Bends(Body body, Vector3 hand, Lodes lodes, ref Vector3 speed)
    {
        float takes = Falls(hand.Y, speed.Y, Place.Y);
        if (takes < 0.1f) return default;
        Vector2 off = new Vector2(speed.X, speed.Z) * takes, bend;
        if (Into >= 0 || Onto >= 0) bend = Leaning.Bend(off - body.Ahead * off.Length(), takes);
        else
        {
            const float lazy = 0.8f, most = 9f;
            Vector3 pull = lodes.On(Place + new Vector3(0f, 1f, 0f), default, 0f, 0f, Fray.Player) * lazy;
            bend = new Vector2(pull.X, pull.Z);
            if (bend.Length() is var hard && hard > most) bend *= most / hard;
            off += 0.5f * takes * takes * bend;
        }
        off = (off - 0.5f * takes * takes * bend) / takes;
        speed = new Vector3(off.X, speed.Y, off.Y);
        return bend;
    }

    private void Choose(Body body, Vector3 hand, int rides, int heeds)
    {
        var at = new Vector2(body.At.X, body.At.Z);
        Vector2 ahead = body.Ahead;
        float far = Nearest + (Farthest - Nearest) * MathF.Pow(Strength, 1.25f) + MathF.Max(Vector2.Dot(body.Level, ahead), 0f) * 0.4f;
        Onto = Toward(at, ahead, 0.4f, far + 2.5f, heeds, Onto, false, out Other one);
        if (Onto >= 0 && Lodes is { Any: true } && Passes(at, ahead, far, rides, hand.Y, one)) Onto = -1;
        if (Onto >= 0)
        {
            Into = -1;
            Vector3 chest = one.Middle, speed = Launch(hand, chest, _arc = Clears(hand, chest));
            Place = chest + one.Speed * MathF.Min(Falls(hand.Y, speed.Y, chest.Y), 1f);
            return;
        }
        Into = Faced(at, ahead, 0.45f, far + 2.5f, rides, Into, hand.Y, false, out SeenSinker best);
        if (Into >= 0)
        {
            // Where it will be by the time.
            Vector3 top = best.At + new Vector3(0f, best.Tall, 0f), speed = Launch(hand, top, _arc = Clears(hand, top));
            float takes = MathF.Min(Falls(hand.Y, speed.Y, top.Y), 1.5f);
            Place = top + best.Speed * takes;
            if (Lodes is { Any: true }) Place += Swerves(Into) * (0.5f * takes * takes);
            return;
        }
        float to = Beyond(at, ahead, far, body.At.Y);
        Vector2 place = at + ahead * to;
        Place = new Vector3(place.X, ground.Land.Has(place.X, place.Y) ? Surface(place) : body.At.Y - 6f, place.Y);
        _arc = Clears(hand, Place);
    }

    /// <summary>Lower down much of what moves goes round something.</summary>
    private Vector3 Swerves(int k)
    {
        Vector3 how = ground.Land.SwervesAt(k) with { Y = 0f };
        return how.Length() is var hard && hard > 11f ? how * (11f / hard) : how;
    }

    /// <summary>Something flies by between them and whoever they have before them, and whatever they pour would get no further than that. Or it hangs up there and is about to be thrown.</summary>
    private bool Passes(Vector2 at, Vector2 ahead, float far, int rides, float hand, in Other one) =>
        Faced(at, ahead, 0.45f, far + 2.5f, rides, Into, hand, false, out SeenSinker s) >= 0 &&
        (s.Speed.Length() > 2.5f && new Vector2(s.At.X - at.X, s.At.Z - at.Y).Length() < new Vector2(one.At.X - at.X, one.At.Z - at.Y).Length() || ground.Land.Has(s.At.X, s.At.Z) && s.At.Y - ground.Land.GroundAt(s.At.X, s.At.Z) > 2f);

    /// <summary>How high the arc has to be to come over all ground between two places. As flat as it may, or it looks lame, and if nothing helps as flat as ever.</summary>
    private float Clears(Vector3 from, Vector3 to)
    {
        float far = new Vector2(to.X - from.X, to.Z - from.Z).Length(), flat = 0.2f + 0.04f * far;
        for (float arc = flat; arc < flat + 3f; arc += 0.4f)
        {
            Vector3 speed = Launch(from, to, arc);
            float all = Falls(from.Y, speed.Y, to.Y);
            bool clear = true;
            // The last bit of the way it may come down as it likes.
            for (int i = 1; i <= 19 && clear; i++)
            {
                float t = all * i / 20f;
                Vector3 at = from + speed * t;
                if ((1f - i / 20f) * far < 1.7f) break;
                clear = !ground.Land.Has(at.X, at.Z) || at.Y - 0.5f * Flights.Pull * t * t > Surface(new Vector2(at.X, at.Z)) + 0.4f;
            }
            if (clear) return arc;
        }
        return flat;
    }

    private float Surface(Vector2 at) => ground.Land.GroundAt(at.X, at.Y) + ground.Land.DepthAt(at.X, at.Y);

    /// <summary>How far to pour, so that it does not only run back: over the next crest, if that is near enough.</summary>
    private float Beyond(Vector2 at, Vector2 ahead, float far, float feet)
    {
        float Height(float d) => at + ahead * d is var p && ground.Land.Has(p.X, p.Y) ? Surface(p) : float.MinValue;
        if (Height(far) < feet + 0.7f) return far;
        float highest = float.MinValue;
        for (float d = MathF.Max(far - 1f, 1f); d < Farthest + 2f; d += 0.4f)
        {
            float high = Height(d);
            // Far enough behind it, for whatever comes down there heaps up at first.
            if (high < highest - 0.35f) return MathF.Min(d + 2.5f, Farthest + 2.5f);
            highest = MathF.Max(highest, high);
        }
        return far;
    }

    /// <summary>The sinker that is most in front of somebody, of those that will do, or -1. The one they had before counts a little more than others.</summary>
    /// <param name="aside">How far to the side it may be, in radians.</param>
    /// <param name="draws">Whether they want something out of it. If not, it must have room.</param>
    private int Faced(Vector2 at, Vector2 ahead, float usual, float far, int rides, int before, float hand, bool draws, out SeenSinker best)
    {
        int found = -1;
        float least = 1f;
        best = default;
        foreach (var (k, s) in ground.Around)
        {
            Vector2 to = new Vector2(s.At.X, s.At.Z) - at;
            float away = to.Length(), aside = Aside(usual, ground.Land.HeldAt(k, s.Full));
            if (k == rides || away > far + s.Radius || !(draws ? s.Full > 0.004f && MathF.Abs(s.Top - hand) < Lower : s.Full < 0.999f && s.Top < hand + 7f)) continue;
            float turn = MathF.Abs(MathF.Atan2(to.X * ahead.Y - to.Y * ahead.X, Vector2.Dot(to, ahead)));
            // Close by it takes up more room.
            turn = MathF.Max(turn - MathF.Atan(0.6f * s.Radius / MathF.Max(away, 0.5f)), 0f);
            float cost = turn / aside + 0.03f * away - (k == before ? 0.3f : 0f);
            if (cost < least && turn < aside * (k == before ? 1.3f : 1f)) (least, found, best) = (cost, k, s);
        }
        return found;
    }

    /// <summary>How fast something has to leave one place to come down at another, in an arc that goes so much higher than the higher of the two.</summary>
    private Vector3 Launch(Vector3 from, Vector3 to, float arc)
    {
        var level = new Vector2(to.X - from.X, to.Z - from.Z);
        float up = MathF.Sqrt(2f * Flights.Pull * (MathF.Max(to.Y - from.Y, 0f) + arc));
        level /= Falls(from.Y, up, to.Y);
        return new Vector3(level.X, up, level.Y);
    }

    /// <summary>When something that leaves a height that fast upwards comes down to another, in seconds.</summary>
    private float Falls(float from, float up, float to) => (up + MathF.Sqrt(MathF.Max(up * up + 2f * Flights.Pull * (from - to), 0f))) / Flights.Pull;

    /// <summary>When it gets into a sinker, whether that was meant or not.</summary>
    private float Caught(Vector3 hand)
    {
        const float dt = 1f / 30f;
        Vector3 at = hand, speed = Speed;
        for (int i = 1; i < 60 && ground.Around.Length + others.Count > 0; i++)
        {
            at += speed * dt;
            speed.Y -= Flights.Pull * dt;
            if (Bent != default) speed += new Vector3(Bent.X, 0f, Bent.Y) * dt;
            foreach (Other one in others)
            {
                Vector3 off = at - one.At - one.Speed * (i * dt);
                if (off.Y < one.Tall && off.Y > 0f && off.X * off.X + off.Z * off.Z < one.Wide * one.Wide) return i * dt;
            }
            foreach (var (_, s) in ground.Around)
            {
                // Its own speed counts as well: some of them move a lot in a second.
                Vector3 off = at - s.At - s.Speed * (i * dt);
                if (off.Y > s.Tall || off.Y < 0f) continue;
                float wide = s.WideAt(off.Y);
                if (off.X * off.X + off.Z * off.Z < wide * wide) return i * dt;
            }
        }
        return 9f;
    }

    // ---- drawing ---------------------------------------------------------------------------------------

    /// <summary>Call in every step of the body.</summary>
    public void Draw(Body body, Vector3 hand, float asked, int rides, int heeds)
    {
        if (asked <= 0f) { (_draws, Of, Out, Found) = (false, -1, -1, false); return; }
        if (!_draws || _steps % 4 == 0) Find(body, hand, rides, heeds);
        _draws = Found;
    }

    private void Find(Body body, Vector3 hand, int rides, int heeds)
    {
        var at = new Vector2(body.At.X, body.At.Z);
        Vector2 ahead = body.Ahead;
        // Whoever stands in what they have lost wants that back, unless they have turned to somebody on purpose.
        bool stands = heeds < 0 && Out < 0 && body.OnGround && Deep(at) > 0.2f;
        Other one = default;
        Out = stands ? -1 : Toward(at, ahead, 0.5f, fight.DrainsFrom, heeds, Out, true, out one);
        if (Out >= 0)
        {
            Of = -1;
            Source = one.Middle;
            Found = true;
            return;
        }
        Of = Faced(at, ahead, 0.6f, Draws, -1, Of, hand.Y, true, out SeenSinker best);
        if (Of < 0 && rides >= 0)
            foreach (var (k, s) in ground.Around) if (k == rides && s.Full > 0.01f) (Of, best) = (k, s);
        if (Of >= 0)
        {
            Source = best.At + new Vector3(0f, best.Tall, 0f);
            Found = true;
            return;
        }
        SeenLand land = ground.Land;
        bool low = body.At.Y - (land.Has(at.X, at.Y) ? Surface(at) : -99f) < 1.5f;
        // Whoever stands in it takes it from there.
        if (low && Deep(at) > 0.2f) { Head(at, 0f); return; }
        float most = 0.02f, away = 0f;
        Vector2 where = at;
        for (int a = -2; a <= 2; a++)
        {
            var (sin, cos) = MathF.SinCos(a * 0.35f);
            var way = new Vector2(ahead.X * cos - ahead.Y * sin, ahead.X * sin + ahead.Y * cos);
            for (float d = low ? 1.5f : 0f; d <= Draws; d += 1.3f)
            {
                Vector2 there = at + way * d;
                if (!land.Has(there.X, there.Y) || MathF.Abs(Surface(there) - hand.Y) > Lower) continue;
                float good = MathF.Min(Deep(there), 1.2f) * (1f - 0.13f * MathF.Abs(a)) * (1f - 0.06f * d);
                if (good > most) (most, where, away) = (good, there, d);
            }
        }
        // With nothing ahead it calls in what little there is around it.
        if (away == 0f && !low) { Found = most > 0.02f && Head(where, 0f); return; }
        Head(where, away);
    }

    // Leave the forward target alone. Drink from the deepest part of the wake.
    internal void Behind(Body body, int stage)
    {
        var at = new Vector2(body.At.X, body.At.Z);
        Vector2 where = at;
        float most = 0f;
        for (float d = 0; d <= 6f + stage; d += 0.65f)
        {
            Vector2 there = at - body.Ahead * d;
            if (!ground.Land.Has(there.X, there.Y) || Math.Abs(Surface(there) - body.At.Y) > Lower || Deep(there) <= most) continue;
            (most, where) = (Deep(there), there);
        }
        (_draws, Of, Out, Found) = (false, -1, -1, false);
        if (ground.Land.Has(where.X, where.Y) && Math.Abs(body.At.Y - Surface(where)) < Lower) Head(where, 0f);
    }

    private float Deep(Vector2 at) => ground.Land.DepthAt(at.X, at.Y);

    /// <summary>Goes there, but not at a jump: whatever rises from there would tear.</summary>
    private bool Head(Vector2 to, float away)
    {
        var from = new Vector2(Source.X, Source.Z);
        if (_draws && (to - from).Length() is var far && far > 0.2f && far < 12f) to = from + (to - from) * (0.2f / far);
        Source = new Vector3(to.X, ground.Land.Has(to.X, to.Y) ? Surface(to) : Source.Y, to.Y);
        return Found = true;
    }
}
