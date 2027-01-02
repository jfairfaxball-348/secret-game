using System.Numerics;
using SecretGame.Core.Util;
using static SecretGame.Core.Lands.Shapes;

namespace SecretGame.Core.Lands;

/// <summary>
/// The seven forms of Quarter. Above, a land has the shape that fluid gave it. Here each of them has the shape that something heavy gave it, and that still stands there
/// (<see cref="Plan.Anchors"/>). So whoever looks at one of these lands from afar sees what everything on it goes by.
/// </summary>
internal static partial class Forms
{
    private static Plan Under(Form form, ref Rng rng, uint noise) => form switch
    {
        Form.Rings => Rings(ref rng, noise),
        Form.Poles => Poles(ref rng, noise),
        Form.Pocks => Pocks(ref rng, noise),
        Form.Anvil => Anvil(ref rng, noise),
        Form.Rift => Rift(ref rng, noise),
        Form.Knolls => Knolls(ref rng, noise),
        _ => Whorl(ref rng, noise),
    };

    /// <summary>What can be put onto any of them. Something that is held up only by weight is on most.</summary>
    private static readonly Work[] Usual = [Work.Held, Work.Held, Work.Held, Work.Tank, Work.Needle, Work.Needle, Work.Scales, Work.Sand, Work.Stopper, Work.Plug];

    private static Plan Rings(ref Rng rng, uint noise)
    {
        float radius = rng.Range(43f, 46.5f), top = rng.Range(16f, 19f), falls = rng.Range(0.13f, 0.18f), begins = rng.Range(0f, MathF.Tau), side = rng.Chance(0.5f) ? 1f : -1f;
        // Each wall has two ways through it, and none of them lies behind that of the wall before.
        var wall = new (float At, float High, float One, float Two, float Wide)[3];
        for (int k = 0; k < wall.Length; k++)
            wall[k] = (11.5f + 10.3f * k + rng.Range(-0.7f, 0.7f), rng.Range(4.2f, 5.6f) - 0.4f * k, begins + side * 2.3f * k, begins + side * 2.3f * k + MathF.PI + rng.Range(-0.5f, 0.5f), rng.Range(3f, 3.8f));
        float Floor(float r) => top - falls * r - 1.6f * Ease(4f, 8f, r);
        var plan = new Plan
        {
            Inside = (p, q) => radius - Length(p, q) + 3.4f * Rough(p, q, 15f, noise, 4),
            High = (p, q) =>
            {
                float r = Length(p, q) + 1.5f * Rough(p, q, 13f, noise + 1, 3), turn = MathF.Atan2(q, p), h = Floor(r) + 0.5f * Rough(p, q, 9f, noise + 2);
                foreach (var (at, high, one, two, wide) in wall)
                {
                    float off = r - at;
                    if (MathF.Abs(off) > 6f) continue;
                    // Steep towards whatever threw them up, and a slope on the other side.
                    float shape = off < 0f ? 1f - Ease(1f, 3f, -off) : 1f - Ease(1f, 5.4f, off);
                    float near = at * MathF.Min(MathF.Abs(Turned(turn - one)), MathF.Abs(Turned(turn - two)));
                    h += high * shape * Ease(wide * 0.62f, wide * 1.55f, near) * (1f + 0.22f * Rough(p, q, 7f, noise + 3, 2));
                }
                return h;
            },
            Fits = Usual,
            Fine = 0.3f,
        };
        plan.Rock.Bend = (p, q) => 34f + 2.6f * MathF.Sin(0.61f * Length(p, q)) + 1.2f * Rough(p, q, 24f, noise + 4, 2);
        plan.Rock.Shows = 0.2f;
        plan.Anchors.Add((default, rng.Range(74f, 88f), 1f));
        // One river, which has to go by the same gates as everybody else.
        float a = wall[1].One, b = wall[2].One, half = side * 0.5f * Turned(side * (b - a) is var t && t < 0f ? t + MathF.Tau : t);
        var through = new List<Vector2>();
        float inner = 0.5f * (wall[0].At + wall[1].At) + 0.7f, outer = 0.5f * (wall[1].At + wall[2].At) + 0.7f;
        for (float k = 2.2f; k > 0.2f; k -= 0.65f) through.Add(inner * Way(a - side * k));
        through.Add(wall[1].At * Way(a));
        for (float k = 0.3f; k < 0.95f; k += 0.3f) through.Add(outer * Way(a + side * k * 2.3f));
        through.Add((wall[2].At + 0.5f) * Way(b));
        through.Add((radius + 7f) * Way(b + side * 0.12f));
        plan.Rivers.Add(new River([.. through], rng.Range(3.6f, 4.8f)) { Wide = 3.2f, Winds = 0.5f, Deep = 1f, Falls = 0.022f });
        plan.Landmark = (default, 13f);
        plan.Start = (outer + 1f) * Way(b + MathF.PI);
        plan.Wet = 0.34f;
        return plan;
    }

