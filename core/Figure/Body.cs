using System.Numerics;

namespace SecretGame.Core.Figure;

/// <summary>What a body is doing.</summary>
public enum Stance
{
    /// <summary>On the ground or on the fluid: standing, running, climbing.</summary>
    Stand,
    /// <summary>In the air: rising, hanging, falling.</summary>
    Air,
    /// <summary>A quick step aside.</summary>
    Slip,
    /// <summary>Sliding along by the slope alone, for as long as the slip is held.</summary>
    Glide,
    /// <summary>Gathering itself in the air, then going straight down.</summary>
    Slam,
    /// <summary>Nothing holds it down any more. It falls upwards.</summary>
    Cast,
}

/// <summary>What has just happened to a body, for whoever shows it, shakes the camera, or makes a sound of it.</summary>
[Flags]
public enum Tidings
{
    None = 0,
    Jumped = 1,
    /// <summary>A jump off a steep face.</summary>
    Kicked = 2,
    /// <summary>It is no longer on the ground, by jumping or otherwise.</summary>
    Left = 4,
    Landed = 8,
    Slipped = 16,
    /// <summary>A slam has begun, and has hit.</summary>
    Gathered = 32,
    Slammed = 64,
    /// <summary>It was asked for something heavy while it stood.</summary>
    Stamped = 128,
    CastOff = 256,
}

/// <summary>
/// Somebody who runs, jumps, hangs, slips, glides and slams, and does all of it differently with every bit of weight. It knows nothing of
/// pictures or buttons: it is told what is wanted (<see cref="Wish"/>) and asks where the ground is (<see cref="IGround"/>), 120 times a second,
/// and gives the same answer every time.
///
/// The land is a height grid, so there are no walls, only steep slopes. One rule therefore does for floors, stairs and cliffs: how
/// steep is it, evened out over a stride, and how steep can somebody of this weight go. Where the fluid carries it, the same rule holds for the fluid's surface.
/// </summary>
public sealed partial class Body
{
    public const float StepSeconds = 1f / 120f;
    private const float Dt = StepSeconds;

    private readonly BodyTuning _t;

    /// <summary>Where its feet are, in metres from the middle of the land.</summary>
    public Vector3 At { get; private set; }
    /// <summary>Metres a second. On the ground its height follows from the slope.</summary>
    public Vector3 Speed { get; private set; }
    /// <summary>How heavy it is: 0 with nothing in it, 1 with all it can carry.</summary>
    public float Weight { get => _weight; set => _weight = Math.Clamp(value, 0f, 1f); }
    private float _weight = 0.5f;
    /// <summary>To where it is turned, in radians from z towards x.</summary>
    public float Facing { get; private set; }

    public Stance Stance { get; private set; } = Stance.Air;
    /// <summary>For how long it has been doing that, in seconds.</summary>
    public float Since { get; private set; }
    public long Steps { get; private set; }

    /// <summary>What the last step brought, and how hard it was: the speed at which it met the ground, in m/s.</summary>
    public Tidings Tidings { get; private set; }
    public float Impact { get; private set; }

