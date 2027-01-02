using System.Numerics;

namespace SecretGame.Core.Flow;

/// <summary>
/// A lump of fired clay that once hung from a line, as everything here did. It can hold weight, and what it holds decides what it does. With less than a quarter
/// of what it could, it hangs in the air, the higher the less there is in it. With up to half it floats. With more it stands fast and sinks, and breaks the
/// ground that it falls on. Whoever stands on it counts as if they were in it.
/// </summary>
public sealed class Sinker(float radius, float tall, long most)
{
    /// <summary>With less than this share of what it could hold it hangs, and with less than that it floats.</summary>
    public const float Hangs = 0.25f, Floats = 0.5f;
    /// <summary>It is narrower at the top than at its foot: how wide that is, as a share of its radius.</summary>
    public const float Narrow = 0.68f;

    /// <summary>At its foot, and how high it is, in metres.</summary>
    public readonly float Radius = radius, Tall = tall;
    /// <summary>What it could hold, in units.</summary>
    public readonly long Most = most;

    /// <summary>The middle of its foot, in metres from the middle of the land.</summary>
    public Vector3 At;
    public Vector3 Speed;
    public long Held;
    /// <summary>How it leans along x and z, rise over run, and how fast that changes.</summary>
    public Vector2 Tilt, TiltSpeed;
    /// <summary>How it is turned, in radians. It never changes.</summary>
    public float Turn;
    /// <summary>The height of whatever was last below it.</summary>
    public float Under;
    /// <summary>
    /// Two can hang from the two ends of one line that runs over something far above. This is the other one, or -1. They hang from the place
    /// "Hung", and their heights always add up to "Both".
    /// </summary>
    public int Partner = -1;
    public Vector2 Hung;
    public float Both;
    /// <summary>It fell off the land. It keeps its place in the list, so that nobody's number changes.</summary>
    public bool Gone;

    public float Full => (float)((double)Held / Most);
    public float Top => At.Y + Tall;
    /// <summary>How wide it is at a height above its foot.</summary>
    public float WideAt(float above) => Radius * (1f - (1f - Narrow) * Math.Clamp(above / Tall, 0f, 1f));

    /// <summary>As of the last step: whether it stands on something, on which other one or -1, and how much of it is in fluid, 0 to 1.</summary>
    public bool Rests { get; internal set; }
    public int On { get; internal set; } = -1;
    public float Sunk { get; internal set; }

    /// <summary>For the next step only: what stands on it, in units, how far that makes it lean, and how it is pushed, in m/s times its mass.</summary>
    internal long Rides;
    internal Vector2 Leans;
    internal Vector3 Pushed;

    /// <summary>How hard it is to get going. An empty one of middle size counts 0.3, a full one 2.3.</summary>
    public float Mass => MassOf(Radius, Full);
    internal Sinker Copy() => (Sinker)MemberwiseClone();
    public static float MassOf(float radius, float full) => (0.3f + 2f * full) * (radius / 1.5f) * (radius / 1.5f);
}

/// <summary>Something that has just happened to one of them, for whoever shows it: where, how hard, in m/s, and how full it was.</summary>
public readonly record struct Knock(int Which, Vector3 At, float Radius, float Hard, float Full, bool Wet, bool Together, long Spilled);

/// <summary>
/// All the <see cref="Sinker"/>s of a land. They move with it, thirty steps a second, and are saved with it. The fluid goes round them, carries the light ones along, and
/// loses its way out if one stands on a drain.
/// </summary>
public sealed class Sinkers(Land land)
{
    /// <summary>How high above what is below it an empty one hangs, in metres. Any higher, and it would be above the picture.</summary>
    public const float High = 5f;
    private const float Lost = -70f;

    public readonly List<Sinker> All = [];
    /// <summary>There is room for so many on a land. Whoever draws them has made that many beforehand.</summary>
    public const int Most = 40;
    /// <summary>What happened in the last step.</summary>
    public readonly List<Knock> News = [];
    /// <summary>What was in those that fell off the land, in units.</summary>
    public long LostUnits { get; internal set; }

    private float Dt => land.Grid.Settings.StepSeconds;

