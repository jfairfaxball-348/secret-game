using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// What comes off a lathe: some curled blades that belong to nobody and move as one. They come to where somebody is and go round whatever is heaviest there, as filings do. Then the ring draws
/// wide, hangs still for a moment, and shuts.
///
/// What it teaches: one need not be the heaviest thing about. They cut a full vessel as gladly, and stick to that. Whoever leaves the ring while it shuts leaves it empty.
/// </summary>
public sealed partial class Swarf(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(Kind.Swarf, which, land, seen, fight, seed)
{
    /// <summary>So many there are, for whoever draws them.</summary>
    public const int Many = 26;
    /// <summary>How wide they go while they are on their way.</summary>
    private const float Small = 1.0f;
    /// <summary>How far from whoever they are after something heavier may be for them to go round that instead.</summary>
    private const float Beside = 6f;

    private Vector3 _round, _goal, _past;
    private float _wide = Small, _from, _turn, _looks, _idle, _girth;
    private int _mark = Fray.Nobody;

    /// <summary>The middle of their ring, how wide it is, and where the first of them is on it, in radians.</summary>
    public Vector3 Round => _round;
    public float Ring => _wide;
    public float Turn => _turn;
    /// <summary>Which way round they go.</summary>
    public float Side => Which % 2 == 0 ? 1f : -1f;
    /// <summary>They have cut into something that holds more than they do, and hang there.</summary>
    public bool Sticks => Mood == Mood.Open && _mark >= Lodes.Vessels;

    /// <summary>In the air a blow finds a few of them, and the others close up behind it.</summary>
    private bool Flies => Mood is Mood.Rises or Mood.Seeks or Mood.Gathers or Mood.Strikes;
    internal override bool Minds => !Flies;
    internal override float Yields(float loss) => Flies ? MathF.Min(loss, Fight.Parts) : loss;

    protected override void Think(Fray fray)
    {
        if (_round == default) _round = Bulk.At;
        bool hunts = fray.Hunts(this, out _, out _);
        switch (Mood)
        {
            case Mood.Seeks:
                if (!hunts) { Idle(); break; }
                _idle = 0f;
                if ((_looks -= Dt) <= 0f) { _looks = 0.25f; _mark = Heaviest(fray); }
                Vector3 at = Where(fray);
                float off = Follow(at), wide = off < 0.9f ? Tuning.Reach + _girth : Small;
                _wide += (wide - _wide) * (1f - MathF.Exp(-Dt / 0.28f));
                Fly(Tuning.Walks.At(Weight) / MathF.Max(_wide, 1.2f), 1f);
                if (off < 0.9f && _wide > 0.86f * wide && Calm <= 0f && fray.Lets(this)) { _from = _wide; Gather(fray); }
                break;
            case Mood.Gathers:
                // Wider, slower, and for a moment they all hang there. Until then it comes along with whoever is in it.
                float t = Tell;
                if (t < 0.72f) Follow(Where(fray));
                Aimed = _round;
                _wide = _from + 0.8f * Smooth(0f, 0.8f, t);
                Fly(Tuning.Walks.At(Weight) / _wide * (1f - 0.9f * Smooth(0.3f, 0.85f, t)), 1f);
                if (Since >= Gathering) { _from = _wide; Become(Mood.Strikes); }
                break;
            case Mood.Strikes:
                // Whoever slips leaves the ring, and what they leave behind is in it.
                (_goal, _past) = fray.Who.Stays > 0f ? (fray.Who.Left, fray.Who.Body.At) : (fray.Who.Body.At, new Vector3(0f, -999f, 0f));
                float s = Math.Clamp(Since / Flying, 0f, 1f);
                bool held = _mark >= Lodes.Vessels;
                // What sticks to something sticks to that side of it from which one can get at it.
                if (held) _turn += MathF.IEEERemainder(MathF.Atan2(_goal.X - _round.X, _goal.Z - _round.Z) - _turn, MathF.Tau) * 0.12f;
                _wide = _from + ((held ? _girth + 0.45f : 0.12f) - _from) * s * s;
                Fly(7f * s, 3f);
                if (s < 1f) break;
                Bulk.Shove(-Bulk.Speed);
                if (held && fray.Lodes.Of(_mark) is { } lode)
                {
                    Cheated();
                    fray.Tell(What.Cheated, Which, _mark, Tip, Vector3.UnitY, 0.5f, 0f);
                    _round = lode.At;
                }
                else Become(Mood.Rests);
                break;
            default:
                // They lie there in a heap, and have to get out of it first.
                Bulk.Step(default, null, 30f, Weight, Ground);
                if (Since >= Tuning.Rests.At(Weight)) { Become(Mood.Seeks); _mark = Fray.Player; Calm = Rng.Range(0.5f, 1.3f); }
                break;
        }
    }

    internal override bool Hits(Vector3 tip, float size, Vector3 feet, float wide, float tall)
    {
        if (Vector3.DistanceSquared(feet, _past) < 0.05f) return false;
        if (Vector3.DistanceSquared(feet, _goal) < 0.3f) return base.Hits(tip, size, feet, wide, tall);
        // Anybody else is in the way of some other of them.
        float off = new Vector2(feet.X - _round.X, feet.Z - _round.Z).Length() - _wide;
        return MathF.Abs(off) < wide + 0.3f && MathF.Abs(feet.Y + 0.5f * tall - tip.Y) < 0.5f * tall + size;
    }

    /// <summary>The heaviest thing where somebody is, themselves among them, by its number.</summary>
    private int Heaviest(Fray fray)
    {
        int mark = Fray.Player;
        float most = MathF.Max(fray.Who.Exchange.Content, 3f) * (_mark == Fray.Player ? 1.12f : 1f);
        Vector3 there = fray.Who.Body.At;
        foreach (ref readonly Lode lode in fray.Lodes.All)
        {
            if (lode.Who < 0 || lode.Who == Which || lode.Who < Lodes.Vessels && lode.Much < 25f) continue;
            float away = new Vector2(lode.At.X - there.X, lode.At.Z - there.Z).Length() - lode.Wide, much = lode.Much * (lode.Who == _mark ? 1.25f : 1f);
            if (away > Beside || MathF.Abs(lode.At.Y - there.Y) > 3f || much <= most) continue;
            (most, mark) = (much, lode.Who);
        }
        return mark;
    }

    private Vector3 Where(Fray fray)
    {
        if (_mark >= 0 && fray.Lodes.Of(_mark) is { } lode) { _girth = MathF.Min(lode.Wide, 2f); return lode.At; }
        (_mark, _girth) = (Fray.Player, 0f);
        return fray.Who.Body.At;
    }

    /// <summary>The middle of the ring goes there, and how far off it is still.</summary>
    private float Follow(Vector3 to)
    {
        var off = new Vector2(to.X - _round.X, to.Z - _round.Z);
        float far = off.Length(), most = (Mood == Mood.Gathers ? 0.55f : 1.15f) * Tuning.Walks.At(Weight) * Dt;
        if (far > most) off *= most / far;
        _round += new Vector3(off.X, 0f, off.Y);
        _round.Y = Floor(_round);
        return far;
    }

    /// <summary>The first of them along the ring. All the others come after it.</summary>
    private void Fly(float spins, float grips)
    {
        _turn = MathF.IEEERemainder(_turn + Side * spins * Dt, MathF.Tau);
        var (sin, cos) = MathF.SinCos(_turn);
        Vector2 off = new(_round.X + sin * _wide - Bulk.At.X, _round.Z + cos * _wide - Bulk.At.Z), goes = off * (11f * grips);
        if (goes.Length() is var fast && fast > 15f * grips) goes *= 15f * grips / fast;
        Bulk.Turn(goes, 16f);
        // Full they only just get off the ground.
        Bulk.Step(goes, 0.62f - 0.5f * Weight * Weight, 90f * grips, Weight, Ground);
    }

    private void Idle()
    {
        _idle += Dt;
        var home = new Vector2(Home.X - _round.X, Home.Z - _round.Z);
        _wide += (Small - _wide) * (1f - MathF.Exp(-Dt / 0.4f));
        if (_idle > 2f && (home.Length() < 1.2f || _idle > 30f)) { _idle = 0f; LieDown(); return; }
        if (_idle > 1f) Follow(_round + new Vector3(home.X, 0f, home.Y) * 0.02f);
        Fly(0.5f * Tuning.Walks.At(Weight) / _wide, 1f);
    }

    protected override void Hold(float dt)
    {
        Size = 0.48f;
        if (_round == default) _round = Bulk.At;
        if (Mood == Mood.Strikes)
        {
            // Of all of them the one that comes nearest to whoever is in the ring.
            var off = new Vector2(_goal.X - _round.X, _goal.Z - _round.Z);
            off = off.Length() > 0.05f ? Vector2.Normalize(off) : Bulk.Ahead;
            Vector3 blade = _round + new Vector3(off.X, 0f, off.Y) * _wide;
            Tip = blade with { Y = Floor(blade) + 0.72f };
            return;
        }
        if (Mood is not (Mood.Seeks or Mood.Gathers) && !Sticks)
        {
            Vector3 heap = Bulk.At - _round;
            _round += heap * (1f - MathF.Exp(-dt / 0.06f));
            _wide += (0.55f - _wide) * (1f - MathF.Exp(-dt / 0.12f));
        }
        Lead(Middle, 0.04f, dt);
    }
}
