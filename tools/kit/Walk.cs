using System.Globalization;
using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Util;

namespace SecretGame.Kit;

/// <summary>
/// How moving feels, as numbers, and bots that cross rough lands at different weights, without the engine.
///
///   walk [--feel] [--trips=20] [--seed=1,2,3] [--land=hollow,hill,dam] [--worn=300] [--load=a.land,b.land] [--weights=0,0.25,0.5,0.75,1] [--worst]
///
/// --worn    for how many seconds fluid has been running over each land before the bots come, so that it has ledges, gorges and falls.
///           The worn lands are kept in the folder given by --keep, because making them takes most of the time. Delete them after a change to the fluid
/// --worst   also lists the slowest trips, to look at them
/// </summary>
internal static class Walk
{
    public static int Run(string[] args)
    {
        var o = args.Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.OrdinalIgnoreCase);
        string[] known = ["feel", "trips", "seed", "land", "worn", "load", "weights", "worst", "keep"];
        if (o.Keys.FirstOrDefault(k => !known.Contains(k, StringComparer.OrdinalIgnoreCase)) is string odd) { Console.WriteLine($"There is no option called {odd}."); return 2; }
        string Text(string name, string fallback) => o.TryGetValue(name, out string? v) && v.Length > 0 ? v : fallback;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Feel();
        if (o.ContainsKey("feel")) return 0;

        float[] weights = Text("weights", "0,0.25,0.5,0.75,1").Split(',').Select(float.Parse).ToArray();
        int trips = int.Parse(Text("trips", "20"));
        float worn = float.Parse(Text("worn", "300"));
        ulong[] seeds = Text("seed", "1,2,3").Split(',').Select(ulong.Parse).ToArray();
        var lands = Text("load", "") is { Length: > 0 } files
            ? files.Split(',').Select(f => (Name: Path.GetFileNameWithoutExtension(f), Make: (Func<Land>)(() => LandFile.Read(File.ReadAllBytes(f), new FlowSettings())))).ToArray()
            : (from kind in Text("land", "hollow,hill,dam").Split(',') from seed in seeds select (Name: $"{kind} {seed}", Make: (Func<Land>)(() => Kept(Text("keep", ""), kind, seed, worn)))).ToArray();