    /// <summary>Puts one down, or lets it hang where it belongs.</summary>
    /// <param name="holds">How much it could hold, in m³.</param>
    /// <param name="full">How much of that is in it, 0 to 1.</param>
    public Sinker Add(float x, float z, float radius, float tall, float holds, float full, float turn = 0f)
    {
        var s = new Sinker(radius, tall, land.Grid.UnitsOf(holds)) { Turn = turn };
        s.Held = (long)(s.Most * (double)Math.Clamp(full, 0f, 1f));
        s.Under = Floor(s, x, z, out _);
        s.At = new Vector3(x, s.Under + (s.Full < Sinker.Hangs ? High * (1f - s.Full / Sinker.Hangs) : 0f), z);
        s.Rests = s.Full >= Sinker.Floats;
        var (surface, share, _) = Fluid(s);
        if (s.Rests && share > 0.3f) s.Sunk = Math.Clamp((surface - s.At.Y) / tall, 0f, 1f);
        All.Add(s);
        return s;
    }

    /// <summary>Hangs two of them from the ends of one line, the first this much higher than the second.</summary>
    public void Pair(int one, int two, float height, float higher)
    {
        var (a, b) = (All[one], All[two]);
        (a.Partner, b.Partner) = (two, one);
        (a.Hung, b.Hung) = (new Vector2(a.At.X, a.At.Z), new Vector2(b.At.X, b.At.Z));
        a.Both = b.Both = 2f * height;
        (a.At.Y, b.At.Y) = (height + 0.5f * higher, height - 0.5f * higher);
    }

    // ---- what others may do ----------------------------------------------------------------------------

    /// <summary>Puts up to this much into one. Returns what went in.</summary>
    public long Fill(int which, long units)
    {
        Sinker s = All[which];
        long room = Math.Clamp(units, 0, s.Most - s.Held);
        s.Held += room;
        return room;
    }

    /// <summary>Takes up to this much out of one. Returns what came.</summary>
    public long Empty(int which, long units)
    {
        Sinker s = All[which];
        long came = Math.Clamp(units, 0, s.Held);
        s.Held -= came;
        return came;
    }

    /// <summary>During the next step something that heavy stands on it, so far from its middle, along x and z. It leans that way.</summary>
    public void Ride(int which, long units, Vector2 off)
    {
        Sinker s = All[which];
        s.Rides += units;
        s.Leans += off / s.Radius * (float)Math.Min(0.05 + 0.6 * units / s.Most, 0.3);
    }

    /// <summary>Pushes it in the next step, in m/s times <see cref="Sinker.Mass"/>.</summary>
    public void Push(int which, Vector3 how) => All[which].Pushed += how;

    /// <summary>Whether one stands on it, so that nothing gets out there.</summary>
    internal bool Stop(in Drain drain)
    {
        foreach (Sinker s in All)
        {
            float dx = s.At.X - drain.X, dz = s.At.Z - drain.Y;
            if (!s.Gone && s.Rests && dx * dx + dz * dz < s.Radius * s.Radius && s.At.Y < s.Under + 0.8f) return true;
        }
        return false;
    }

    // ---- one step --------------------------------------------------------------------------------------

    /// <summary>Before the fluid moves: it has to go round whatever stands in it, and feels what floats on it.</summary>
    internal void Block()
    {
        bool leans = land.Leans > 0f;
        foreach (Sinker s in All)
        {
            if (leans && !s.Gone) land.Grid.Weigh(land.CellX(s.At.X), land.CellY(s.At.Z), (float)land.Grid.CubicMetresOf(s.Held));
            if (s.Gone || s.Sunk <= 0f) continue;
            if (s.Rests) land.Stand(s.At.X, s.At.Z, s.Radius * 0.92f, s.Top);
            else land.Press(s.At.X, s.At.Z, s.Radius * 1.4f, 0.5f * s.Sunk * s.Tall);
        }
    }

