using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>Makes a land from a number. The same number always makes the same land.</summary>
public static class LandMaker
{
    /// <summary>For how long everything has been running when somebody comes, in seconds.</summary>
    public const float History = 14f;

    /// <summary>What lands there are in each depth. The numbers of all journeys go by these, so nothing may be added to the first.</summary>
    public static readonly Form[] Half = [.. Enumerable.Range(0, (int)Form.Fen + 1).Select(i => (Form)i)];
    public static readonly Form[] Quarter = [Form.Rings, Form.Poles, Form.Pocks, Form.Anvil, Form.Rift, Form.Knolls, Form.Whorl];
    public static int Forms => Half.Length;
    public static Form[] In(Depth depth) => depth == Depth.Half ? Half : Quarter;
    public static Depth DepthOf(Form form) => form <= Form.Fen ? Depth.Half : Depth.Quarter;

    /// <summary>"made" for whatever a number makes, or the name of a form for one of that. Nothing for any other name.</summary>
    public static Shard? Named(string name, ulong seed) => name == "made" ? Make(seed) : Enum.TryParse(name, true, out Form form) ? Make(seed, form) : null;

    public static Form FormOf(ulong seed) => (Form)(Rng.For(seed, "form").Next(Forms));

    /// <summary>So many are made at most until one is good. The best of them is taken then.</summary>
    public const int Tries = 8;

    /// <param name="again">Called before every try but the first, by the same thread. Each asks for 28 MB anew, and there are moments when that is too much.</param>
    public static Shard Make(ulong seed, Form? form = null, float history = History, int tries = Tries, Action? again = null)
    {
        Form own = form ?? FormOf(seed);
        Shard? best = null;
        for (int attempt = 0; attempt < tries; attempt++)
        {
            if (attempt > 0) again?.Invoke();
            Shard one = Try(seed, own, attempt, history);
            if (one.Verdict.Wrong == null) return one;
            if (best == null || one.Verdict.Reached.Middle > best.Verdict.Reached.Middle) best = one;
        }
        return best!;
    }

