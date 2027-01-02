using System.Numerics;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>Something that stands or hangs somewhere at the beginning. See <see cref="Flow.Sinker"/>.</summary>
internal readonly record struct Thing(Vector2 At, float Radius, float Tall, float Holds, float Full, float Turn)
{
    public static Thing Small(Vector2 at, float full, float turn) => new(at, 1.1f, 1.5f, 10f, full, turn);
    public static Thing Middle(Vector2 at, float full, float turn) => new(at, 1.6f, 2.2f, 24f, full, turn);
    public static Thing Large(Vector2 at, float full, float turn) => new(at, 2.4f, 3.2f, 60f, full, turn);
}

/// <summary>A machine that was put somewhere, and how far around its middle it reaches.</summary>
/// <param name="Size">Of whatever is round in it, in metres.</param>
/// <param name="First">The number of the first thing that belongs to it, and how many do.</param>
/// <param name="To">A second place that matters for it: where its gate is, or where its line hangs.</param>
public readonly record struct Placed(Work Work, Vector2 At, float Radius, float Size, int First, int Count, Vector2 To);

/// <summary>
/// Presses small machines into a land, each where there is room for it. They are the ones that worked on the <see cref="Flow.ToyLand"/>, made so that they fit into other places.
/// Each looks for its place in many tries, does what it needs to the ground, and says what has to stand there.
/// </summary>
internal sealed partial class Works(Canvas canvas, Rng rng, uint noise)
{
    public readonly List<Placed> All = [];
    public readonly List<Thing> Things = [];
    /// <summary>Two that hang from one line: the first of them, how high above the ground its middle is, and how much higher the first one hangs.</summary>
    public readonly List<(int First, float Above, float Higher)> Pairs = [];
    /// <summary>What they add to the places that nobody has to reach on foot.</summary>
    public readonly List<(Vector2 At, float Radius)> Aloft = [];
    private Rng _rng = rng;
    /// <summary>By how much more uneven and steep a place may be than one would like.</summary>
    private float _modest = 1f;

    /// <summary>The ground about a place: how high it is, how steep and which way down, how far it is from being level apart from that.</summary>
    private readonly record struct Site(float High, Vector2 Down, float Steep, float Uneven);

    /// <summary>Puts some of these onto the land, in any order, until there are enough or nothing fits any more.</summary>
    public void Fill(Work[] fits, int many)
    {
        Work[] order = [.. fits];
        for (int i = order.Length - 1; i > 0; i--)
        {
            int other = _rng.Next(i + 1);
            (order[i], order[other]) = (order[other], order[i]);
        }
        // Two of those that need much room come first, or the small ones would take it from them everywhere.
        Work[] large = [.. order.Where(w => w is Work.Tank or Work.Plug or Work.Winding or Work.Basins or Work.Mesa or Work.Held).Distinct().Take(2)];
        order = [.. large, .. order.Where(w => !large.Contains(w))];
        int made = 0;
        // Whoever finds no room at first may be content with less level ground, for they make it level where they stand.
        for (_modest = 1f; _modest < 2.1f && made < many; _modest += 0.5f)
            foreach (Work work in order)
            {
                if (made >= many || _modest > 1f && made >= Math.Min(many, 3)) break;
                // Two of one kind only if they are small.
                if (All.Count(p => p.Work == work) < (work is Work.Needle or Work.Lifts ? 2 : 1) && Put(work)) made++;
            }
    }

    private bool Put(Work work) => work switch
    {
        Work.Tank => Sized(7.5f, 5f, 6.8f, 0.3f, 3.2f, Tank),
        Work.Plug => Sized(9f, 6f, 4.2f, 0.2f, 2.6f, Plug),
        Work.Mesa => Sized(6.5f, 4.2f, 8.6f, 0.3f, 3.5f, Mesa),
        Work.Scales => _rng.Chance(0.5f) && Wall(true) || Sized(7f, 4.6f, 7.4f, 0.3f, 3.5f, Scales) || Wall(true),
        Work.Needle => Sized(1.75f, 1.75f, 4.5f, 0.45f, 1.8f, Needle),
        Work.Sand => Sized(9f, 4.2f, 2.4f, 0.3f, 2.6f, Sand),
        Work.Winding => Sized(1f, 1f, 14f, 0.16f, 2.4f, Winding),
        Work.Basins => Basins(),
        Work.Stopper => Stopper(),
        Work.Lifts => Lifts(),
        Work.Held => Held(),
        _ => Rafts(),
    };

