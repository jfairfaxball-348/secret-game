using System.Numerics;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>
/// The thirteen forms of Half. Each is thought out along p and across q, in metres from its middle, and chooses its own numbers, so that two lands of one form are relatives and not copies.
/// Heights go from about 5 to 35 m. What a form has to see to: that one can get about on it at any weight, that there is something to see from afar, and that its rivers get away.
/// </summary>
internal static partial class Forms
{
    public static Plan Of(Form form, ref Rng rng, uint noise) => form switch
    {
        Form.Stair => Stair(ref rng, noise),
        Form.Bowl => Bowl(ref rng, noise),
        Form.Spine => Spine(ref rng, noise),
        Form.Comb => Comb(ref rng, noise),
        Form.Needles => Needles(ref rng, noise),
        Form.Ring => Ring(ref rng, noise),
        Form.Crescent => Crescent(ref rng, noise),
        Form.Twins => Twins(ref rng, noise),
        Form.Slab => Slab(ref rng, noise),
        Form.Shell => Shell(ref rng, noise),
        Form.Cracks => Cracks(ref rng, noise),
        Form.Dunes => Dunes(ref rng, noise),
        Form.Fen => Fen(ref rng, noise),
        _ => Under(form, ref rng, noise),
    };

    private static Plan Stair(ref Rng rng, uint noise)
    {
        float half = rng.Range(41f, 46f), wide = rng.Range(23f, 31f), bowed = rng.Range(-0.006f, 0.006f);
        int steps = 4 + rng.Next(3);
        float rise = rng.Range(15f, 20f) / (steps - 1), low = 7f;
        var edges = new (float P, float Ramp, float Second)[steps - 1];
        float side = rng.Chance(0.5f) ? 1f : -1f;
        for (int k = 0; k < edges.Length; k++, side = -side)
            edges[k] = (-half + (k + 1f) * 2f * half / steps + rng.Range(-2f, 2f), side * wide * rng.Range(0.45f, 0.6f), -side * wide * rng.Range(0.7f, 0.85f));
        var plan = new Plan
        {
            Inside = (p, q) => Lower(half - MathF.Abs(p), wide - MathF.Abs(q + bowed * p * p * 2f), 9f) + 5f * Rough(p, q, 17f, noise, 4),
            High = (p, q) =>
            {
                float at = p + 3.5f * Rough(p, q, 13f, noise + 1, 3) + bowed * q * q, h = low + 0.03f * p + 0.5f * Rough(p, q, 9f, noise + 2);
                foreach (var (edge, ramp, second) in edges)
                {
                    float gentle = MathF.Max(1f - Ease(3.5f, 6.5f, MathF.Abs(q - ramp)), 1f - Ease(3f, 6f, MathF.Abs(q - second))), over = 0.8f + (0.95f * rise - 0.8f) * gentle;
                    h += rise * Ease(edge - over, edge + over, at);
                }
                return h;
            },
            Fits = [Work.Tank, Work.Plug, Work.Mesa, Work.Scales, Work.Needle, Work.Needle, Work.Sand, Work.Stopper, Work.Lifts],
        };
        // Every terrace has a cap of hard rock.
        for (int k = 0; k < steps; k++) plan.Rock.Caps.Add((low + k * rise - 0.9f + 30f, low + k * rise + 0.5f + 30f));
        plan.Rock.Bend = (p, q) => 30f - 0.03f * p + 0.4f * Rough(p, q, 40f, noise + 3, 2);
        plan.Rock.Shows = 0.25f;
        var through = new List<Vector2> { new(half - 8f, rng.Range(-0.3f, 0.3f) * wide) };
        for (int k = edges.Length - 1; k >= 0; k--) through.Add(new Vector2(edges[k].P, -0.35f * edges[k].Ramp + rng.Range(-3f, 3f)));
        through.Add(new Vector2(-half - 6f, rng.Range(-0.3f, 0.3f) * wide));
        plan.Rivers.Add(new River([.. through], rng.Range(4f, 5.5f)) { Wide = 4.2f, Falls = 0.03f });
        plan.Landmark = (new Vector2(edges[^1].P - 2f, through[1].Y), 9f);
        plan.Start = new Vector2(edges[1].P + 0.5f * half / steps, edges[1].Ramp);
        return plan;
    }

    private static Plan Bowl(ref Rng rng, uint noise)
    {
        float radius = rng.Range(41f, 45.5f), crest = rng.Range(0.66f, 0.74f) * radius, floor = rng.Range(0.33f, 0.42f) * radius, low = 8f, top = rng.Range(17f, 22f), level = low + rng.Range(2.1f, 2.9f);
        float rim = rng.Range(11f, 14f), breach = rng.Range(0.35f, 0.55f);
        var island = new Vector2(rng.Range(-6f, 1f), rng.Range(-5f, 5f));
        float tall = level + rng.Range(4.5f, 9f), broad = rng.Range(3f, 4.6f);
        float Off(float p, float q) => Length(p, q) + 5f * Rough(p, q, 26f, noise + 1, 3);
        var plan = new Plan
        {
            Inside = (p, q) => radius - Length(p, q) + 6f * Rough(p, q, 21f, noise, 4),
            High = (p, q) =>
            {
                float r = Off(p, q), angle = MathF.Abs(MathF.Atan2(q, p)), up = rim + (top - rim) * Ease(0.5f * breach, 2.6f * breach, angle);
                up += 2.2f * Rough(p, q, 15f, noise + 2, 3);
                float h = r < crest ? low + (up - low) * Ease(floor, crest, r) : up + (rim - up) * Ease(crest, radius + 2f, r);
                float hill = Length(p - island.X, q - island.Y);
                return MathF.Max(h + 0.5f * Rough(p, q, 9f, noise + 3), tall - 0.8f * MathF.Max(hill - 0.4f * broad, 0f) - 2.6f * MathF.Max(hill - broad, 0f));
            },
            Wet = 0.34f,
            Fits = [Work.Rafts, Work.Rafts, Work.Tank, Work.Mesa, Work.Scales, Work.Needle, Work.Sand, Work.Basins, Work.Stopper],
        };
        float dips = rng.Range(0.18f, 0.42f) * (rng.Chance(0.5f) ? 1f : -1f);
        plan.Rock.Bend = (p, q) => 40f + dips * Length(p, q) + 1.5f * Rough(p, q, 30f, noise + 4, 2);
        plan.Rock.Shows = 0.75f;
        plan.Pools.Add(new Pool(default, crest, level));
        float from = MathF.PI + rng.Range(-0.8f, 0.8f), rate = rng.Range(3.5f, 5f);
        plan.Rivers.Add(new River([new(floor * 0.8f, 0f), new(crest * 0.8f, rng.Range(-3f, 3f)), new(crest + 3f, rng.Range(-4f, 4f)), new(radius + 7f, rng.Range(-6f, 6f))], 0f) { Wide = 4.6f, Deep = 0f, Wall = 0.9f, Falls = 0.045f, From = (level, rate) });
        plan.Rivers.Add(new River([crest * 0.98f * Way(from), 0.8f * crest * Way(from + 0.22f), 0.62f * crest * Way(from + 0.05f), 0.45f * crest * Way(from + 0.1f)], rate) { Deep = 0.9f });
        plan.Landmark = (island, 12f);
        plan.Start = 0.62f * crest * Way(from + 1.35f);
        return plan;
    }