    private static Shard Try(ulong seed, Form form, int attempt, float history)
    {
        Rng rng = Rng.For(seed, $"land {form} {attempt}");
        uint noise = (uint)rng.NextULong();
        Plan plan = Lands.Forms.Of(form, ref rng, noise);
        Frame frame = Frame.For(plan.Inside, ref rng);
        var brink = new Brink(Canvas.Size, Canvas.Size, Canvas.Cell, (x, z) => frame.In(x, z) is var at ? plan.Inside(at.P, at.Q) : 0f);
        var canvas = new Canvas(brink, rng);

        var settings = new FlowSettings { CellSize = Canvas.Cell };
        var grid = new FlowGrid(Canvas.Size, Canvas.Size, settings, brink);
        plan.Rock.Lay(grid.Layers.Hardness, Rng.For(seed, $"stack {attempt}"));
        Ground(canvas, plan, frame, grid.Layers.Hardness, noise);
        var works = new Works(canvas, Rng.For(seed, $"works {attempt}"), noise + 60);
        foreach (var (at, radius, rate) in plan.Drains) canvas.Drains.Add((frame.Out(at), radius, rate));
        foreach (Pool pool in plan.Pools) canvas.Fill(frame.Out(pool.At), pool.Reach, pool.Level);
        foreach (River river in plan.Rivers)
        {
            float stands = river.Stands;
            var (line, bed) = canvas.Carve(Array.ConvertAll(river.Through, frame.Out), river.Wide, MathF.Max(river.Deep, stands + 0.25f), river.Wall, 0.85f * stands, river.Winds, noise + 31, river.From?.Level - stands, river.Falls);
            if (river.Rate > 0f) canvas.Springs.Add((line[0], 1.6f, river.Rate));
            canvas.Brim(line, 4f);
            if (river.Rate > 1.5f) works.Runs.Add((line, bed));
        }
        foreach (var (at, rate) in plan.Wells)
        {
            Vector2 from = canvas.Lowest(frame.Out(at), 9f);
            var (line, bed) = canvas.Carve(canvas.Down(from, 6f), 2.6f, 0.35f, 2f, 0.4f, 0f, noise + 31);
            canvas.Springs.Add((from, 1.4f, rate));
            canvas.Brim(line, 4f);
            works.Runs.Add((line, bed));
        }
        foreach (var (at, holds, full) in plan.Anchors) works.Anchor(frame.Out(at), holds, full);
        works.Fill(plan.Fits, 3 + rng.Next(3));
        Harden(canvas, plan, noise);

        grid.SetGround((x, y) => canvas.High[y * Canvas.Size + x]);
        var land = new Land(grid) { Leans = DepthOf(form) == Depth.Quarter ? 1f : 0f };
        for (int y = 0; y < Canvas.Size; y++)
            for (int x = 0; x < Canvas.Size; x++)
            {
                int k = y * Canvas.Size + x, i = grid.At(x, y);
                grid.Layers.Bend[i] = Layers.Quantise(canvas.Bend[k]);
                grid.Layers.Tough[i] = Layers.Quantise(Math.Clamp(canvas.Tough[k], 0.2f, 60f));
                if (!canvas.Is(k)) continue;
                grid.Loose[i] = FlowGrid.Quantise(Math.Clamp(canvas.Loose[k], 0f, MathF.Max(grid.Ground[i] - 1f, 0f)));
                grid.Depth[i] = MathF.Max(FlowGrid.Quantise(canvas.Level[k] - grid.Ground[i]), 0f);
            }
        grid.Settled();
        foreach (var (at, radius, rate) in canvas.Springs) land.Springs.Add(new Spring(at.X, at.Y, radius, land.PerStep(rate)));
        foreach (var (at, radius, rate) in canvas.Drains) land.Drains.Add(new Drain(at.X, at.Y, radius, land.PerStep(rate)));
        foreach (Thing thing in works.Things)
        {
            Sinker one = land.Sinkers.Add(thing.At.X, thing.At.Y, thing.Radius, thing.Tall, thing.Holds, thing.Full, thing.Turn);
            // Where one stands there is no fluid. Otherwise it would run off over the top of it in the first second.
            if (one.Full >= Sinker.Floats) canvas.Around(thing.At, thing.Radius + 0.2f, (i, _, _, _) => grid.Depth[grid.At(i % Canvas.Size, i / Canvas.Size)] = 0f);
        }
        foreach (var (first, above, higher) in works.Pairs)
        {
            Vector2 middle = 0.5f * (works.Things[first].At + works.Things[first + 1].At);
            land.Sinkers.Pair(first, first + 1, land.GroundAt(middle.X, middle.Y) + above, higher);
        }
        land.PouredUnits += grid.FluidUnits();
        for (int i = 0; i < history * 30f; i++) land.Step();
        var shard = new Shard(land, seed, form, attempt + 1)
        {
            Landmark = (frame.Out(plan.Landmark.At), plan.Landmark.Radius), Works = works.All,
            Aloft = [.. plan.Aloft.Select(a => (frame.Out(a.At), a.Radius)), .. works.Aloft],
        };
        shard.Start = Begin(shard, canvas, plan.Start is { } wished ? frame.Out(wished) : default);
        shard.MostWet = plan.Wet;
        shard.Verdict = shard.Look();
        if (shard.Verdict.Wrong != null) return shard;
        Welcome(shard, Rng.For(seed, $"welcome {attempt}"));
        shard.Haunts = Lairs.Of(shard, Rng.For(seed, $"lairs {attempt}"));
        string? wrong = land.Sinkers.All.Count > Sinkers.Most ? "too much stands about" : Lairs.Wrong(shard);
        if (wrong != null) shard.Verdict = shard.Verdict with { Wrong = wrong };
        return shard;
    }

    /// <summary>
    /// Decides where one looks at first: towards the thing that is there to be noticed. And something small hangs in the way there, so near that one runs into it. That is how one finds out that these
    /// things can be moved, for nothing else ever says so.
    /// </summary>
    private static void Welcome(Shard shard, Rng rng)
    {
        Land land = shard.Land;
        Vector2 to = shard.Landmark.At - shard.Start;
        float wished = MathF.Atan2(to.X, to.Y);
        shard.Facing = wished;
        // If there is no room for it in that direction, a little to one side.
        for (int n = 0; n < 24; n++)
        {
            float turn = wished + (n + 1) / 2 * 0.26f * (n % 2 == 0 ? 1f : -1f);
            Vector2 at = shard.Start + 4.6f * new Vector2(MathF.Sin(turn), MathF.Cos(turn));
            if (land.Inside(at.X, at.Y) < 3f || land.DepthAt(at.X, at.Y) > 0.05f || MathF.Abs(land.GroundAt(at.X, at.Y) - land.GroundAt(shard.Start.X, shard.Start.Y)) > 1.4f) continue;
            if (land.Sinkers.All.Any(s => Vector2.Distance(new Vector2(s.At.X, s.At.Z), at) < s.Radius + 2.5f)) continue;
            Thing one = Thing.Small(at, 0.235f, rng.Range(0f, MathF.Tau));
            land.Sinkers.Add(at.X, at.Y, one.Radius, one.Tall, one.Holds, one.Full, one.Turn);
            if (n < 5) shard.Facing = turn;
            return;
        }
    }

