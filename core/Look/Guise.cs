using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Play;

namespace SecretGame.Core.Look;

/// <summary>What one kind of them is made in: the pose that its shape belongs to, and what whoever draws it has to know.</summary>
/// <param name="Between">The two joints of each bone.</param>
/// <param name="Shape">Its shape in that pose. It takes a tenth of a second, so it is made once, while loading.</param>
/// <param name="Empty">Up to which height of the shape it looks full with nothing in it, and "Brimful" with all it can hold.</param>
/// <param name="Shoulders">The bones from "First" to "Last" fill last, from this height on.</param>
/// <param name="Coarse">How many times as thick as the cord of a figure its own is, or 0 if it has none.</param>
/// <param name="Around">From where its feet are to any part of it, with its cord, it is never further than that, in metres: to the sides, down and up.</param>
public sealed record Mould(Pose Rest, (int From, int To)[] Between, Func<Solid.Mesh> Shape, float Empty, float Brimful, float Shoulders, int First, int Last, float Coarse, Vector3 Around)
{
    public const int Kinds = 9;

    public static Mould Of(Kind kind) => kind switch
    {
        Kind.Ewer => EwerGuise.Cast, Kind.Toller => TollerGuise.Cast,
        Kind.Moult => MoultGuise.Cast, Kind.Sounder => SounderGuise.Cast,
        Kind.Swarf => SwarfGuise.Cast, Kind.Gemel => GemelGuise.Cast,
        Kind.Ladle => LadleGuise.Cast, Kind.Quern => QuernGuise.Cast, Kind.Orrery => OrreryGuise.Cast,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>A pose at rest in which every bone is turned to the front.</summary>
    internal static Pose Still(Vector3[] joints, int bones)
    {
        var pose = new Pose(joints.Length, bones);
        joints.CopyTo(pose.Joints, 0);
        Array.Fill(pose.Fronts, Vector3.UnitZ);
        return pose;
    }
}

/// <summary>Weight itself, to be seen in one of them or on its way from it: a drop so wide, and along "Way" that many times as long as it is wide, with that as its length.</summary>
public readonly record struct Gleam(Vector3 At, Vector3 Way, float Wide);

/// <summary>
/// How one of them carries itself: from what it is about, 120 times a second, to where each of its joints is, and the rope or thread that belongs to it. It only looks. What it strikes with is
/// where the <see cref="Foe"/> says it is, so what is seen is what is so.
/// </summary>
public abstract class Guise
{
    protected const float Dt = Body.StepSeconds;
    /// <summary>The same rope as that of a figure, with as many points, because both are drawn the same way. The first ones are wound round something, and the last ones part into strands.</summary>
    public const int Wound = 13;

    private float _stir, _flash, _time;
    private Vector2 _slosh, _sloshSpeed, _before;
    private bool _begun;

    protected Foe Foe { get; }
    public Mould Mould { get; }
    public Pose Pose { get; }
    /// <summary>How many times as wide as usual each bone is.</summary>
    public float[] Wide { get; }
    public Vector3[] Line { get; } = new Vector3[Cord.Points];
    /// <summary>As many lumps as any of them has, and those of this one. One that is not there has no width.</summary>
    public const int MostGleams = 1 + Orrery.Many * (1 + OrreryGuise.Drops);
    public Gleam[] Gleams { get; } = new Gleam[MostGleams];
    /// <summary>Up to where its shape is full, 0 to 1. Nearly always that is as full as it is.</summary>
    public virtual float Fullness => Foe.Weight;
    /// <summary>How much the silver stirs in its cracks, 0 to 1: it is about to do something, or a blow has just gone in.</summary>
    public float Stirs => MathF.Max(_stir, _flash);
    /// <summary>How the level of what is in it slopes, to its left and to the front, as seen by somebody who stands upright in it.</summary>
    public Vector2 Slosh => _slosh;
    /// <summary>Everything of it is shaken aside by so much for as long as it stands still from a blow.</summary>
    public Vector3 Shaken { get; private set; }
    /// <summary>Where a foot of it has come down in this step, and how hard, 0 to 1.</summary>
    public List<(Vector3 At, float Hard)> Trod { get; } = [];
    /// <summary>It is all in one place, so that there is shade below it.</summary>
    public virtual bool Shades => true;
    /// <summary>Parts of it that look the same have just changed places. There is no way between how it was and how it is.</summary>
    public bool Anew { get; protected set; }
    /// <summary>Whether there is anything of it to be seen.</summary>
    public bool Shows => Foe.Mood != Mood.Gone || Foe is Sounder or Orrery { Lies: true };