    private static Plan Spine(ref Rng rng, uint noise)
    {
        float half = rng.Range(44f, 47f), wide = rng.Range(20f, 24f), swings = rng.Range(4f, 8f), long_ = rng.Range(0.045f, 0.06f), begins = rng.Range(0f, 6f), edge = 8f;
        float peak = rng.Range(-16f, 16f), tall = rng.Range(23f, 28f), one = peak + rng.Range(14f, 19f), two = peak - rng.Range(14f, 19f), sharp = rng.Range(1.2f, 1.7f), shelf = rng.Range(0.52f, 0.6f);
        float Axis(float p) => swings * MathF.Sin(p * long_ + begins);
        float Wide(float p) => wide * MathF.Sqrt(MathF.Max(0f, 1f - p * p / (half * half)));
        float Crest(float p) => tall - 7f * (1f - Bump(p - peak, 17f)) - 4.5f * Bump(p - one, 4.5f) - 4.5f * Bump(p - two, 4.5f) - 5f * Ease(0.7f * half, half, MathF.Abs(p));
        var plan = new Plan
        {
            Inside = (p, q) => 0.95f * (Wide(p) - MathF.Abs(q - Axis(p))) + 4f * Rough(p, q, 14f, noise, 4),
            High = (p, q) =>
            {
                float off = q - Axis(p) + 3f * Rough(p, q, 12f, noise + 1, 3), out_ = Math.Clamp(MathF.Abs(off) / MathF.Max(Wide(p), 6f), 0f, 1f);
                float shape = MathF.Pow(1f - out_, off > 0f ? sharp : 1.25f);
                // Half way down there is a shelf on either side, wide enough to stand about on.
                float at = off > 0f ? shelf : shelf + 0.1f, level = 0.36f + 0.05f * Rough(p, q, 20f, noise + 5, 2);
                shape += (level - shape) * Ease(at - 0.27f, at - 0.1f, out_) * (1f - Ease(at + 0.1f, at + 0.24f, out_));
                return edge + (Crest(p) + 1.6f * Rough(p, q, 8f, noise + 2) - edge) * shape + 0.8f * Rough(p, q, 10f, noise + 3);
            },
            Fits = [Work.Lifts, Work.Scales, Work.Needle, Work.Needle, Work.Sand, Work.Basins, Work.Basins, Work.Stopper, Work.Tank],
        };
        float tilt = rng.Range(0.8f, 1.3f);
        plan.Rock.Bend = (p, q) => 60f + tilt * (q - Axis(p)) + 2f * Rough(p, q, 30f, noise + 4, 2);
        plan.Rock.Shows = 0.3f;
        plan.Rock.Soft = (1f, 2.2f);
        for (int k = 0; k < 2; k++)
        {
            float at = k == 0 ? one : two, side = k == 0 ? 1f : -1f, on = k == 0 ? 1f : -1f, turn = rng.Range(6f, 12f) * on * (rng.Chance(0.5f) ? 1f : -1f);
            if (MathF.Abs(at + turn) > half - 10f) turn = -turn;
            float Q(float p, float share) => Axis(p) + side * share * Wide(p);
            plan.Rivers.Add(new River([new(at, Q(at, 0.12f)), new(at + 0.5f * turn, Q(at + 0.5f * turn, 0.45f)), new(at + turn, Q(at + turn, 0.8f)), new(at + turn, Q(at + turn, 1f) + side * 7f)], rng.Range(2.6f, 3.8f)) { Wide = 2.8f, Deep = 1.5f, Wall = 1.4f });
        }
        plan.Landmark = (new Vector2(peak, Axis(peak)), 10f);
        float down = -MathF.Sign(peak) * rng.Range(26f, 31f);
        plan.Start = new Vector2(down, Axis(down) + 5f);
        return plan;
    }

    private static Plan Comb(ref Rng rng, uint noise)
    {
        int arms = 3 + rng.Next(2);
        float back = -rng.Range(26f, 30f), thick = rng.Range(11f, 13.5f), apart = arms == 3 ? rng.Range(27f, 30f) : rng.Range(21f, 22.5f), high = rng.Range(17f, 21f);
        var arm = new (float P, float End, float Half, float Tip, float Drop, float Pad)[arms];
        for (int k = 0; k < arms; k++)
            arm[k] = ((k - 0.5f * (arms - 1)) * apart + rng.Range(-1f, 1f), rng.Range(14f, 33f), rng.Range(4.2f, 5.6f), arms == 3 ? rng.Range(8f, 11f) : rng.Range(6.5f, 8.2f), rng.Range(4f, 10f), rng.Range(-1.2f, 1.6f));
        int linked = rng.Next(arms - 1), runs = rng.Next(arms), far = (runs + 1 + rng.Next(arms - 1)) % arms;
        var horn = new Vector2(arm[far].P + 1.5f, arm[far].End + 0.35f * arm[far].Tip);
        float tall = rng.Range(9f, 13f);
        float link = rng.Range(-4f, 8f);
        var plan = new Plan
        {
            Inside = (p, q) =>
            {
                float d = Lower(thick - MathF.Abs(q - back), 44f - MathF.Abs(p), 8f);
                foreach (var (at, end, half, tip, _, _) in arm)
                    d = Higher(d, Higher(half - Line(at, back, at + 1.5f, end, p, q).Away, tip - Length(p - at - 1.5f, q - end), 4f), 4f);
                d = Higher(d, 2.6f - Line(arm[linked].P, link, arm[linked + 1].P, link + 5f, p, q).Away, 2.5f);
                return d + 2.6f * Rough(p, q, 12f, noise, 4);
            },
            High = (p, q) =>
            {
                float sum = 0f, weights = 0f;
                foreach (var (at, end, _, tip, drop, pad) in arm)
                {
                    float w = 1f / (0.5f + MathF.Pow(MathF.Abs(p - at - 1f) / apart * 2f, 4f)), out_ = Ease(back + thick - 4f, end - 2f, q);
                    sum += w * (high - drop * out_ + pad * (1f - Ease(tip - 3f, tip, Length(p - at - 1.5f, q - end))));
                    weights += w;
                }
                // The back rises towards its far side.
                float h = sum / weights + 3.5f * Ease(back + 2f, back - thick, q) + 1.4f * Rough(p, q, 13f, noise + 1) + 0.6f * Rough(p, q, 7f, noise + 2);
                // At the end of one arm there stands a horn, bent outwards, with one side less steep.
                float off = p - horn.X, on = q - horn.Y, away_ = Length(off, on) + 0.7f * Rough(p, q, 4f, noise + 4, 2);
                return MathF.Max(h, h + tall - (on > 0f ? 5f : 5f - 2.6f * Bump(off, 2.2f) * Ease(0f, 1.5f, -on)) * MathF.Max(away_ - 1.6f, 0f));
            },
            Fits = [Work.Tank, Work.Mesa, Work.Scales, Work.Needle, Work.Needle, Work.Sand, Work.Plug, Work.Winding],
        };
        plan.Aloft.Add((horn, 6f));
        plan.Rock.Soft = (2.6f, 4f);
        plan.Rock.Hard = (1.2f, 2f);
        plan.Rock.Shows = 0.6f;
        plan.Rock.Bend = (p, q) => 30f + 0.05f * p + 1.5f * Rough(p, q, 35f, noise + 3, 2);
        var a = arm[runs];
        plan.Rivers.Add(new River([new(a.P + (runs == 0 ? 12f : -12f), back - 2f), new(a.P, back + 5f), new(a.P + 1f, 0.5f * (back + a.End)), new(a.P + 1.5f, a.End - 2f), new(a.P + rng.Range(-3f, 6f), a.End + a.Tip + 8f)], rng.Range(3.5f, 5f)) { Wide = 3.2f, Winds = 1f });
        plan.Landmark = (horn, 9f);
        plan.Start = new Vector2(arm[far].P, back + 3f);
        return plan;
    }

