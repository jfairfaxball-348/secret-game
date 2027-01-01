using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Saving;

namespace SecretGame.Core.Play;

/// <summary>A place whose ground has to stay as it is, and so far around it. Farther away it may only be changed little by little, so that nobody finds themselves on a pillar.</summary>
public readonly record struct Spare(Vector2 At, float Ground, float Radius);

/// <summary>The first four belong to the four ways of life, in the same order. Then what the many make where the fluid stands, what is left for somebody who has no place for anything else, and where
/// everybody lives on a land that it all runs through.</summary>
public enum Shape { Basin, Race, Beds, Hill, Mirror, Yard, Hollow }

/// <summary>
/// What a household makes of the ground it lives on while nobody is there. Each of the four ways of life has a figure of its own: a round well with steps, a race cut into the bed of a stream, beds and
/// ditches in the shallows, and a hill with steps.
///
/// What becomes of the land between them depends on how much comes down on it. Where that is little the ground is firm. Everybody lives on a mound in the end, high enough to look out over the land, and
/// lays beds in all the shallows within reach, until there is hardly more than ditches left of them. So it gets high and dry. Where much comes down it is soaked, and nothing that is heaped up stays there.
/// If it stands, whoever lives by that makes a level field around them, with a film of it on top, and keeps only an island for themselves. The many need no island. If it all runs through, everybody goes
/// after it: they dig themselves a hollow with a cut that leads over the edge, until they live lower down than the land around them.
///
/// A figure is planned once, goes by heights that are written down then, and is laid bit by bit. All of it is the ground that was there, moved from one place to another.
/// </summary>
public sealed class Groundwork
{
    /// <summary>How high above the fluid they want the ground that they live on.</summary>
    private const float Dry = 0.35f;
    /// <summary>A well: how wide it is, how many steps lead down into it, how high and wide each of them is, and how far the level ground around it may reach.</summary>
    private const float Well = 3.8f, Down = 0.85f, Tier = 0.6f, Around = 7.5f;
    private const int Tiers = 5;
    /// <summary>The mound under a home: how high it gets, at least and at most, and how far above the middle height of the land they want to stand on it.</summary>
    private const float Least = 1.6f, Most = 5.5f, Above = 1f;
    /// <summary>How wide it is on top, how steep it is, how much it falls off on top, so that nothing stays there, and how wide and deep the ditch around it is that gives what is missing.</summary>
    private const float Yard = 1.4f, Steep = 1.3f, Round = 0.12f, Moat = 3.5f, Dips = 1.5f;
    /// <summary>A hill: how many steps it has, how high each of them is, how wide the topmost is, and by how much the next one below is wider.</summary>
    private const int Steps = 4;
    private const float Step = 0.9f, Top = 1.7f, Tread = 0.75f, Foothill = Top + (Steps - 1) * Tread;
    /// <summary>
    /// A race: half of its width and how deep it is cut, at least and for every m²/s of the stream there, and up to how much of that counts. Then how far on either side of it what was dug may lie, and how
    /// long it may be, upstream and downstream of where it begins.
    /// </summary>
    private const float Race = 0.7f, Wider = 0.35f, Cut = 1f, Deeper = 0.6f, Strong = 2.5f, Banks = 6f, Upstream = 5f, Downstream = 30f;
    /// <summary>
    /// A hollow: how far below the middle height of the land whoever lives there wants to be, how deep it can get at most, and for how much less than that nobody digs. Then how wide the ditch around their
    /// yard is and how deep, how steep it is all around and where a way leads up, half of the width of the cut that leads out of it, at least, and how close to another of these it ends in that. It is as deep
    /// as it is to be before all of it is done, so that there is time left to keep it dry. Last how far it may be to where the fluid runs off.
    /// </summary>
    private const float Under = 2f, Deepest = 7.5f, Worth = 0.7f, Ring = 0.9f, Drain = 1f, Wall = 1.8f, Ramp = 0.75f, Gap = 1.1f, Meets = 1.4f, Soon = 0.85f;
    private const int Leads = 28;
    /// <summary>Whoever stands in so much fluid there does something about it.</summary>
    internal const float Wet = 0.15f;
    /// <summary>A field under a film of fluid: how deep that is, how far it can reach, and up to which height above it and depth below it the ground is made level. First for the many, then for all others.</summary>
    private const float Film = 0.15f, Far = 19f, High = 4.2f, Terrace = 2.4f, Farther = 11f, Higher = 2.2f, Lower = 1.3f;
    /// <summary>The island in it that a household lives on: how wide, and how far it runs out for every metre that it goes down.</summary>
    private const float Isle = 1.5f, Shore = 1.1f;
    /// <summary>Beds: how far they reach from the middle, how far from the middle of one to the next, across and along, how wide the ditch between them is, how deep, and how high they are above the fluid.</summary>
    private const float Plot = 7.6f, Row = 3.4f, Long = 6.5f, Ditch = 0.9f, Dug = 2.2f, Bed = 0.18f;
    /// <summary>And on firm ground, where everybody lays them: how far they can reach, and up to which height above the fluid and depth below it.</summary>
    private const float Widest = 14f, Hump = 1.4f, Drop = 1.2f;
    private const int Rays = 32, MostWay = 80;

