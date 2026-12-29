using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// Too heavy for anything. Its head hangs from its shoulders on a rope, and drags along the ground behind it. It hauls that up like a bell, holds it over itself for a moment, and lets it
/// fall. If somebody is too near for that it swings it all the way round, close to the ground.
///
/// What it teaches: weight can be taken. Blows ring off it, but drained it comes loose from the ground, and can do nothing.
/// </summary>
public sealed partial class Toller(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(Kind.Toller, which, land, seen, fight, seed)
{
    /// <summary>How long the rope is that it drags.</summary>
    private const float Rope = 2.5f;
    /// <summary>The swing all the way round takes longer than the fall, goes this far round, in radians, and from so near to so far out.</summary>
    private const float Circles = 0.62f, Round = 8.4f, Inner = 1.35f, Outer = 3.9f;

    private Vector3 _from;
    private float _idle;

    /// <summary>What the rope is fastened to.</summary>
    public Vector3 Neck => Bulk.At + new Vector3(0f, 2.42f - 0.22f * Weight, 0f) + Ahead3 * 0.30f;

    protected override float Flying => Other ? Circles : Tuning.Flies;

    protected override void Think(Fray fray)
    {
        bool hunts = fray.Hunts(this, out Vector2 to, out float far);
        // It soaks up what it stands in, but slowly.
        if (Exchange.Weight < Tuning.Full && Ground.DepthAt(Tip.X, Tip.Z) > 0.08f && Mood is Mood.Seeks or Mood.Rests) Drinking = 0.17f;
        if (Mood != Mood.Seeks)
        {
            if (Mood == Mood.Gathers && !Other && Tell >= Fight.BellHigh && Loose(fray)) return;
            Blows(fray, Other ? 0.6f : 0.82f, at =>
            {
                var off = new Vector2(at.X - Bulk.At.X, at.Z - Bulk.At.Z);
                float away = off.Length();
                off = Aside(off) > 0.9f || away < 0.1f ? Bulk.Ahead * Math.Clamp(away, 1.7f, Tuning.Reach) : off * (Math.Clamp(away, 1.7f, Tuning.Reach) / away);
                var there = new Vector3(Bulk.At.X + off.X, 0f, Bulk.At.Z + off.Y);
                return there with { Y = Floor(there) + 0.35f };
            });
            return;
        }
        if (!hunts) { Idle(); return; }
        _idle = 0f;
        Vector2 way = to / MathF.Max(far, 0.1f);
        float aside = Aside(to);
        if (Calm <= 0f && fray.Lets(this))
        {
            // Whoever is close, or behind it, gets the one that goes round.
            if (far < 2.9f && (aside > 0.8f || Rng.Chance(0.35f))) { Gather(fray, true); Gathering *= 0.85f; Stand(); return; }
            if (far < 0.95f * Tuning.Reach && aside < 0.45f) { Gather(fray); Stand(); return; }
        }
        if (far > 2.6f) Go(way, 1f);
        else { Bulk.Turn(way, Tuning.Turns.At(Weight)); Stand(); }
    }

    // For a moment the head hangs free. Take the weight out of it then, before it starts down.
    // A full body has no room for that rush. The low sweep never lifts the head clear.
    private bool Loose(Fray fray)
    {
        Somebody who = fray.Who;
        if (who.Aim.Out != Which || who.Drawing < Fight.BellPull || who.Halts > 0f ||
            Vector3.DistanceSquared(At, who.Body.At) > Fight.BellReach * Fight.BellReach ||
            who.Exchange.Most - who.Exchange.Content < Fight.BellRush || Exchange.Content < Fight.BellRush) return false;

        Vector3 to = who.Body.At + Vector3.UnitY - Tip;
        Vector3 way = to / MathF.Max(to.Length(), 0.01f);
        Exchange.Lose(Fight.BellRush, Tip, to / 0.24f + Vector3.UnitY * (0.12f * Flights.Pull), into: who.Exchange);
        fray.Tell(What.Robbed, Which, Fray.Player, Tip, way, 0.9f, Fight.BellRush);
        Cheated();
        Halt(0.075f);
        Stand();
        return true;
    }

    private void Idle()
    {
        _idle += Dt;
        var home = new Vector2(Home.X - Bulk.At.X, Home.Z - Bulk.At.Z);
        if (_idle < 4f) Stand();
        else if (home.Length() > 2f && _idle < 45f) Go(home, 0.6f);
        else { _idle = 0f; LieDown(); }
    }

    /// <summary>The bell comes down: it breaks the ground, and throws back whatever fluid stands there.</summary>
    protected override void Lands(Fray fray)
    {
        if (Other) return;
        Fell = true;
        Tip = Aimed;
        float w = Exchange.Weight;
        var at = new Vector2(Aimed.X, Aimed.Z);
        if (!Ground.Land.Has(at.X, at.Y)) return;
        Exchange.Press(at, 1.5f + 1.3f * w, 1.5f + 7f * w, 5);
        Exchange.Dent(at, 0.75f + 0.65f * w, 0.25f + 1.05f * w, 3);
        fray.Shake(this, at, 0.3f + 0.6f * w);
        fray.Tell(What.Fell, Which, Which, Aimed, -Vector3.UnitY, 0.35f + 0.65f * w, 0f);
    }

    protected override void Hold(float dt)
    {
        Vector3 at = Bulk.At, ahead = Ahead3, neck = Neck, left = new(ahead.Z, 0f, -ahead.X);
        Size = 0.55f;
        switch (Mood)
        {
            case Mood.Gathers when Other:
                // Wound up to its right, just off the ground.
                float t = Tell;
                var (sin, cos) = MathF.SinCos(Bulk.Facing - 1.9f - 0.7f * Smooth(0f, 0.8f, t));
                Lead(at + new Vector3(sin, 0f, cos) * Inner + new Vector3(0f, 0.55f + 0.25f * t, 0f), 0.10f, dt);
                _from = Tip;
                break;
            case Mood.Strikes when Other:
                float s = Math.Clamp(Since / Flying, 0f, 1f), turn = Bulk.Facing - 2.6f + Round * s, far = Inner + (Outer - Inner) * s;
                Tip = Vector3.Lerp(_from, at + new Vector3(MathF.Sin(turn) * far, 0.62f, MathF.Cos(turn) * far), Smooth(0f, 0.08f, s));
                float floor = Floor(Tip) + 0.5f;
                if (Tip.Y < floor) Tip = Tip with { Y = MathF.Min(floor, Tip.Y + 1.2f) };
                break;
            case Mood.Gathers:
                // From behind it up over its back, and there it hangs, and trembles.
                t = Tell;
                float up = Smooth(0f, 0.72f, t), b = 3.75f - 2.1f * up, shakes = 0.05f * MathF.Sin(Since * 60f) * Smooth(0.7f, 1f, t);
                Lead(neck + ahead * (MathF.Cos(b) * 2.1f + shakes) + new Vector3(0f, MathF.Sin(b) * 2.1f, 0f), 0.06f, dt);
                _from = Tip;
                break;
            case Mood.Strikes:
                s = Math.Clamp(Since / Flying, 0f, 1f);
                s *= MathF.Sqrt(s);
                Vector3 over = neck + ahead * 1.6f + new Vector3(0f, 1.5f, 0f);
                // Round, as something on a rope goes.
                Tip = Vector3.Lerp(Vector3.Lerp(_from, over, s), Vector3.Lerp(over, Aimed, s), s);
                break;
            case Mood.Rests when !Other && Since < 0.6f * Tuning.Rests.At(Weight):
                // There already, unless something kept it from getting there by itself. Then it drops.
                Vector3 falls = Aimed with { Y = Floor(Aimed) + 0.28f } - Tip;
                Tip += falls * MathF.Min(1f, 45f * dt / MathF.Max(falls.Length(), 1e-3f));
                break;
            case Mood.Adrift or Mood.Cast:
                Lead(neck - new Vector3(0f, Rope, 0f) + left * (0.25f * MathF.Sin(Since * 1.3f)), 0.12f, dt);
                floor = Floor(Tip) + 0.4f;
                if (Mood == Mood.Adrift && Tip.Y < floor) Tip = Tip with { Y = floor };
                break;
            case Mood.Sleeps: Lead(at - ahead * 0.9f + new Vector3(0f, 0.15f, 0f), 0.3f, dt); break;
            default:
                // It drags behind, as far as the rope goes.
                Vector3 to = Tip - at;
                var level = new Vector2(to.X, to.Z);
                float away = level.Length(), most = 1.75f, least = 1.05f;
                if (away < 0.05f) (level, away) = (-Bulk.Ahead, 1f);
                level *= Math.Clamp(away, least, most) / away;
                var there = new Vector3(at.X + level.X, 0f, at.Z + level.Y);
                Lead(there with { Y = Floor(there) + 0.42f }, 0.07f, dt);
                break;
        }
    }
}