    /// <summary>The slope it feels underfoot, rise over run along x and z. Zero in the air.</summary>
    public Vector2 Slope { get; private set; }
    /// <summary>Whether what carries it is fluid, and how deep it stands in it.</summary>
    public bool Afloat { get; private set; }
    public float Submerged { get; private set; }
    /// <summary>Whether it is going up something too steep to stand on.</summary>
    public bool Scrambling { get; private set; }
    /// <summary>Whether it is sliding down because the ground is too steep for it.</summary>
    public bool Losing { get; private set; }
    /// <summary>Whether it is hanging in the air.</summary>
    public bool Hanging { get; private set; }
    /// <summary>During a slam: whether it is on its way down, and no longer gathering itself.</summary>
    public bool Plunging { get; private set; }
    /// <summary>The knees are bent for a jump that comes in a moment, 0 to 1.</summary>
    public float Crouching => _crouch > 0f ? 1f - _crouch / MathF.Max(_t.Crouch.At(_weight), 1e-3f) : 0f;
    /// <summary>For how much longer it stays down after a slam, 0 to 1.</summary>
    public float Down { get; private set; }
    /// <summary>For how long it has been falling beside the land, lower than the rim and with nothing below it, in seconds.</summary>
    public float Lost { get; private set; }
    /// <summary>How high the land stands where it last had some below it.</summary>
    public float Rim { get; private set; }
    /// <summary>What is wanted of it now, for whoever draws it.</summary>
    public Vector2 Wanted { get; private set; }
    /// <summary>How whatever carries it moves by itself, and takes it along: fluid that runs, or something else that it stands on.</summary>
    public Vector3 Carried { get; private set; }
    /// <summary>How it slides over whatever it stands on because something heavy draws it, in m/s. Set it before every step.</summary>
    public Vector2 Drifts { get; set; }
    /// <summary>How hard something with nothing in it would be drawn here, and which way, in m/s². Only for what hangs from it. Set it before every step.</summary>
    public Vector3 Draws { get; set; }
    /// <summary>What it does itself: how fast it moves over whatever carries it.</summary>
    public Vector3 Own => Speed - Carried;
    /// <summary>Fluid takes it along, and it lets that happen.</summary>
    public bool Swept { get; private set; }
    /// <summary>Which way it turns while it stands, runs or flies, if that is not where it goes.</summary>
    public Vector2? Faces { get; set; }

    private float _jumpAsked, _slipAsked, _heavyAsked, _grace, _crouch, _breath, _rest, _climb, _downFor;
    private Vector2 _slipWay;
    private bool _cut, _leapt, _airSlip, _slipHeld, _thrown;

    public Body(BodyTuning? tuning = null) => _t = tuning ?? BodyTuning.Default;

    public BodyTuning Tuning => _t;
    internal Practice? Practice { get; init; }
    private float Ease(Use use) => Practice?.Ease(use) ?? 0f;
    private bool Has(Gift gift) => Practice?.Slope.Has(gift) == true;
    public Vector2 Level => new(Speed.X, Speed.Z);
    public bool OnGround => Stance is Stance.Stand or Stance.Glide || Stance == Stance.Slip && !_airSlip;
    /// <summary>Straight ahead of it.</summary>
    public Vector2 Ahead => new(MathF.Sin(Facing), MathF.Cos(Facing));