    public Shape Kind { get; private set; }
    /// <summary>Where they live, and how high the ground was there.</summary>
    public Vector3 Home { get; private set; }
    /// <summary>Its middle, and the height that all others in it are counted from: where the fluid stood, or the ground that somebody lives on.</summary>
    public Vector2 At { get; private set; }
    public float Level { get; private set; }
    /// <summary>How high the fluid stood that they live by when this was planned.</summary>
    public float Fluid { get; private set; }
    /// <summary>Which way the beds run, all over the land. Of a race or a hollow, half of the width of the cut and how deep it is.</summary>
    public Vector2 Along { get; private set; }
    /// <summary>Where a race runs and how high its bed lies there, from its upper end on, or the cut out of a hollow, from where they live. Of anything else, how far the land around may be changed in each
    /// direction, in X, if it is to be.</summary>
    public Vector3[] Way { get; private set; } = [];
    /// <summary>The middle of that, and how high the fluid stands there. Of a hollow, where they live and how high that is to be in the end.</summary>
    public Vector3 Pond { get; private set; }
    /// <summary>Whether beds are laid there, or else it is a field under a film.</summary>
    public bool Tills { get; private set; }
    /// <summary>How high the mound is to be that they live on.</summary>
    public float Rise { get; private set; }
    /// <summary>How much of it there is, 0 to 1.</summary>
    public float Laid { get; private set; }
    /// <summary>And how much of the mound. That becomes less again where the ground gets soaked.</summary>
    public float Heaped { get; private set; }
    /// <summary>And how much of the field or of the beds around, if that is not all that there is.</summary>
    public float Spread { get; private set; }
    private bool Field => Kind is not Shape.Race and not Shape.Hollow && Way.Length > 0;

    /// <summary>How far the mound reaches from where they live, without the ditch.</summary>
    private float Foot => Yard + Rise / Steep;

    /// <summary>How far it reaches from its middle.</summary>
    public float Reach => MathF.Max(Rise > 0f ? MathF.Max(MathF.Abs(Home.X - At.X), MathF.Abs(Home.Z - At.Y)) + Foot + Moat : 0f,
        MathF.Max(Field ? MathF.Max(MathF.Abs(Pond.X - At.X), MathF.Abs(Pond.Z - At.Y)) + Way.Max(p => p.X) + 0.5f : 0f, Kind switch
        {
            Shape.Basin => Around, Shape.Beds => Plot + 0.3f, Shape.Hill => Foothill + Moat, Shape.Mirror or Shape.Yard => 0f,
            // The first place on the way of a hollow is where they live.
            _ => MathF.Max(Way.Max(p => MathF.Max(MathF.Abs(p.X - At.X), MathF.Abs(p.Z - At.Y))) + Banks, Kind == Shape.Hollow ? MathF.Max(MathF.Abs(Home.X - At.X), MathF.Abs(Home.Z - At.Y)) + 2f * Banks : 0f)
        }));

    // ---- where it goes ------------------------------------------------------------------------------------------

    /// <summary>Looks for a place for it. There may be none.</summary>
    public static Groundwork? Of(Land land, House house, IReadOnlyList<House> banks, Soil soil)
    {
        var work = new Groundwork { Kind = house.Shapes(soil), At = house.Home, Along = Vector2.UnitX, Home = new(house.Home.X, land.GroundAt(house.Home.X, house.Home.Y), house.Home.Y) };
        work.Fluid = land.GroundAt(house.Pool.X, house.Pool.Y) + land.DepthAt(house.Pool.X, house.Pool.Y);
        Vector2 off = house.Pool - house.Home;
        if (off.LengthSquared() > 0.01f) work.Along = Vector2.Normalize(off);
        // They build until they can look out over the land.
        if (!house.Sings && work.Kind != Shape.Hill) work.Rise = Math.Clamp(Middle(land) + Above - work.Home.Y, Least, Most);
        bool found = work.Kind switch
        {
            Shape.Basin => work.Basin(land, house, banks),
            Shape.Race => work.Runs(land, house, banks),
            Shape.Beds => work.Beds(land, house),
            Shape.Hill => work.Hill(land, house),
            _ => work.Mirror(land, house, banks, Far, High, Terrace),
        };
        work.Line(banks);
        if (found) return work;
        if (house.Sings) return null;
        (work.Kind, work.At) = (Shape.Yard, house.Home);
        return work;
    }

    /// <summary>The middle height of a land.</summary>
    public static float Middle(Land land)
    {
        double sum = 0;
        int n = 0;
        for (float z = -48f; z <= 48f; z += 3f)
            for (float x = -48f; x <= 48f; x += 3f)
                if (land.Has(x, z)) (sum, n) = (sum + land.GroundAt(x, z), n + 1);
        return n == 0 ? 0f : (float)(sum / n);
    }

    /// <summary>It lies in the fluid that they live by, and they live beside it.</summary>
    private bool Basin(Land land, House house, IReadOnlyList<House> banks)
    {
        Level = land.GroundAt(house.Pool.X, house.Pool.Y) + land.DepthAt(house.Pool.X, house.Pool.Y);
        float least = float.MaxValue;
        for (int k = 0; k < 24; k++)
        {
            Vector2 at = house.Home + House.Direction(k * MathF.Tau / 24f) * (Well + 2.8f);
            if (land.Inside(at.X, at.Y) < Well + 2f || banks.Any(b => b != house && MathF.Min(Vector2.Distance(b.Home, at), Vector2.Distance(b.Pool, at)) < Well + 2f)) continue;
            float cost = 0.1f * Vector2.Distance(house.Pool, at);
            for (int i = 0; i < 24; i++)
            {
                Vector2 p = at + House.Direction(i * 2.39996f) * (Well / 4.9f * MathF.Sqrt(i));
                cost += MathF.Abs(land.GroundAt(p.X, p.Y) - Level + 0.5f) / 24f;
            }
            if (cost < least) (least, At) = (cost, at);
        }
        return least < 2.6f;
    }

