using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// Two stones, one on the other, with more in them than anything else that moves. Whatever lies about comes along with it. When it turns faster everything does: loose vessels, others, whoever
/// stands near. And then it grinds.
///
/// What it teaches: to be drawn is a way to get somewhere. Blows ring off it from the side, but it has to be open at the top, or nothing could get in. And if something hard gets between the
/// stones they stand still.
/// </summary>
public sealed partial class Quern(int which, Land land, SeenLand seen, FightTuning fight, ulong seed) : Foe(Kind.Quern, which, land, seen, fight, seed)
{
    /// <summary>How far out it grinds, and from how far away it draws loose things in.</summary>
    public const float Grinds = 2.45f;
    private const float Comes = 5.5f;
    /// <summary>How long the upper stone takes to come down.</summary>
    private const float Down = 0.14f;

    private float _idle, _spin, _turn;
    private int _jam = -1;

    /// <summary>How fast the upper stone turns, in radians a second, and how far round it is.</summary>
    public float Spin => _spin;
    public float Turn => _turn;
    /// <summary>Something is between the stones.</summary>
    public bool Jammed => Mood == Mood.Open && _jam >= 0;

    public override float Draws => Mood == Mood.Gathers ? 1f + 2.4f * Smooth(0f, 0.35f, Tell) : Mood == Mood.Strikes ? 2f : 1f;

    /// <summary>Nothing stops it but what gets between its stones.</summary>
    internal override bool Minds => Mood is Mood.Open or Mood.Adrift;

    /// <summary>What somebody leaves there is ground like everything else.</summary>
    internal override bool Fooled(Vector3 there) => false;

    /// <summary>From above it goes in.</summary>
    internal override float Opens(Somebody who, in Blow blow, float content) =>
        (who.Body.Tidings & Tidings.Slammed) != 0 && new Vector2(who.Body.At.X - At.X, who.Body.At.Z - At.Z).Length() < Wide + 0.6f ? Fight.Eye * content : 0f;

    protected override void Think(Fray fray)
    {
        bool hunts = fray.Hunts(this, out Vector2 to, out float far);
        // It takes up what it stands in.
        if (Exchange.Weight < Tuning.Full && Ground.DepthAt(At.X, At.Z) > 0.08f) Drinking = 0.14f;
        switch (Mood)
        {
            case Mood.Seeks:
                if (!hunts) { Idle(); break; }
                _idle = 0f;
                if (far < Tuning.Reach + 3.2f && Calm <= 0f && fray.Lets(this)) { Gather(fray); Stand(); break; }
                if (far > 1.5f) Go(to, 1f);
                else Stand();
                break;
            case Mood.Gathers:
                // Slowly after whoever it is about, for as long as they are all on their way to it.
                if (Tell < 0.8f) Go(to, 0.55f);
                else Stand();
                Aimed = At;
                Pull(fray);
                if (Since >= Gathering) Become(Mood.Strikes);
                break;
            case Mood.Strikes:
                Stand();
                if (Since >= Down && Since - Dt < Down) Grind(fray);
                if (Mood == Mood.Strikes && Since >= Flying) Become(Mood.Rests);
                break;
            default:
                Stand();
                if (Since >= Tuning.Rests.At(Weight)) { Become(Mood.Seeks); Calm = Rng.Range(0.6f, 1.5f); }
                break;
        }
    }

    /// <summary>What stands loose near by comes as well, the lighter it is the sooner. And what hangs in the air comes down.</summary>
    private void Pull(Fray fray)
    {
        foreach (var (k, s) in Ground.Around)
        {
            var off = new Vector2(At.X - s.At.X, At.Z - s.At.Z);
            float away = off.Length() - s.Radius - Wide, over = s.Rests ? 0f : MathF.Max(s.At.Y - At.Y - 0.9f, 0f);
            if (s.Hung != null || away < -0.2f && over <= 0f || away > Comes || k == fray.Who.Rides) continue;
            Vector3 to = Vector3.Normalize(new Vector3(off.X, -over, off.Y) + new Vector3(0f, -0.01f, 0f));
            float much = 26f * Smooth(0f, 0.4f, Tell) * (1f - 0.7f * MathF.Max(away, 0f) / Comes);
            if (Vector3.Dot(s.Speed, to) > 5f) continue;
            Exchange.Push(k, (to * much + new Vector3(0f, s.Rests ? 0.35f * much : 0f, 0f)) * (Dt * MathF.Min(s.Mass, 2.2f)));
        }
    }

    /// <summary>The upper stone comes down, and everything near it goes round with it.</summary>
    private void Grind(Fray fray)
    {
        var at = new Vector2(At.X, At.Z);
        _jam = -1;
        foreach (var (k, s) in Ground.Around)
            if (new Vector2(s.At.X - at.X, s.At.Z - at.Y).Length() - s.Radius < Wide + 0.55f && s.At.Y < At.Y + 1.2f) { _jam = k; break; }
        float w = Exchange.Weight;
        Exchange.Press(at, 2.6f, 2f + 6f * w, 6);
        Exchange.Dent(at, 2.3f, 0.10f + 0.35f * w, 6);
        fray.Shake(this, at, 0.35f + 0.4f * w);
        fray.Tell(What.Fell, Which, Which, At, -Vector3.UnitY, 0.5f + 0.4f * w, 0f);
        if (_jam < 0) return;
        // It stands still, with a crack in it, and what was between the stones is spat out again.
        SeenSinker thing = Ground.Land.SinkerAt(_jam);
        Vector2 out_ = new Vector2(thing.At.X, thing.At.Z) - at;
        out_ = out_.LengthSquared() > 0.01f ? Vector2.Normalize(out_) : Bulk.Ahead;
        Exchange.Push(_jam, new Vector3(out_.X * 5f, 4.5f, out_.Y * 5f) * thing.Mass);
        Cheated();
        Exchange.Lose(Fight.Jam, At + new Vector3(0f, 0.9f, 0f), new Vector3(0f, 4.5f, 0f), 1.4f);
        fray.Tell(What.Cheated, Which, Fray.Nobody, At + new Vector3(0f, 0.8f, 0f), Vector3.UnitY, 1f, Fight.Jam);
    }

    private void Idle()
    {
        _idle += Dt;
        var home = new Vector2(Home.X - Bulk.At.X, Home.Z - Bulk.At.Z);
        if (_idle < 4f) Stand();
        else if (home.Length() > 2f && _idle < 45f) Go(home, 0.6f);
        else { _idle = 0f; LieDown(); }
    }

    protected override void Hold(float dt)
    {
        float to = Mood switch
        {
            Mood.Sleeps or Mood.Cast => 0f, Mood.Gathers => 1.5f + 13f * Tell * Tell, Mood.Strikes => 21f, Mood.Rests => 0.6f, Mood.Open => 0f, Mood.Reels => 0.4f, Mood.Adrift => 0.5f, _ => 1.1f,
        };
        _spin += (to - _spin) * (1f - MathF.Exp(-dt / (to > _spin ? 0.12f : Mood == Mood.Open ? 0.05f : 0.45f)));
        _turn = MathF.IEEERemainder(_turn + _spin * dt, MathF.Tau);
        Size = Grinds;
        Tip = At + new Vector3(0f, 0.5f, 0f);
    }

    /// <summary>All round it, and not above it.</summary>
    internal override bool Hits(Vector3 tip, float size, Vector3 feet, float wide, float tall) =>
        Since >= Down && new Vector2(feet.X - At.X, feet.Z - At.Z).Length() < Grinds + wide && feet.Y < At.Y + 0.85f && feet.Y + tall > At.Y - 0.4f;
}