    private static Plan Needles(ref Rng rng, uint noise)
    {
        float radius = rng.Range(39f, 44f), low = 8f;
        int many = 10 + rng.Next(7);
        var pillars = new List<(float P, float Q, float Radius, float Top)>();
        for (int tries = 0; tries < 900 && pillars.Count < many; tries++)
        {
            bool giant = pillars.Count == 0, stub = rng.Chance(0.35f);
            float r = giant ? rng.Range(5f, 6.5f) : rng.Range(2f, 4.3f), p = rng.Range(-radius, radius), q = rng.Range(-radius, radius), away = Length(p, q);
            if (away > (giant ? 0.45f : 0.86f) * radius - r || MathF.Abs(q - 0.35f * p) < r + 3.5f) continue;
            if (pillars.Any(o => Length(o.P - p, o.Q - q) < o.Radius + r + 5.5f)) continue;
            pillars.Add((p, q, r, low + (giant ? rng.Range(17f, 22f) : stub ? rng.Range(3f, 5f) : rng.Range(7f, 15f))));
        }
        var plan = new Plan
        {
            Inside = (p, q) => radius - Length(p, q) + 9f * Rough(p, q, 17f, noise, 4),
            High = (p, q) =>
            {
                float h = low + 1.5f * Rough(p, q, 19f, noise + 1) + 0.7f * Rough(p, q, 8f, noise + 2) - 0.02f * Length(p, q), bent = 1.6f * Rough(p, q, 6f, noise + 3, 2);
                foreach (var (cp, cq, r, top) in pillars)
                {
                    float away = Length(p - cp, q - cq);
                    if (away > r + 6f) continue;
                    float over = top + 0.5f * Rough(p, q, 4f, noise + 4, 2) - 4.6f * MathF.Max(away + bent * 0.5f - r, 0f);
                    // A foot of what came down.
                    h = MathF.Max(h, MathF.Max(over, h + 1.3f - 0.55f * MathF.Max(away - r, 0f)));
                }
                return h;
            },
            Fits = [Work.Stopper, Work.Sand, Work.Plug, Work.Winding, Work.Tank, Work.Scales, Work.Lifts, Work.Lifts, Work.Needle],
            Fine = 0.3f,
        };
        foreach (var (p, q, r, top) in pillars) if (top > low + 3.5f) plan.Aloft.Add((new Vector2(p, q), r + 2.2f));
        plan.Rock.Soft = (0.9f, 3.1f);
        plan.Rock.Hard = (0.4f, 1.7f);
        plan.Rock.Hardness = (8f, 14f);
        plan.Rock.Shows = 0.15f;
        plan.Rock.Bend = (p, q) => 30f + 0.06f * q + 1f * Rough(p, q, 30f, noise + 5, 2);
        plan.Rivers.Add(new River([new(-0.68f * radius, -0.24f * radius), new(-0.3f * radius, -0.1f * radius), new(0.05f * radius, 0.02f * radius), new(0.5f * radius, 0.17f * radius), new(radius + 8f, 0.35f * radius)], rng.Range(4.5f, 6f)) { Wide = 5f, Deep = 0.9f, Winds = 2f });
        plan.Landmark = (new Vector2(pillars[0].P, pillars[0].Q), 11f);
        plan.Start = new Vector2(-0.5f * radius, -0.18f * radius + 7f);
        return plan;
    }