    private static Plan Poles(ref Rng rng, uint noise)
    {
        float apart = rng.Range(20f, 23.5f), low = 15f, half = rng.Range(44f, 46.5f), wide = rng.Range(32f, 36f), tall = rng.Range(8f, 11f), other = rng.Range(6.5f, 9f), ridge = rng.Range(3.2f, 4.4f);
        int lines = 4 + rng.Next(2);
        float phase = rng.Range(-0.35f, 0.35f);
        // Every line from one to the other is part of a circle. This goes around from one of them to the next.
        float Bow(float p, float q) => Turned(MathF.Atan2(q, p - apart) - MathF.Atan2(q, p + apart));
        var plan = new Plan
        {
            Inside = (p, q) => half * (1f - MathF.Sqrt(p * p / (half * half) + q * q / (wide * wide))) * 0.9f + 3.5f * Rough(p, q, 14f, noise, 4),
            High = (p, q) =>
            {
                float x = p + 1.6f * Rough(p, q, 15f, noise + 1, 3), y = q + 1.6f * Rough(p, q, 15f, noise + 2, 3);
                float one = Length(x - apart, y), two = Length(x + apart, y), near = MathF.Min(one, two);
                float h = low + 0.035f * p + 0.6f * Rough(p, q, 11f, noise + 3);
                float wave = 0.5f + 0.5f * MathF.Cos(lines * Bow(x, y) + phase);
                // Low in the middle, so that one gets across, and where they come together there is no room for them.
                float shows = Ease(5.5f, 11f, near) * (1f - 0.62f * Bump(x - 3f * MathF.Sin(0.13f * y), 4.2f)) * (1f - Ease(0.72f * wide, wide, MathF.Abs(q)) * 0.6f);
                h += ridge * Ease(0.34f, 0.92f, wave) * shows;
                h += tall * (1f - Ease(3.2f, 15f, one)) + other * (1f - Ease(3.2f, 13f, two));
                return h;
            },
            Fits = Usual,
            Fine = 0.3f,
        };
        plan.Rock.Bend = (p, q) => 30f + 1.7f * MathF.Cos(lines * Bow(p, q)) * Ease(4f, 10f, MathF.Min(Length(p - apart, q), Length(p + apart, q))) + 1.3f * Rough(p, q, 26f, noise + 4, 2);
        plan.Rock.Shows = 0.25f;
        bool first = rng.Chance(0.5f);
        plan.Anchors.Add((new Vector2(apart, 0f), 78f, first ? 1f : 0.62f));
        plan.Anchors.Add((new Vector2(-apart, 0f), 70f, first ? 0.62f : 1f));
        // Each river comes from the foot of one of the hills, runs along a furrow as far as the middle, and leaves the land there.
        for (int k = 0; k < 2; k++)
        {
            float side = k == 0 ? 1f : -1f, bow = Math.Clamp((MathF.PI * (k + 1) - phase) / lines, 0.35f, 2.2f);
            // The circle on which one sees the two under this angle.
            float middle = apart / MathF.Tan(bow), r = apart / MathF.Sin(bow);
            Vector2 On(float p) => new(p, side * (middle + MathF.Sqrt(MathF.Max(r * r - p * p, 1f))));
            plan.Rivers.Add(new River([On(side * 0.66f * apart), On(side * 0.3f * apart), On(-side * 2f), new(-side * 7f, side * 0.84f * wide), new(-side * 9f, side * (wide + 9f))], rng.Range(2.6f, 3.6f)) { Winds = 0.5f, Wide = 3f });
        }
        plan.Landmark = (new Vector2(first ? apart : -apart, 0f), 12f);
        plan.Start = new Vector2(0f, rng.Chance(0.5f) ? 7f : -7f);
        return plan;
    }