        var seen = new SeenLand[lands.Length];
        var limited = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) };
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        Parallel.For(0, lands.Length, limited, k => seen[k] = SeenLand.Of(lands[k].Make()));
        double made = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds;
        var jobs = (from land in Enumerable.Range(0, lands.Length) from weight in weights from trip in Enumerable.Range(0, trips) select (land, weight, trip)).ToArray();
        var results = new Trip[jobs.Length];
        Parallel.For(0, jobs.Length, limited, j => results[j] = Cross(seen[jobs[j].land], jobs[j].weight, (ulong)(jobs[j].trip + 1)));

        Console.WriteLine();
        Console.WriteLine("land        from lowest to highest   mean slope   steeper than 45 / 60 degrees   ledges of 1 m / 2 m in 100 m of straight way");
        for (int k = 0; k < lands.Length; k++)
        {
            Rough r = Measure(seen[k]);
            Console.WriteLine($"{lands[k].Name,-12}{r.Relief,18:F1} m {r.Slope,14:F2} {100f * r.Steep,13:F1}% /{100f * r.Steeper,5:F1}% {r.Ledges,21:F1} /{r.High,4:F1}");
        }
        Console.WriteLine();
        Console.WriteLine($"Lands ready after {made:F1} s, trips done after {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds:F1} s.");
        Console.WriteLine($"{jobs.Length} trips over {lands.Length} lands, worn for {worn:0} s. Pace is the way as the crow flies by the time it took, in m/s.");
        Console.WriteLine("weight   arrived   pace: median, slowest in ten   detours a trip   longest stop: median, worst   fell off   had to get lighter");
        foreach (float weight in weights)
        {
            Trip[] of = results.Where((_, j) => jobs[j].weight == weight).ToArray();
            float[] pace = of.Select(t => t.Far / t.Seconds).Order().ToArray(), stop = of.Select(t => t.Stop).Order().ToArray();
            Console.WriteLine($"{weight,6:F2} {of.Count(t => t.Arrived),5}/{of.Length,-4} {pace[pace.Length / 2],10:F1} {pace[pace.Length / 10],8:F1} {of.Average(t => t.Detours),23:F1} {stop[stop.Length / 2],19:F1} s {stop[^1],6:F1} s {of.Count(t => t.Fell),10} {of.Count(t => t.Pours > 0),15}");
        }
        Console.WriteLine();
        Console.WriteLine("weight   the eye: hidden from it, longest   nearest to the ground   fastest turn   looks down by");
        foreach (float weight in weights)
        {
            Look[] of = results.Where((_, j) => jobs[j].weight == weight).Select(t => t.Look).ToArray();
            Console.WriteLine($"{weight,6:F2} {100f * of.Average(l => l.Hidden),20:F2}% {of.Max(l => l.Longest),10:F2} s {of.Min(l => l.Clear),20:F2} m {of.Max(l => l.Turned) * 57.3f,12:F0} deg/s {of.Average(l => l.Steep),10:F0} deg");
        }
        if (o.ContainsKey("worst"))
            foreach (int j in Enumerable.Range(0, jobs.Length).OrderByDescending(j => results[j].Look.Longest).Take(6))
                Console.WriteLine($"  {lands[jobs[j].land].Name}, weight {jobs[j].weight:F2}, trip {jobs[j].trip + 1}: hidden for {results[j].Look.Longest:F2} s at {results[j].Look.At.X:F1}, {results[j].Look.At.Y:F1}");
        if (o.ContainsKey("worst"))
            foreach (int j in Enumerable.Range(0, jobs.Length).OrderByDescending(j => results[j].Arrived ? results[j].Stop : 1000f + results[j].Stop).Take(12))
                Console.WriteLine($"  {lands[jobs[j].land].Name}, weight {jobs[j].weight:F2}, trip {jobs[j].trip + 1}: {(results[j].Arrived ? "arrived" : "NOT arrived")} after {results[j].Seconds:F1} s, stood {results[j].Stop:F1} s at {results[j].StopAt.X:F1}, {results[j].StopAt.Y:F1}, detours {results[j].Detours}, let go of weight {results[j].Pours} times");
        return results.All(r => r.Arrived) ? 0 : 1;
    }

    /// <summary>How rough a land is. A ledge is a rise or a drop of so much within one metre.</summary>
    private readonly record struct Rough(float Relief, float Slope, float Steep, float Steeper, float Ledges, float High);

    private static Rough Measure(IGround ground)
    {
        const float half = 47f, step = 0.25f;
        float low = 1e9f, high = -1e9f, slopes = 0f, way = 0f;
        int all = 0, steep = 0, steeper = 0, ledges = 0, highs = 0;
        for (float line = -half; line <= half; line += 2f)
            foreach (bool turned in (ReadOnlySpan<bool>)[false, true])
            {
                float At(float along) => turned ? ground.GroundAt(line, along) : ground.GroundAt(along, line);
                float free = -99f, freeHigh = -99f;
                for (float along = -half; along + 1f <= half; along += step)
                {
                    float x = turned ? line : along, z = turned ? along : line, e = 0.2f;
                    if (!ground.Has(x, z) || !ground.Has(turned ? x : x + 1f, turned ? z + 1f : z)) continue;
                    float here = At(along), one = MathF.Abs(At(along + 1f) - here);
                    way += step;
                    float slope = new Vector2(ground.GroundAt(x + e, z) - ground.GroundAt(x - e, z), ground.GroundAt(x, z + e) - ground.GroundAt(x, z - e)).Length() / (2f * e);
                    (low, high, slopes, all) = (MathF.Min(low, here), MathF.Max(high, here), slopes + slope, all + 1);
                    if (slope > 1f) steep++;
                    if (slope > 1.732f) steeper++;
                    // One ledge is counted once, however many samples lie on it.
                    if (one >= 1f && along > free) (ledges, free) = (ledges + 1, along + 1f);
                    if (one >= 2f && along > freeHigh) (highs, freeHigh) = (highs + 1, along + 1f);
                }
            }
        return new Rough(high - low, slopes / all, (float)steep / all, (float)steeper / all, ledges * 100f / way, highs * 100f / way);
    }

    internal readonly record struct Trip(bool Arrived, bool Fell, float Far, float Seconds, int Detours, int Pours, float Stop, Vector2 StopAt, Look Look);

    /// <summary>What the eye saw of a trip: for how much of it the body was hidden and for how long at a time, how close it came to the ground, how fast it turned, and how steeply it looked.</summary>
    internal readonly record struct Look(float Hidden, float Longest, float Clear, float Turned, float Steep, Vector2 At);

    /// <param name="reach">If somebody knows the way: where one can get to. Trips then go between places in reach of each other.</param>
    /// <param name="places">Which of its places those are.</param>
    internal static Trip Cross(IGround ground, float weight, ulong seed, Reach? reach = null, IReadOnlyList<int>? places = null)
    {
        Rng rng = Rng.For(seed, "trips");
        Vector2 Place()
        {
            if (reach != null && places != null) return reach.Middle(places[rng.Next(places.Count)]);
            Vector2 at;
            do at = new Vector2(rng.Range(-44f, 44f), rng.Range(-44f, 44f)); while (!ground.Has(at.X, at.Y) || !ground.Has(at.X + 1f, at.Y) || !ground.Has(at.X - 1f, at.Y) || !ground.Has(at.X, at.Y + 1f) || !ground.Has(at.X, at.Y - 1f));
            return at;
        }
        Vector2 from = Place(), to = Place();
        for (int i = 0; i < 200 && (to - from).Length() < 35f; i++) to = Place();
        var body = new Body { Weight = weight };
        body.Drop(new Vector3(from.X, ground.GroundAt(from.X, from.Y) + 1f, from.Y));
        var bot = new Crosser(seed);
        bot.Begin(to, reach != null ? new Guide(reach, to) : null);
        const float patience = 90f;
        float worst = 0f;
        Vector2 anchor = from, worstAt = from;
        long since = 0;
        var eye = new Onlooker(new Vector3(0.45f, 0.55f, -0.7f));
        eye.Begin(body, rng.Range(-3f, 3f));
        int hidden = 0, inARow = 0, longest = 0;
        float clear = 99f, turned = 0f, steep = 0f;
        Vector2 hiddenAt = default;
        while (body.Steps * Body.StepSeconds < patience)
        {
            Wish wish = bot.Decide(body, ground);
            // What it pours is not in this land, where it would only help: the way up from it is shorter then.
            body.Weight = MathF.Max(0f, body.Weight - wish.Pour * Vessel.PourRate / Vessel.Most * Body.StepSeconds);
            body.Step(wish, ground);
            float yaw = eye.Yaw;
            eye.Step(body, ground);
            turned = MathF.Max(turned, MathF.Abs(MathF.IEEERemainder(eye.Yaw - yaw, MathF.Tau)) / Body.StepSeconds);
            steep += eye.Pitch;
            clear = MathF.Min(clear, eye.Eye.Y - (ground.Has(eye.Eye.X, eye.Eye.Z) ? ground.GroundAt(eye.Eye.X, eye.Eye.Z) : -99f));
            if (body.Steps % 4 == 0)
            {
                bool sees = Sees(ground, eye.Eye, body.At + new Vector3(0f, 1.2f, 0f));
                hidden += sees ? 0 : 1;
                inARow = sees ? 0 : inARow + 1;
                if (inARow > longest) (longest, hiddenAt) = (inARow, new Vector2(body.At.X, body.At.Z));
            }
            Look Seen() => new(4f * hidden / body.Steps, 4f * longest * Body.StepSeconds, clear, turned, steep / body.Steps, hiddenAt);
            var at = new Vector2(body.At.X, body.At.Z);
            // A stop lasts until it is two metres from where it began.
            if ((at - anchor).Length() > 2f) (anchor, since) = (at, body.Steps);
            float stood = (body.Steps - since) * Body.StepSeconds;
            if (stood > worst) (worst, worstAt) = (stood, anchor);
            if (body.At.Y < -40f) return new Trip(false, true, (to - from).Length(), body.Steps * Body.StepSeconds, bot.Detours, bot.Pours, worst, worstAt, Seen());
            if ((to - at).Length() < 1.5f) return new Trip(true, false, (to - from).Length(), body.Steps * Body.StepSeconds, bot.Detours, bot.Pours, worst, worstAt, Seen());
        }
        return new Trip(false, false, (to - from).Length(), patience, bot.Detours, bot.Pours, worst, worstAt, default);
    }

    /// <summary>Whether nothing of the land is in between.</summary>
    private static bool Sees(IGround ground, Vector3 from, Vector3 to)
    {
        int parts = (int)((to - from).Length() / 0.2f) + 1;
        for (int i = 0; i <= parts; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)parts);
            if (ground.Has(p.X, p.Z) && p.Y < ground.GroundAt(p.X, p.Z)) return false;
        }
        return true;
    }

    private static Land Kept(string folder, string kind, ulong seed, float seconds)
    {
        if (folder.Length == 0) return Worn(kind, seed, seconds);
        string file = Path.Combine(folder, $"worn-{kind}-{seed}-{seconds:0}.land");
        if (File.Exists(file)) return LandFile.Read(File.ReadAllBytes(file), new FlowSettings());
        Land land = Worn(kind, seed, seconds);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(file, LandFile.Write(land));
        return land;
    }

    /// <summary>A test land after fluid has run over it for a while, from two places.</summary>
    private static Land Worn(string kind, ulong seed, float seconds)
    {
        Land land = TestLand.Named(kind, 256, seed);
        Rng rng = Rng.For(seed, "worn");
        LandScript script = LandScript.Parse($"pour:{rng.Range(-25f, -10f):F1},{rng.Range(-25f, -10f):F1},3,7@0-{seconds * 0.8f:F0}; pour:{rng.Range(-5f, 25f):F1},{rng.Range(-20f, 20f):F1},2.5,5@{seconds * 0.1f:F0}-{seconds * 0.9f:F0}");
        for (int i = 0; i < seconds * 30f; i++)
        {
            script.Act(land);
            land.Step();
        }
        return land;
    }

    // ---- how it feels ----------------------------------------------------------------------------------

    private sealed class Plain(Func<float, float, float> height, float depth = 0f) : IGround
    {
        public bool Has(float x, float z) => true;
        public float GroundAt(float x, float z) => height(x, z);
        public float DepthAt(float x, float z) => depth;
    }

    private static void Feel()
    {
        float[] weights = [0f, 0.25f, 0.5f, 0.75f, 1f];
        Console.WriteLine($"{"weight",-44}{string.Join("", weights.Select(w => $"{w,8:F2}"))}");
        void Row(string name, Func<float, float> of) => Console.WriteLine($"{name,-44}{string.Join("", weights.Select(w => $"{of(w),8:F2}"))}");
        var flat = new Plain((_, _) => 0f);
        Vector2 on = Vector2.UnitX;

        Body Standing(float w, IGround ground)
        {
            var body = new Body { Weight = w };
            body.Drop(new Vector3(0f, ground.GroundAt(0f, 0f) + 0.01f, 0f), facing: MathF.PI / 2f);
            for (int i = 0; i < 60; i++) body.Step(default, ground);
            return body;
        }
        Row("run, m/s", w => { Body b = Standing(w, flat); for (int i = 0; i < 240; i++) b.Step(new Wish(on), flat); return b.Level.Length(); });
        Row("to nine tenths of it, s", w => { Body b = Standing(w, flat); int i = 0; while (b.Level.Length() < 0.9f * b.Tuning.Run.At(w)) { b.Step(new Wish(on), flat); i++; } return i * Body.StepSeconds; });
        Row("to a stop, m", w => { Body b = Standing(w, flat); for (int i = 0; i < 240; i++) b.Step(new Wish(on), flat); float x = b.At.X; for (int i = 0; i < 240; i++) b.Step(default, flat); return b.At.X - x; });
        Row("to turn back and be as fast, s", w => { Body b = Standing(w, flat); for (int i = 0; i < 240; i++) b.Step(new Wish(on), flat); int n = 0; while (b.Speed.X > -0.9f * b.Tuning.Run.At(w)) { b.Step(new Wish(-on), flat); n++; } return n * Body.StepSeconds; });
        (float High, float Seconds, float Far) Jump(float w, int hold, bool runs)
        {
            Body b = Standing(w, flat);
            if (runs) for (int i = 0; i < 240; i++) b.Step(new Wish(on), flat);
            float high = 0f, from = b.At.X;
            int n = 0;
            b.Step(new Wish(runs ? on : default, Deeds.Jump, Deeds.Jump), flat);
            do
            {
                b.Step(new Wish(runs ? on : default, n < hold ? Deeds.Jump : Deeds.None), flat);
                high = MathF.Max(high, b.At.Y);
                n++;
            } while (n < 6000 && (b.Stance == Stance.Air || b.Crouching > 0f));
            return (high, n * Body.StepSeconds, b.At.X - from);
        }
        Row("short press: how high, m", w => Jump(w, 3, false).High);
        Row("held to the top: how high, m", w => Jump(w, (int)(MathF.Sqrt(2f * BodyTuning.Default.Jump.At(w) / BodyTuning.Default.Rising.At(w)) * 120f), false).High);
        Row("   and in the air, s", w => Jump(w, (int)(MathF.Sqrt(2f * BodyTuning.Default.Jump.At(w) / BodyTuning.Default.Rising.At(w)) * 120f), false).Seconds);
        Row("held on: in the air, s", w => Jump(w, 9999, false).Seconds);
        Row("   and how far from a run, m", w => Jump(w, 9999, true).Far);
        Row("slip: how far, m", w => { Body b = Standing(w, flat); float x = b.At.X; b.Step(new Wish(on, Deeds.None, Deeds.Slip), flat); while (b.Stance == Stance.Slip) b.Step(default, flat); return b.At.X - x; });
        float Climb(float w, float slope)
        {
            var hill = new Plain((x, _) => MathF.Max(x - 6f, 0f) * slope);
            Body b = Standing(w, hill);
            for (int i = 0; i < 480; i++) b.Step(new Wish(on), hill);
            return b.At.Y;
        }
        Row("four seconds up a slope of 0.6: how high, m", w => Climb(w, 0.6f));
        Row("   of 1.2", w => Climb(w, 1.2f));
        Row("   of 2.5", w => Climb(w, 2.5f));
        Row("   of 5", w => Climb(w, 5f));
        float Ledge(float w, bool jumps)
        {
            float best = 0f;
            for (float high = 0.25f; high <= 12f; high += 0.25f)
            {
                var step = new Plain((x, _) => high * Math.Clamp((x - 9f) / (high / 5f) , 0f, 1f));
                Body b = Standing(w, step);
                for (int i = 0; i < 360; i++)
                {
                    bool now = jumps && b.At.X > 9f - 1.4f && i % 60 == 0;
                    b.Step(new Wish(on, jumps ? Deeds.Jump : Deeds.None, now ? Deeds.Jump : Deeds.None), step);
                }
                if (b.At.Y >= high - 0.01f) best = high; else break;
            }
            return best;
        }
        Row("highest ledge it runs up, m", w => Ledge(w, false));
        Row("highest ledge it gets up with jumps, m", w => Ledge(w, true));
        float Glide(float w, float slope)
        {
            var hill = new Plain((x, _) => -x * slope);
            Body b = Standing(w, hill);
            b.Step(new Wish(on, Deeds.Slip, Deeds.Slip), hill);
            for (int i = 0; i < 480; i++) b.Step(new Wish(on, Deeds.Slip), hill);
            return b.Speed.Length();
        }
        Row("four seconds of gliding down 0.4: m/s", w => Glide(w, 0.4f));
        Row("falling from 30 m: s", w => { var b = new Body { Weight = w }; b.Drop(new Vector3(0, 30, 0)); int n = 0; while (b.Stance == Stance.Air) { b.Step(default, flat); n++; } return n * Body.StepSeconds; });
        Row("a slam from 6 m: s until it hits", w => { var b = new Body { Weight = w }; b.Drop(new Vector3(0, 6, 0)); b.Step(new Wish(default, Deeds.Heavy, Deeds.Heavy), flat); int n = 0; while (b.Stance == Stance.Slam) { b.Step(default, flat); n++; } return n * Body.StepSeconds; });
        Row("   and how hard, m/s", w => { var b = new Body { Weight = w }; b.Drop(new Vector3(0, 6, 0)); b.Step(new Wish(default, Deeds.Heavy, Deeds.Heavy), flat); while (b.Stance == Stance.Slam) b.Step(default, flat); return b.Impact; });
        Row("stands so deep in a lake 3 m deep, m", w => { var lake = new Plain((_, _) => 0f, 3f); Body b = Standing(w, lake); return 3f - b.At.Y; });
    }
}