    internal void Step()
    {
        News.Clear();
        if (All.Count == 0) return;
        // Whatever stands on another weighs on it. Twice, for a third on top.
        Span<long> load = All.Count <= 64 ? stackalloc long[All.Count] : new long[All.Count];
        for (int k = 0; k < load.Length; k++) load[k] = All[k].Held + All[k].Rides;
        for (int k = 0; k < load.Length; k++)
            for (int on = All[k].On, deep = 0; on >= 0 && deep < 3 && !All[k].Gone; on = All[on].On, deep++) load[on] += All[k].Held + All[k].Rides;
        for (int k = 0; k < load.Length; k++)
        {
            Sinker s = All[k];
            if (s.Gone) continue;
            if (s.Partner < 0) Move(s, k, (float)((double)load[k] / s.Most));
            else if (s.Partner > k) MoveBoth(s, All[s.Partner], k, load[k], load[s.Partner]);
        }
        for (int i = 0; i < All.Count; i++)
            for (int j = i + 1; j < All.Count; j++) Meet(All[i], All[j], i);
        foreach (Sinker s in All) (s.Rides, s.Leans, s.Pushed) = (0, Vector2.Zero, Vector3.Zero);
    }

    /// <summary>What it stands on or would: the ground under it, evened out, but more the higher parts of it. And how that slopes.</summary>
    private float Floor(Sinker s, float x, float z, out Vector2 slope)
    {
        float off = 0.7f * s.Radius, sum = land.GroundAt(x, z), most = sum;
        Span<float> at = stackalloc float[8];
        for (int k = 0; k < 8; k++)
        {
            at[k] = land.GroundAt(x + Round[k].X * off, z + Round[k].Y * off);
            sum += at[k];
            most = MathF.Max(most, at[k]);
        }
        slope = new Vector2(at[0] - at[4], at[2] - at[6]) / (2f * off);
        return 0.5f * most + sum / 18f;
    }

    /// <summary>Eight directions, the first along x.</summary>
    private static readonly Vector2[] Round = [new(1f, 0f), new(D, D), new(0f, 1f), new(-D, D), new(-1f, 0f), new(-D, -D), new(0f, -1f), new(D, -D)];
    private const float D = 0.70710678f;

    /// <summary>The fluid round about it: how high it stands on average where there is any, how much of the way round that is, and how it runs.</summary>
    private (float Surface, float Share, Vector2 Flow) Fluid(Sinker s)
    {
        FlowGrid g = land.Grid;
        float off = s.Radius + 0.5f, surface = 0f, wet = 0f, deep = 0f;
        Vector2 flow = Vector2.Zero;
        for (int k = 0; k < 8; k++)
        {
            float cx = land.CellX(s.At.X + Round[k].X * off), cy = land.CellY(s.At.Z + Round[k].Y * off);
            if (cx < 0f || cy < 0f || cx > g.Width - 1 || cy > g.Height - 1) continue;
            int i = g.At((int)(cx + 0.5f), (int)(cy + 0.5f));
            float depth = g.Depth[i];
            if (depth < 0.05f) continue;
            wet += 1f;
            surface += g.Ground[i] + depth;
            deep += depth;
            flow += new Vector2(g.AlongX[i], g.AlongY[i]) * depth;
        }
        return wet == 0f ? (float.MinValue, 0f, Vector2.Zero) : (surface / wet, wet / 8f, flow / deep);
    }

    private static float Between(float a, float b, float share) => a + (b - a) * Math.Clamp(share, 0f, 1f);

