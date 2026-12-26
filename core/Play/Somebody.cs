using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// Somebody on a land, with all that they do to it: they move, pour and draw, run into what stands there, and leave a mark wherever they come down. Whoever is played
/// is one of these, and so is every bot, so neither can do anything that the other could not.
/// </summary>
public sealed class Somebody
{
    private readonly Aim _aim;
    /// <summary>How much their arms show that they pour and draw, 0 to 1, and how far they bend down for it.</summary>
    private float _pours, _draws, _low;

    /// <summary>Where they last ploughed the ground up.</summary>
    private Vector2 _ploughed;

    public Body Body { get; } = new();
    public Bearing Bearing { get; } = new();
    public Exchange Exchange { get; }
    /// <summary>The land as they find it, with whatever stands on it.</summary>
    public Footing Ground { get; }
    public Aim Aim => _aim;
    /// <summary>The number of the sinker that they stand on, or -1.</summary>
    public int Rides { get; private set; } = -1;
    /// <summary>What they pour now, 0 to 1, and what they draw.</summary>
    public float Pouring { get; private set; }
    public float Drawing { get; private set; }
    /// <summary>How hard they are pulled up now because they let go of weight in the air, 0 to 1. Their cord shows it.</summary>
    public float Hoisted { get; private set; }

    public Somebody(SeenLand land, Exchange exchange)
    {
        Exchange = exchange;
        Ground = new Footing(land);
        _aim = new Aim(Ground);
    }

    /// <summary>From one step to the next they are somewhere else.</summary>
    public void Begin(Vector3 at, Vector3 speed = default, float facing = 0f)
    {
        Body.Weight = Exchange.Weight;
        Body.Drop(at, speed, facing);
        Ground.Look(at);
        Bearing.Begin(Body, Ground);
        _aim.Begin();
        (_pours, _draws, _low, Rides) = (0f, 0f, 0f, -1);
    }

    /// <summary>One step of <see cref="Body.StepSeconds"/>.</summary>
    public void Step(in Wish wish)
    {
        float lost = (Body.Weight - Exchange.Weight) * 0.12f;
        Body.Weight -= lost;
        Ground.Look(Body.At);
        Hang(lost);
        int stood = Rides;
        Body.Step(wish, Ground);
        Meet();
        Rides = Body.OnGround ? Ground.On(Body.At.X, Body.At.Z) : -1;
        if (Rides >= 0 && (Body.Tidings & Tidings.Landed) != 0) Exchange.Push(Rides, new Vector3(0f, -0.6f * Mass * MathF.Min(Body.Impact, 45f), 0f));
        // Whoever jumps off kicks it down and away.
        else if (stood >= 0 && Rides < 0 && (Body.Tidings & Tidings.Jumped) != 0) Exchange.Push(stood, Body.Own * new Vector3(-0.5f, -0.5f, -0.5f) * Mass);
        Bearing.Step(Body, Ground);
        Marks();
        Arms(wish);
        Hands(wish);
        Tie(wish);
    }

    /// <summary>How hard they are to push, in the measure of <see cref="Sinker.Mass"/>.</summary>
    public float Mass => 0.15f + Heavy * Body.Weight;
    private const float Heavy = 3.2f;

    /// <summary>
    /// They hang from above, like everything here. Whoever lets go of weight in the air is hoisted, the more the less there is left of them. Whoever takes some on is dragged
    /// down by it.
    /// </summary>
    private void Hang(float lost)
    {
        const float hoist = 5f, plain = 9f;
        Hoisted = 0f;
        if (Body.OnGround || Body.Stance == Stance.Slam || lost == 0f) return;
        float up = hoist * Heavy * lost / Mass;
        Body.Shove(Vector3.Zero, new Vector3(0f, up, 0f));
        Hoisted = Math.Clamp(up / (plain * Body.StepSeconds), 0f, 1f);
    }

    /// <summary>
    /// For as long as something runs out of a sinker into their hands, that is a cord between the two. It draws them together, and the lighter one comes: a sinker that hangs or
    /// floats to whoever stands on the ground, and whoever is in the air to the sinker.
    /// </summary>
    private void Tie(in Wish wish)
    {
        const float pull = 5f, near = 1.4f, quick = 7f;
        if (_aim.Of < 0 || _aim.Of == Rides || Exchange.Came <= 0f || wish.Draw <= 0f) return;
        foreach (var (k, s) in Ground.Around)
        {
            if (k != _aim.Of) continue;
            Vector3 way = s.At + new Vector3(0f, s.Tall, 0f) - Body.At - new Vector3(0f, 1f, 0f);
            float far = way.Length(), room = far - s.Radius - near;
            if (room <= 0f) return;
            way /= far;
            float closing = Vector3.Dot(Body.Speed - s.Speed, way), much = pull * wish.Draw * MathF.Min(room, 1f) * Math.Clamp(1f - closing / quick, 0f, 1f) * Body.StepSeconds;
            Exchange.Push(k, way * -much);
            if (!Body.OnGround) Body.Shove(Vector3.Zero, way * (much / Mass));
            return;
        }
    }