    /// <summary>Looks for room, first for a large one and then for smaller ones.</summary>
    private bool Sized(float largest, float smallest, float more, float steepest, float unevenMost, Action<Vector2, float, Site> press, float steepAtLeast = 0f)
    {
        for (float size = largest; size >= smallest - 0.01f; size -= MathF.Max(0.2f * (largest - smallest), 0.5f))
            if (Find(size + more, steepest, unevenMost, steepAtLeast) is var (at, site))
            {
                press(at, size, site);
                return true;
            }
        return false;
    }

    private (Vector2, Site)? Find(float radius, float steepest, float unevenMost, float steepAtLeast = 0f)
    {
        (Vector2, Site)? best = null;
        float most = float.MinValue;
        for (int tries = 0; tries < 900; tries++)
        {
            var at = new Vector2(_rng.Range(-46f, 46f), _rng.Range(-46f, 46f));
            float luck = _rng.NextFloat();
            if (canvas.Brink.At(at.X, at.Y) < radius + 0.8f || !Free(at, radius)) continue;
            if (Look(at, radius) is not { } site || site.Steep > steepest * _modest || site.Steep < steepAtLeast || site.Uneven > unevenMost * _modest) continue;
            float score = luck - 1.2f * site.Steep / steepest - site.Uneven / unevenMost;
            if (score > most) (most, best) = (score, (at, site));
        }
        return best;
    }

    /// <summary>Whether a circle meets no other machine.</summary>
    private bool Free(Vector2 at, float radius)
    {
        foreach (Placed other in All) if (Vector2.Distance(other.At, at) < other.Radius + radius + 1.5f) return false;
        return true;
    }

    /// <summary>What the ground is like within a circle, or nothing if fluid stands or runs there.</summary>
    private Site? Look(Vector2 at, float radius, bool wet = false)
    {
        const int rings = 3, spokes = 10;
        Span<float> highs = stackalloc float[rings * spokes + 1];
        Span<Vector2> offs = stackalloc Vector2[rings * spokes + 1];
        float sum = 0f, sx = 0f, sz = 0f, sxx = 0f;
        for (int n = 0; n < highs.Length; n++)
        {
            float angle = (n % spokes + 0.5f * (n / spokes)) * MathF.Tau / spokes, away = n == highs.Length - 1 ? 0f : radius * (n / spokes + 1) / rings;
            offs[n] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * away;
            int i = Canvas.At(at + offs[n]);
            if (!canvas.Is(i) || !wet && (canvas.River[i] < 1.2f || canvas.Level[i] > canvas.High[i])) return null;
            highs[n] = canvas.High[i];
            sum += highs[n];
        }
        float mean = sum / highs.Length;
        for (int n = 0; n < highs.Length; n++)
        {
            sx += offs[n].X * (highs[n] - mean);
            sz += offs[n].Y * (highs[n] - mean);
            sxx += 0.5f * offs[n].LengthSquared();
        }
        var up = new Vector2(sx / sxx, sz / sxx);
        float uneven = 0f;
        for (int n = 0; n < highs.Length; n++) uneven = MathF.Max(uneven, MathF.Abs(highs[n] - mean - Vector2.Dot(up, offs[n])));
        return new Site(mean, up.LengthSquared() > 1e-8f ? -Vector2.Normalize(up) : Vector2.UnitX, up.Length(), uneven);
    }