    private static Plan Pocks(ref Rng rng, uint noise)
    {
        float radius = rng.Range(42f, 46f), low = 14f;
        int many = 15 + rng.Next(6);
        var pits = new List<(float P, float Q, float R)>();
        for (int tries = 0; tries < 1200 && pits.Count < many; tries++)
        {
            float r = pits.Count == 0 ? rng.Range(12f, 14f) : pits.Count < 4 ? rng.Range(8f, 10.5f) : rng.Range(3f, 6.5f), p = rng.Range(-radius, radius), q = rng.Range(-radius, radius), away = Length(p, q);
            if (away > (pits.Count == 0 ? 0.35f * radius : radius - r - 1f) || pits.Any(o => Length(o.P - p, o.Q - q) < (o.R + r) * (pits.Count < 4 ? 1.05f : 0.86f))) continue;
            pits.Add((p, q, r));
        }
        var plan = new Plan
        {
            Inside = (p, q) => radius - Length(p, q) + 7f * Rough(p, q, 18f, noise, 4),
            High = (p, q) =>
            {
                float h = low + 2.4f * Rough(p, q, 26f, noise + 1) + 0.5f * Rough(p, q, 9f, noise + 2) + 0.05f * p, bent = 1f + 0.14f * Rough(p, q, 7f, noise + 3, 2);
                foreach (var (cp, cq, r) in pits)
                {
                    float at = Length(p - cp, q - cq) * bent / r;
                    if (at > 1.7f) continue;
                    float deep = 0.27f * r + 0.5f, rim = 0.12f * r + 0.4f;
                    // A level bottom, a bowl up to the rim, and what was thrown out around it.
                    h += at < 1f ? -deep + (deep + rim) * Ease(0.18f, 1.06f, at) : rim * (1f - Ease(1f, 1.7f, at));
                }
                return h;
            },
            Fits = [Work.Rafts, .. Usual],
            Fine = 0.25f,
        };
        plan.Rock.Bend = (p, q) => 34f - 0.12f * Length(p - pits[0].P, q - pits[0].Q) + 2f * Rough(p, q, 22f, noise + 4, 3);
        plan.Rock.Shows = 0.15f;
        plan.Anchors.Add((new Vector2(pits[0].P, pits[0].Q), 86f, 1f));
        plan.Anchors.Add((new Vector2(pits[2].P, pits[2].Q), 48f, rng.Range(0.7f, 1f)));
        // A small one in some of the small ones, as it came down.
        foreach (var (p, q, r) in pits.Skip(4).Where(c => c.R is > 3.4f and < 5f).Take(3)) plan.Anchors.Add((new Vector2(p, q), 12f, rng.Range(0.55f, 0.95f)));
        var (lp, lq, lr) = pits[1];
        float level = low + 0.05f * lp - 0.27f * lr + 1.7f, out_ = MathF.Atan2(lq, lp);
        plan.Pools.Add(new Pool(new Vector2(lp, lq), lr, level));
        plan.Rivers.Add(new River([new Vector2(lp, lq) + 0.35f * lr * Way(out_), new Vector2(lp, lq) + 0.9f * lr * Way(out_), (radius + 8f) * Way(out_)], 0f) { Deep = 0f, Wide = 3.6f, Falls = 0.04f, From = (level, 3.6f) });
        Vector2 from = new(pits[3].P, pits[3].Q);
        plan.Rivers.Add(new River([from + 0.95f * pits[3].R * Way(MathF.Atan2(lq - from.Y, lp - from.X)), 0.5f * (from + new Vector2(lp, lq)), new Vector2(lp, lq) + 0.5f * lr * Way(out_ + 2.4f)], rng.Range(3f, 4f)) { Wide = 3f, Winds = 2.5f });
        plan.Landmark = (new Vector2(pits[0].P, pits[0].Q), 15f);
        plan.Start = new Vector2(pits[0].P, pits[0].Q) + (pits[0].R + 5.5f) * Way(MathF.Atan2(pits[0].Q - lq, pits[0].P - lp));
        plan.Wet = 0.32f;
        return plan;
    }