    private bool Hill(Land land, House house)
    {
        Level = land.GroundAt(house.Home.X, house.Home.Y);
        return land.Inside(house.Home.X, house.Home.Y) > 3f;
    }

    /// <summary>Beds run the same way all over a land, as the first who laid any began them.</summary>
    private void Line(IReadOnlyList<House> banks)
    {
        if (Kind is Shape.Race or Shape.Hill or Shape.Hollow) return;
        foreach (House b in banks) if (b.Works is { Kind: not Shape.Race and not Shape.Hill } other && other != this && (other.Kind == Shape.Beds || other.Tills)) { Along = other.Along; return; }
    }

    private bool Beds(Land land, House house)
    {
        At = house.Pool;
        Level = land.GroundAt(At.X, At.Y) + land.DepthAt(At.X, At.Y);
        return land.DepthAt(At.X, At.Y) > 0.03f;
    }

    /// <summary>Follows the stream that somebody lives beside, a little way up and then down as far as it goes, over the edge if nobody lives in between.</summary>
    private bool Runs(Land land, House house, IReadOnlyList<House> banks)
    {
        float most = 0f;
        Vector2 from = default;
        for (int k = 0; k < 65; k++)
        {
            Vector2 p = house.Pool + House.Direction(k * 2.39996f) * (k * 0.075f);
            if (!land.Has(p.X, p.Y) || Flow(land, p).Length() is var speed && speed <= 0.3f || speed * land.DepthAt(p.X, p.Y) is var much && much <= most) continue;
            (most, from) = (much, p);
        }
        if (most < 0.02f) return false;
        List<Vector2> way = [from];
        foreach (int sign in (ReadOnlySpan<int>)[-1, 1])
        {
            Vector2 p = from, last = default;
            for (float d = 0f; d < (sign < 0 ? Upstream : Downstream) && way.Count < MostWay; d += 1f)
            {
                Vector2 flow = Flow(land, p);
                // Never into a lake: that is not to run dry.
                if (flow.Length() < (sign < 0 ? 0.5f : 0.1f) || land.DepthAt(p.X, p.Y) < 0.025f) break;
                Vector2 on = Vector2.Normalize(Vector2.Normalize(flow) * sign + 0.6f * last);
                p += on;
                last = on;
                if (banks.Any(b => b != house && !b.Sings && Vector2.Distance(b.Home, p) < 2.8f) || land.Remains.Any(r => Vector2.Distance(new(r.At.X, r.At.Z), p) < 3f)) break;
                if (sign < 0) way.Insert(0, p);
                else way.Add(p);
                if (land.Inside(p.X, p.Y) < 0.3f) break;
            }
        }
        if (way.Count < 6) return false;
        most = MathF.Min(most, Strong);
        Along = new(Race + Wider * most, Cut + Deeper * most);
        At = 0.5f * (new Vector2(way.Min(p => p.X), way.Min(p => p.Y)) + new Vector2(way.Max(p => p.X), way.Max(p => p.Y)));
        Way = new Vector3[way.Count];
        // Fluid does not run uphill. So it goes by what is in its way farther down, and only over an edge can it be cut all the way.
        Vector2 end = way[^1];
        float bed = land.GroundAt(end.X, end.Y) - (land.Inside(end.X, end.Y) < 1.5f ? Along.Y : 0.2f);
        for (int i = way.Count - 1; i >= 0; i--)
        {
            float ground = land.GroundAt(way[i].X, way[i].Y);
            bed = MathF.Max(ground - Along.Y * Math.Clamp(0.12f * i, 0f, 1f), bed + 0.02f);
            Way[i] = new(way[i].X, MathF.Min(bed, ground), way[i].Y);
        }
        Level = Way[0].Y;
        return true;
    }