    private static Plan Ring(ref Rng rng, uint noise)
    {
        float outer = rng.Range(42f, 45.5f), inner = rng.Range(12.5f, 16f), low = 9f, high = rng.Range(20f, 25f), aside = rng.Range(-5f, 3f), cross = rng.Range(0.6f, 2.5f) * (rng.Chance(0.5f) ? 1f : -1f);
        bool barred = rng.Chance(0.6f);
        float dips = rng.Range(0.15f, 0.35f);
        float Slope(float p, float q) => 0.5f + 0.5f * MathF.Cos(MathF.Atan2(q, p));
        var plan = new Plan
        {
            Inside = (p, q) =>
            {
                float hole = Length(p - aside, q) - inner + 3f * Rough(p, q, 9f, noise + 1, 3);
                if (barred) hole = Higher(hole, 2.8f - Line(aside - 24f * MathF.Cos(cross), -24f * MathF.Sin(cross), aside + 24f * MathF.Cos(cross), 24f * MathF.Sin(cross), p, q).Away + 0.8f * Rough(p, q, 7f, noise + 1, 2), 2f);
                return MathF.Min(outer - Length(p, q) + 5f * Rough(p, q, 19f, noise, 4), hole);
            },
            High = (p, q) =>
            {
                float r = Length(p - 0.5f * aside, q), up = Slope(p, q);
                // Across the hole it takes the height of both ends.
                if (r < inner) up += (0.5f + 0.5f * p / inner * 0.8f - up) * (1f - r / inner);
                float h = low + (high - low) * (up * up * 0.35f + up * 0.65f);
                h += 0.1f * (r - 0.5f * (outer + inner)) + 2f * Ease(outer - 9f, outer - 2f, r);
                return h + 1.8f * Rough(p, q, 16f, noise + 2) + 0.5f * Rough(p, q, 7f, noise + 3);
            },
            Fits = [Work.Tank, Work.Plug, Work.Mesa, Work.Scales, Work.Needle, Work.Sand, Work.Winding, Work.Basins, Work.Stopper],
        };
        plan.Rock.Bend = (p, q) => 40f - dips * Length(p, q) + 2f * Rough(p, q, 30f, noise + 4, 2);
        plan.Rock.Shows = 0.7f;
        float middle = 0.48f * (outer + inner);
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? 1f : -1f, falls = side * rng.Range(1.5f, 2.6f), from = side * rng.Range(0.2f, 0.45f);
            var into = new Vector2(aside, 0f);
            plan.Rivers.Add(new River([(middle + 4f) * Way(from), (middle + 1f) * Way(from + 0.35f * (falls - from)), (middle - 2f) * Way(from + 0.75f * (falls - from)), into + (inner + 4f) * Way(falls), into + (inner - 5f) * Way(falls + 0.1f * side)], rng.Range(2.6f, 4f)) { Wide = 3.4f });
        }
        plan.Landmark = (new Vector2(aside, 0f), inner + 8f);
        plan.Start = (middle + 3f) * Way(MathF.PI + rng.Range(-0.4f, 0.4f));
        return plan;
    }

    private static Plan Crescent(ref Rng rng, uint noise)
    {
        float radius = rng.Range(43f, 46f), bite = rng.Range(25f, 30f), off = rng.Range(21f, 25f), low = 8f, tall = rng.Range(15f, 19f), leans = rng.Range(-6f, 6f);
        // Two high steps or three low ones.
        float[] shelves = rng.Chance(0.5f) ? [rng.Range(9f, 11f), rng.Range(24f, 27f)] : [rng.Range(8f, 10f), rng.Range(18f, 20f), rng.Range(29f, 32f)];
        float Bay(float p, float q) => Length(p - off, q) - bite;
        var plan = new Plan
        {
            Inside = (p, q) => Lower(radius - Length(p, q) + 5f * Rough(p, q, 19f, noise, 4), Bay(p, q) + 3.5f * Rough(p, q, 12f, noise + 1, 4), 3f),
            High = (p, q) =>
            {
                float d = Bay(p, q) + 3f * Rough(p, q, 14f, noise + 2, 3), h = low - leans * Math.Clamp(q / radius, -1f, 1f) * 0.5f;
                for (int k = 0; k < shelves.Length; k++)
                {
                    float gentle = MathF.Max(1f - Ease(3f, 6.5f, MathF.Abs(q - (k - 1) * 17f - 6f)), 1f - Ease(3f, 6.5f, MathF.Abs(q + (k - 1) * 19f + 20f))), rise = tall / shelves.Length, over = 0.9f + (0.85f * rise - 0.9f) * gentle;
                    h += rise * Ease(shelves[k] - over, shelves[k] + over, d);
                }
                return h + 0.04f * d + 1.5f * Rough(p, q, 17f, noise + 3) + 0.5f * Rough(p, q, 7f, noise + 4);
            },
            Fits = [Work.Tank, Work.Plug, Work.Mesa, Work.Scales, Work.Needle, Work.Sand, Work.Winding, Work.Basins, Work.Stopper],
        };
        plan.Rock.Bend = (p, q) => 40f + 0.22f * p + 2.5f * Rough(p, q, 28f, noise + 5, 2);
        plan.Rock.Shows = 0.5f;
        float at = rng.Range(-9f, 9f);
        plan.Rivers.Add(new River([new(-radius + 7f, at), new(off - bite - 14f, at + rng.Range(-6f, 6f)), new(off - bite - 5f, 0.5f * at), new(off - bite + 7f, 0.4f * at)], rng.Range(4.5f, 6f)) { Wide = 4.4f });
        float side = at > 0f ? -1f : 1f;
        plan.Rivers.Add(new River([new(-18f, side * 30f), new(-9f, side * 27f), new(2f, side * 24f), new(8f, side * 17f)], rng.Range(2f, 3f)) { Wide = 2.8f });
        plan.Landmark = (new Vector2(-radius + 12f, at * 0.6f), 14f);
        plan.Start = new Vector2(off - bite - 9f, side * -14f);
        return plan;
    }

    private static Plan Twins(ref Rng rng, uint noise)
    {
        float one = rng.Range(19f, 23f), two = rng.Range(18.5f, 22.5f), left = -46f + one, right = 46f - two, high = rng.Range(19f, 24f), low = 8f, skew = rng.Range(-7f, 7f), level = low + rng.Range(1.8f, 2.4f);
        float first = rng.Range(-9f, -4f), second = rng.Range(6f, 12f);
        var plan = new Plan
        {
            Inside = (p, q) =>
            {
                float d = MathF.Max(one - Length(p - left, q + skew), two - Length(p - right, q - skew)) + 4f * Rough(p, q, 15f, noise, 4);
                float neck = MathF.Max(3.9f - Line(left + 8f, first - 0.5f * skew, right - 8f, first + 0.5f * skew, p, q).Away, 2.7f - Line(left + 8f, second - 0.5f * skew, right - 8f, second + 0.5f * skew, p, q).Away);
                return Higher(d, neck + 0.9f * Rough(p, q, 9f, noise + 1, 2), 3f);
            },
            High = (p, q) =>
            {
                float share = Ease(left + one - 5f, right - two + 6f, p), a = Length(p - left, q + skew), b = Length(p - right, q - skew);
                float upper = high + 3f * Rough(p, q, 17f, noise + 2) - 2.2f * Bump(a, 0.45f * one) + 1.5f * Ease(one - 7f, one, a);
                float lower = low + 3.4f * Ease(0.35f * two, two - 3f, b) + 1f * Rough(p, q, 13f, noise + 3);
                return upper + (lower - upper) * share + 0.5f * Rough(p, q, 7f, noise + 4);
            },
            Wet = 0.42f,
            Fits = [Work.Rafts, Work.Tank, Work.Mesa, Work.Scales, Work.Needle, Work.Sand, Work.Basins, Work.Stopper],
        };
        float folds = rng.Range(2.5f, 4.5f);
        plan.Rock.Bend = (p, q) => 40f + folds * MathF.Sin(p * 0.12f + 0.05f * q) + 1.5f * Rough(p, q, 25f, noise + 5, 2);
        plan.Rock.Shows = 0.6f;
        plan.Pools.Add(new Pool(new Vector2(right, skew), 0.75f * two, level));
        float rate = rng.Range(3.5f, 5f);
        plan.Rivers.Add(new River([new(left - 0.35f * one, -skew - 6f), new(left + 0.4f * one, first - 2f), new(left + one + 1f, first), new(right - two + 2f, first), new(right - 0.3f * two, 0.4f * first + 0.5f * skew)], rate) { Winds = 0.7f, Wide = 3.4f, Deep = 0.9f });
        float out_ = rng.Range(-0.9f, 0.9f);
        plan.Rivers.Add(new River([new Vector2(right, skew) + 0.45f * two * Way(out_), new Vector2(right, skew) + 0.8f * two * Way(out_), new Vector2(right, skew) + (two + 7f) * Way(out_)], 0f) { Deep = 0f, Wide = 4.2f, Falls = 0.045f, From = (level, rate) });
        plan.Landmark = (new Vector2(0.5f * (left + one + right - two), 0.5f * (first + second)), 14f);
        plan.Start = new Vector2(left + 0.2f * one, -skew + 7f);
        return plan;
    }

    private static Plan Slab(ref Rng rng, uint noise)
    {
        int sides = 5 + rng.Next(3);
        var cuts = new (float X, float Y, float Far)[sides];
        float turn = rng.Range(0f, 6f);
        for (int k = 0; k < sides; k++)
        {
            float angle = turn + (k + rng.Range(-0.28f, 0.28f)) * MathF.Tau / sides;
            cuts[k] = (MathF.Cos(angle), MathF.Sin(angle), rng.Range(33f, 43f));
        }
        float period = rng.Range(21f, 27f), rise = rng.Range(5.2f, 6.8f), phase = rng.Range(0f, 1f), low = 9f, dip = rise / (0.86f * period);
        (float Ramp, float Second, float Wide) Ramps(int k)
        {
            uint h = Noise.Hash(k, 17, noise);
            float at = (h & 1023) / 1023f * 40f - 20f, apart = 17f + (h >> 12 & 1023) / 1023f * 16f;
            return (at, (h >> 28 & 3) == 0 ? 99f : at > 0f ? at - apart : at + apart, 2.5f + 3.5f * (h >> 24 & 15) / 15f);
        }
        (int Which, float Along) Bed(float p, float q)
        {
            float at = (p + 2.5f * Rough(p, q, 24f, noise + 1, 3)) / period + phase;
            int k = (int)MathF.Floor(at);
            return (k, at - k);
        }
        var plan = new Plan
        {
            Inside = (p, q) => cuts.Min(c => c.Far - c.X * p - c.Y * q) + 1.3f * Rough(p, q, 8f, noise, 3),
            High = (p, q) =>
            {
                var (k, along) = Bed(p, q);
                var (ramp, second, broad) = Ramps(k);
                // It climbs slowly along the bed and drops off at its end, except where the end came down.
                float gentle = 1f - Ease(broad, broad + 3.5f, MathF.Min(MathF.Abs(q - ramp), MathF.Abs(q - second))), drop = 0.1f + 0.24f * gentle;
                float h = along < 1f - drop ? along / (1f - drop) : 1f - Ease(1f - drop, 1f, along);
                return low + rise * h + 0.05f * p + 0.4f * Rough(p, q, 9f, noise + 2);
            },
            Fits = [Work.Tank, Work.Plug, Work.Mesa, Work.Scales, Work.Needle, Work.Sand, Work.Stopper, Work.Lifts, Work.Lifts],
            Fine = 0.25f,
        };
        // All beds lie along the slabs. The top one of each is hard, so that whole slopes are bare rock.
        plan.Rock.Bend = (p, q) => 60f - (dip + 0.05f) * (p + 2.5f * Rough(p, q, 24f, noise + 1, 3));
        for (int k = -3; k <= 4; k++)
        {
            float bed = low + 60f - dip * (k - phase) * period;
            plan.Rock.Caps.Add((bed - 1.1f, bed + 0.6f));
        }
        plan.Rock.Shows = 0f;
        plan.Rock.Soft = (0.9f, 1.6f);
        plan.Rock.Hard = (0.3f, 0.6f);
        // The rivers run in the furrows.
        int runs = 0;
        for (int k = -2; k <= 2 && runs < 2; k++)
        {
            float at = (k - phase + 0.1f) * period, side = runs == 0 ? 1f : -1f;
            if (MathF.Abs(at) > 19f) continue;
            plan.Rivers.Add(new River([new(at, -side * rng.Range(6f, 20f)), new(at, side * 8f), new(at, side * 24f), new(at + rng.Range(-4f, 4f), side * 52f)], rng.Range(2.8f, 4f)) { Winds = 0.8f, Deep = 1.2f });
            runs++;
        }
        float ridge = MathF.Round(phase) - phase + 0.86f;
        plan.Landmark = (new Vector2(ridge * period, 0f), 10f);
        plan.Start = new Vector2((0.5f - phase) * period, rng.Range(-8f, 8f));
        return plan;
    }

    private static Plan Shell(ref Rng rng, uint noise)
    {
        float start = rng.Range(37f, 41f), wide = rng.Range(11.8f, 15.5f), climb = rng.Range(5f, 7.5f), low = 8f, flat = rng.Range(0.8f, 1f), begins = rng.Range(0f, 0.38f);
        // The summit is not in the middle, and there is a spike on it, or a lake in it, or neither.
        Vector2 aside = Way(rng.Range(0f, MathF.Tau)) * rng.Range(0f, 5.5f);
        int crown = rng.Next(3);
        var spike = new Vector2(-3.5f, 1.5f);
        float tall = rng.Range(7f, 11f);
        // From the land to a round and even shell, and back.
        (float X, float Y) In(float p, float q)
        {
            q /= flat;
            float share = MathF.Max(1f - (p * p + q * q) / (start * start), 0f);
            return (p - aside.X * share, q - aside.Y * share);
        }
        Vector2 Out(Vector2 to)
        {
            Vector2 at = to;
            for (int n = 0; n < 12; n++) at = to + aside * MathF.Max(1f - at.LengthSquared() / (start * start), 0f);
            return at with { Y = at.Y * flat };
        }
        static float Turn(float x, float y) => MathF.Atan2(y, x) / MathF.Tau is var turn && turn < 0f ? turn + 1f : turn;
        // How many times one has gone round, and how far one is from the middle of the way, outwards positive.
        (float Turns, float Off) Where(float p, float q)
        {
            var (x, y) = In(p, q);
            float r = Length(x, y) + 1.2f * Rough(p, q, 16f, noise + 1, 2), turn = Turn(x, y), whole = MathF.Max(MathF.Round((start - r) / wide - turn), 0f) + turn;
            return (whole, r - (start - wide * whole));
        }
        float most = (start - 8f) / wide;
        var plan = new Plan
        {
            Inside = (p, q) =>
            {
                var (x, y) = In(p, q);
                float turn = Turn(x, y);
                // The first turn begins at a mouth. What was there before it has broken off.
                if (turn < begins) turn += 1f;
                return start - wide * turn + 0.5f * wide + 0.8f - Length(x, y) + 2f * Rough(p, q, 11f, noise, 3);
            },
            High = (p, q) =>
            {
                var (turns, off) = Where(p, q);
                float h = low + climb * (MathF.Min(turns, most) - begins), next = low + climb * (MathF.Min(turns + 1f, most) - begins);
                // Inside it is the wall to the next turn, and at the foot of that a gutter.
                h += (next - h) * Ease(-0.5f * wide + 1.9f, -0.5f * wide, off);
                h += 0.05f * off + 0.35f * Rough(p, q, 8f, noise + 2);
                if (crown == 0) return h;
                var (x, y) = In(p, q);
                if (crown == 1) return h - 2.1f * Bump(Length(x, y), 4.2f);
                float away = Length(x - spike.X, y - spike.Y) + 0.8f * Rough(p, q, 3.5f, noise + 4, 2);
                return away < 7f ? MathF.Max(h, h + tall - 4.4f * MathF.Max(away - 1.5f, 0f)) : h;
            },
            Fits = [Work.Needle, Work.Sand, Work.Lifts, Work.Lifts, Work.Scales, Work.Scales, Work.Plug, Work.Stopper],
            Fine = 0.25f,
        };
        if (crown == 2) plan.Aloft.Add((Out(spike), 4.2f));
        plan.Rock.Soft = (0.8f, 1.6f);
        plan.Rock.Hard = (0.4f, 0.8f);
        plan.Rock.Shows = 0.1f;
        plan.Rock.Bend = (p, q) => 30f + 0.8f * Rough(p, q, 35f, noise + 3, 2);
        // Down the way for a while, then over its side and down to the turn below, and again.
        var through = new List<Vector2> { Out(new Vector2(1.5f, 1f)) };
        float turns = most - 0.35f, along = rng.Range(0.12f, 0.4f);
        void On(float out_) => through.Add(Out((start - wide * turns + out_ * wide) * Way(turns * MathF.Tau)));
        while (true)
        {
            On(-0.18f);
            turns -= MathF.Min(along, MathF.Max(turns - begins - 0.15f, 0.05f));
            On(-0.18f);
            turns -= 0.12f;
            On(0.5f);
            turns -= 0.06f;
            if (turns - 1f < begins) break;
            turns -= 1f;
        }
        // There is no turn below the last one.
        On(1.1f);
        plan.Rivers.Add(new River([.. through], rng.Range(2.6f, 3.6f)) { Winds = 0.4f, Wide = 3f, Deep = 0.8f, Wall = 2f, Falls = 0.03f });
        plan.Landmark = (Out(default), 1.5f * wide);
        plan.Start = Out((start - wide * (begins + 0.12f) + 1f) * Way((begins + 0.12f) * MathF.Tau));
        return plan;
    }

    private static Plan Cracks(ref Rng rng, uint noise)
    {
        const int reach = 5, across = 2 * reach + 1;
        float radius = rng.Range(40f, 44f), size = rng.Range(22f, 27f), narrow = rng.Range(1.9f, 2.5f), low = 9f, joined = rng.Range(0.25f, 0.34f);
        var blocks = new (float P, float Q, float Top)[across * across];
        for (int j = -reach; j <= reach; j++)
            for (int i = -reach; i <= reach; i++)
            {
                uint h = Noise.Hash(i, j, noise + 1);
                float a = ((h & 255) / 255f - 0.5f) * 0.62f, b = ((h >> 8 & 255) / 255f - 0.5f) * 0.62f;
                blocks[(j + reach) * across + i + reach] = ((i + 0.5f + a + (j & 1) * 0.5f) * size, (j + 0.5f + b) * size * 0.9f, low + 4.5f + 2f * (h >> 16 & 3) + 0.8f * ((h >> 20 & 255) / 255f));
            }
        static uint Pair(int one, int two, uint seed) => Noise.Hash(Math.Min(one, two), Math.Max(one, two), seed);
        // Some have never come apart. From every group of those something has come down into a crack, towards the middle of the land if it can be: there one gets up to it, and over to the next.
        int[] group = [.. Enumerable.Range(0, blocks.Length)];
        // Those that lie too far out are gone. The rest are whole, and make the outline.
        bool Gone(int k) => Length(blocks[k].P, blocks[k].Q) > radius - 2.5f;
        // Only in the middle, or there would be cracks out at the edge that lead nowhere.
        bool Whole(int k, int l) => (Pair(k, l, noise + 4) & 1023) / 1023f < joined && Length(blocks[k].P + blocks[l].P, blocks[k].Q + blocks[l].Q) < radius;
        int Of_(int k) => group[k] == k ? k : group[k] = Of_(group[k]);
        var near = new List<(int K, int L, float P, float Q, float Away)>();
        for (int k = 0; k < blocks.Length; k++)
            for (int l = k + 1; l < blocks.Length; l++)
            {
                var (one, two) = (blocks[k], blocks[l]);
                float p = 0.5f * (one.P + two.P), q = 0.5f * (one.Q + two.Q);
                // Only those that touch: nobody else is nearer to the place half way between them.
                if (Length(two.P - one.P, two.Q - one.Q) > 1.35f * size || Gone(k) || Gone(l) || blocks.Any(b => b != one && b != two && Length(b.P - p, b.Q - q) < 0.52f * Length(two.P - one.P, two.Q - one.Q))) continue;
                if (Whole(k, l)) group[Of_(k)] = Of_(l);
                else near.Add((k, l, p, q, Length(p, q)));
            }
        var heaps = new List<(float P, float Q, float Top, float X, float Y)>();
        var served = new HashSet<int>();
        foreach (var (k, l, p, q, _) in near.OrderBy(n => n.Away))
        {
            if (served.Contains(Of_(k)) && served.Contains(Of_(l))) continue;
            served.Add(Of_(k));
            served.Add(Of_(l));
            Vector2 over = Vector2.Normalize(new Vector2(blocks[l].P - blocks[k].P, blocks[l].Q - blocks[k].Q));
            heaps.Add((p, q, MathF.Max(blocks[k].Top, blocks[l].Top) - 0.3f, over.X, over.Y));
        }
        // It lies as steep as loose matter can, a little longer along the crack than across it.
        float Heap(float p, float q)
        {
            float h = -99f, rough = 2.2f * Rough(p, q, 6f, noise + 8);
            foreach (var (hp, hq, high, ox, oy) in heaps)
            {
                float dx = p - hp, dy = q - hq, over = dx * ox + dy * oy, along = dx * oy - dy * ox, far = Length(1.15f * over, 0.9f * along);
                if (far < 20f) h = MathF.Max(h, high - 0.6f * MathF.Max(far + rough - 1.8f, 0f));
            }
            return h;
        }
        // How far it is to the nearest crack, and how high the block is there, with whatever it grew together with.
        (float Away, float Top, float Out) Of(float p, float q)
        {
            p += 2.6f * Rough(p, q, 14f, noise + 2, 2);
            q += 2.6f * Rough(p, q, 14f, noise + 3, 2);
            int j0 = Math.Clamp((int)MathF.Floor(q / (size * 0.9f)) + reach, 2, across - 3), i0 = Math.Clamp((int)MathF.Floor(p / size) + reach, 2, across - 3), own = 0;
            float best = float.MaxValue;
            for (int j = j0 - 1; j <= j0 + 1; j++)
                for (int i = i0 - 2; i <= i0 + 1; i++)
                    if (blocks[j * across + i] is var b && Length(b.P - p, b.Q - q) is var d && d < best) (best, own) = (d, j * across + i);
            var here = blocks[own];
            // How far it is to the nearest of those that are gone, or how far it is into one of them.
            float away = 99f, top = here.Top, out_ = 99f;
            bool gone = Gone(own);
            for (int j = Math.Max(own / across - 2, 0); j <= Math.Min(own / across + 2, across - 1); j++)
                for (int i = Math.Max(own % across - 2, 0); i <= Math.Min(own % across + 2, across - 1); i++)
                {
                    int k = j * across + i;
                    var b = blocks[k];
                    float between = Length(b.P - here.P, b.Q - here.Q);
                    if (k == own || between > 2.1f * size) continue;
                    // To the line half way between the two.
                    float far = Length(b.P - p, b.Q - q), e = (far * far - best * best) / (2f * between);
                    if (Gone(k) != gone) out_ = MathF.Min(out_, e);
                    if (Whole(own, k)) top += (b.Top - here.Top) * 0.5f * (1f - Ease(0f, 6f, e));
                    else if (e < away) away = e;
                }
            return (away, top, gone ? -out_ : out_);
        }
        var plan = new Plan
        {
            Inside = (p, q) =>
            {
                float d = radius + 6f - Length(p, q) + 4f * Rough(p, q, 17f, noise, 3);
                if (d < -4f) return d;
                var (away, _, out_) = Of(p, q);
                d = MathF.Min(d, out_ - narrow - 0.4f + 0.7f * Rough(p, q, 5f, noise + 9, 2));
                // Where a crack comes to the edge it is wider.
                return MathF.Min(d, d - 4f + 2.4f * MathF.Max(away - narrow, 0f) + 4f * Ease(2f, 9f, d));
            },
            High = (p, q) =>
            {
                var (away, top, _) = Of(p, q);
                float floor = low - 0.07f * Length(p, q) + 0.4f * Rough(p, q, 9f, noise + 5);
                return MathF.Max(MathF.Min(top + 0.5f * Rough(p, q, 9f, noise + 6), floor + 4.6f * MathF.Max(away - narrow, 0f)), Heap(p, q));
            },
            Loose = (p, q) =>
            {
                float heap = Heap(p, q);
                if (heap < 0f) return 0f;
                var (away, top, _) = Of(p, q);
                float under = MathF.Min(top, low - 0.07f * Length(p, q) + 4.6f * MathF.Max(away - narrow, 0f));
                return MathF.Min(0.5f * MathF.Max(heap - under, 0f), 1f);
            },
            Fits = [Work.Stopper, Work.Stopper, Work.Lifts, Work.Lifts, Work.Needle, Work.Sand, Work.Scales, Work.Scales, Work.Tank],
            Fine = 0.3f,
        };
        plan.Rock.Soft = (1.8f, 2.8f);
        plan.Rock.Hard = (0.8f, 1.4f);
        plan.Rock.Shows = 0.2f;
        plan.Rock.Bend = (p, q) => 30f + 0.8f * Rough(p, q, 40f, noise + 7, 2);
        plan.Wells.Add((new Vector2(rng.Range(-14f, -3f), rng.Range(-8f, 8f)), rng.Range(3.4f, 4.8f)));
        plan.Wells.Add((new Vector2(rng.Range(3f, 14f), rng.Range(-10f, 10f)), rng.Range(3.4f, 4.8f)));
        plan.Landmark = (default, 16f);
        return plan;
    }

    private static Plan Dunes(ref Rng rng, uint noise)
    {
        float half = rng.Range(42f, 46f), wide = rng.Range(30f, 37f), length = rng.Range(14f, 18f), tall = rng.Range(2.7f, 3.5f), low = 8f, phase = rng.Range(0f, 9f);
        var oasis = new Vector2(rng.Range(-8f, 8f), rng.Range(-8f, 8f));
        var knobs = new (float P, float Q, float Radius, float Top)[3 + rng.Next(3)];
        for (int k = 0; k < knobs.Length; k++)
            for (int tries = 0; tries < 60; tries++)
            {
                float angle = rng.Range(0f, MathF.Tau), out_ = rng.Range(0.42f, 0.74f), r = rng.Range(3.2f, 5.6f), p = MathF.Cos(angle) * out_ * half, q = MathF.Sin(angle) * out_ * wide;
                if (knobs.Take(k).Any(o => Length(o.P - p, o.Q - q) < o.Radius + r + 9f) || Length(p - oasis.X, q - oasis.Y) < 17f) continue;
                knobs[k] = (p, q, r, low + rng.Range(6f, 9.5f));
                break;
            }
        float Base(float p, float q) => low + 2f * Rough(p, q, 30f, noise + 1, 2) - 0.015f * Length(p, q);
        float Waves(float p, float q)
        {
            float at = (p + 6f * Rough(p, q, 26f, noise + 2, 2) + 1.3f * Rough(p, q, 9f, noise + 3, 2)) / length + phase, u = at - MathF.Floor(at);
            float shape = u < 0.68f ? Ease(-0.12f, 0.74f, u) * 0.98f : Ease(1.03f, 0.66f, u), strong = Math.Clamp(0.75f + 0.9f * Rough(p, q, 21f, noise + 4, 2), 0.25f, 1.2f);
            return tall * shape * strong;
        }
        float Oasis(float p, float q) => Length(p - oasis.X, q - oasis.Y) + 2f * Rough(p, q, 9f, noise + 5, 2);
        var plan = new Plan
        {
            Inside = (p, q) => (1f - Length(p / half, q / wide)) * 0.5f * (half + wide) + 5f * Rough(p, q, 26f, noise, 2),
            High = (p, q) =>
            {
                float h = Base(p, q) + Waves(p, q), o = Oasis(p, q);
                h += (low - 2.6f - h) * (1f - Ease(6f, 12.5f, o));
                foreach (var (cp, cq, r, top) in knobs)
                {
                    float away = Length(p - cp, q - cq) + 1.2f * Rough(p, q, 5f, noise + 6, 2);
                    if (r > 0f) h = MathF.Max(h, top + 0.4f * Rough(p, q, 4f, noise + 7, 2) - 2.2f * MathF.Max(away - r, 0f));
                }
                return h;
            },
            Loose = (p, q) =>
            {
                float deep = 0.6f + Waves(p, q);
                foreach (var (cp, cq, r, _) in knobs) if (r > 0f) deep *= Ease(r + 0.5f, r + 4f, Length(p - cp, q - cq));
                return deep * Ease(5f, 13f, Oasis(p, q));
            },
            Crumbles = 1f,
            Fine = 0.06f,
            Fits = [Work.Sand, Work.Rafts, Work.Needle, Work.Needle, Work.Scales, Work.Mesa, Work.Tank, Work.Winding],
        };
        plan.Rock.Shows = 0f;
        plan.Rock.Soft = (0.8f, 1.5f);
        plan.Rock.Bend = (p, q) => 30f + 0.2f * p + 2f * Rough(p, q, 25f, noise + 8, 2);
        plan.Pools.Add(new Pool(oasis, 13f, low - 0.15f));
        float way = rng.Range(0f, MathF.Tau);
        // It wells up in the middle of the lake and leaves it at the side.
        plan.Rivers.Add(new River([oasis, oasis + 9f * Way(way), oasis + 22f * Way(way + 0.3f), oasis + 40f * Way(way), oasis + 62f * Way(way)], rng.Range(3.5f, 5f)) { Winds = 3f, Deep = 0f, Wide = 3.8f, Wall = 0.62f, Falls = 0.045f, From = (low - 0.15f, 0f) });
        plan.Landmark = (new Vector2(knobs[0].P, knobs[0].Q), 10f);
        plan.Start = oasis + 16f * Way(way + 2.4f);
        return plan;
    }

    private static Plan Fen(ref Rng rng, uint noise)
    {
        float radius = rng.Range(40f, 44f), low = 8f, level = low + 0.55f, grain = rng.Range(8f, 12f), drowned = rng.Range(-0.12f, 0.02f);
        var rocks = new (float P, float Q, float Top)[3 + rng.Next(4)];
        for (int k = 0; k < rocks.Length; k++) rocks[k] = Way(rng.Range(0f, MathF.Tau)) * (rng.Range(0.15f, 0.72f) * radius) is var at ? (at.X, at.Y, low + (k == 0 ? rng.Range(9f, 13f) : rng.Range(2.5f, 6f))) : default;
        var eyes = new Vector2[2 + rng.Next(2)];
        for (int k = 0; k < eyes.Length; k++)
            for (int tries = 0; tries < 60; tries++)
            {
                eyes[k] = Way(rng.Range(0f, MathF.Tau)) * (rng.Range(0.1f, 0.62f) * radius);
                if (!rocks.Any(r => Length(r.P - eyes[k].X, r.Q - eyes[k].Y) < 11f) && !eyes.Take(k).Any(o => Vector2.Distance(o, eyes[k]) < 15f)) break;
            }
        var plan = new Plan
        {
            Inside = (p, q) => radius - Length(p, q) + 11f * Rough(p, q, 18f, noise, 5),
            High = (p, q) =>
            {
                float isles = Rough(p, q, grain, noise + 1, 4) - drowned, h = low + 1.9f * MathF.Max(isles, 0f) / (0.35f + MathF.Max(isles, 0f)) + 1.6f * MathF.Min(isles, 0f);
                // A low bank all around holds it.
                h = MathF.Max(h, low + 1.15f * Ease(0.68f * radius, 0.86f * radius, Length(p, q) + 5f * Rough(p, q, 15f, noise + 2, 3)));
                foreach (var (cp, cq, top) in rocks)
                {
                    float away = Length(p - cp, q - cq) + 1f * Rough(p, q, 4f, noise + 3, 2);
                    h = MathF.Max(h, top - 3.6f * MathF.Max(away - 1.6f, 0f));
                    h = MathF.Max(h, low + 1.6f - 0.3f * MathF.Max(away - 3f, 0f));
                }
                // Here and there it is deep.
                foreach (Vector2 eye in eyes) h = MathF.Min(h, low - 2.4f + 3.4f * Ease(3f, 6.4f, Length(p - eye.X, q - eye.Y) + 1.2f * Rough(p, q, 6f, noise + 6, 2)) + (h - low - 1f) * Ease(4.6f, 6.4f, Length(p - eye.X, q - eye.Y)));
                return h;
            },
            Wet = 0.72f,
            Fine = 0.12f,
            Fits = [Work.Rafts, Work.Rafts, Work.Needle, Work.Needle, Work.Scales, Work.Mesa, Work.Sand],
        };
        foreach (var (p, q, top) in rocks) if (top > low + 3f) plan.Aloft.Add((new Vector2(p, q), 3.4f));
        float folds = rng.Range(2f, 3.5f), wave = rng.Range(0.16f, 0.26f);
        plan.Rock.Bend = (p, q) => 30f + folds * MathF.Sin(p * wave + 3f * Rough(p, q, 30f, noise + 4, 2)) + 3f * Rough(p, q, 17f, noise + 5, 3);
        plan.Rock.Soft = (0.5f, 1.1f);
        plan.Rock.Hard = (0.25f, 0.6f);
        plan.Rock.Shows = 0f;
        plan.Pools.Add(new Pool(default, 50f, level));
        float turn = rng.Range(0f, MathF.Tau);
        int outlets = 2 + rng.Next(2);
        float more = rng.Range(3f, 4.5f);
        for (int k = 0; k < outlets; k++)
        {
            float a = turn + k * MathF.Tau / outlets + rng.Range(-0.4f, 0.4f);
            plan.Rivers.Add(new River([0.5f * radius * Way(a), 0.8f * radius * Way(a + 0.1f), (radius + 9f) * Way(a)], k == 0 ? 0f : rng.Range(2.4f, 3.4f)) { Deep = 0f, Wide = 4.4f, Wall = 0.8f, Falls = 0.05f, From = (level, k == 0 ? more : 0f) });
        }
        plan.Rivers.Add(new River([default, 6f * Way(turn)], more) { Deep = 0.4f });
        plan.Landmark = (new Vector2(rocks[0].P, rocks[0].Q), 9f);
        return plan;
    }

    private static Vector2 Way(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
}