    private static Plan Anvil(ref Rng rng, uint noise)
    {
        float radius = rng.Range(41.5f, 45f), low = 8f, tall = rng.Range(9.5f, 12.5f), half = rng.Range(13f, 16f), thick = rng.Range(7.5f, 9.5f), one = rng.Range(28f, 33f), two = rng.Range(21f, 26f), bent = rng.Range(-7f, 7f);
        float ramp = rng.Chance(0.5f) ? 1f : -1f;
        // Above zero on the block: a back, and two horns that get thinner.
        float Block(float p, float q)
        {
            var (a, along) = Line(0.6f * half, 0f, one, bent, p, q);
            var (b, back) = Line(-0.6f * half, 0f, -two, -0.7f * bent, p, q);
            float d = Lower(half - MathF.Abs(p), thick - MathF.Abs(q), 4f);
            d = Higher(d, 0.72f * thick * (1f - 0.8f * along) - a, 3f);
            return Higher(d, 0.72f * thick * (1f - 0.75f * back) - b, 3f) + 0.9f * Rough(p, q, 8f, noise + 1, 3);
        }
        // Two ways up, one along either side, so wide that the heavy get up as well.
        float Up(float p, float q)
        {
            var (a, t) = Line(-ramp * (half + 12f), ramp * (thick + 4.2f), ramp * 4f, ramp * (thick + 1.6f), p, q);
            var (b, s) = Line(ramp * (half + 12f), -ramp * (thick + 4.2f), -ramp * 4f, -ramp * (thick + 1.6f), p, q);
            return MathF.Max(a < 6f ? low + tall * Ease(0f, 0.97f, t) - 2.4f * MathF.Max(a - 2.9f, 0f) : 0f, b < 6f ? low + tall * Ease(0f, 0.97f, s) - 2.4f * MathF.Max(b - 2.9f, 0f) : 0f);
        }
        var plan = new Plan
        {
            Inside = (p, q) => radius - Length(p, q * 1.12f) + 6f * Rough(p, q, 17f, noise, 4),
            High = (p, q) =>
            {
                float d = Block(p, q), floor = low + 1.2f * Rough(p, q, 18f, noise + 2) + 0.5f * Rough(p, q, 8f, noise + 3) - 0.03f * p + 3f * Ease(radius - 11f, radius, Length(p, q * 1.12f));
                // What came down lies at its foot, and under the top it is a little drawn in.
                float h = MathF.Max(floor + 1.1f * Ease(-4.5f, -0.5f, d), low + (tall + 0.4f * Rough(p, q, 7f, noise + 4, 2)) * Ease(-0.4f, 1.3f, d));
                return Higher(h, Up(p, q), 0.8f);
            },
            Fits = Usual,
            Fine = 0.3f,
        };
        plan.Rock.Bend = (p, q) => 36f + 0.02f * p * p / 10f + 1.1f * Rough(p, q, 30f, noise + 5, 2);
        plan.Rock.Caps.Add((low + tall - 1.1f + 36f, low + tall + 0.7f + 36f));
        plan.Rock.Shows = 0.3f;
        plan.Anchors.Add((new Vector2(0f, 0f), 84f, 1f));
        plan.Anchors.Add((new Vector2(-0.55f * radius, 0.5f * ramp * radius), 46f, rng.Range(0.3f, 0.55f)));
        // It wells up on top, runs along a horn and falls off its end.
        plan.Rivers.Add(new River([new(0.5f * half, 1.5f), new(0.5f * (half + one), 0.45f * bent), new(one + 1f, bent), new(one + 4f, 1.15f * bent), new(radius + 8f, 1.5f * bent)], rng.Range(3f, 4f)) { Wide = 2.6f, Winds = 0.3f, Deep = 0.9f });
        plan.Rivers.Add(new River([new(-two - 4f, -0.9f * bent - ramp * 10f), new(-10f, -ramp * (thick + 13f)), new(10f, -ramp * (thick + 15f)), new(0.6f * radius, -ramp * 0.95f * radius)], rng.Range(2.4f, 3.2f)) { Wide = 3f });
        plan.Landmark = (default, 14f);
        plan.Start = new Vector2(-ramp * (half + 15f), ramp * (thick + 8f));
        return plan;
    }