    private void Move(Sinker s, int k, float load)
    {
        float dt = Dt;
        bool over = land.Has(s.At.X, s.At.Z);
        Vector2 slope = Vector2.Zero;
        float floor = over ? Floor(s, s.At.X, s.At.Z, out slope) : float.MinValue;
        // Another one below it carries it too.
        int on = -1;
        for (int j = 0; j < All.Count; j++)
        {
            Sinker o = All[j];
            float dx = s.At.X - o.At.X, dz = s.At.Z - o.At.Z, near = 0.6f * (s.Radius + o.Radius);
            if (j == k || o.Gone || dx * dx + dz * dz > near * near || s.At.Y < o.Top - 0.5f || o.Top <= floor) continue;
            (floor, on, slope) = (o.Top, j, Vector2.Zero);
        }
        s.On = -1;
        var (surface, share, flow) = Fluid(s);
        var level = new Vector2(s.Speed.X, s.Speed.Z);
        float up = s.Speed.Y, mass = Sinker.MassOf(s.Radius, load);
        level += new Vector2(s.Pushed.X, s.Pushed.Z) / mass;
        up += s.Pushed.Y / mass;
        if (land.Leans > 0f && load < Sinker.Floats && Drawn(s, k, load) is var drawn && drawn != Vector2.Zero) level = level * (1f - 0.9f * dt) + drawn * dt;

        bool wet = share > 0.3f && surface > floor + 0.05f;
        if (over) s.Under = wet ? MathF.Max(surface, floor) : floor;
        s.Sunk = wet ? Math.Clamp((surface - s.At.Y) / s.Tall, 0f, 1f) : 0f;
        if (load < Sinker.Hangs)
        {
            float high = s.Under + High * (1f - load / Sinker.Hangs);
            up += Math.Clamp(1.5f * (high - s.At.Y) - 2.3f * up, -6f, 5f) * dt;
            level *= 1f - 0.6f * dt;
            // It wants to stay over the land.
            float half = 0.5f * land.Wide - 2f;
            if (land.Grid.Brink == null) level -= new Vector2(Beyond(s.At.X, half), Beyond(s.At.Z, half)) * (0.5f * dt);
            else if (land.Inside(s.At.X, s.At.Z) is var off && off < 2f) level += land.Inwards(s.At.X, s.At.Z) * ((2f - off) * 0.5f * dt);
        }
        else
        {
            float heavy = (load - Sinker.Hangs) / (1f - Sinker.Hangs), draft = s.Tall * 0.92f * (load - Sinker.Hangs) / (Sinker.Floats - Sinker.Hangs);
            if (wet && load < Sinker.Floats && s.At.Y < surface - draft + 0.6f) up += Math.Clamp(16f * (surface - draft - s.At.Y) - 6f * up, -Between(9f, 42f, heavy), 30f) * dt;
            else up = MathF.Max(up - Between(9f, 42f, heavy) * (1f - 0.6f * s.Sunk) * dt, -Between(10f, 46f, heavy) * (1f - 0.7f * s.Sunk));
        }
        if (s.Sunk > 0f && share > 0f)
        {
            // It is taken along, the more of it is in the fluid and the less is in it.
            Vector2 off = flow - level;
            float pull = share * s.Sunk * (0.6f + 1.1f * off.Length()) / (0.25f + 2.4f * load * load);
            level += off * MathF.Min(pull * dt, 0.5f);
        }

        float y = s.At.Y + up * dt;
        s.Rests = y <= floor + 1e-3f;
        if (s.Rests)
        {
            float hard = MathF.Max(-up, 0f);
            // It does not jump up when the ground is heaped up under it, but is lifted.
            y = MathF.Max(MathF.Min(floor, s.At.Y + 2.5f * dt), y);
            if (hard > 2.5f) Hit(s, k, hard, load, on, wet && s.Sunk > 0.2f);
            up = on >= 0 ? MathF.Max(up, All[on].Speed.Y) : 0f;
            s.On = on;
            float steep = slope.Length(), grip = 0.55f + 0.7f * load;
            if (on >= 0) level += (new Vector2(All[on].Speed.X, All[on].Speed.Z) - level) * MathF.Min(8f * dt, 1f);
            else
            {
                if (steep > grip) level -= slope / steep * ((steep - grip) * 11f * dt);
                float slow = (steep > grip ? 1.5f : 4f + 9f * load) * (1f - 0.7f * s.Sunk) * dt, fast = level.Length();
                level *= fast > slow ? (fast - slow) / fast : 0f;
                // Whatever heavy is dragged over the land ploughs it up.
                if (load > 0.45f && fast > 0.25f) land.Dent(s.At.X, s.At.Z, 0.8f * s.Radius, 0.17f * load * MathF.Min(fast, 8f) * dt);
            }
        }
        float quick = level.Length();
        if (quick > 16f) level *= 16f / quick;
        s.At = new Vector3(s.At.X + level.X * dt, y, s.At.Z + level.Y * dt);
        s.Speed = new Vector3(level.X, up, level.Y);
        // The side that is weighed down is the lower one.
        Lean(s, s.Rests ? slope * 0.75f - s.Leans * 0.15f : level * -0.03f - s.Leans, s.Rests ? 9f : 2.6f);
        if (y > Lost || over) return;
        s.Gone = true;
        LostUnits += s.Held;
        s.Held = 0;
    }