    private void Note(Work work, Vector2 at, float radius, float size, int first, Vector2? to = null) => All.Add(new Placed(work, at, radius, size, first, Things.Count - first, to ?? at));
    private float Turn() => _rng.Range(0f, MathF.Tau);
    private static Vector2 Way(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
    private static Vector2 Aside(Vector2 way) => new(-way.Y, way.X);

    /// <summary>Lets whatever runs out of a machine find its way to a river or over an edge, in a small bed of its own.</summary>
    private void Drain(Vector2 from, float clear, float wide, float deep, float full, float? sill = null, float falls = 0.012f)
    {
        List<Vector2> way = canvas.Down(from, clear);
        if (way.Count >= 2) canvas.Brim(canvas.Carve(way, wide, deep, 1f, full, 0f, noise + 77, sill, falls).Line, 2.5f);
    }

    // ---- the machines ----------------------------------------------------------------------------------

    /// <summary>How wide the gap of a gate is on either side of its middle.</summary>
    private const float Gap = 1.3f;

    private void Tank(Vector2 at, float size, Site site)
    {
        float floor = site.High + 0.3f + 0.35f * site.Steep * size, level = floor + 2.85f, top = floor + 4.2f;
        // The gate looks to where the ground goes down.
        List<Vector2> down = canvas.Down(at, size + 8f);
        Vector2 way = Vector2.Normalize(down[Math.Min(down.Count - 1, 3)] - at + 1e-3f * site.Down);
        canvas.Around(at, size + 9f, (i, x, z, away) =>
        {
            float r = away + 0.8f * Rough(x, z, 6f, noise + 1, 2), crest = top + 0.35f * Rough(x, z, 3f, noise + 2, 2);
            float inner = floor + (crest - floor) * Ease(size - 1.7f, size + 0.4f, r);
            canvas.High[i] = r < size + 0.8f ? inner : MathF.Max(canvas.High[i], crest - 1.05f * MathF.Max(r - size - 1.9f, 0f));
        });
        Vector2 gate = at + way * (size + 1.1f), aside = Aside(way);
        canvas.Around(gate, 9f, (i, x, z, _) =>
        {
            float beyond = (x - gate.X) * way.X + (z - gate.Y) * way.Y, off = MathF.Abs((x - gate.X) * aside.X + (z - gate.Y) * aside.Y), rough = Rough(x, z, 2.2f, noise + 3, 2);
            if (MathF.Abs(beyond) > 5f || off > 6f) return;
            if (off < Gap + 0.2f && beyond > -2.6f) canvas.High[i] = MathF.Min(canvas.High[i], floor);
            canvas.High[i] = MathF.Max(canvas.High[i], MathF.Min(top + 0.3f * rough - 2.6f * MathF.Max(MathF.Abs(beyond + 0.5f * rough) - 1.4f, 0f), floor + 5f * (off - Gap)));
        });
        // Below it a dry bed waits for what will come.
        Vector2 below = gate + way * 3.4f;
        List<Vector2> run = [gate + way * 1.2f, below, .. canvas.Down(below, 5f).Skip(1)];
        canvas.Carve(run, 3.2f, 0.7f, 1f, -1f, 0f, noise + 4, floor);
        canvas.Around(at, size + 2f, (i, x, z, _) =>
        {
            if ((x - gate.X) * way.X + (z - gate.Y) * way.Y < 0f) canvas.Level[i] = MathF.Max(canvas.Level[i], level);
        });
        canvas.Harden(at, size + 4f, 3f, 7f);
        int first = Things.Count;
        Things.Add(new Thing(gate, 1.6f, 3.9f, 28f, 0.78f, MathF.Atan2(way.X, way.Y)));
        Note(Work.Tank, at, size + 6.8f, size, first, gate);
    }

    private void Plug(Vector2 at, float size, Site site)
    {
        float rim = site.High + 0.1f, level = rim - 0.75f;
        canvas.Around(at, size + 4f, (i, x, z, away) =>
        {
            float r = away + 1.2f * Rough(x, z, 7f, noise + 1, 2);
            canvas.High[i] = MathF.Max(canvas.High[i], rim + 0.25f - 0.5f * MathF.Max(MathF.Abs(r - size - 1.2f) - 1.2f, 0f));
        });
        canvas.To(at, size, 2.4f, (x, z) => rim - 3.9f + 0.2f * Rough(x, z, 4f, noise + 2, 2), noise + 3);
        canvas.Fill(at, size + 3f, level);
        canvas.Harden(at, size + 2f, 2f, 3f);
        canvas.Drains.Add((at, 1.3f, 11f));
        int first = Things.Count;
        Things.Add(new Thing(at, 1.6f, 2.9f, 28f, 0.85f, Turn()));
        float turn = Turn();
        Things.Add(Thing.Middle(at + Way(turn) * 0.58f * size, 0.33f, Turn()));
        if (size > 7.4f) Things.Add(Thing.Large(at - Way(turn + 0.5f) * 0.56f * size, 0.30f, Turn()));
        Note(Work.Plug, at, size + 4.2f, size, first);
    }

    private void Mesa(Vector2 at, float size, Site site)
    {
        float top = site.High + _rng.Range(5.6f, 7.2f);
        canvas.To(at, size, 1.2f, (x, z) => top + 0.3f * Rough(x, z, 3.3f, noise + 1, 2), noise + 2);
        canvas.Harden(at, size + 2f, 1f, 7f);
        Aloft.Add((at, size + 1.6f));
        // Up to it, one above the other, and what waits there.
        Vector2 high = at, low = at;
        for (int tries = 0; tries < 20; tries++)
        {
            float turn = Turn();
            high = at + Way(turn) * (size + 4.3f);
            low = high + Way(turn + 0.5f * MathF.PI * (tries % 2 * 2 - 1)) * 6.6f;
            if (canvas.Brink.At(low.X, low.Y) > 2.5f && canvas.River[Canvas.At(low)] > 1f) break;
        }
        int first = Things.Count;
        Things.Add(Thing.Middle(low, 0.14f, Turn()));
        Things.Add(Thing.Middle(high, 0.05f, Turn()));
        Things.Add(size > 5.4f ? Thing.Large(at + Way(Turn()) * 0.4f * size, 0.92f, Turn()) : Thing.Middle(at + Way(Turn()) * 0.4f * size, 0.88f, Turn()));
        Note(Work.Mesa, at, size + 8.6f, size, first, high);
    }

    private void Scales(Vector2 at, float size, Site site)
    {
        float top = site.High + _rng.Range(5f, 6.2f);
        canvas.To(at, size, 1.3f, (x, z) => top + 0.3f * Rough(x, z, 3.3f, noise + 1, 2), noise + 2);
        canvas.Harden(at, size + 2f, 1f, 7f);
        Aloft.Add((at, size + 1.6f));
        Vector2 way = Way(Turn()), middle = at + way * (size + 3f), along = Aside(way) * 3.4f;
        int first = Things.Count;
        Things.Add(Thing.Middle(middle - along, 0.20f, Turn()));
        Things.Add(Thing.Middle(middle + along, 0.26f, Turn()));
        Pairs.Add((first, 3.9f, 6f));
        Note(Work.Scales, at, size + 7.4f, size, first, middle);
    }

    private void Needle(Vector2 at, float size, Site site)
    {
        float top = site.High + _rng.Range(4.6f, 6.6f);
        canvas.To(at, size, 0.95f, top, noise + 1);
        canvas.Harden(at, size + 1.6f, 0.5f, 11f);
        Aloft.Add((at, size + 1.6f));
        int first = Things.Count;
        Things.Add(Thing.Small(at, 0.62f, Turn()));
        Note(Work.Needle, at, size + 4.5f, size, first);
    }

    private void Sand(Vector2 at, float size, Site site)
    {
        canvas.Around(at, size + 2.4f, (i, x, z, away) =>
        {
            float share = 1f - Ease(size - 2.4f, size + 2.4f, away * (1f + 0.15f * Rough(x, z, 7f, noise + 1, 2)));
            // A little higher than all around, and smooth.
            canvas.High[i] += (site.High + 0.5f - site.Steep * Vector2.Dot(new Vector2(x, z) - at, site.Down) - canvas.High[i]) * 0.8f * share;
            canvas.Loose[i] = MathF.Max(canvas.Loose[i], 3.2f * share);
        });
        int first = Things.Count;
        float turn = Turn();
        Things.Add(Thing.Small(at + Way(turn) * 0.75f * size, 0.45f, Turn()));
        Things.Add(Thing.Small(at + Way(turn + 0.7f) * 0.95f * size, 0.30f, Turn()));
        Things.Add(Thing.Small(at + Way(turn - 0.6f) * 0.6f * size, 0.02f, Turn()));
        Note(Work.Sand, at, size + 2.6f, size, first);
    }

    private void Winding(Vector2 at, float size, Site site)
    {
        // Twice round and down, five metres further in with every turn.
        const float outer = 11.4f, apart = 5f, deeper = 1.9f;
        float top = site.High + 0.4f, begins = top - 1.5f, turned = Turn();
        (float Off, float Floor) Where(float x, float z)
        {
            float dx = x - at.X, dz = z - at.Y, r = Length(dx, dz), turn = Turned(MathF.Atan2(dz, dx) - turned) / MathF.Tau;
            if (turn < 0f) turn += 1f;
            float whole = Math.Clamp(MathF.Round((outer - r) / apart - turn), 0f, 1f) + turn;
            return r < 2.2f ? (0f, begins - 2f * deeper) : (r - (outer - apart * whole), begins - deeper * whole);
        }
        canvas.To(at, 13f, 1.8f, (_, _) => top, noise + 1, 0.06f);
        canvas.Around(at, 13.6f, (i, x, z, _) =>
        {
            // The wall between two turns is as high above the outer one all along, and wide enough on top that the cells do not make teeth of it.
            var (off, floor) = Where(x, z);
            canvas.High[i] = Lower(canvas.High[i], Lower(floor + 0.16f * off * off + 5f * MathF.Max(MathF.Abs(off) - 1.55f, 0f), floor + 2.1f + (off > 0f ? deeper : 0f), 0.5f), 0.2f);
            if (MathF.Abs(off) < 2.2f) canvas.Level[i] = MathF.Max(canvas.Level[i], floor + 0.8f);
        });
        canvas.Harden(at, 13f, 1.5f, 7f);
        Vector2 spring = at + Way(turned + 0.14f) * (outer - 0.2f);
        canvas.Springs.Add((spring, 1.2f, 3.4f));
        canvas.Drains.Add((at, 1.3f, 9f));
        int first = Things.Count;
        Things.Add(Thing.Small(at + Way(turned + 0.7f) * (outer - 0.5f), 0.31f, Turn()));
        Note(Work.Winding, at, 15f, size, first, spring);
    }

    private bool Basins()
    {
        for (int tries = 0; tries < 400; tries++)
        {
            float size = tries < 200 ? 5.4f : 4.4f, room = size + 2.2f, apart = 2f * size + 1.6f;
            var at = new Vector2(_rng.Range(-46f, 46f), _rng.Range(-46f, 46f));
            if (canvas.Brink.At(at.X, at.Y) < room + 0.8f || !Free(at, room) || Look(at, room) is not { } one || one.Steep < 0.1f || one.Steep > 0.42f * _modest * _modest || one.Uneven > 2.2f * _modest) continue;
            Vector2 next = at + one.Down * apart;
            if (canvas.Brink.At(next.X, next.Y) < room + 0.8f || !Free(next, room) || Look(next, room) is not { } two || one.High - two.High < 1.2f || one.High - two.High > 4.4f * _modest || two.Uneven > 2.2f * _modest) continue;
            Vector2 last = next + Vector2.Normalize(one.Down + two.Down) * apart;
            if (canvas.Brink.At(last.X, last.Y) < room + 0.8f || !Free(last, room) || Look(last, room) is not { } three || two.High - three.High < 1.2f || two.High - three.High > 4.4f * _modest || three.Uneven > 2.2f * _modest) continue;

            Vector3[] steps = [new(at, one.High + 0.1f), new(next, two.High + 0.1f), new(last, three.High + 0.1f)];
            foreach (Vector3 step in steps)
            {
                canvas.To(new Vector2(step.X, step.Y), size + 2.4f, 1.8f, step.Z + 0.5f, noise + 1);
                canvas.To(new Vector2(step.X, step.Y), size, 1.6f, step.Z - 1.5f, noise + 1);
                canvas.Harden(new Vector2(step.X, step.Y), size + 2.4f, 1f, 4f);
            }
            for (int k = 0; k < 2; k++)
            {
                Vector3 a = steps[k], b = steps[k + 1];
                Vector2 from = new(a.X, a.Y), to = new(b.X, b.Y);
                canvas.Around(0.5f * (from + to), 0.5f * apart + size, (i, x, z, _) =>
                {
                    var (away, along) = Line(from.X, from.Y, to.X, to.Y, x, z);
                    float floor = along < 0.55f ? a.Z - 0.1f - 0.45f * along : a.Z - 0.35f + (b.Z - 0.2f - a.Z + 0.35f) * (along - 0.55f) / 0.45f;
                    canvas.High[i] = Lower(canvas.High[i], floor + 0.3f * away * away, 0.4f);
                });
            }
            foreach (Vector3 step in steps) canvas.Fill(new Vector2(step.X, step.Y), size + 1.5f, step.Z - 0.05f);
            // Deep enough to hold what wells up here, or it would run all over whatever lies below.
            Drain(last, size + 3f, 2.2f, 1f, 0.5f, steps[2].Z - 0.1f, 0.03f);
            canvas.Springs.Add((at, 1.3f, 1.8f));
            int first = Things.Count;
            Things.Add(Thing.Small(next + Aside(one.Down) * 0.45f * size, 0.35f, Turn()));
            Note(Work.Basins, at, room, size, first, last);
            All.Add(new Placed(Work.Basins, next, room, size, first, 1, last));
            All.Add(new Placed(Work.Basins, last, room, size, first, 1, last));
            return true;
        }
        return false;
    }

    /// <summary>The rivers that were cut before, so that something can be done to one of them.</summary>
    public readonly List<(List<Vector2> Line, float[] Bed)> Runs = [];

    private bool Stopper()
    {
        if (Runs.Count == 0) return false;
        for (int tries = 0; tries < 120; tries++)
        {
            var (line, bed) = Runs[_rng.Next(Runs.Count)];
            if (line.Count < 40) continue;
            int k = 14 + _rng.Next(line.Count - 28);
            Vector2 at = line[k], along = Vector2.Normalize(line[k + 6] - line[k - 6]), aside = Aside(along) * (_rng.Chance(0.5f) ? 1f : -1f);
            float fall = bed[k - 12] - bed[k + 12];
            // Between walls that are there already one only has to stand up there, near enough that a push is all it takes.
            for (float far = 3f; far < 7.5f; far += 0.4f)
            {
                Vector2 edge = at + aside * far;
                if (canvas.Brink.At(edge.X, edge.Y) < 3f || !Free(edge, 3f) || Look(edge, 1.7f) is not { Steep: < 0.35f, Uneven: < 0.7f } above || above.High - bed[k] is < 2.6f or > 11f) continue;
                if (canvas.HighAt(at + aside * (far - 2.3f)) > above.High - 1.2f || canvas.HighAt(at - aside * 4.5f) < bed[k] + 2f) continue;
                int one = Things.Count;
                Things.Add(Thing.Middle(edge, 0.75f, Turn()));
                Note(Work.Stopper, edge, 4f, 1.45f, one, at);
                return true;
            }
            if (canvas.Brink.At(at.X, at.Y) < 8f || fall > 1.6f || !Free(at, 7f) || Look(at, 6.5f, wet: true) is not { } site || site.Uneven > 2.4f) continue;
            // Banks on both sides, and a cut between them that is just narrow enough.
            float bank = MathF.Max(bed[k] + 2.5f, site.High + 0.2f);
            if (bank > bed[k] + 3.6f) continue;
            int from = Math.Max(0, k - 14), to = Math.Min(line.Count - 1, k + 14);
            canvas.Around(at, 8.4f, (i, x, z, _) =>
            {
                float best = 99f, low = bed[k], share = 0f;
                for (int n = from; n <= to; n++)
                    if (Vector2.Distance(line[n], new Vector2(x, z)) is var far && far < best) (best, low, share) = (far, bed[n], 1f - Ease(8f, 12f, MathF.Abs(n - k)));
                if (share <= 0f) return;
                float wall = MathF.Min(low + (best > 1.45f ? 3.4f * (best - 1.45f) : 0f), bank + 0.2f * Rough(x, z, 3f, noise + 1, 2) - 0.75f * MathF.Max(best - 4.6f, 0f));
                float made = MathF.Max(wall, best > 1.45f ? canvas.High[i] : low);
                canvas.High[i] += (made - canvas.High[i]) * share;
                canvas.Tough[i] = MathF.Max(canvas.Tough[i], 6f * share);
                if (best < 1.9f) canvas.Level[i] = MathF.Max(canvas.Level[i], low + 0.9f);
            });
            int first = Things.Count;
            Things.Add(Thing.Middle(at + aside * 3.7f, 0.75f, Turn()));
            Note(Work.Stopper, at, 7f, 1.45f, first, at + aside * 3.7f);
            return true;
        }
        return false;
    }

    private bool Lifts() => Wall(false);

    /// <summary>Looks for a wall that is too high to climb, with level ground before it and behind it, and hangs two in front of it: one beside the other, or both from the ends of one line.</summary>
    private bool Wall(bool paired)
    {
        for (int tries = 0; tries < 700; tries++)
        {
            var at = new Vector2(_rng.Range(-46f, 46f), _rng.Range(-46f, 46f));
            if (canvas.Brink.At(at.X, at.Y) < 3f || Look(at, 2.4f) is not { Steep: < 0.4f, Uneven: < 0.9f } foot) continue;
            for (int n = 0; n < 12; n++)
            {
                Vector2 way = Way(n * MathF.Tau / 12f), along = Aside(way) * (_rng.Chance(0.5f) ? 1f : -1f), top = at + way * 6f;
                if (canvas.Brink.At(top.X, top.Y) < 2f || canvas.HighAt(at + way * 4f) - foot.High < 4.2f) continue;
                if (Look(top, 1.5f) is not { Steep: < 0.5f } above || above.High - foot.High is < 4.6f or > 7.6f) continue;
                int first = Things.Count;
                if (paired)
                {
                    Vector2 one = at - along * 3.4f, two = at + along * 3.4f;
                    if (!Free(at, 6f) || Look(one, 1.8f) is not { Steep: < 0.5f } || Look(two, 1.8f) is not { Steep: < 0.5f }) continue;
                    Things.Add(Thing.Middle(one, 0.20f, Turn()));
                    Things.Add(Thing.Middle(two, 0.26f, Turn()));
                    Pairs.Add((first, 3.9f, 6f));
                    Note(Work.Scales, at, 6.5f, 0f, first, top);
                    return true;
                }
                Vector2 low = at + along * 6.4f;
                if (!Free(at, 5f) || canvas.Brink.At(low.X, low.Y) < 2.5f || Look(low, 1.8f) is not { Steep: < 0.5f }) low = at - along * 6.4f;
                if (!Free(at, 5f) || canvas.Brink.At(low.X, low.Y) < 2.5f || Look(low, 1.8f) is not { Steep: < 0.5f }) continue;
                Things.Add(Thing.Middle(low, 0.14f, Turn()));
                Things.Add(Thing.Middle(at, 0.05f, Turn()));
                Note(Work.Lifts, at, 6.5f, 0f, first, top);
                return true;
            }
        }
        return false;
    }

    /// <summary>Whatever floats best floats in the deepest places of a lake.</summary>
    private bool Rafts()
    {
        int first = Things.Count, wanted = 2 + _rng.Next(2);
        Vector2 middle = default;
        for (int tries = 0; tries < 600 && Things.Count - first < wanted; tries++)
        {
            var at = new Vector2(_rng.Range(-46f, 46f), _rng.Range(-46f, 46f));
            int i = Canvas.At(at);
            bool large = Things.Count == first && _rng.Chance(0.6f);
            if (!canvas.Is(i) || canvas.Level[i] - canvas.High[i] < (large ? 1.3f : 0.9f) || !Free(at, 3f)) continue;
            bool deep = true;
            for (int n = 0; n < 8 && deep; n++) deep = Canvas.At(at + Way(n * MathF.Tau / 8f) * (large ? 3f : 2.2f)) is var j && canvas.Is(j) && canvas.Level[j] - canvas.High[j] > 0.6f;
            if (!deep || Things.Skip(first).Any(o => Vector2.Distance(o.At, at) < 6.5f)) continue;
            Things.Add(large ? Thing.Large(at, _rng.Range(0.28f, 0.34f), Turn()) : Thing.Middle(at, _rng.Range(0.28f, 0.42f), Turn()));
            middle += at;
        }
        if (Things.Count == first) return false;
        Note(Work.Rafts, middle / (Things.Count - first), 2f, 2f, first);
        return true;
    }
}