    /// <summary>
    /// Somebody who lives high up on a land that it all runs through goes down. They look for the way that costs them the least digging: over the edge, or to where it runs off already, or into such a way of
    /// somebody else. If there is none that is low enough, they stay where they are.
    /// </summary>
    internal static Groundwork? Sink(Land land, House house, IReadOnlyList<House> banks, IReadOnlyList<Spare> keeps)
    {
        Vector2 home = house.Home;
        float ground = land.GroundAt(home.X, home.Y), floor = MathF.Max(Middle(land) - Under, ground - Deepest), low = floor - Drain - 0.2f;
        if (ground - floor < Worth) return null;
        // Nobody else is to find themselves on a pillar.
        float Least(Vector2 p)
        {
            float least = float.MinValue;
            foreach (Spare k in keeps) if (k.At != home) least = MathF.Max(least, k.Ground - MathF.Max(Vector2.Distance(k.At, p) - k.Radius, 0f));
            return least;
        }
        const int side = 2 * Leads + 1, start = Leads * side + Leads;
        Vector2 Place(int k) => home + new Vector2(k % side - Leads, k / side - Leads);
        var cost = new float[side * side];
        var back = new int[side * side];
        Array.Fill(cost, float.MaxValue);
        var next = new PriorityQueue<int, float>();
        next.Enqueue(start, cost[start] = 0f);
        float end = float.NaN;
        int last = -1;
        while (float.IsNaN(end) && next.TryDequeue(out int k, out float so))
        {
            if (so > cost[k]) continue;
            Vector2 p = Place(k);
            if (k != start)
            {
                if (land.Inside(p.X, p.Y) < 1f) end = low;
                else if (land.DepthAt(p.X, p.Y) is > 0.04f and var deep && land.GroundAt(p.X, p.Y) is var bottom && bottom + deep < low && Flow(land, p).Length() > 0.3f) end = bottom;
                else foreach (House b in banks) if (b != house && b.Works is { Kind: Shape.Hollow, Laid: > 0f } other) foreach (Vector3 w in other.Way) if (w.Y < low && Vector2.DistanceSquared(new(w.X, w.Z), p) < Meets * Meets) end = w.Y;
                if (!float.IsNaN(end)) { last = k; break; }
            }
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = k % side + dx, z = k / side + dz, n = z * side + x;
                    if (x < 0 || z < 0 || x >= side || z >= side || dx == 0 && dz == 0) continue;
                    Vector2 q = Place(n);
                    if (!land.Has(q.X, q.Y) || Least(q) > low) continue;
                    // Where it runs already there is less to do, and it is led away at the same time.
                    float far = MathF.Sqrt(dx * dx + dz * dz), dig = 0.25f + MathF.Max(land.GroundAt(q.X, q.Y) - low, 0f);
                    if (land.DepthAt(q.X, q.Y) > 0.05f && Flow(land, q).Length() > 0.5f) dig *= 0.6f;
                    if (so + far * dig >= cost[n]) continue;
                    (cost[n], back[n]) = (so + far * dig, k);
                    next.Enqueue(n, cost[n]);
                }
        }
        if (last < 0) return null;
        List<Vector2> way = [];
        for (int k = last; k != start; k = back[k]) way.Insert(0, Place(k));
        way.Insert(0, home);
        if (way.Count is < 3 or > MostWay) return null;
        for (int round = 0; round < 2; round++)
            for (int i = 1; i + 1 < way.Count; i++) way[i] = 0.25f * way[i - 1] + 0.5f * way[i] + 0.25f * way[i + 1];
        var work = new Groundwork { Kind = Shape.Hollow, Home = new(home.X, ground, home.Y), Level = ground, Way = new Vector3[way.Count] };
        float much = 0f, below = float.MinValue;
        for (int i = way.Count - 1; i >= 0; i--)
        {
            // Fluid does not run uphill.
            below = MathF.Max(MathF.Max(low + (MathF.Min(end, low) - low) * i / (way.Count - 1f), Least(way[i])), below + 0.02f);
            work.Way[i] = new(way[i].X, below, way[i].Y);
            much = MathF.Max(much, Flow(land, way[i]).Length() * land.DepthAt(way[i].X, way[i].Y));
        }
        floor = MathF.Max(floor, below + Drain + 0.1f);
        if (ground - floor < Worth) return null;
        work.Fluid = floor;
        work.Pond = new(home.X, floor, home.Y);
        work.Along = new(Gap + Wider * MathF.Min(much, Strong), Cut);
        work.At = 0.5f * (new Vector2(way.Min(p => p.X), way.Min(p => p.Y)) + new Vector2(way.Max(p => p.X), way.Max(p => p.Y)));
        return work;
    }

    /// <summary>
    /// Whoever does not live by what runs looks for room around them as well: for beds where the ground is firm, and for a field where it is soaked and all of that stands. That one stays. Once the fluid in
    /// it stands higher or lower than it did they begin again from there.
    /// </summary>
    internal void Tend(Land land, House house, IReadOnlyList<House> banks, Soil soil)
    {
        if (Kind is Shape.Race or Shape.Hill or Shape.Hollow) return;
        bool tills = Kind != Shape.Mirror && soil.Holds && (Tills || Spread <= 0f);
        if (!Field && !tills && !soil.Stands) return;
        if (Field && tills == Tills && (tills || MathF.Abs(land.GroundAt(house.Pool.X, house.Pool.Y) + land.DepthAt(house.Pool.X, house.Pool.Y) - Pond.Y) < 0.3f)) return;
        var (at, level, pond, way) = (At, Level, Pond, Way);
        bool found = tills ? Mirror(land, house, banks, Widest, Hump, Drop) : Kind == Shape.Mirror ? Mirror(land, house, banks, Far, High, Terrace) : Mirror(land, house, banks, Farther, Higher, Lower);
        if (!found) (Pond, Way) = (pond, way);
        else if (tills != Tills) (Tills, Spread) = (tills, 0f);
        if (!found || Kind != Shape.Mirror) (At, Level) = (at, level);
        if (found && tills) Line(banks);
    }

    /// <summary>
    /// Looks in all directions from where they stand how far the land can be levelled: not up to an edge, nor to a cliff that goes up or down, nor to those who do not belong to them.
    /// </summary>
    private bool Mirror(Land land, House house, IReadOnlyList<House> banks, float reach, float high, float low)
    {
        At = Vector2.Lerp(house.Home, house.Pool, 0.5f);
        float deep = land.DepthAt(house.Pool.X, house.Pool.Y);
        Level = land.GroundAt(house.Pool.X, house.Pool.Y) + deep;
        if (deep < 0.05f) return false;
        Pond = new(At.X, Level, At.Y);
        Span<float> far = stackalloc float[Rays];
        for (int k = 0; k < Rays; k++)
        {
            Vector2 way = House.Direction(k * MathF.Tau / Rays);
            float d = 0.5f;
            for (; d < reach + 2f; d += 0.5f)
            {
                Vector2 p = At + way * d;
                if (land.Inside(p.X, p.Y) < 1.5f) break;
                float ground = land.GroundAt(p.X, p.Y), fluid = land.DepthAt(p.X, p.Y);
                // Their own home stands on an island in it.
                if (ground > Level + high && Vector2.Distance(house.Home, p) > Foot || ground < Level - low && fluid < 0.05f
                    || banks.Any(b => b != house && !b.Sings && (Vector2.Distance(b.Pool, p) < 3.5f || Vector2.Distance(b.Home, p) < 2.5f))) break;
            }
            far[k] = MathF.Max(d - 2f, 0f);
        }
        // No spikes: nowhere farther than a little more than beside it.
        for (int round = 0; round < 2; round++)
            for (int k = 0; k < 2 * Rays; k++) far[k % Rays] = MathF.Min(far[k % Rays], MathF.Min(far[(k + 1) % Rays], far[(k + Rays - 1) % Rays]) + 1.2f);
        Way = new Vector3[Rays];
        float all = 0f;
        for (int k = 0; k < Rays; k++) all += (Way[k] = new(far[k], 0f, 0f)).X;
        return all > 3f * Rays;
    }

    /// <summary>Whether it is still good for what it was made for.</summary>
    internal bool Serves(SeenLand land)
    {
        if (Kind is Shape.Yard or Shape.Hollow) return false;
        if (Kind == Shape.Basin) return land.DepthAt(At.X, At.Y) >= 0.5f;
        if (Kind == Shape.Hill) return land.DepthAt(At.X, At.Y) < 0.1f;
        int wet = 0;
        if (Kind == Shape.Race)
        {
            foreach (Vector3 p in Way) if (land.DepthAt(p.X, p.Z) > 0.04f && land.SpeedAt(p.X, p.Z) > 0.3f) wet++;
            return 3 * wet > Way.Length;
        }
        for (int k = 0; k < 32; k++)
        {
            Vector2 p = At + House.Direction(k * 2.39996f) * (k * 0.18f);
            if (land.DepthAt(p.X, p.Y) > 0.04f) wet++;
        }
        return wet >= 2;
    }

    internal static Vector2 Flow(Land land, Vector2 p)
    {
        FlowGrid g = land.Grid;
        float x = Math.Clamp(land.CellX(p.X), 0f, g.Width - 1f), y = Math.Clamp(land.CellY(p.Y), 0f, g.Height - 1f);
        return new(LandPicture.Smooth(g, g.AlongX, x, y), LandPicture.Smooth(g, g.AlongY, x, y));
    }

    // ---- how it is laid -----------------------------------------------------------------------------------------

    /// <summary>Whether there is anything left to do, if there is to be so much of it on ground as firm as that, and with a mound as high as <paramref name="high"/>.</summary>
    public bool Wants(float ripe, Soil soil, float high) => ripe > Laid || Rise > 0f && MathF.Abs(ripe * high - Heaped) > 0.001f || Kind != Shape.Mirror && Field && ripe * Share(soil) - Spread > 0.001f;

    /// <summary>How much of the land around is to be changed in the end.</summary>
    private float Share(Soil soil) => (Tills ? soil.Holds : soil.Stands) ? Tills ? 1f : 1f - soil.Firm : 0f;

    /// <summary>One piece of the work: how much of it there is to be afterwards, how much of the mound there was before and is to be, how much of the field, and what stays as it is.</summary>
    public readonly record struct Stroke(Groundwork Of, float Laid, float Had, float Heaped, float Spread, Spare[] Keeps)
    {
        /// <summary>Returns how many units were moved. What has slid or been washed away since the last one is put right on the way.</summary>
        public long Do(Land land) => Of.Lay(land, this);
    }

    /// <summary>Gives out the next piece. From then on it counts as done, and whoever steps the land does it before the next step.</summary>
    /// <param name="ripe">How much of it there is to be in the end.</param>
    /// <param name="part">How much of what is missing is done now, 0 to 1, and how much at most, as a share of all of it.</param>
    /// <param name="soil">What the ground is like there.</param>
    /// <param name="high">And how much of a mound can stand on it. Where it is soaked nobody can heap up anything high.</param>
    public Stroke Next(float ripe, float part, float most, Soil soil, float high, IEnumerable<Spare> keeps)
    {
        float had = Heaped;
        Laid += MathF.Min(MathF.Max(ripe - Laid, 0f) * part, most);
        if (Rise > 0f) Heaped = Math.Clamp(Heaped + Math.Clamp((ripe * high - Heaped) * part, -most, most), 0f, 1f);
        // What has been made level stays so, even if the ground gets firm again.
        if (Kind == Shape.Mirror) Spread = Laid;
        else if (Field) Spread = Math.Clamp(Spread + MathF.Min(MathF.Max(ripe * Share(soil) - Spread, 0f) * part, most), 0f, 1f);
        return Again(keeps, had);
    }

    /// <summary>All that there is of it so far once more, and put right where that is needed.</summary>
    public Stroke Again(IEnumerable<Spare> keeps) => Again(keeps, Heaped);

    private Stroke Again(IEnumerable<Spare> keeps, float had)
    {
        float reach = Reach;
        return new(this, Laid, had, Heaped, Spread, [.. keeps.Where(k => MathF.Max(MathF.Abs(k.At.X - At.X), MathF.Abs(k.At.Y - At.Y)) < reach + k.Radius + 3f)]);
    }

    private long Lay(Land land, Stroke now)
    {
        var (_, laid, had, heaped, spread, near) = now;
        var reach = new Vector2(Reach);
        float yard = Kind == Shape.Hollow ? Stoop(land, laid) : 0f;
        if (Kind is Shape.Race or Shape.Hollow) Bound();
        return land.Lay(At - reach, At + reach, spot =>
        {
            // Nobody cuts an edge, except for a stream that goes over it.
            if (Kind is not Shape.Race and not Shape.Hollow && spot.Inside < 1.2f) return spot.As;
            bool floods = spread > 0f && !Tills;
            Ask wish = Kind switch { Shape.Basin => Basin(spot, laid, floods), Shape.Race => Runs(spot, laid), Shape.Beds when !floods => Beds(spot, laid), Shape.Hill => Hill(spot, laid), Shape.Hollow => Hollow(spot, laid, yard), _ => spot.As };
            if (MathF.Max(had, heaped) > 0f)
            {
                // What they dig out becomes the mound that they live on. What is missing comes out of a ditch around it, and if there is still too little it is lower everywhere.
                float far = Vector2.Distance(new(Home.X, Home.Z), new(spot.X, spot.Z)), mound = Home.Y + Rise * heaped - Steep * MathF.Max(far - Yard, 0f) - Round * far;
                if (had > heaped)
                {
                    // It runs out into the ditch, and down whatever slope it stood on. The rest is washed away. What was there before is higher than it is, or lies under it.
                    if (far < Foot && spot.Ground > mound && spot.Ground < mound + Rise * (had - heaped) + 0.3f) wish = Ask.To(mound);
                    else if (wish == spot.As && far < Foot + Moat && spot.Ground < Home.Y - 0.1f) wish = new(spot.Ground, spot.Ground, MathF.Min(Home.Y, spot.Ground + Dips));
                }
                else if (mound > spot.Ground - 0.4f) wish = Ask.To(MathF.Max(mound, spot.Ground), -1f);
                else if (wish == spot.As && far > Foot + 0.5f) wish = Gives(spot, far - Foot);
            }
            // As long as they still heap up more, the field keeps off from that.
            if (floods && (heaped <= had || heaped <= 0f || Vector2.Distance(new(Home.X, Home.Z), new(spot.X, spot.Z)) > Foot + Moat)) wish = Mirror(spot, wish, spread);
            else if (spread > 0f && Tills && wish == spot.As) wish = Till(spot, spread);
            if (wish == spot.As) return wish;
            foreach (Spare keep in near)
            {
                float off = MathF.Max(Vector2.Distance(keep.At, new(spot.X, spot.Z)) - keep.Radius, 0f), least = MathF.Min(keep.Ground - off, spot.Ground), most = MathF.Max(keep.Ground + off, spot.Ground);
                wish = new(Math.Clamp(wish.Height, least, most), MathF.Max(wish.Low, least), MathF.Min(wish.High, most), wish.Rank);
            }
            return wish;
        }, over: Kind is Shape.Race or Shape.Hollow || had > heaped);
    }

    /// <summary>How low they live by now. They follow the cut down, and stay above whatever runs in it.</summary>
    private float Stoop(Land land, float laid)
    {
        float yard = Pond.Y + Left(laid);
        // And if they ever stand in it they step up again.
        if (land.DepthAt(Home.X, Home.Z) is > Wet and var wet) yard = MathF.Max(yard, land.GroundAt(Home.X, Home.Z) + wet + 0.1f);
        for (int i = 2; i < Math.Min(6, Way.Length); i++)
            if (land.DepthAt(Way[i].X, Way[i].Z) is > 0.1f and var deep) yard = MathF.Max(yard, land.GroundAt(Way[i].X, Way[i].Z) + deep + 0.5f * Dry);
        return MathF.Min(yard, Home.Y);
    }

    /// <summary>How much higher than in the end all of it still is.</summary>
    private float Left(float laid) => MathF.Max(1f - laid / Soon, 0f) * (Home.Y - Pond.Y);

    private Ask Hollow(in Spot s, float laid, float yard)
    {
        var p = new Vector2(s.X, s.Z);
        Vector2 home = new(Home.X, Home.Z), off = p - home;
        float far = off.Length(), up = Left(laid);
        var (aside, bed, _) = Beside(p);
        // They live on a low step with a ditch around it, which runs out into the cut. On the other side a way leads up.
        float cut = bed + up + 2.2f * MathF.Max(aside - Along.X, 0f), steep = Wall;
        if (far > 0.1f)
        {
            Vector3 on = Way[Math.Min(3, Way.Length - 1)];
            float behind = -Vector2.Dot(off / far, Vector2.Normalize(new Vector2(on.X, on.Z) - home + new Vector2(1e-4f, 0f)));
            steep += (Ramp - Wall) * Math.Clamp((behind - 0.75f) / 0.17f, 0f, 1f);
        }
        float pit = far < Yard + 0.5f * Ring ? yard : yard - Drain + steep * MathF.Max(far - Yard - Ring, 0f);
        float slope = MathF.Max(MathF.Min(cut, pit), yard - 1.3f * MathF.Max(far - Yard, 0f) - (far < Yard + 2f ? 0f : 99f));
        if (slope < s.Ground || far < Yard) return Ask.To(slope, -1f);
        if (aside < Along.X + 1.2f || far < Yard + Ring + 0.5f) return s.As;
        // What they dig out there fills whatever is low around them, and beside the cut.
        float heap = Home.Y + 0.8f - 0.2f * far;
        if (aside < Banks) heap = MathF.Max(heap, bed + up + Along.Y + 1f - 0.5f * (aside - Along.X - 1.2f));
        return new(s.Ground, s.Ground, MathF.Min(slope, heap));
    }

    private Ask Basin(in Spot s, float laid, bool floods)
    {
        float far = Vector2.Distance(new(s.X, s.Z), At);
        if (far < Well)
        {
            // Steps lead down into it all around. The lowest comes last. If the mound needs more, it comes from there.
            int step = Math.Min(1 + (int)((Well - far) / Tier), Tiers);
            float floor = MathF.Min(s.Ground, Level + Dry - Down * MathF.Min(step, Tiers * laid));
            return new(floor, step >= Tiers - 1 ? floor - 1.5f : floor, floor);
        }
        // Whatever is not needed for a mound becomes dry ground beside it, as far as it goes.
        if (far > Around || floods || s.Speed > 0.7f && s.Depth > 0.1f || s.Ground < Level - 1.1f) return s.As;
        return Ask.To(MathF.Max(s.Ground, Level + Dry), far);
    }

    private Ask Hill(in Spot s, float laid)
    {
        float far = Vector2.Distance(new(s.X, s.Z), At);
        if (far < Foothill)
        {
            int step = Steps - (int)MathF.Ceiling(MathF.Max(far - Top, 0f) / Tread);
            return Ask.To(MathF.Max(s.Ground, Level + Step * MathF.Min(step, Steps * laid)), far);
        }
        return far < Foothill + 0.5f ? s.As : Gives(s, far - Foothill);
    }

    /// <summary>What can be dug around whatever is heaped up, so far from its foot.</summary>
    private Ask Gives(in Spot s, float off) => off < Moat ? new(s.Ground, MathF.Min(s.Ground, MathF.Max(s.Ground - Dips, Home.Y - 2f)), s.Ground) : s.As;

    private Ask Beds(in Spot s, float laid)
    {
        float far = Vector2.Distance(new(s.X, s.Z), At);
        // They begin where they stand, and go on outwards.
        return far > Plot * laid ? s.As : Beds(s, Level, far);
    }

    private Ask Till(in Spot s, float spread)
    {
        var p = new Vector2(s.X, s.Z);
        if (Kind == Shape.Basin && Vector2.Distance(p, At) < Well) return s.As;
        return Room(p, out float far) is var most && far > MathF.Min(most, 2f + (Widest - 2f) * spread) ? s.As : Beds(s, Pond.Y, far);
    }

    /// <summary>All beds on a land lie in the same rows, whoever lays them. Whatever is dry already stays as it is, and a stream goes on through them.</summary>
    private Ask Beds(in Spot s, float level, float rank)
    {
        if (s.Depth < 0.03f || s.Speed > 0.3f) return s.As;
        float u = s.X * Along.X + s.Z * Along.Y, v = s.X * Along.Y - s.Z * Along.X, row = MathF.Round(v / Row);
        v -= row * Row;
        if (row % 2f != 0f) u += 0.5f * Long;
        u -= MathF.Round(u / Long) * Long;
        float edge = MathF.Max(MathF.Abs(v) - 0.5f * Row, MathF.Abs(u) - 0.5f * Long) + 0.5f * Ditch;
        if (edge < 0f) return s.Depth < 1f ? Ask.To(s.Surface + Bed, rank) : s.As;
        float floor = MathF.Min(s.Ground, level - 0.9f);
        return new(floor, MathF.Min(floor, level - Dug), floor);
    }

    /// <summary>At most so many things grow on what one household has laid.</summary>
    public const int Grown = 84;
    /// <summary>How high their beds lie, and how far out something grows on them.</summary>
    public float Tilled => (Tills ? Pond.Y : Level) + Bed;
    public float Sown => Kind == Shape.Beds ? Plot * Laid : Tills && Field && Spread > 0f ? 2f + (Widest - 2f) * Spread : 0f;

    /// <summary>Whether anything grows there: on a bed, or on the dry ground beside it, and not in a ditch.</summary>
    public bool Bears(float ground, float depth) => depth < Sodden && ground - Tilled is > -0.5f and < 1.8f;
    /// <summary>Nothing grows in fluid as deep as that.</summary>
    public const float Sodden = 0.24f;

    /// <summary>
    /// What grows on their beds, for the eye only: where it stands, and in Y how big it is by now, 0 to 1. It stands in two lines on each bed, and in one where they have beds all around them. What was
    /// planted last is farthest out and smallest.
    /// </summary>
    /// <returns>How many there are.</returns>
    public int Grows(Span<Vector3> places)
    {
        bool beds = Kind == Shape.Beds;
        float most = Sown, apart = beds ? 1.15f : 1.9f;
        if (most < 2.1f) return 0;
        Vector2 middle = beds ? At : new(Pond.X, Pond.Z);
        float u0 = Vector2.Dot(middle, Along), v0 = middle.X * Along.Y - middle.Y * Along.X;
        int many = 0, each = beds ? 5 : 3;
        for (int row = (int)MathF.Ceiling((v0 - most) / Row - 0.5f); row * Row < v0 + most + 0.5f * Row; row++)
            for (int bed = (int)MathF.Floor((u0 - most) / Long); bed * Long < u0 + most + Long; bed++)
                for (int k = 0; k < (beds ? 2 * each : each); k++)
                {
                    float u = (bed - (row % 2 != 0 ? 0.5f : 0f)) * Long + (k % each - 0.5f * (each - 1)) * apart, v = row * Row + (beds ? k < each ? -0.62f : 0.62f : 0f);
                    var p = new Vector2(u * Along.X + v * Along.Y, u * Along.Y - v * Along.X);
                    float end = most, far = beds ? Vector2.Distance(p, At) : 0f;
                    if (!beds) end = MathF.Min(most, Room(p, out far));
                    if (far > end - 0.3f || Kind == Shape.Basin && Vector2.Distance(p, At) < Well) continue;
                    if (many == places.Length) return many;
                    places[many++] = new(p.X, Math.Clamp(0.25f + (end - far) / 4f, 0f, 1f), p.Y);
                }
        return many;
    }

    /// <summary>How far the land around may be changed in the direction of a place, and how far away from the middle of it that is.</summary>
    private float Room(Vector2 p, out float far)
    {
        Vector2 off = p - new Vector2(Pond.X, Pond.Z);
        far = off.Length();
        float turn = MathF.Atan2(off.X, off.Y) / MathF.Tau * Rays;
        int k = (int)MathF.Floor(turn);
        float share = turn - k;
        return Way[(k + 2 * Rays) % Rays].X * (1f - share) + Way[(k + 1 + 2 * Rays) % Rays].X * share;
    }

    private Ask Runs(in Spot s, float laid)
    {
        var p = new Vector2(s.X, s.Z);
        var (aside, bed, along) = Beside(p);
        // From below upwards, so that it all begins to run when the last piece gives way.
        if (along < (1f - laid) * (Way.Length - 1)) return s.As;
        float slope = bed + 2.2f * MathF.Max(aside - Along.X, 0f);
        if (slope < s.Ground && aside < Along.X + 1.6f) return Ask.To(slope);
        // What is dug out there keeps it in its bed.
        return aside < Along.X + 1.2f ? s.As : new(s.Ground, s.Ground, MathF.Min(slope, bed + Along.Y + 1f - 0.5f * (aside - Along.X - 1.2f)));
    }

    /// <summary>The corners of a square around every few pieces of the way, with its banks. Most places are outside of nearly all of them, and need not be measured against what is inside.</summary>
    private Vector4[] _round = [];
    private const int Few = 6;

    private void Bound()
    {
        int many = (Way.Length + Few - 2) / Few;
        if (_round.Length < many) _round = new Vector4[many];
        for (int k = 0; k < many; k++)
        {
            Vector2 low = new(float.MaxValue), high = new(float.MinValue);
            for (int i = k * Few; i <= (k + 1) * Few && i < Way.Length; i++) (low, high) = (Vector2.Min(low, new(Way[i].X, Way[i].Z)), Vector2.Max(high, new(Way[i].X, Way[i].Z)));
            _round[k] = new Vector4(low - new Vector2(Banks + 0.01f), high.X + Banks + 0.01f, high.Y + Banks + 0.01f);
        }
    }

    /// <summary>How far a place is from the way, if it is not farther than the banks are wide, how high the bed is there, and how far along.</summary>
    private (float Aside, float Bed, float Along) Beside(Vector2 p)
    {
        float near = Banks * Banks, bed = 999f, along = -1f;
        for (int k = 0; k * Few < Way.Length - 1; k++)
        {
            Vector4 round = _round[k];
            if (p.X < round.X || p.Y < round.Y || p.X > round.Z || p.Y > round.W) continue;
            for (int i = k * Few; i < (k + 1) * Few && i + 1 < Way.Length; i++)
            {
                Vector2 a = new(Way[i].X, Way[i].Z), b = new(Way[i + 1].X, Way[i + 1].Z), ab = b - a;
                float t = Math.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0f, 1f), far = Vector2.DistanceSquared(p, a + ab * t);
                if (far < near) (near, bed, along) = (far, Way[i].Y + (Way[i + 1].Y - Way[i].Y) * t, i + t);
            }
        }
        return (MathF.Sqrt(near), bed, along);
    }

    /// <param name="other">What it would be without the field.</param>
    private Ask Mirror(in Spot s, in Ask other, float spread)
    {
        var p = new Vector2(s.X, s.Z);
        // A well in it stays a well.
        if (Kind == Shape.Basin && Vector2.Distance(p, At) < Well) return other;
        float level = Pond.Y, floor = level - Film;
        if (Kind != Shape.Mirror && level + Dry - MathF.Max(Vector2.Distance(p, new(Home.X, Home.Z)) - Isle, 0f) / Shore is var isle && isle > floor) return Ask.To(isle, -1f);
        // It grows outwards from where they stand.
        float most = MathF.Min(Room(p, out float far), 2f + ((Kind == Shape.Mirror ? Far : Farther) - 2f) * spread);
        if (far > most || s.Ground > level + High + MathF.Max(Rise, 0f)) return other;
        if (s.Ground > floor) return new(floor, s.Depth > 0.05f ? floor - 1f : floor, floor);
        // Downhill they build a terrace, with an edge that is only just high enough to hold it. Where the fluid is deep enough there is no need for that.
        if (s.Surface < floor) return Ask.To(far > most - 1.2f ? level + 0.05f : floor, far);
        return far > most - 1.2f ? s.As : new(s.Ground, s.Ground - 1f, floor - 0.1f);
    }

    internal static Groundwork Keep(Fields s, Groundwork? w)
    {
        var k = w ?? new Groundwork();
        k.Kind = s.Value(k.Kind);
        k.At = s.Value(k.At);
        k.Level = s.Value(k.Level);
        k.Home = s.Value(k.Home);
        k.Fluid = s.Value(k.Fluid);
        k.Along = s.Value(k.Along);
        k.Rise = s.Value(k.Rise);
        k.Laid = s.Value(k.Laid);
        k.Heaped = s.Value(k.Heaped);
        k.Spread = s.Value(k.Spread);
        k.Pond = s.Value(k.Pond);
        k.Tills = s.Value(k.Tills);
        int n = s.Count(k.Way.Length, MostWay + 1);
        if (s.Reading) k.Way = new Vector3[n];
        s.Vectors(k.Way);
        bool whole = k.Kind switch { Shape.Race or Shape.Hollow => n > 1, Shape.Mirror => n == Rays, _ => n is 0 or Rays };
        if (!Enum.IsDefined(k.Kind) || !(k.Laid is >= 0f and <= 1f) || !(k.Heaped is >= 0f and <= 1f) || !(k.Spread is >= 0f and <= 1f) || !(k.Rise is >= 0f and <= Most) || !whole)
            throw new InvalidDataException("Bad groundwork.");
        return k;
    }
}