    /// <summary>Where weight leans, one that hangs or floats drifts to whatever is heavy near it. One that stands does not.</summary>
    private Vector2 Drawn(Sinker s, int k, float load)
    {
        const float lazy = 0.34f, holds = 0.35f, near = 1.8f;
        float own = (float)land.Grid.CubicMetresOf(s.Held);
        Vector2 sum = Vector2.Zero;
        void Add(Vector3 at, float much, float wide)
        {
            Vector2 to = new(at.X - s.At.X, at.Z - s.At.Z);
            float far = to.Length();
            // It stays beside them, and not over their heads.
            if (far > wide + near) sum += to / far * Leaning.Force(own, much, far - wide);
        }
        for (int j = 0; j < All.Count; j++)
            if (j != k && !All[j].Gone) Add(All[j].At, (float)land.Grid.CubicMetresOf(All[j].Held), s.Radius + All[j].Radius);
        foreach (var (at, much) in land.Laden) Add(at, much, s.Radius + 1.2f);
        float hard = sum.Length() * lazy;
        return hard <= holds ? Vector2.Zero : sum * (lazy * (hard - holds) / hard * (1f - load / Sinker.Floats) * land.Leans);
    }

    private static float Beyond(float at, float half) => at > half ? at - half : at < -half ? at + half : 0f;

    private void Lean(Sinker s, Vector2 to, float stiff)
    {
        float dt = Dt;
        s.TiltSpeed += ((to - s.Tilt) * (stiff * stiff) - s.TiltSpeed * (0.7f * stiff)) * dt;
        s.Tilt += s.TiltSpeed * dt;
        float far = s.Tilt.Length();
        if (far > 1f) s.Tilt /= far;
    }

    /// <summary>It comes down on something: breaks the ground, throws the fluid back, and loses some of what is in it.</summary>
    private void Hit(Sinker s, int k, float hard, float load, int on, bool wet)
    {
        long spilled = 0;
        if (on >= 0) All[on].Speed.Y -= hard * MathF.Min(s.Mass / All[on].Mass, 1f) * 0.5f;
        else
        {
            float force = MathF.Pow(hard / 30f, 1.2f) * (0.2f + load);
            land.Dent(s.At.X, s.At.Z, s.Radius * (1f + 0.25f * MathF.Min(force, 1.6f)), s.Radius * 0.95f * force);
            if (hard > 5f) land.Press(s.At.X, s.At.Z, s.Radius * 2.4f, 1f + 6f * force);
            // What hits hard spills.
            if (hard > 13f) spilled = land.Pour(s.At.X, s.At.Z, s.Radius * 1.5f, (long)(s.Held * 0.45 * Math.Min((hard - 13f) / 26f, 1f)));
            s.Held -= spilled;
        }
        News.Add(new Knock(k, s.At, s.Radius, hard, load, wet, on >= 0, spilled));
    }

