using System.Numerics;

namespace SecretGame.Core.Flow;

/// <summary>Fluid that has been thrown: one step's worth of it.</summary>
public struct Lump
{
    public Vector3 At, Speed;
    public long Units;
    /// <summary>How wide it spreads where it comes down, in metres.</summary>
    public float Radius;
    /// <summary>In seconds.</summary>
    public float Age;
    /// <summary>It never falls faster than this, in m/s, if it is above zero.</summary>
    public float Most;
    /// <summary>Something heavy draws it aside all the way, along x and z, in m/s². Only where weight leans.</summary>
    public Vector2 Bent;
}

/// <summary>Where some of it came down, for whoever shows it.</summary>
/// <param name="Into">The number of the sinker that caught it, or -1 for the land itself.</param>
/// <param name="Units">What stayed there.</param>
public readonly record struct Landing(Vector3 At, Vector3 Speed, long Units, int Into);

/// <summary>Somebody who stands in the way of what flies, and takes it in. It counts for one step, and has to be said again before the next.</summary>
public interface ICatches
{
    /// <summary>The middle of their feet, and how wide and tall they are.</summary>
    Vector3 At { get; }
    float Wide { get; }
    float Tall { get; }

    /// <summary>Takes in as much of it as there is room for, and returns that.</summary>
    long Catch(long units, Vector3 speed);
}

/// <summary>
/// All fluid that is in the air over a land. It leaves whoever throws it at once, and comes down when it gets there and not before, on the ground, in the fluid
/// or in a <see cref="Sinker"/> that was in the way. So nothing has to know beforehand where it will be.
/// </summary>
public sealed class Flights(Land land)
{
    /// <summary>
    /// How hard it falls, in m/s². On the ground fluid is slow as honey, but it is weight itself, and falls like everything heavy here: whoever pours
    /// must not have to wait for it.
    /// </summary>
    public const float Pull = 22f;

    /// <summary>Below this it has missed the land, and falls to whatever is below it.</summary>
    private const float Lost = -40f;

    public readonly List<Lump> All = [];
    /// <summary>What came down in the last step.</summary>
    public readonly List<Landing> News = [];

    /// <summary>What ran over the edge of a full sinker in the last step: which one, from where, how fast, and how much.</summary>
    public readonly List<(int Which, Vector3 From, Vector3 Speed, long Units)> Over = [];

    /// <summary>Who is in the way during the next step.</summary>
    public readonly List<ICatches> Catchers = [];

    /// <summary>What missed the land and fell past it, in units.</summary>
    public long LostUnits { get; internal set; }

    /// <summary>All that is in the air now, in units.</summary>
    public long Units
    {
        get
        {
            long sum = 0;
            foreach (Lump l in All) sum += l.Units;
            return sum;
        }
    }

    /// <summary>Throws some fluid. Returns what was thrown, which is all of it.</summary>
    public long Throw(Vector3 from, Vector3 speed, float radius, long units, float most = 0f, Vector2 bent = default)
    {
        if (units <= 0) return 0;
        All.Add(new Lump { At = from, Speed = speed, Units = units, Radius = radius, Most = most, Bent = bent });
        return units;
    }

    internal void Step()
    {
        News.Clear();
        Over.Clear();
        const float pull = Pull;
        float dt = land.Grid.Settings.StepSeconds;
        int left = 0;
        // What runs over an edge is thrown again, and has its turn in the next step.
        int many = All.Count;
        for (int i = 0; i < many; i++)
        {
            Lump l = All[i];
            Vector3 to = l.At + l.Speed * dt - new Vector3(0f, 0.5f * pull * dt * dt, 0f);
            l.Speed.Y -= pull * dt;
            if (l.Most > 0f) l.Speed.Y = MathF.Max(l.Speed.Y, -l.Most);
            if (l.Bent != Vector2.Zero)
            {
                to += new Vector3(l.Bent.X, 0f, l.Bent.Y) * (0.5f * dt * dt);
                l.Speed += new Vector3(l.Bent.X, 0f, l.Bent.Y) * dt;
            }
            l.Age += dt;
            if (Caught(ref l, ref to) || Drunk(ref l, ref to) || !High(l) && Lands(l, to)) continue;
            if (to.Y < Lost) { LostUnits += l.Units; continue; }
            l.At = to;
            All[left++] = l;
        }
        for (int i = many; i < All.Count; i++) All[left++] = All[i];
        All.RemoveRange(left, All.Count - left);
        Catchers.Clear();
    }

    /// <summary>What comes from above is nowhere near the ground at first. Nobody need look.</summary>
    private static bool High(in Lump l) => l.Most == Fall.Fast && l.Age < 0.5f * Fall.High / Fall.Fast;