    private static Plan Rift(ref Rng rng, uint noise)
    {
        float half = rng.Range(43.5f, 46.5f), wide = rng.Range(34f, 39f), high = rng.Range(17.5f, 20f), deep = rng.Range(9f, 11.5f), swings = rng.Range(5f, 8f), long_ = rng.Range(0.07f, 0.095f), begins = rng.Range(0f, 6f), step = rng.Range(1.4f, 3f);
        float Axis(float p) => swings * MathF.Sin(p * long_ + begins) + 1.8f * MathF.Sin(p * 2.7f * long_);
        // Narrow in two places, where one is drawn across from the other side.
        float one = rng.Range(-20f, -13f), two = rng.Range(12f, 19f);
        float Gap(float p) => 6.4f - 3.3f * Bump(p - one, 5f) - 3.3f * Bump(p - two, 5f) + 2.2f * Ease(0.66f * half, half, MathF.Abs(p));
        var plan = new Plan
        {
            Inside = (p, q) => Lower(half - MathF.Abs(p), wide - MathF.Abs(q), 14f) + 5f * Rough(p, q, 17f, noise, 4),
            High = (p, q) =>
            {
                float off = q - Axis(p) + 1.1f * Rough(p, q, 7f, noise + 1, 3), side = MathF.Sign(off), gap = Gap(p);
                float plain = high + side * 0.5f * step + 1.3f * Rough(p, q, 21f, noise + 2) + 0.4f * Rough(p, q, 8f, noise + 3) - 2.2f * Ease(0.45f * wide, wide, MathF.Abs(q));
                // At either end the one or the other side comes down in a long slope, and that is the way in and out.
                float slope = MathF.Max(1f - Ease(4f, 13f, MathF.Abs(p - side * 0.72f * half)), 1f - Ease(3f, 11f, MathF.Abs(p + side * 0.28f * half))), reach = 1.6f + 15f * slope;
                return plain - deep * (1f - Ease(gap - 0.8f, gap + reach, MathF.Abs(off))) + 0.02f * p;
            },
            Fits = [Work.Lifts, .. Usual],
            Fine = 0.3f,
        };
        plan.Rock.Bend = (p, q) => 34f + 0.05f * (q - Axis(p)) + 1.6f * Rough(p, q, 32f, noise + 4, 2);
        plan.Rock.Shows = 0.45f;
        plan.Rock.Soft = (1f, 2.4f);
        plan.Anchors.Add((new Vector2(one, Axis(one) + 8.4f), 72f, 1f));
        plan.Anchors.Add((new Vector2(two, Axis(two) - 8.4f), 72f, 1f));
        plan.Anchors.Add((new Vector2(0.5f * (one + two), Axis(0.5f * (one + two)) + 15f), 24f, rng.Range(0.05f, 0.18f)));
        var bed = new List<Vector2>();
        for (float p = 0.8f * half; p > -half; p -= 9f) bed.Add(new Vector2(p, Axis(p)));
        bed.Add(new Vector2(-half - 7f, Axis(-half)));
        plan.Rivers.Add(new River([.. bed], rng.Range(4f, 5.2f)) { Wide = 3.4f, Winds = 0.6f, Deep = 1f });
        plan.Rivers.Add(new River([new(8f, Axis(8f) + 24f), new(3f, Axis(3f) + 15f), new(0f, Axis(0f) + 7.5f), new(-2f, Axis(-2f))], rng.Range(1.8f, 2.6f)) { Wide = 2.4f });
        plan.Landmark = (new Vector2(one, Axis(one)), 13f);
        plan.Start = new Vector2(0.5f * (one + two) + 2f, Axis(0f) - 15f);
        return plan;
    }