    // ---- what is in the way ----------------------------------------------------------------------------

    /// <summary>Runs into the sides of sinkers. Both give way, the lighter one more.</summary>
    private void Meet()
    {
        const float tall = 1.75f, wide = 0.30f;
        foreach (var (k, s) in Ground.Around)
        {
            Vector3 at = Body.At;
            float dx = at.X - s.At.X, dz = at.Z - s.At.Z;
            if (at.Y >= s.TopAt(dx, dz) - Footing.Step || at.Y + tall < s.At.Y) continue;
            float room = s.WideAt(at.Y + 0.6f - s.At.Y) + wide, away = MathF.Sqrt(dx * dx + dz * dz);
            if (away >= room) continue;
            Vector2 way = away > 1e-3f ? new Vector2(dx, dz) / away : Body.Ahead;
            float closing = -Vector2.Dot(Body.Level - new Vector2(s.Speed.X, s.Speed.Z), way), mine = Mass, its = s.Mass, hit = MathF.Max(closing, 0f) * mine * its / (mine + its);
            Vector2 back = way * MathF.Min(room - away, 0.15f), faster = way * (hit / mine);
            Body.Shove(new Vector3(back.X, 0f, back.Y), new Vector3(faster.X, 0f, faster.Y));
            if (hit > 0f) Exchange.Push(k, new Vector3(way.X, 0f, way.Y) * -hit);
        }
    }

    // ---- what they leave behind ------------------------------------------------------------------------

    /// <summary>How hard somebody comes down, 0 to 1, by the speed at which they meet the ground. A step down is nothing.</summary>
    public static float Landing(float impact, float weight) => Math.Clamp((impact - 4f) / 26f, 0f, 1f) * (0.30f + 0.70f * weight);
    /// <summary>The same for whoever comes down on purpose.</summary>
    public static float Slam(float impact, float weight) => Math.Clamp(impact / 57f, 0.3f, 1f) * (0.40f + 0.60f * weight);

    /// <summary>What their coming and going does to the ground and to the fluid. What it looks like and how it feels is for others to show.</summary>
    private void Marks()
    {
        float w = Body.Weight;
        if (Bearing.Stepped >= 0) Tread(Bearing.SteppedAt, Bearing.SteppedHard, w);
        Tidings news = Body.Tidings;
        var at = new Vector2(Body.At.X, Body.At.Z);
        Plough(at, w);
        if (news == Tidings.None) return;
        // Whoever comes down on deep fluid never gets to the ground, and whoever stands on something else does not touch it.
        bool wet = Wet(Body.At), bare = Rides < 0 && Ground.Has(at.X, at.Y) && Body.At.Y - Ground.GroundAt(at.X, at.Y) < 0.4f;
        if ((news & Tidings.Slammed) != 0)
        {
            float force = Slam(Body.Impact, w);
            // Fluid that stands near by is thrown back too, even if the place itself is dry.
            Exchange.Press(at, 1.5f + 2.6f * force, 1.6f + 9f * force, 5);
            if (bare) Exchange.Dent(at, 0.6f + 1.35f * force, 2f * MathF.Pow(force, 1.2f), 4);
            Shake(at, force);
        }
        else if ((news & Tidings.Landed) != 0 && Landing(Body.Impact, w) is var force && force > 0f)
        {
            if (wet) Exchange.Press(at, 0.8f + 1.1f * force, 0.3f + 3.2f * force, 3);
            if (bare && force > 0.12f) Exchange.Dent(at, 0.45f + 0.8f * force, 1.0f * MathF.Pow(force, 1.4f), 3);
        }
        if ((news & Tidings.Stamped) != 0)
        {
            Exchange.Press(at, 0.9f + 1.1f * w, 0.6f + 3f * w, 3);
            if (bare) Exchange.Dent(at, 0.5f + 0.5f * w, 0.06f + 0.4f * w * w, 2);
            Shake(at, 0.12f + 0.3f * w);
        }
        if (wet && (news & (Tidings.Jumped | Tidings.Slipped)) != 0) Exchange.Press(at, 0.7f, 0.25f + 0.6f * w, 2);
    }

    /// <summary>Whether they, or whatever else is at a place, stand in fluid.</summary>
    public bool Wet(Vector3 at) => Ground.Has(at.X, at.Z) && Ground.DepthAt(at.X, at.Z) > 0.035f;

    /// <summary>Only whoever is heavy leaves a step in the ground itself.</summary>
    private void Tread(Vector3 at, float hard, float w)
    {
        var there = new Vector2(at.X, at.Z);
        if (Wet(at)) Exchange.Press(there, 0.55f, 0.04f + 0.30f * hard * (0.3f + w), 2);
        if (w < 0.45f || Rides >= 0 || at.Y - Ground.GroundAt(at.X, at.Z) > 0.3f) return;
        float heavy = (w - 0.45f) / 0.55f;
        Exchange.Dent(there, 0.45f + 0.15f * heavy, 0.13f * hard * heavy * MathF.Sqrt(heavy), 1);
    }