    private bool Lands(in Lump l, Vector3 to)
    {
        if (!land.Has(to.X, to.Z)) return false;
        float ground = land.GroundAt(to.X, to.Z), surface = ground + land.DepthAt(to.X, to.Z);
        if (to.Y > surface) return false;
        // Beside the land and lower than its rim, it runs down the broken side.
        if (!land.Has(l.At.X, l.At.Z) && surface - to.Y > 1.5f) return false;
        long landed = land.Pour(to.X, to.Z, l.Radius, l.Units);
        LostUnits += l.Units - landed;
        land.Strike(to.X, to.Z, l.Radius, l.Speed.Length(), landed);
        News.Add(new Landing(new Vector3(to.X, surface, to.Z), l.Speed, landed, -1));
        return true;
    }

    /// <summary>Whether a sinker has caught it. What it has no room for runs over its edge, and what hits its side runs down there. Either pushes it.</summary>
    private bool Caught(ref Lump l, ref Vector3 to)
    {
        List<Sinker> all = land.Sinkers.All;
        for (int k = 0; k < all.Count; k++)
        {
            Sinker s = all[k];
            float dx = to.X - s.At.X, dz = to.Z - s.At.Z, away = dx * dx + dz * dz;
            if (s.Gone || away > s.Radius * s.Radius || to.Y > s.Top || to.Y < s.At.Y) continue;
            double share = (double)l.Units / s.Most;
            float off = MathF.Sqrt(away), above = to.Y - s.At.Y;
            Vector2 way = off > 0.05f ? new Vector2(dx, dz) / off : Vector2.UnitX;
            // How hard it is hit goes by how much of it that is.
            land.Sinkers.Push(k, l.Speed * new Vector3(1f, 0.4f, 1f) * (float)(share * 0.7));
            if (l.At.Y >= s.Top - 0.05f && off < s.Radius * Sinker.Narrow + 0.1f)
            {
                long stays = land.Sinkers.Fill(k, l.Units);
                if (stays > 0) News.Add(new Landing(new Vector3(to.X, s.Top, to.Z), l.Speed, stays, k));
                l.Units -= stays;
                if (l.Units == 0) return true;
                // Over the edge, on the side to which it was going anyway.
                var level = new Vector2(l.Speed.X, l.Speed.Z);
                way = level.LengthSquared() > 0.01f ? Vector2.Normalize(level) : way;
                Vector2 edge = way * (s.Radius * Sinker.Narrow + 0.2f);
                l.At = new Vector3(s.At.X + edge.X, s.Top - 0.1f, s.At.Z + edge.Y);
                l.Speed = new Vector3(way.X * 1.6f + s.Speed.X, 0f, way.Y * 1.6f + s.Speed.Z);
                l.Bent = Vector2.Zero;
                All.Add(l);
                Over.Add((k, l.At, l.Speed, l.Units));
                return true;
            }
            if (off >= s.WideAt(above)) continue;
            float wide = s.WideAt(above) + 0.05f;
            to = new Vector3(s.At.X + way.X * wide, to.Y, s.At.Z + way.Y * wide);
            l.Speed = new Vector3(s.Speed.X + way.X * 0.4f, l.Speed.Y * 0.6f, s.Speed.Z + way.Y * 0.4f);
            l.Bent = Vector2.Zero;
        }
        return false;
    }

    /// <summary>Whether somebody has taken all of it in. What they have no room for runs down their side.</summary>
    private bool Drunk(ref Lump l, ref Vector3 to)
    {
        foreach (ICatches one in Catchers)
        {
            float dx = to.X - one.At.X, dz = to.Z - one.At.Z, off = MathF.Sqrt(dx * dx + dz * dz);
            if (off > one.Wide || to.Y < one.At.Y || to.Y > one.At.Y + one.Tall) continue;
            l.Units -= one.Catch(l.Units, l.Speed);
            if (l.Units == 0) return true;
            Vector2 way = off > 0.05f ? new Vector2(dx, dz) / off : Vector2.UnitX;
            to = new Vector3(one.At.X + way.X * (one.Wide + 0.05f), to.Y, one.At.Z + way.Y * (one.Wide + 0.05f));
            l.Speed = new Vector3(way.X * 0.8f, l.Speed.Y * 0.6f, way.Y * 0.8f);
            l.Bent = Vector2.Zero;
        }
        return false;
    }

    internal void Mix(Action<ulong> mix)
    {
        if (All.Count == 0 && LostUnits == 0) return;
        foreach (Lump l in All)
        {
            foreach (float v in (ReadOnlySpan<float>)[l.At.X, l.At.Y, l.At.Z, l.Speed.X, l.Speed.Y, l.Speed.Z, l.Radius, l.Age]) mix(BitConverter.SingleToUInt32Bits(v));
            mix((ulong)l.Units);
            if (l.Most > 0f) mix(BitConverter.SingleToUInt32Bits(l.Most));
            if (l.Bent != Vector2.Zero) { mix(BitConverter.SingleToUInt32Bits(l.Bent.X)); mix(BitConverter.SingleToUInt32Bits(l.Bent.Y)); }
        }
        mix((ulong)LostUnits);
    }
}