    /// <summary>Lets it fall from a place, with nothing left of whatever it was doing.</summary>
    public void Drop(Vector3 at, Vector3 speed = default, float? facing = null)
    {
        (At, Speed, Slope) = (at, speed, Vector2.Zero);
        if (facing is { } turned) Facing = turned;
        (_jumpAsked, _slipAsked, _heavyAsked, _grace, _crouch, _rest, _climb, _downFor, Down) = (0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
        (_cut, _airSlip, Scrambling, Losing, Hanging, Plunging, Afloat, Submerged) = (false, false, false, false, false, false, false, 0f);
        _breath = _t.Breath.At(_weight);
        Lost = 0f;
        (Carried, Swept, Faces, _thrown) = (Vector3.Zero, false, null, false);
        Become(Stance.Air);
    }

    /// <summary>Nothing has happened to it: it stands still in the middle of a movement, and takes no step.</summary>
    public void Quiet() => (Tidings, Impact) = (Tidings.None, 0f);

    /// <summary>A blow takes its feet from under it. Whatever it was doing is over, and it goes this fast.</summary>
    public void Stumble(Vector3 speed)
    {
        bool stood = OnGround;
        (_crouch, _downFor, Down, _slipAsked, _jumpAsked, _heavyAsked) = (0f, 0f, 0f, 0f, 0f, 0f);
        (Plunging, _airSlip, Hanging, _cut) = (false, false, false, false);
        if (stood && speed.Y >= 1f)
        {
            _climb = speed.Y;
            Leave(At, new Vector2(speed.X, speed.Z));
            _thrown = true;
            return;
        }
        Speed = speed;
        if (stood) { if (Stance != Stance.Stand) Become(Stance.Stand); }
        else { _thrown = true; Become(Stance.Air); }
    }

    /// <summary>Nothing holds it any more.</summary>
    public void CastOff()
    {
        Speed = new Vector3(Speed.X * 0.5f, MathF.Max(Speed.Y, 1.5f), Speed.Z * 0.5f);
        (Scrambling, Losing, Hanging, Plunging, Afloat, Submerged, Down, Slope) = (false, false, false, false, false, 0f, 0f, Vector2.Zero);
        Tidings |= Tidings.CastOff;
        Become(Stance.Cast);
    }

    /// <summary>Something in its way moves it aside, by so much at once, and makes it so much faster.</summary>
    public void Shove(Vector3 by, Vector3 faster)
    {
        At += by;
        Speed += faster;
        if (!OnGround || faster.Y < 1f) return;
        _climb = faster.Y;
        Leave(At, Level);
    }

    /// <summary>One step of <see cref="StepSeconds"/>.</summary>
    public void Step(in Wish wish, IGround ground)
    {
        Steps++;
        Since += Dt;
        (Tidings, Impact) = (Tidings.None, 0f);
        Vector2 move = wish.Move;
        if (move.LengthSquared() > 1f) move = Vector2.Normalize(move);
        Wanted = move;
        Later(ref _jumpAsked, (wish.Pressed & Deeds.Jump) != 0);
        Later(ref _slipAsked, (wish.Pressed & Deeds.Slip) != 0);
        Later(ref _heavyAsked, (wish.Pressed & Deeds.Heavy) != 0);
        _slipHeld = (wish.Held & Deeds.Slip) != 0;
        _rest = MathF.Max(0f, _rest - Dt);
        bool jumpHeld = (wish.Held & Deeds.Jump) != 0;
        Hanging = false;
        BeCarried(ground);

        switch (Stance)
        {
            case Stance.Stand: StepStand(move, ground); break;
            case Stance.Air: StepAir(move, jumpHeld, ground); break;
            case Stance.Slip: StepSlip(move, ground); break;
            case Stance.Glide: StepGlide(move, ground); break;
            case Stance.Slam: StepSlam(ground); break;
            case Stance.Cast: StepCast(); break;
        }
        Speed += Carried;
        if (ground.Has(At.X, At.Z)) (Rim, Lost) = (ground.GroundAt(At.X, At.Z), 0f);
        else if (At.Y < Rim - 1.5f) Lost += Dt;
    }

    /// <summary>
    /// Whatever it stands on takes it along first. All that it does itself in this step is reckoned from there, and whoever jumps off keeps the speed.
    /// </summary>
    private void BeCarried(IGround ground)
    {
        Vector3 before = Carried;
        Carried = OnGround ? Taken(ground) : Vector3.Zero;
        if (OnGround && Drifts != Vector2.Zero) Carried += new Vector3(Drifts.X, 0f, Drifts.Y);
        Swept = Stance == Stance.Stand && Wanted.LengthSquared() < 0.01f && _downFor <= 0f && new Vector2(Carried.X, Carried.Z).Length() > (Swept ? 1.1f : 1.6f) && Submerged + (Afloat ? 1f : 0f) > 0.05f;
        if (Carried == Vector3.Zero) return;
        // What drops away under it does not pull it down.
        _climb += MathF.Max(before.Y - Carried.Y, 0f);
        At += Carried * Dt;
        Speed -= Carried;
    }

    /// <summary>
    /// How whatever is under it moves it. Fluid takes along whoever floats on it, and those who wade the more the nearer they are to floating. So a stream that
    /// carries off the light ones is a wind to those in between, and nothing to the heavy ones.
    /// </summary>
    private Vector3 Taken(IGround ground)
    {
        if (!ground.Has(At.X, At.Z)) return Vector3.Zero;
        Vector3 moves = ground.MovesAt(At.X, At.Z);
        float floats = MathF.Max(_t.Draft.At(_weight), 0.3f), t = Math.Clamp((ground.DepthAt(At.X, At.Z) / floats - 0.25f) / 0.75f, 0f, 1f);
        if (t <= 0f) return moves;
        Vector2 flow = ground.FlowAt(At.X, At.Z) * (t * t * (3f - 2f * t));
        return moves + new Vector3(flow.X, 0f, flow.Y);
    }

    // ---- on the ground ---------------------------------------------------------------------------------

    private void StepStand(Vector2 move, IGround ground)
    {
        float push = move.Length();
        Vector2 way = push > 1e-3f ? move / push : Vector2.Zero, level = Level;
        Feel(ground);
        float steep = Slope.Length(), rise = Vector2.Dot(Slope, way), own = _t.Grip.At(_weight), breath = _t.Breath.At(_weight);

        if (_downFor > 0f)
        {
            // It has just come down with all it had.
            _downFor = MathF.Max(0f, _downFor - Dt * (1f + 0.32f * Ease(Use.Land)));
            float all = _t.SlamRest.At(_weight);
            Down = _downFor / all;
            // What is asked in the first part has to wait for the second.
            if (_downFor > all * (1f - _t.SlamHeld)) (_jumpAsked, _slipAsked) = (_jumpAsked > 0f ? _t.Early : 0f, _slipAsked > 0f ? _t.Early : 0f);
            else if (_jumpAsked > 0f || _slipAsked > 0f) _downFor = 0f;
            push = 0f;
            way = Vector2.Zero;
        }
        else Down = 0f;

        // Whoever stands well gets their breath back. Whoever goes up something too steep uses it up.
        Scrambling = push > 0.3f && rise > own && _breath > 0f;
        if (Scrambling) _breath -= Dt;
        else if (steep < own) _breath = MathF.Min(breath, _breath + 5f * breath * Dt);
        float grip = Scrambling ? 99f : own * (push < 0.01f ? 1f + 0.22f * Ease(Use.Still) : 1f);

        if (_rest <= 0f && _crouch <= 0f && Take(ref _slipAsked))
        {
            BeginSlip(way != Vector2.Zero ? way : Ahead, inAir: false);
            StepSlip(move, ground);
            return;
        }
        bool leaps = false;
        if (_crouch > 0f) leaps = (_crouch -= Dt) <= 0f;
        else if (Take(ref _jumpAsked)) leaps = (_crouch = _t.Crouch.At(_weight)) < Dt;
        if (leaps)
        {
            Leap(steep > own * 1.05f && !Afloat);
            StepAir(move, true, ground);
            return;
        }
        if (Take(ref _heavyAsked)) Tidings |= Tidings.Stamped;

        // How fast it wants to go, along the ground, and what is left of that seen from above.
        float wet = Math.Clamp(Afloat ? 0f : Submerged / 1.3f, 0f, 1f);
        float run = _t.Run.At(_weight) * push * (1f - (1f - _t.Wading) * wet * (Has(Gift.Wade) ? 0.25f : 1f));
        if (Has(Gift.Run)) run *= 1.10f;
        if (Scrambling) run = MathF.Max(_t.Scramble.At(_weight), run * 0.5f);
        else if (rise > 0f)
        {
            float share = MathF.Min(rise / own, 1f);
            run *= 1f - (1f - _t.Uphill) * share * MathF.Sqrt(share);
        }
        else run *= 1f + 0.3f * MathF.Min(-rise, 0.8f);
        Vector2 aim = way * (run / MathF.Sqrt(1f + rise * rise));
        // Not further up than its feet hold.
        if (steep > grip && rise > 0f)
        {
            Vector2 up = Slope / steep;
            aim -= up * MathF.Max(Vector2.Dot(aim, up), 0f);
        }

        if (rise > own && Vector2.Dot(level, way) > 0f)
        {
            // It has run into a wall. What speed is left goes up along it.
            Vector3 along = Along(new Vector3(level.X, _climb, level.Y));
            level = new Vector2(along.X, along.Z);
        }

        float hold = Afloat ? _t.Afloat : 1f, speed = level.Length(), wanted = aim.Length();
        float change = push > 1e-3f ? _t.Speeding.At(_weight) * (1f + 0.35f * Ease(Use.Run)) : _t.Stopping.At(_weight);
        Vector2 downhill = steep > 1e-3f ? -Slope / steep : Vector2.Zero;
        float sliding = Vector2.Dot(level, downhill);
        if (speed > wanted && speed > _t.Run.At(_weight) * 1.02f && Vector2.Dot(level, aim) >= 0f)
        {
            // Faster than it could run, from a slip or a slope. It keeps most of that, and only turns.
            float kept = MathF.Max(speed - _t.Calming.At(_weight) * hold * Dt, wanted);
            Vector2 turned = Toward(level, push > 1e-3f ? way * speed : level, change * hold * Dt);
            level = turned / MathF.Max(turned.Length(), 1e-4f) * kept;
        }
        else level = Toward(level, aim, change * hold * Dt);

        Losing = steep > grip;
        if (Losing)
        {
            // Feet that do not hold cannot brake either. They only drag a little.
            float slides = MathF.Max(sliding, 0f) * (1f - _t.Dragging * Dt) + _t.Falling.At(_weight) * (steep - grip) / (1f + steep * steep) * Dt;
            level += downhill * MathF.Max(slides - Vector2.Dot(level, downhill), 0f);
        }

        if (Faces is { } to) TurnTo(to, _t.Turning.At(_weight) * 1.6f);
        else if (push > 1e-3f) TurnTo(way, _t.Turning.At(_weight) * (0.35f + 0.65f * push));
        else if (Swept) TurnTo(Vector2.Normalize(new Vector2(Carried.X, Carried.Z)), 2.5f);
        Follow(level, ground);
    }

    /// <summary>Moves along the ground and stays on it, unless it falls away faster than somebody of this weight comes down.</summary>
    private void Follow(Vector2 level, IGround ground)
    {
        float x = At.X + level.X * Dt, z = At.Z + level.Y * Dt;
        if (!ground.Has(x, z)) { Leave(new Vector3(x, At.Y, z), level); return; }
        float height = Carries(ground, x, z), flown = At.Y + _climb * Dt;
        // Whoever has just come down with all they had goes down with the ground that they broke.
        if (height >= flown || _downFor > 0f && flown - height < 1f)
        {
            At = new Vector3(x, height, z);
            // By the slope as it is felt, or every small step would throw it into the air.
            _climb = Vector2.Dot(Slope, level);
        }
        else
        {
            At = new Vector3(x, flown, z);
            _climb -= _t.Stick.At(_weight) * (Stance == Stance.Glide ? 0.4f : 1f) * Dt;
            if (flown - height > _t.Off) { Leave(At, level); return; }
        }
        Speed = new Vector3(level.X, _climb, level.Y);
        _grace = _t.Grace;
        (_airSlip, _leapt, _thrown) = (false, false, false);
    }

    /// <summary>What is left of a speed that goes into the ground: the part along it.</summary>
    private Vector3 Along(Vector3 speed)
    {
        var normal = Vector3.Normalize(new Vector3(-Slope.X, 1f, -Slope.Y));
        return speed - normal * MathF.Min(Vector3.Dot(speed, normal), 0f);
    }

    private void Leave(Vector3 at, Vector2 level)
    {
        At = at;
        Speed = new Vector3(level.X, Math.Clamp(_climb, -_t.Fastest.At(_weight), 9f), level.Y);
        Slope = Vector2.Zero;
        (Scrambling, Losing, Afloat, Submerged, _crouch) = (false, false, false, 0f, 0f);
        _cut = false;
        Tidings |= Tidings.Left;
        Become(Stance.Air);
    }

    private void Leap(bool offFace)
    {
        float up = MathF.Sqrt(2f * _t.Rising.At(_weight) * _t.Jump.At(_weight)) * (1f + 0.09f * Ease(Use.Jump));
        if (Has(Gift.Leap)) up *= 1.07f;
        if (Has(Gift.Vault) && Stance is Stance.Slip or Stance.Glide) up += 2.6f;
        Vector2 level = Level;
        if (offFace)
        {
            Vector2 out_ = Slope / -MathF.Max(Slope.Length(), 1e-4f);
            up *= _t.Kick;
            level -= out_ * MathF.Min(Vector2.Dot(level, out_), 0f);
            level = level * 0.6f + out_ * _t.KickAway;
            Tidings |= Tidings.Kicked;
        }
        // Whoever runs uphill jumps higher, but nobody lower for running down.
        else up += MathF.Max(_climb, 0f) * 0.35f;
        Speed = new Vector3(level.X, up, level.Y);
        (_jumpAsked, _crouch, _grace, _climb, _cut, _leapt, _downFor, Down) = (0f, 0f, 0f, 0f, false, true, 0f, 0f);
        (Scrambling, Losing, Afloat, Submerged, Slope) = (false, false, false, 0f, Vector2.Zero);
        Tidings |= Tidings.Jumped | Tidings.Left;
        Become(Stance.Air);
    }

    // ---- in the air ------------------------------------------------------------------------------------

    private void StepAir(Vector2 move, bool jumpHeld, IGround ground)
    {
        float above = ground.Has(At.X, At.Z) ? At.Y - Carries(ground, At.X, At.Z) : 99f;
        // Whoever only stumbles over an edge, or hops along because they are light, can still jump.
        if (!_leapt && above < _t.Hop) _grace = _t.Grace;
        _grace = MathF.Max(0f, _grace - Dt);
        if (_grace > 0f && Take(ref _jumpAsked)) { _climb = 0f; Leap(false); jumpHeld = true; }
        if (!_airSlip && _rest <= 0f && Take(ref _slipAsked))
        {
            BeginSlip(move.LengthSquared() > 0.01f ? Vector2.Normalize(move) : Ahead, inAir: true);
            StepSlip(move, ground);
            return;
        }
        if (above > _t.SlamFrom && Take(ref _heavyAsked))
        {
            Plunging = false;
            Tidings |= Tidings.Gathered;
            Become(Stance.Slam);
            StepSlam(ground);
            return;
        }

        float up = Speed.Y;
        if (up > 0f && !jumpHeld && !_thrown) _cut = true;
        Hanging = jumpHeld && up < _t.HangFrom;
        float pull = Hanging ? _t.Hanging.At(_weight) : up > 0f ? _t.Rising.At(_weight) * (_cut ? _t.Cut : 1f) : _t.Falling.At(_weight);
        float fastest = -(Hanging ? _t.HangFastest.At(_weight) * (1f - 0.25f * Ease(Use.Fall)) : _t.Fastest.At(_weight));
        if (Hanging && Has(Gift.Float)) { pull *= 0.7f; fastest *= 0.8f; }
        // Whoever begins to hang while falling fast is slowed down and not stopped.
        up = up < fastest ? MathF.Min(fastest, up + (up - fastest) * -6f * Dt) : MathF.Max(fastest, up - pull * Dt);

        Vector2 level = Level;
        float push = move.Length(), speed = level.Length();
        if (push > 1e-3f)
        {
            Vector2 aim = move * _t.AirSpeed.At(_weight);
            float most = MathF.Max(speed, aim.Length());
            level = Toward(level, speed > aim.Length() && Vector2.Dot(level, move) > 0f ? move / push * speed : aim, _t.AirSpeeding.At(_weight) * Dt);
            if (level.Length() > most) level *= most / level.Length();
            if (Faces == null) TurnTo(move / push, _t.Turning.At(_weight) * 0.6f);
        }
        else level *= 1f - 0.5f * Dt;
        if (Faces is { } to) TurnTo(to, _t.Turning.At(_weight) * 1.2f);
        Fly(new Vector3(level.X, up, level.Y), ground);
    }

    /// <summary>Moves through the air, and meets whatever is in the way.</summary>
    private void Fly(Vector3 speed, IGround ground)
    {
        Vector3 to = At + speed * Dt;
        Speed = speed;
        if (!ground.Has(to.X, to.Z)) { At = to; return; }
        float height = Carries(ground, to.X, to.Z);
        if (to.Y > height) { At = to; return; }
        if (!ground.Has(At.X, At.Z) && height - to.Y > 1.2f)
        {
            // Beside the land and lower than its rim: the broken side of it is in the way.
            Speed = new Vector3(0f, speed.Y, 0f);
            At = new Vector3(At.X, to.Y, At.Z);
            return;
        }
        At = new Vector3(to.X, height, to.Z);
        Feel(ground);
        // Whatever it has come down on may be moving itself. How hard it lands goes by both.
        Carried = Taken(ground);
        speed -= Carried;
        Vector3 along = Along(speed);
        Impact = (speed - along).Length();
        bool slammed = Stance == Stance.Slam;
        // Whoever slams stands like a post. But on a slope, whoever holds the slip as well turns all of it into speed.
        if (slammed && !_slipHeld) along = Vector3.Zero;
        Speed = along;
        _climb = Vector2.Dot(Slope, new Vector2(along.X, along.Z));
        Tidings |= Tidings.Landed;
        (Plunging, _airSlip, _leapt, _thrown) = (false, false, false, false);
        if (_slipHeld && new Vector2(along.X, along.Z).Length() > _t.GlideSlowest) { Become(Stance.Glide); }
        else
        {
            if (slammed) { _downFor = _t.SlamRest.At(_weight); Down = 1f; }
            Become(Stance.Stand);
        }
        if (slammed) Tidings |= Tidings.Slammed;
    }

    // ---- slipping and gliding --------------------------------------------------------------------------

    private void BeginSlip(Vector2 way, bool inAir)
    {
        _slipWay = way;
        _airSlip = inAir;
        Facing = MathF.Atan2(way.X, way.Y);
        (Scrambling, Losing, _crouch, _downFor, Down) = (false, false, 0f, 0f, 0f);
        Tidings |= Tidings.Slipped;
        Become(Stance.Slip);
    }

    private void StepSlip(Vector2 move, IGround ground)
    {
        float all = _t.SlipSeconds.At(_weight), t = Math.Clamp(Since / all, 0f, 1f);
        // Fastest at once and then less and less, down to about a run.
        float speed = _t.SlipFar.At(_weight) / all * (1.3f - 0.9f * t * t) * (1f + 0.13f * Ease(Use.Slip));
        if (Has(Gift.Slip)) speed *= 1.15f;
        Vector2 level = _slipWay * speed;
        if (_airSlip)
        {
            // The lighter it is, the longer it hangs there.
            Fly(new Vector3(level.X, MathF.Max(MathF.Min(Speed.Y, 0f) * 0.8f, -_weight * 9f * t), level.Y), ground);
            if (Stance != Stance.Slip) { if ((Tidings & Tidings.Landed) != 0) EndSlip(ground); return; }
            if (Since >= all) { Become(Stance.Air); _rest = _t.SlipRest.At(_weight); _airSlip = true; }
            return;
        }
        Feel(ground);
        float rise = Vector2.Dot(Slope, _slipWay), own = _t.Grip.At(_weight);
        level /= MathF.Sqrt(1f + rise * rise * (rise > 0f ? 1f : 0.3f));
        if (Since > 0.06f && Take(ref _jumpAsked))
        {
            // A jump out of a slip takes its speed along.
            Speed = new Vector3(level.X, 0f, level.Y);
            _rest = _t.SlipRest.At(_weight);
            Leap(false);
            return;
        }
        Follow(level, ground);
        if (Stance != Stance.Slip) { _rest = _t.SlipRest.At(_weight); return; }
        if (Since >= all || rise > own * 1.3f && Since > 0.08f) EndSlip(ground);
    }

    private void EndSlip(IGround ground)
    {
        _rest = _t.SlipRest.At(_weight);
        if (Stance == Stance.Glide) return;
        Become(_slipHeld && Level.Length() > _t.GlideSlowest ? Stance.Glide : Stance.Stand);
    }

    private void StepGlide(Vector2 move, IGround ground)
    {
        Feel(ground);
        if (!_slipHeld || Speed.Length() < _t.GlideSlowest) { Become(Stance.Stand); StepStand(move, ground); return; }
        if (Take(ref _jumpAsked)) { Leap(false); return; }
        // Where the ground rises towards it, it loses what goes into the ground. Where it falls away, nothing.
        var normal = Vector3.Normalize(new Vector3(-Slope.X, 1f, -Slope.Y));
        float before = Speed.Length(), into = Vector3.Dot(Speed, normal);
        Vector3 along = Speed - normal * into;
        if (into > 0f) along *= before / MathF.Max(along.Length(), 1e-4f);
        // The slope alone makes it faster.
        along += (normal * normal.Y - Vector3.UnitY) * (_t.GlidePull.At(_weight) * Dt);
        float speed = along.Length();
        speed = MathF.Max(0f, speed - (_t.GlideDrag.At(_weight) + _t.GlideAir * speed * speed) * Dt * (Has(Gift.Glide) ? 0.62f : 1f));
        var level = new Vector2(along.X, along.Z);
        if (move.LengthSquared() > 0.01f)
        {
            // It can lean into a curve, and brake by leaning back.
            float turn = Between(level, move);
            level = Turned(level, Math.Clamp(turn, -1f, 1f) * _t.GlideTurning.At(_weight) * Dt);
            if (MathF.Abs(turn) > 2.2f) speed = MathF.Max(0f, speed - 14f * Dt);
        }
        level *= speed / MathF.Max(along.Length(), 1e-4f);
        Facing = MathF.Atan2(level.X, level.Y);
        Follow(level, ground);
    }

    // ---- slamming --------------------------------------------------------------------------------------

    private void StepSlam(IGround ground)
    {
        if (!Plunging)
        {
            float all = _t.SlamGather.At(_weight), t = Math.Clamp(Since / all, 0f, 1f);
            if (Since < all)
            {
                Fly(new Vector3(Speed.X * (1f - 14f * Dt), 2.4f * (1f - t), Speed.Z * (1f - 14f * Dt)), ground);
                return;
            }
            Plunging = true;
        }
        float plunge = _t.SlamSpeed.At(_weight) * (Has(Gift.Plunge) ? 1.22f : 1f);
        float down = MathF.Min(Speed.Y, -0.55f * plunge);
        Fly(new Vector3(Speed.X * (1f - 10f * Dt), MathF.Max(down - 160f * Dt, -plunge), Speed.Z * (1f - 10f * Dt)), ground);
    }

    // ---- falling upwards -------------------------------------------------------------------------------

    /// <summary>Slowly at first, and then as fast as anything heavy falls.</summary>
    private void StepCast()
    {
        Speed = new Vector3(Speed.X * (1f - 0.5f * Dt), MathF.Min(Speed.Y + (5f + 16f * MathF.Min(Since, 1f)) * Dt, 46f), Speed.Z * (1f - 0.5f * Dt));
        At += Speed * Dt;
    }

    // ---- what it feels ---------------------------------------------------------------------------------

    /// <summary>What carries it at a place: the ground, or the fluid if that is deeper than somebody of this weight sinks in.</summary>
    public float Carries(IGround ground, float x, float z)
    {
        float floor = ground.GroundAt(x, z);
        return floor + MathF.Max(ground.DepthAt(x, z) - _t.Draft.At(_weight), 0f);
    }

    /// <summary>The slope underfoot, evened out over a stride, and whether it is fluid.</summary>
    private void Feel(IGround ground)
    {
        float reach = _t.Stride;
        var here = new Vector2(At.X, At.Z);
        float Height(float x, float z)
        {
            Vector2 at = ground.Feels(here, here + new Vector2(x, z));
            return ground.Has(at.X, at.Y) ? Carries(ground, at.X, at.Y) : At.Y;
        }
        Slope = new Vector2(Height(reach, 0f) - Height(-reach, 0f), Height(0f, reach) - Height(0f, -reach)) / (2f * reach);
        if (!ground.Has(At.X, At.Z)) { (Afloat, Submerged) = (false, 0f); return; }
        float depth = ground.DepthAt(At.X, At.Z);
        Afloat = depth > _t.Draft.At(_weight);
        Submerged = MathF.Max(ground.GroundAt(At.X, At.Z) + depth - At.Y, 0f);
    }

    private void Become(Stance stance)
    {
        Stance = stance;
        Since = 0f;
    }

    /// <summary>Remembers for a little while that something was asked.</summary>
    private void Later(ref float asked, bool now) => asked = now ? _t.Early : MathF.Max(0f, asked - Dt);

    /// <summary>Whether something was asked, and has not been done yet.</summary>
    private static bool Take(ref float asked)
    {
        if (asked <= 0f) return false;
        asked = 0f;
        return true;
    }

    private void TurnTo(Vector2 way, float rate)
    {
        float off = MathF.IEEERemainder(MathF.Atan2(way.X, way.Y) - Facing, MathF.Tau), most = rate * Dt;
        Facing = MathF.IEEERemainder(Facing + Math.Clamp(off, -most, most), MathF.Tau);
    }

    private static Vector2 Toward(Vector2 from, Vector2 to, float most)
    {
        Vector2 way = to - from;
        float far = way.Length();
        return far <= most ? to : from + way * (most / far);
    }

    /// <summary>The angle from one direction to another, in radians.</summary>
    private static float Between(Vector2 a, Vector2 b) => MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));

    private static Vector2 Turned(Vector2 v, float angle)
    {
        var (sin, cos) = MathF.SinCos(angle);
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }
}