    /// <summary>Two that hang from one line: the heavier goes down, and the other up by as much.</summary>
    private void MoveBoth(Sinker a, Sinker b, int k, long loadA, long loadB)
    {
        float dt = Dt;
        double most = Math.Max(a.Most, b.Most);
        float more = (float)((loadA - loadB) / most), up = a.Speed.Y + a.Pushed.Y / (a.Mass + b.Mass) - b.Pushed.Y / (a.Mass + b.Mass);
        up += Math.Clamp(-more * 16f, -14f, 14f) * dt;
        up *= 1f - 0.8f * dt;
        up = Math.Clamp(up, -11f, 11f);
        float floorA = Floor(a, a.At.X, a.At.Z, out Vector2 slopeA), floorB = Floor(b, b.At.X, b.At.Z, out Vector2 slopeB);
        float y = a.At.Y + up * dt, highest = a.Both - floorB;
        (a.Under, b.Under, a.On, b.On) = (floorA, floorB, -1, -1);
        (a.Rests, b.Rests) = (y <= floorA + 1e-3f, y >= highest - 1e-3f);
        if (a.Rests || b.Rests)
        {
            float hard = a.Rests ? -up : up;
            y = a.Rests ? floorA : highest;
            up = 0f;
            if (hard > 2.5f) Hit(a.Rests ? a : b, a.Rests ? k : a.Partner, hard, (float)((a.Rests ? loadA : loadB) / most), -1, false);
        }
        foreach (Sinker s in (ReadOnlySpan<Sinker>)[a, b])
        {
            var level = new Vector2(s.Speed.X, s.Speed.Z) + new Vector2(s.Pushed.X, s.Pushed.Z) / s.Mass;
            var (surface, share, flow) = Fluid(s);
            s.Sunk = share > 0.3f ? Math.Clamp((surface - s.At.Y) / s.Tall, 0f, 1f) : 0f;
            if (s.Rests) level *= 1f - MathF.Min(6f * dt, 1f);
            level += ((s.Hung - new Vector2(s.At.X, s.At.Z)) * 1.3f - level * 0.35f + flow * s.Sunk) * dt;
            float height = s == a ? y : s.Both - y;
            s.At = new Vector3(s.At.X + level.X * dt, height, s.At.Z + level.Y * dt);
            s.Speed = new Vector3(level.X, s == a ? up : -up, level.Y);
            Lean(s, (new Vector2(s.At.X, s.At.Z) - s.Hung) * 0.06f - s.Leans * 0.6f + (s.Rests ? (s == a ? slopeA : slopeB) * 0.6f : Vector2.Zero), s.Rests ? 9f : 3f);
        }
    }

    /// <summary>Two that touch push each other away.</summary>
    private void Meet(Sinker a, Sinker b, int which)
    {
        if (a.Gone || b.Gone || a.Partner >= 0 && b.Partner >= 0 || a.At.Y >= b.Top - 0.4f || b.At.Y >= a.Top - 0.4f) return;
        float dx = b.At.X - a.At.X, dz = b.At.Z - a.At.Z, near = 0.9f * (a.Radius + b.Radius), apart = MathF.Sqrt(dx * dx + dz * dz);
        if (apart >= near) return;
        Vector2 way = apart > 1e-3f ? new Vector2(dx, dz) / apart : Vector2.UnitX;
        float ma = a.Mass, mb = b.Mass, shareA = mb / (ma + mb), over = MathF.Min(near - apart, 0.25f);
        a.At -= new Vector3(way.X, 0f, way.Y) * (over * shareA);
        b.At += new Vector3(way.X, 0f, way.Y) * (over * (1f - shareA));
        float closing = (a.Speed.X - b.Speed.X) * way.X + (a.Speed.Z - b.Speed.Z) * way.Y;
        if (closing <= 0f) return;
        float hit = 1.35f * closing;
        a.Speed -= new Vector3(way.X, 0f, way.Y) * (hit * shareA);
        b.Speed += new Vector3(way.X, 0f, way.Y) * (hit * (1f - shareA));
        if (closing > 1.5f) News.Add(new Knock(which, a.At + new Vector3(way.X * a.Radius, a.Tall * 0.5f, way.Y * a.Radius), 0.5f, closing, a.Full, false, true, 0));
    }

    internal void Mix(Action<ulong> mix)
    {
        // Lands from before there were any keep the mark they had.
        if (All.Count == 0) return;
        foreach (Sinker s in All)
        {
            foreach (float v in (ReadOnlySpan<float>)[s.At.X, s.At.Y, s.At.Z, s.Speed.X, s.Speed.Y, s.Speed.Z, s.Tilt.X, s.Tilt.Y, s.TiltSpeed.X, s.TiltSpeed.Y, s.Under]) mix(BitConverter.SingleToUInt32Bits(v));
            mix((ulong)s.Held);
            mix(s.Gone ? 1UL : 0UL);
        }
        mix((ulong)LostUnits);
    }
}