    private static Plan Knolls(ref Rng rng, uint noise)
    {
        float radius = rng.Range(42f, 46f), low = 8f, level = low + rng.Range(1f, 1.35f);
        int many = 9 + rng.Next(4);
        var hills = new List<(float P, float Q, float R, float Top)>();
        for (int tries = 0; tries < 1500 && hills.Count < many; tries++)
        {
            // The second of them is where one comes down.
            bool giant = hills.Count == 0, wide = hills.Count == 1;
            float r = giant ? rng.Range(11f, 13f) : wide ? 9f : rng.Range(5.5f, 9f), p = rng.Range(-radius, radius), q = rng.Range(-radius, radius);
            if (wide && Length(p - hills[0].P, q - hills[0].Q) is < 23f or > 30f) continue;
            // Each stands so near to another that one can wade across.
            if (Length(p, q) > (giant ? 0.3f * radius : radius - 0.9f * r) || hills.Any(o => Length(o.P - p, o.Q - q) < o.R + r - 1.5f) || !giant && hills.All(o => Length(o.P - p, o.Q - q) > o.R + r + 5f)) continue;
            hills.Add((p, q, r, level + (giant ? rng.Range(8f, 10.5f) : wide ? 2.6f : rng.Range(2.2f, 4.4f))));
        }
        float winds = rng.Range(0f, MathF.Tau), side = rng.Chance(0.5f) ? 1f : -1f;
        var plan = new Plan
        {
            Inside = (p, q) =>
            {
                float d = -99f;
                foreach (var (cp, cq, r, _) in hills) d = Higher(d, r + 4.5f - Length(p - cp, q - cq), 7f);
                return d + 1.8f * Rough(p, q, 9f, noise, 3);
            },
            High = (p, q) =>
            {
                float h = low + 0.35f * Rough(p, q, 10f, noise + 1);
                foreach (var (cp, cq, r, top) in hills)
                {
                    float at = Length(p - cp, q - cq) / r + 0.10f * Rough(p, q, 6f, noise + 2, 2);
                    if (at > 1.15f) continue;
                    float hill = top - (top - low + 0.4f) * Ease(0.28f, 1.12f, at);
                    if (r > 10f)
                    {
                        // Once around it a way goes up, or nobody light would ever get there.
                        float turn = side * (MathF.Atan2(q - cq, p - cp) - winds);
                        turn = (turn - MathF.Floor(turn / MathF.Tau) * MathF.Tau) / MathF.Tau;
                        float way = level + 0.3f + (top - level - 0.5f) * turn, off = MathF.Abs(at - 1.02f + 0.66f * turn) * r;
                        hill += (way - hill) * (1f - Ease(1.3f, 2.5f, off)) * Ease(0f, 0.03f, turn) * (1f - Ease(0.97f, 1f, turn));
                    }
                    h = Higher(h, hill, 0.7f);
                }
                return h;
            },
            Wet = 0.66f,
            Fits = [Work.Rafts, Work.Rafts, .. Usual],
            Fine = 0.18f,
        };
        plan.Rock.Bend = (p, q) =>
        {
            float near = 99f;
            foreach (var (cp, cq, r, _) in hills) near = MathF.Min(near, Length(p - cp, q - cq) / r);
            return 32f + 2.3f * MathF.Min(near, 1.4f) + 0.9f * Rough(p, q, 20f, noise + 3, 2);
        };
        plan.Rock.Shows = 0.1f;
        plan.Rock.Soft = (0.7f, 1.6f);
        plan.Anchors.Add((new Vector2(hills[0].P, hills[0].Q), 88f, 1f));
        var lone = hills.Skip(2).OrderByDescending(h => Length(h.P - hills[0].P, h.Q - hills[0].Q)).First();
        plan.Anchors.Add((new Vector2(lone.P, lone.Q), 62f, rng.Range(0.75f, 1f)));
        plan.Pools.Add(new Pool(default, 54f, level));
        float turn = rng.Range(0f, MathF.Tau);
        for (int k = 0; k < 2; k++)
        {
            float a = turn + k * MathF.PI + rng.Range(-0.5f, 0.5f);
            plan.Rivers.Add(new River([0.55f * radius * Way(a), 0.85f * radius * Way(a), (radius + 10f) * Way(a)], k == 0 ? 0f : rng.Range(1.6f, 2.2f)) { Deep = 0f, Wide = 4f, Wall = 0.8f, Falls = 0.04f, From = (level, 2f) });
        }
        plan.Rivers.Add(new River([0.3f * radius * Way(turn + 1.5f), 0.45f * radius * Way(turn + 1.3f)], rng.Range(2.6f, 3.4f)) { Deep = 0.3f });
        plan.Landmark = (new Vector2(hills[0].P, hills[0].Q), hills[0].R + 2f);
        plan.Start = new Vector2(hills[1].P, hills[1].Q);
        return plan;
    }