    protected Guise(Foe foe, Mould mould)
    {
        (Foe, Mould, Pose) = (foe, mould, new Pose(mould.Rest.Joints.Length, mould.Between.Length));
        Wide = new float[mould.Between.Length];
        Array.Fill(Wide, 1f);
        _time = foe.Which * 1.7f;
    }

    public static Guise Of(Foe foe) => foe switch
    {
        Ewer ewer => new EwerGuise(ewer),
        Toller toller => new TollerGuise(toller),
        Moult moult => new MoultGuise(moult),
        Sounder sounder => new SounderGuise(sounder),
        Swarf swarf => new SwarfGuise(swarf),
        Gemel gemel => new GemelGuise(gemel),
        Ladle ladle => new LadleGuise(ladle),
        Quern quern => new QuernGuise(quern),
        Orrery orrery => new OrreryGuise(orrery),
        _ => throw new ArgumentException($"Nobody knows how a {foe.Kind} looks."),
    };

    /// <summary>A blow has gone in.</summary>
    public void Flash(float hard) => _flash = MathF.Max(_flash, hard);

    /// <summary>Call after every step of the <see cref="Fray"/>.</summary>
    public void Step()
    {
        Trod.Clear();
        _time += Dt;
        _flash = MathF.Max(0f, _flash - Dt / 0.16f);
        Shaken = Vector3.Zero;
        Anew = false;
        if (!Shows) return;
        if (Foe.Halts > 0f && _begun)
        {
            // It stands still in the middle of a movement, and shivers.
            float much = MathF.Min(Foe.Halts, 0.1f) * 0.55f;
            Shaken = new Vector3(MathF.Sin(_time * 190f), 0f, MathF.Cos(_time * 230f)) * much;
            return;
        }
        float to = Foe.Mood switch
        {
            Mood.Gathers => 0.25f + 0.75f * Foe.Tell,
            Mood.Strikes => 1f,
            Mood.Rises => 0.5f,
            // Nobody should have to guess that one more drop, or one heavy blow, is too much for it.
            _ => 0.55f * Smooth(0.86f, 0.93f, Foe.Weight) * (0.75f + 0.25f * MathF.Sin(_time * 11f)),
        };
        _stir += (to - _stir) * (1f - MathF.Exp(-Dt / (to > _stir ? 0.05f : 0.14f)));
        Move(!_begun);
        _begun = true;
    }

    /// <summary>One step of all its joints.</summary>
    /// <param name="first">It was not there before, so everything has to be where it belongs at once.</param>
    protected abstract void Move(bool first);

    /// <summary>The level of what is in it stays level in the world, swings, and is left behind when it is pulled.</summary>
    protected void Swash(float roll, float pitch)
    {
        const float slow = MathF.Tau * 1.6f;
        Vector2 level = Foe.Bulk.Level, pull = (level - _before) / Dt, ahead = Foe.Bulk.Ahead, left = new(ahead.Y, -ahead.X);
        _before = level;
        if (pull.Length() > 60f) pull = Vector2.Zero;
        var to = new Vector2(roll - Vector2.Dot(pull, left) * 0.010f, pitch - Vector2.Dot(pull, ahead) * 0.010f);
        _sloshSpeed += ((to - _slosh) * (slow * slow) - _sloshSpeed * (2f * 0.18f * slow)) * Dt;
        _slosh = Vector2.Clamp(_slosh + _sloshSpeed * Dt, new Vector2(-1f), new Vector2(1f));
    }