    /// <summary>Whether they plough the ground up now: whoever is heavy and slides does. Fluid finds that furrow.</summary>
    public bool Ploughs => Body.Weight > 0.4f && Rides < 0 && Body.OnGround && (Body.Stance is Stance.Slip or Stance.Glide || Body.Losing && !Body.Scrambling) && !Body.Afloat;

    private void Plough(Vector2 at, float w)
    {
        if (!Ploughs) { _ploughed = at; return; }
        if ((at - _ploughed).Length() < 0.4f) return;
        float heavy = (w - 0.4f) / 0.6f;
        // Behind them, or they would run into what they heap up.
        Vector2 behind = at - Body.Level * 0.05f;
        if (Ground.Has(behind.X, behind.Y)) Exchange.Dent(behind, 0.5f + 0.3f * heavy, 0.05f + 0.24f * heavy, 1);
        _ploughed = at;
    }

    /// <summary>The ground shakes, and what stands on it near by is thrown up, the lighter it is the higher.</summary>
    private void Shake(Vector2 at, float force)
    {
        float reach = 2.5f + 7f * force;
        foreach (var (k, s) in Ground.Around)
        {
            Vector2 way = new Vector2(s.At.X, s.At.Z) - at;
            float far = way.Length(), share = 1f - far / reach;
            if (share <= 0f || k == Rides || !s.Rests) continue;
            way /= MathF.Max(far, 0.5f);
            Exchange.Push(k, new Vector3(way.X * 4.5f, 6.5f, way.Y * 4.5f) * (force * share));
        }
    }

    // ---- hands -----------------------------------------------------------------------------------------

    /// <summary>One arm holds out what they pour. Both go to what they draw: down to it if it is at their feet, and out towards it if it is not.</summary>
    private void Arms(in Wish wish)
    {
        const float quick = 1f / 12f;
        _pours += ((Exchange.Weight > 0f ? MathF.Min(wish.Pour * 3f, 1f) : 0f) - _pours) * quick;
        _draws += (MathF.Min(wish.Draw * 3f, 1f) - _draws) * quick;
        if (_pours < 1e-3f) _pours = 0f;
        if (_draws < 1e-3f) _draws = 0f;
        Vector3 at = Body.At, ahead = new(Body.Ahead.X, 0f, Body.Ahead.Y), left = new(ahead.Z, 0f, -ahead.X), to = _aim.Source - at;
        float far = new Vector2(to.X, to.Z).Length();
        bool below = Body.OnGround && (!_aim.Found || far < 2f && to.Y < 1f);
        _low += ((below ? 1f : 0f) - _low) * quick;
        Bearing.Stooping = _draws * (1f - _pours) * _low;
        Vector3 low = at + ahead * 0.42f + new Vector3(0f, 0.42f, 0f);
        // Out towards it, but no further round than arms go.
        Vector3 way = far > 0.3f ? new Vector3(to.X, 0f, to.Z) / far : ahead;
        way = Vector3.Normalize(ahead * 1.2f + way + new Vector3(0f, Math.Clamp((to.Y - 1.2f) / MathF.Max(far, 1f), -1.2f, 0.8f), 0f));
        Vector3 chest = (Bearing.Pose[Joint.ShoulderL] + Bearing.Pose[Joint.ShoulderR]) * 0.5f, high = chest + way * 0.62f;
        Vector3 hands = Vector3.Lerp(high, low, _low);
        Bearing.Reaching[0] = (hands + left * 0.17f, _draws * (1f - 0.4f * _pours));
        Bearing.Reaching[1] = _pours > _draws ? (Bearing.Pose[Joint.ShoulderR] + ahead * 0.54f - left * 0.05f + new Vector3(0f, 0.10f, 0f), _pours) : (hands - left * 0.17f, _draws);
    }

    /// <summary>What they want of the land now.</summary>
    private void Hands(in Wish wish)
    {
        Vector3 left = Bearing.Pose[Joint.FingersL], right = Bearing.Pose[Joint.FingersR];
        // Out of the hand, as soon as that is raised.
        _aim.Pour(Body, right, _pours > 0.5f && Exchange.Weight > 0f ? wish.Pour : 0f, Rides);
        _aim.Draw(Body, (left + right) * 0.5f, _draws > 0.35f ? wish.Draw : 0f, Rides);
        Pouring = _aim.Strength;
        Drawing = _aim.Found ? wish.Draw : 0f;
        Exchange.Want(new Order
        {
            Pour = Pouring, From = right, Speed = _aim.Speed, Seconds = _aim.Seconds,
            Draw = Drawing, Source = _aim.Source, Of = _aim.Of, HandL = left, HandR = right,
            Rides = Rides, Off = Rides < 0 ? default : Off(Rides),
        });
    }

    private Vector2 Off(int which)
    {
        foreach (var (k, s) in Ground.Around) if (k == which) return new Vector2(Body.At.X - s.At.X, Body.At.Z - s.At.Z);
        return default;
    }
}