    private static Plan Whorl(ref Rng rng, uint noise)
    {
        float radius = rng.Range(43f, 46.5f), turn = rng.Range(0f, MathF.Tau), tight = rng.Range(2.5f, 3.1f), rim = rng.Range(20f, 23.5f), low = 7.5f;
        int arms = rng.Chance(0.6f) ? 2 : 1;
        // How far somebody is from the bottom of the valley, as a share of the way to the next turn of it.
        float Arm(float r, float a) => 0.5f - 0.5f * MathF.Cos(arms * (a - turn) + arms * tight * MathF.Log(MathF.Max(r, 3f) / 10f));
        float Bed(float r) => low + (rim - 7f - low) * Ease(7f, radius, r);
        var plan = new Plan
        {
            Inside = (p, q) => radius - Length(p, q) + 5f * Rough(p, q, 16f, noise, 4),
            High = (p, q) =>
            {
                float x = p + 1.8f * Rough(p, q, 14f, noise + 1, 3), y = q + 1.8f * Rough(p, q, 14f, noise + 2, 3), r = Length(x, y), a = MathF.Atan2(y, x);
                float bank = (arms == 2 ? 5.4f : 7f) * Ease(7f, 16f, r) * Ease(0.18f, 0.86f, Arm(r, a)) * (1f - 0.35f * Bump(MathF.Sin(1.5f * a + turn), 0.35f));
                return Bed(r) + bank + 0.5f * Rough(p, q, 9f, noise + 3);
            },
            Fits = Usual,
            Fine = 0.3f,
        };
        plan.Rock.Bend = (p, q) => 32f - 0.3f * Length(p, q) + 1.9f * MathF.Sin(MathF.Atan2(q, p) + 2.2f * MathF.Log(MathF.Max(Length(p, q), 4f))) + 0.9f * Rough(p, q, 22f, noise + 4, 2);
        plan.Rock.Shows = 0.4f;
        plan.Anchors.Add((default, 90f, 1f));
        plan.Drains.Add((new Vector2(4.6f, 2.4f), 1.5f, 10f));
        for (int k = 0; k < arms; k++)
        {
            var through = new List<Vector2>();
            for (float r = 0.84f * radius; r > 8f; r *= 0.84f) through.Add(r * Way(turn + k * MathF.Tau / arms - tight * MathF.Log(r / 10f)));
            through.Add(5.5f * Way(turn + k * MathF.Tau / arms + 1.2f));
            plan.Rivers.Add(new River([.. through], arms == 2 ? rng.Range(2.6f, 3.4f) : rng.Range(4.2f, 5.4f)) { Wide = 3f, Winds = 0.4f, Deep = 0.9f });
        }
        plan.Landmark = (default, 15f);
        plan.Start = 0.6f * radius * Way(turn + MathF.PI / arms - tight * MathF.Log(0.06f * radius) + 0.25f);
        return plan;
    }
}