    /// <summary>How much of the view is walled in at a place: how far the ground round about rises above whoever stands there, beyond what one sees over, on the average. The eye is up to 16 m away.</summary>
    private static float Walls(Land land, Vector2 at)
    {
        const int ways = 12;
        float here = land.GroundAt(at.X, at.Y), sum = 0f;
        for (int n = 0; n < 2 * ways; n++)
        {
            float turn = n * MathF.Tau / ways, far = n < ways ? 8f : 14f;
            sum += MathF.Max(land.GroundAt(at.X + far * MathF.Cos(turn), at.Y + far * MathF.Sin(turn)) - here - 2.5f, 0f);
        }
        return sum / (2 * ways);
    }

    /// <summary>
    /// How far somebody slides on who comes down there and does nothing, at most, whatever they weigh. On a slope a fall turns into speed, and the heavy ones fall fast.
    /// </summary>
    private static float Slides(Footing ground, Vector2 at)
    {
        float most = 0f, height = ground.Land.GroundAt(at.X, at.Y);
        foreach (float weight in (ReadOnlySpan<float>)[0f, 0.5f, 1f])
        {
            var body = new Body { Weight = weight };
            body.Drop(new Vector3(at.X, height + 1f, at.Y), new Vector3(0f, -body.Tuning.Fastest.At(weight), 0f));
            for (int n = 0; n < 3f / Body.StepSeconds; n++)
            {
                ground.Look(body.At);
                body.Step(default, ground);
            }
            most = MathF.Max(most, Vector2.Distance(new Vector2(body.At.X, body.At.Z), at));
        }
        return most;
    }

    /// <summary>
    /// Where one comes down: on dry, level ground a good way from any edge, clear of all machines, rather in the open than behind a wall, and as near as may be to where the form would like it. And one
    /// has to stay there: whoever came down heavy on a slope would shoot across half the land before they had seen any of it.
    /// </summary>
    private static Vector2 Begin(Shard shard, Canvas canvas, Vector2 wished)
    {
        const int looks = 90;
        const float near = 1.5f, far = 3.5f;
        Land land = shard.Land;
        var places = new List<(float Cost, Vector2 At)>();
        for (float z = -46f; z <= 46f; z += 1.5f)
            for (float x = -46f; x <= 46f; x += 1.5f)
            {
                var at = new Vector2(x, z);
                float inside = land.Inside(x, z), river = canvas.River[Canvas.At(at)];
                if (inside < 5f || river < 2f || shard.Aloft.Any(a => Vector2.Distance(a.At, at) < a.Radius + 1f)) continue;
                float cost = Vector2.Distance(at, wished) + 4f * MathF.Max(9f - inside, 0f) + 0.6f * MathF.Max(river - 14f, 0f);
                if (shard.Works.Any(w => Vector2.Distance(w.At, at) < w.Radius + 1f)) continue;
                float here = land.GroundAt(x, z), uneven = 0f;
                bool dry = land.DepthAt(x, z) < 0.02f;
                for (int n = 0; n < 16 && dry && uneven < 1.3f; n++)
                {
                    Vector2 off = at + (n < 8 ? 1.4f : 3f) * new Vector2(MathF.Cos(n * MathF.Tau / 8f), MathF.Sin(n * MathF.Tau / 8f));
                    uneven = MathF.Max(uneven, MathF.Abs(land.GroundAt(off.X, off.Y) - here) * (n < 8 ? 1.6f : 1f));
                    dry = land.DepthAt(off.X, off.Y) < 0.02f;
                }
                if (dry && uneven < 1.3f) places.Add((cost + 4f * Walls(land, at) + 7f * uneven, at));
            }
        var ground = new Footing(SeenLand.Of(land));
        var best = new Vector2(float.NaN);
        float least = far;
        foreach (var (_, at) in places.OrderBy(p => p.Cost).Take(looks))
        {
            float slides = Slides(ground, at);
            if (slides < least) (least, best) = (slides, at);
            if (slides < near) break;
        }
        return best;
    }