    // ---- what they have in common ----------------------------------------------------------------------

    /// <summary>Seconds of its own clock.</summary>
    protected float Time => _time;

    protected static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>One direction turned towards another, by no more than so many radians. Without that, something that has to look the other way would do it from one step to the next.</summary>
    protected static Vector3 Turned(Vector3 from, Vector3 to, float most)
    {
        float turn = MathF.Acos(Math.Clamp(Vector3.Dot(from, to), -1f, 1f));
        if (turn <= most) return to;
        Vector3 side = Unit(to - from * Vector3.Dot(from, to), Unit(Vector3.Cross(from, MathF.Abs(from.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX), Vector3.UnitX));
        var (sin, cos) = MathF.SinCos(most);
        return from * cos + side * sin;
    }

    protected static float Mix(float a, float b, float share) => a + (b - a) * share;

    protected static Vector3 Unit(Vector3 v, Vector3 otherwise) => v.LengthSquared() > 1e-8f ? Vector3.Normalize(v) : otherwise;

    protected static float Share(float seconds) => 1f - MathF.Exp(-Dt / seconds);

    /// <summary>A number that is pulled to where it belongs, and swings a little beyond.</summary>
    protected struct Spring
    {
        public float At, Speed;

        public void Step(float to, float often, float damp)
        {
            float rate = MathF.Tau * often;
            Speed += (rate * rate * (to - At) - 2f * damp * rate * Speed) * Dt;
            At += Speed * Dt;
        }

        public void Set(float to) => (At, Speed) = (to, 0f);
    }

    /// <summary>The same for a place.</summary>
    protected struct Trailing
    {
        public Vector3 At, Speed;

        public void Step(Vector3 to, float often, float damp, Vector3 along = default)
        {
            float rate = MathF.Tau * often;
            Speed += (rate * rate * (to - At) - 2f * damp * rate * (Speed - along)) * Dt;
            At += Speed * Dt;
        }

        public void Set(Vector3 to, Vector3 along = default) => (At, Speed) = (to, along);
    }

    /// <summary>
    /// Two bones from a place towards another, with the joint between them out to the side that is asked for. A place that is too far away draws both of them out a little, and what is still
    /// missing then is not reached.
    /// </summary>
    protected static Vector3 Bent(Vector3 from, ref Vector3 to, float upper, float lower, Vector3 bends, out Vector3 hinge)
    {
        Vector3 way = to - from;
        float far = way.Length(), all = (upper + lower) * 0.998f;
        way = far > 1e-4f ? way / far : -Vector3.UnitY;
        if (far > all)
        {
            float drawn = MathF.Min(far / all, 1.22f);
            (upper, lower, all) = (upper * drawn, lower * drawn, all * drawn);
        }
        far = Math.Clamp(far, MathF.Abs(upper - lower) + 0.02f, all);
        to = from + way * far;
        float along = (far * far + upper * upper - lower * lower) / (2f * far), off = MathF.Sqrt(MathF.Max(upper * upper - along * along, 0f));
        Vector3 side = Unit(bends - way * Vector3.Dot(bends, way), Unit(Vector3.Cross(way, new Vector3(0.3f, 0.1f, 0.9f)), Vector3.UnitX));
        hinge = Vector3.Cross(side, way);
        return from + way * along + side * off;
    }

    /// <summary>A foot that stands where it is until the rest has gone on too far, and is put down ahead of it then.</summary>
    protected struct Sole
    {
        public Vector3 At, From;
        public float Way;
        public bool Goes;
    }

    /// <param name="home">Where it belongs now, on the land.</param>
    /// <param name="far">How far off it may be.</param>
    /// <param name="may">Whether it may go now, or has to wait for another.</param>
    /// <param name="hard">How hard it comes down.</param>
    protected void Tread(ref Sole sole, Vector3 home, float far, bool may, float seconds, float lift, float hard)
    {
        Vector3 off = sole.At - home;
        float away = new Vector2(off.X, off.Z).Length();
        if (!sole.Goes)
        {
            sole.At.Y = Floor(sole.At);
            // Nobody waits for a leg that is being torn off.
            if (away > far && may || away > 2.2f * far) (sole.Goes, sole.From, sole.Way) = (true, sole.At, 0f);
            else return;
        }
        sole.Way = MathF.Min(sole.Way + Dt / seconds, 1f);
        Vector2 level = Foe.Bulk.Level, ahead = level * ((1f - sole.Way) * seconds) + (level.Length() is var fast && fast > 0.2f ? level / fast * MathF.Min(0.8f * far, fast * 0.2f) : default);
        Vector3 lands = home + new Vector3(ahead.X, 0f, ahead.Y);
        lands.Y = Floor(lands);
        float t = sole.Way * sole.Way * (3f - 2f * sole.Way);
        sole.At = Vector3.Lerp(sole.From, lands, t) + new Vector3(0f, lift * MathF.Sin(MathF.PI * MathF.Pow(sole.Way, 0.75f)), 0f);
        if (sole.Way < 1f) return;
        sole.Goes = false;
        Trod.Add((sole.At, hard));
    }

    /// <summary>What a foot stands on there. Never far above or below the rest of it, or it would step off the land.</summary>
    protected float Floor(Vector3 at)
    {
        float here = Foe.At.Y;
        if (!Foe.Ground.Has(at.X, at.Z)) return here;
        return Math.Clamp(Foe.Ground.GroundAt(at.X, at.Z), here - 1.1f, here + 0.9f);
    }

    /// <summary>Fills in places that lie evenly along a line from one place to the next.</summary>
    protected static void Lay(ReadOnlySpan<Vector3> along, Span<Vector3> even)
    {
        float all = 0f;
        for (int i = 1; i < along.Length; i++) all += (along[i] - along[i - 1]).Length();
        int k = 1;
        float gone = 0f, piece = (along[1] - along[0]).Length();
        for (int i = 0; i < even.Length; i++)
        {
            float at = all * i / (even.Length - 1);
            while (k < along.Length - 1 && gone + piece < at) { gone += piece; k++; piece = (along[k] - along[k - 1]).Length(); }
            even[i] = Vector3.Lerp(along[k - 1], along[k], Math.Clamp((at - gone) / MathF.Max(piece, 1e-4f), 0f, 1f));
        }
    }

    /// <summary>Winds the first part of the rope round something as thick as that.</summary>
    protected void Wind(Vector3 middle, Vector3 axis, Vector3 begins, float thick, float tall, float turns)
    {
        Vector3 a = Unit(begins - axis * Vector3.Dot(begins, axis), Vector3.UnitX), b = Vector3.Cross(axis, a);
        for (int i = 0; i < Wound; i++)
        {
            float share = i / (Wound - 1f);
            var (sin, cos) = MathF.SinCos(MathF.Tau * turns * (share - 1f));
            Line[i] = middle + (a * cos + b * sin) * thick + axis * (tall * (share - 0.5f));
        }
    }

    /// <summary>Fills in a limb: the two bones from hip or shoulder to its end, and which way they are turned.</summary>
    protected void Limb(int from, int middle, int end, int upper, int lower, Vector3 a, Vector3 b, Vector3 c, Vector3 hinge)
    {
        // An elbow that has to go to the other side goes there, and is not simply there.
        const float most = 26f * Dt;
        Vector3 was = Pose.Joints[middle] - Pose.Joints[from], turn = b - a - was;
        if (_begun && turn.Length() is var far && far > most) b = a + was + turn * (most / far);
        (Pose.Joints[from], Pose.Joints[middle], Pose.Joints[end]) = (a, b, c);
        Pose.Fronts[upper] = Vector3.Cross(b - a, hinge);
        Pose.Fronts[lower] = Vector3.Cross(c - b, hinge);
    }
}