    /// <summary>The ground as the form wants it, with the beds of its rock showing, and how those lie.</summary>
    private static void Ground(Canvas canvas, Plan plan, Frame frame, float[] hardness, uint noise)
    {
        float[] steps = Rock.Steps(hardness);
        for (int y = 0; y < Canvas.Size; y++)
            for (int x = 0; x < Canvas.Size; x++)
            {
                int i = y * Canvas.Size + x;
                // A few metres beyond the edge as well, for its sides are drawn with what lies there.
                if (canvas.Brink.Inside[i] < -4f) continue;
                float mx = Canvas.Metres(x), mz = Canvas.Metres(y);
                var (p, q) = frame.In(mx, mz);
                float bend = plan.Rock.Bend(p, q), high = plan.High(p, q);
                high = plan.Rock.Stepped(steps, high, bend, 0.5f + 0.9f * Math.Clamp(0.5f + Rough(mx, mz, 14f, noise + 41, 2), 0f, 1f));
                canvas.High[i] = high + plan.Fine * Rough(mx, mz, 3.6f, noise + 42, 3);
                canvas.Bend[i] = bend;
                canvas.Loose[i] = plan.Loose?.Invoke(p, q) ?? 0f;
                canvas.Tough[i] = 1f;
            }
    }

    /// <summary>
    /// Makes the rock as tough as it has to be. The outer metres are tougher, or every river would saw through the edge and drain its lake. And whatever stands steeper than earth can is harder than
    /// earth, for it would not be standing there otherwise.
    /// </summary>
    private static void Harden(Canvas canvas, Plan plan, uint noise)
    {
        const float earth = 1.3f, softest = 0.8f;
        for (int y = 1; y < Canvas.Size - 1; y++)
            for (int x = 1; x < Canvas.Size - 1; x++)
            {
                int i = y * Canvas.Size + x;
                if (!canvas.Is(i)) continue;
                float here = canvas.High[i], fall = 0f;
                foreach (int j in (ReadOnlySpan<int>)[i - 1, i + 1, i - Canvas.Size, i + Canvas.Size]) if (canvas.Is(j)) fall = MathF.Max(fall, MathF.Abs(here - canvas.High[j]));
                float mx = Canvas.Metres(x), mz = Canvas.Metres(y), knots = MathF.Exp(plan.Rock.Knots * Rough(mx, mz, 11f, noise + 43));
                float holds = 1.15f * fall / Canvas.Cell / (earth * softest) * (1f - plan.Crumbles);
                canvas.Tough[i] = MathF.Max(knots * canvas.Tough[i] * (1f + 5f * (1f - Ease(1f, 5f, canvas.Brink.Inside[i]))), holds);
            }
    }
}

/// <summary>A land that was made from a number, and what is known about it.</summary>
public sealed class Shard(Land land, ulong seed, Form form, int tries)
{
    public readonly Land Land = land;
    public readonly ulong Seed = seed;
    public readonly Form Form = form;
    /// <summary>How many had to be made until one was good.</summary>
    public readonly int Tries = tries;
    /// <summary>The thing one sees from anywhere on it.</summary>
    public (Vector2 At, float Radius) Landmark;
    /// <summary>The small machines on it.</summary>
    public IReadOnlyList<Placed> Works { get; init; } = [];
    /// <summary>What is too high to be reached on foot, such as the tops of pillars.</summary>
    public IReadOnlyList<(Vector2 At, float Radius)> Aloft { get; init; } = [];
    /// <summary>Where one comes down, or no number if there is no such place, and which way one looks then.</summary>
    public Vector2 Start { get; internal set; }
    public float Facing { get; internal set; }
    /// <summary>Who lies where in its ground. The first of these is met first.</summary>
    public IReadOnlyList<Haunts.Haunt> Haunts { get; internal set; } = [];
    public Depth Depth => LandMaker.DepthOf(Form);
    /// <summary>Whether it belongs to one of the great ones.</summary>
    public bool Sounding => Haunts.Count == 1 && Haunts[0].Who is [(Kind.Sounder or Kind.Orrery, _, _)];
    public Verdict Verdict { get; internal set; }
    /// <summary>The most of it that may be under fluid.</summary>
    internal float MostWet { get; set; }

    /// <summary>The traveller comes down facing the empty clay, as they did when they woke.</summary>
    public void FaceLastSite(SeenLand seen)
    {
        if (Land.Remains.Count == 0) return;
        var site = Land.Remains[^1];
        (Start, Facing) = site.Bank(seen, Start);
    }

    /// <summary>Where one used to come down may lie at the bottom of a lake by now. The nearest dry place will do, and if there is none, one gets wet.</summary>
    public void FindFoot(SeenLand seen)
    {
        if (Foot(seen, Start) is not { } p || p == Start) return;
        Vector2 to = Landmark.At - p;
        (Start, Facing) = (p, to.LengthSquared() > 1f ? MathF.Atan2(to.X, to.Y) : Facing);
    }

    /// <summary>
    /// Whoever comes down where somebody lives looks to where most of that can be seen, and never with a house in front of their eye. If it is nearly as much the way they looked when they came here for the first time,
    /// they look that way again.
    /// </summary>
    public void FaceMost(SeenLand seen, Hearth[] hearths)
    {
        float ground = seen.GroundAt(Start.X, Start.Y) + seen.DepthAt(Start.X, Start.Y);
        float Worth(float turn)
        {
            Vector2 ahead = new(MathF.Sin(turn), MathF.Cos(turn));
            Vector3 eye = new(Start.X - 5.5f * ahead.X, ground + 2.8f, Start.Y - 5.5f * ahead.Y);
            float all = 0f;
            foreach (Hearth h in hearths)
            {
                Vector2 to = h.Home - Start;
                float far = to.Length(), along = Vector2.Dot(to, ahead);
                if (along is > -8.5f and < 2f && MathF.Abs(to.X * ahead.Y - to.Y * ahead.X) < 2.6f) return 0f;
                if (far > 46f || along < 0.8f * far) continue;
                if (seen.ClearTo(eye, new(h.Home.X, seen.GroundAt(h.Home.X, h.Home.Y) + 1.1f, h.Home.Y))) all += 1f / (1f + far / 14f);
            }
            return all;
        }
        float most = 0f, best = Facing;
        for (int k = 0; k < 36; k++)
            if (Worth(k * MathF.Tau / 36f) is var worth && worth > most) (most, best) = (worth, k * MathF.Tau / 36f);
        if (Worth(Facing) < 0.7f * most) Facing = best;
    }

    /// <summary>The nearest place to stand on, from there on, if there is any.</summary>
    public Vector2? Foot(SeenLand seen, Vector2 from)
    {
        bool Good(Vector2 p)
        {
            for (int k = 0; k < 4; k++)
                if (!seen.Has(p.X + (k - 1) % 2 * 3.5f, p.Y + (k - 2) % 2 * 3.5f)) return false;
            var (x, z) = seen.SlopeAt(p.X, p.Y);
            if (seen.DepthAt(p.X, p.Y) > 0.35f || x * x + z * z > 0.6f) return false;
            foreach (Fall f in Land.Falls) if (Vector2.Distance(p, new(f.X, f.Y)) < f.Radius + 2.5f) return false;
            for (int i = 0; i < seen.Sinkers; i++)
                if (seen.SinkerAt(i) is { Gone: false } s && Vector2.Distance(p, new(s.At.X, s.At.Z)) < s.Radius + 1.2f) return false;
            return true;
        }
        if (Good(from)) return from;
        for (int k = 1; k < 900; k++)
        {
            var (sin, cos) = MathF.SinCos(k * 2.399963f);
            Vector2 p = from + new Vector2(sin, cos) * (1.5f * MathF.Sqrt(k));
            if (Good(p)) return p;
        }
        return null;
    }

    /// <summary>The same, but with another copy of its land.</summary>
    public Shard With(Land copy) => new(copy, Seed, Form, Tries) { Landmark = Landmark, Works = Works, Aloft = Aloft, Start = Start, Facing = Facing, Haunts = Haunts, Verdict = Verdict, MostWet = MostWet };

    /// <summary>Looks it over as it is now.</summary>
    /// <param name="later">Whether it has been running for a while. A land wears, so a little less is asked of an old one.</param>
    public Verdict Look(bool later = false) => Judge.Of(this, MostWet, later);
}
