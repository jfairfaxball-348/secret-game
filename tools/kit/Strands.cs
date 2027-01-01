using System.Diagnostics;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using System.Numerics;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Kit;

/// <summary>Has a bot tie one land below the other, and says what came of it.</summary>
internal static class Strands
{
    public static int Run(string[] args)
    {
        string folder = args[0];
        string Text(string name, string usual) => args.FirstOrDefault(a => a.StartsWith($"--{name}=")) is { } a ? a[(name.Length + 3)..] : usual;
        ulong seed = ulong.Parse(Text("seed", "1"));
        int many = int.Parse(Text("lands", "6"));
        string name = Text("save", "");
        if (args.Contains("--ways")) return Ways(seed, many, int.Parse(Text("voyages", "3")), name.Length > 0 ? Path.Combine(folder, name) : null, args.Contains("--tell"), args.Contains("--same"));
        if (args.Any(a => a.StartsWith("--grow="))) return Grow(Path.Combine(folder, name), double.Parse(Text("grow", "6"), System.Globalization.CultureInfo.InvariantCulture), args.Contains("--tell"), Text("write", ""), Text("only", ""), Text("draw", ""), Text("near", ""));
        if (args.Contains("--rim")) return Rim(seed, name.Length > 0 ? Path.Combine(folder, name) : null, args.Contains("--tell"));
        var clock = Stopwatch.StartNew();
        var w = new Wayfarer(seed, 0.9f);
        for (int n = 0; n < many; n++)
        {
            bool well = w.Rig(new Rigger().Tie(w.Shard.Seed).Slide(w.Shard.Seed, n % 3 * 9f - 9f));
            Console.WriteLine($"{clock.Elapsed.TotalSeconds,6:F1} s  {w.Shard.Form} {w.Shard.Seed}: tied {well}, {w.Play.Exchange.Content:F1} m3 left, slow pass {w.Turned.TotalSeconds:F1} s");
            w.Go(1);
            w.Play.Exchange.Carry(0.9f);
        }
        for (int i = 0; i < w.Strand.All.Count; i++)
        {
            Mooring m = w.Strand.All[i];
            Console.WriteLine($"  {i}: {m.Seed} slide {m.Slide:F1}, lets go of {m.Steady.Sum(s => s.Units) / 429497f / 10f:F2} m3/s at {m.Steady.Length} places, gets {w.Strand.On(i).Sum(f => f.Units) / 429497f / 10f:F2} in {w.Strand.On(i).Count} falls");
        }
        for (int i = 0; i < w.Strand.All.Count; i++)
            foreach (Fall f in w.Strand.On(i)) Console.WriteLine($"    {i}: {f.Units / 429497f / 10f:F2} m3/s comes down at {f.X:F1},{f.Y:F1}, {f.Radius:F1} m wide");
        if (name.Length > 0) w.Write(Path.Combine(folder, name + ".strand"));
        return 0;
    }

    /// <summary>Three bots that want different things go from the same land, each on a copy of its own. What counts as alive and as different was fixed before any of them had gone.</summary>
    private static int Ways(ulong seed, int many, int voyages, string? save, bool tell, bool same)
    {
        var clock = Stopwatch.StartNew();
        Manner[] ways = Enum.GetValues<Manner>();
        var found = new Tally[voyages * ways.Length];
        var said = new string[found.Length];
        Parallel.For(0, found.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 4) }, n =>
        {
            ulong voyage = seed + (ulong)(n / ways.Length);
            var w = new Wayfarer(voyage, 0.9f) { Opened = true };
            w.Play.Fray.Silts.Wake();
            var bot = new Keeper(w, ways[n % ways.Length], voyage, picks: !same);
            bot.Run(many);
            found[n] = bot.Look();
            said[n] = string.Join("\n", tell ? bot.Diary : bot.Diary.Where(d => d.Contains("not tied")));
            if (save != null) w.Write($"{save}-{voyage}-{ways[n % ways.Length]}.strand");
        });
        int poor = 0, whole = 0;
        for (int v = 0; v < voyages; v++)
        {
            int before = poor;
            Console.WriteLine($"Voyage {seed + (ulong)v}");
            for (int k = 0; k < ways.Length; k++)
            {
                Tally t = found[v * ways.Length + k];
                if (said[v * ways.Length + k] is { Length: > 0 } words) Console.WriteLine(words);
                Console.WriteLine($"  {ways[k],-8} {t.Tied} tied, {t.Fed} fed, foot on {t.Feet}, {100 * t.Wet,4:F1}% wet, {t.Over,5:F2} m3/s over the last rim, {100 * t.High,3:F0}% of homes high, {t.Homes} of {t.Were} live, {t.Sing} sing{(t.Viable ? "" : "  NOT VIABLE")}");
                if (!t.Viable) poor++;
                for (int j = 0; j < k; j++)
                    if (found[v * ways.Length + j].Parts(t) is < 2 and var parts) { Console.WriteLine($"           too much like {ways[j]}: {parts} of 3 apart"); poor++; }
            }
            if (poor == before) whole++;
        }
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0} s, {poor} short of what was asked, nothing short on {whole} of {voyages} voyages");
        return poor == 0 ? 0 : 1;
    }

    /// <summary>
    /// What would have become of strands that bots have left behind, if so many hours went by for each land that they left after it. Without the bots this takes seconds, so it is for finding out what
    /// growth does to a strand. Whoever wants to know what bots make of such lands has to send them.
    /// </summary>
    /// <param name="only">The numbers of some voyages, with commas between them, or nothing for all.</param>
    /// <param name="draw">For maps of every land, those before in the upper row.</param>
    /// <param name="near">Figures of this kind from close by, twelve of them, as they were and as they are. One file of its own.</param>
    private static int Grow(string name, double hours, bool tell, string write, string only, string draw, string near)
    {
        var clock = Stopwatch.StartNew();
        Manner[] ways = Enum.GetValues<Manner>();
        string[] files = Directory.GetFiles(Path.GetDirectoryName(name)!, Path.GetFileName(name) + "-*.strand");
        var voyages = files.Select(f => ulong.Parse(Path.GetFileNameWithoutExtension(f).Split('-')[^2])).Distinct().Where(v => only.Length == 0 || only.Split(',').Contains(v.ToString())).Order().ToArray();
        List<(Shape Kind, Manner Way, float Laid, float Before, float After, bool High)> kinds = [];
        List<(float Laid, string Name, byte[] Before, byte[] After)> close = [];
        var found = new (Tally Before, Tally After, string Said)[voyages.Length * ways.Length];
        Parallel.For(0, found.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 4) }, n =>
        {
            var (strand, lands) = Wayfarer.Read($"{name}-{voyages[n / ways.Length]}-{ways[n % ways.Length]}.strand");
            var places = lands.ToDictionary(l => l.Visit.Seed, l => l.Place);
            var left = lands.ToDictionary(l => l.Visit.Seed, l => l.Visit.Left);
            int last = left.Values.Max() + 1;
            if (draw == "census")
            {
                for (int i = 0; i < strand.All.Count; i++)
                {
                    Place place = places[strand.All[i].Seed];
                    Land land = place.Shard.Land;
                    SeenLand seen = SeenLand.Of(land);
                    var fray = new Fray(land, seen, new Somebody(seen, new Exchange(land)), seed: strand.All[i].Seed);
                    place.Restore(fray, false);
                    float middle = Groundwork.Middle(land);
                    int damp = 0, whole = 0, still = 0;
                    for (float z = -52f; z <= 52f; z += 0.8f)
                        for (float x = -52f; x <= 52f; x += 0.8f)
                            if (land.Has(x, z)) { whole++; if (land.DepthAt(x, z) > 0.05f) { damp++; if (seen.SpeedAt(x, z) < 0.3f) still++; } }
                    lock (kinds) Console.WriteLine($"LAND {voyages[n / ways.Length]} {ways[n % ways.Length]} {i} {place.Shard.Form} {strand.On(i).Sum(f => f.Units) / 429497f / 10f:F2} {land.Springs.Sum(s => (float)s.UnitsPerStep) * 30f / 429497f:F2} {strand.All[i].Steady.Sum(s => (float)s.Units) / 429497f / 10f:F2} {100f * damp / whole:F1} {100f * still / whole:F1} {fray.Silts.Banks.Count} {fray.Silts.Banks.Count(b => land.GroundAt(b.Home.X, b.Home.Y) > middle)} {whole * 0.64f:F0}");
                    foreach (House b in fray.Silts.Banks)
                    {
                        int under = 0;
                        float fast = 0f, much = 0f, around = 0f;
                        for (int k = 0; k < 65; k++)
                        {
                            var (sin, cos) = MathF.SinCos(k * 2.39996f);
                            Vector2 p = b.Pool + new Vector2(sin, cos) * (k * 0.075f);
                            if (land.Has(p.X, p.Y) && land.DepthAt(p.X, p.Y) > 0.04f) { under++; fast = MathF.Max(fast, seen.SpeedAt(p.X, p.Y)); much = MathF.Max(much, seen.SpeedAt(p.X, p.Y) * land.DepthAt(p.X, p.Y)); }
                        }
                        for (int k = 0; k < 200; k++)
                        {
                            var (sin, cos) = MathF.SinCos(k * 2.39996f);
                            Vector2 p = b.Home + new Vector2(sin, cos) * (0.7f * MathF.Sqrt(k));
                            if (land.Has(p.X, p.Y) && land.DepthAt(p.X, p.Y) > 0.05f) around++;
                        }
                        lock (kinds) Console.WriteLine($"CENSUS {voyages[n / ways.Length]} {ways[n % ways.Length]} {i} {place.Shard.Form} {(b.Sings ? "Many" : b.Life)} {under} {b.Deep:F2} {fast:F2} {land.GroundAt(b.Home.X, b.Home.Y) - middle:F1} {b.Loads} {much:F2} {strand.On(i).Sum(f => f.Units) / (float)Outfall.Least:F2} {around / 200f:F2} {land.DepthAt(b.Home.X, b.Home.Y):F2} {(b.Works is { } w ? $"{w.Kind} {w.Rise:F1} {w.Laid:F2} {w.Heaped:F2} {w.Home.Y - middle:F1} {w.Pond.Y - middle:F1}" : "None 0 0 0 0 0")}");
                    }
                }
                return;
            }
            List<string> was = [], now = [];
            long began = Stopwatch.GetTimestamp();
            Tally before = Keeper.Look(strand, m => places[m.Seed], _ => 0, was);
            double looked = Stopwatch.GetElapsedTime(began).TotalSeconds;
            const int panel = 420;
            int wide = strand.All.Count * panel;
            byte[] picture = new byte[wide * panel * 2 * 3];
            var wet = new float[strand.All.Count][];
            Dictionary<ulong, Land> old = near.Length > 0 ? places.ToDictionary(p => p.Key, p => LandFile.Copy(p.Value.Shard.Land)) : [];
            void Draw(Strand of, int row)
            {
                for (int i = 0; i < of.All.Count; i++)
                {
                    Place place = places[of.All[i].Seed];
                    Land land = place.Shard.Land;
                    byte[] tile = Atlas.Map(place.Shard, panel);
                    SeenLand seen = SeenLand.Of(land);
                    var fray = new Fray(land, seen, new Somebody(seen, new Exchange(land)), seed: of.All[i].Seed);
                    place.Restore(fray, false);
                    foreach (House b in fray.Silts.Banks)
                    {
                        (int, int, int) colour = b.Sings ? (255, 60, 200) : b.Life switch { Life.Wells => (60, 120, 255), Life.Mills => (255, 220, 60), Life.Reeds => (60, 220, 60), _ => (255, 90, 30) };
                        Atlas.Dot(tile, panel, b.Home.X, b.Home.Y, 0.9f, colour);
                        Atlas.Dot(tile, panel, b.Pool.X, b.Pool.Y, 0.45f, colour);
                        if (row == 0 || b.Works is not { } works || wet[i] is not { } was) continue;
                        float before = 0f, after = 0f, middle = Groundwork.Middle(land);
                        foreach (int k in Enumerable.Range(0, was.Length))
                        {
                            Vector2 p = new((k % 256 + 0.5f) * 100f / 256f - 50f, (k / 256 + 0.5f) * 100f / 256f - 50f);
                            if (MathF.Abs(p.X - works.At.X) > works.Reach || MathF.Abs(p.Y - works.At.Y) > works.Reach || !land.Has(p.X, p.Y)) continue;
                            if (was[k] > 0.05f) before += 0.1526f;
                            if (land.DepthAt(p.X, p.Y) > 0.05f) after += 0.1526f;
                        }
                        lock (kinds) kinds.Add((works.Kind, ways[n % ways.Length], works.Laid, before, after, land.GroundAt(b.Home.X, b.Home.Y) > middle));
                    }
                    if (row == 0)
                    {
                        wet[i] = new float[256 * 256];
                        for (int k = 0; k < wet[i].Length; k++) wet[i][k] = land.DepthAt((k % 256 + 0.5f) * 100f / 256f - 50f, (k / 256 + 0.5f) * 100f / 256f - 50f);
                    }
                    for (int y = 0; y < panel; y++) Array.Copy(tile, y * panel * 3, picture, ((row * panel + y) * wide + i * panel) * 3, panel * 3);
                }
            }
            if (draw.Length > 0) Draw(strand, 0);
            Strand after = Tide.Run(strand, 0, m => hours * (last - left[m.Seed]), m => places[m.Seed], (m, place) => places[m.Seed] = place)!;
            double ran = Stopwatch.GetElapsedTime(began).TotalSeconds - looked;
            if (draw.Length > 0)
            {
                Draw(after, 1);
                Png.Write(Path.Combine(Path.GetDirectoryName(name)!, $"{draw}-{voyages[n / ways.Length]}-{ways[n % ways.Length]}.png"), wide, 2 * panel, picture);
            }
            foreach (Mooring m in near.Length > 0 ? after.All : [])
            {
                Place place = places[m.Seed];
                SeenLand seen = SeenLand.Of(place.Shard.Land);
                var fray = new Fray(place.Shard.Land, seen, new Somebody(seen, new Exchange(place.Shard.Land)), seed: m.Seed);
                place.Restore(fray, false);
                foreach (House b in fray.Silts.Banks)
                    if (b.Works is { } works && works.Kind.ToString().Equals(near, StringComparison.OrdinalIgnoreCase))
                        lock (close) close.Add((works.Laid, $"{voyages[n / ways.Length]} {ways[n % ways.Length]} {place.Shard.Form} {works.Laid:F2}", Close(old[m.Seed], works.At, b), Close(place.Shard.Land, works.At, b)));
            }
            int many = (before.Homes + before.Sing) / Math.Max(before.Tied, 1);
            found[n] = (before, Keeper.Look(after, m => places[m.Seed], _ => many, now), string.Join("\n", was.Concat([$"  --- looked {looked:F1} s, ran {ran:F1} s"]).Concat(now)));
            if (write.Length > 0) Wayfarer.Write(Path.Combine(Path.GetDirectoryName(name)!, $"{write}-{voyages[n / ways.Length]}-{ways[n % ways.Length]}.strand"), after, [.. lands.Select(l => (l.Visit, places[l.Visit.Seed]))]);
        });
        if (draw == "census") return 0;
        foreach (var g in kinds.GroupBy(k => (k.Kind, k.Way)).OrderBy(g => g.Key))
            Console.WriteLine($"  {g.Count(),4} {g.Key.Kind,-7} in {g.Key.Way,-8} laid {g.Average(k => k.Laid):F2}, wet around them {g.Average(k => k.Before),5:F0} -> {g.Average(k => k.After),5:F0} m2, high {100 * g.Average(k => k.High ? 1f : 0f):F0}%");
        if (close.Count > 0)
        {
            const int across = 6;
            var shown = close.OrderByDescending(c => c.Name[0]).ThenBy(c => c.Name, StringComparer.Ordinal).Where((_, i) => i % Math.Max(1, close.Count / 12) == 0).Take(12).ToArray();
            var sheet = new byte[across * Panel * 4 * Panel * 3];
            for (int i = 0; i < shown.Length; i++)
                for (int k = 0; k < 2; k++)
                    for (int y = 0; y < Panel; y++)
                        Array.Copy(k == 0 ? shown[i].Before : shown[i].After, y * Panel * 3, sheet, (((i / across * 2 + k) * Panel + y) * across * Panel + i % across * Panel) * 3, Panel * 3);
            Png.Write(Path.Combine(Path.GetDirectoryName(name)!, $"{near}-near.png"), across * Panel, 4 * Panel, sheet);
            Console.WriteLine(string.Join("; ", shown.Select(s => s.Name)));
        }
        int[] poor = [0, 0], dead = [0, 0];
        for (int v = 0; v < voyages.Length; v++)
        {
            Console.WriteLine($"Voyage {voyages[v]}");
            for (int k = 0; k < ways.Length; k++)
            {
                var (a, b, said) = found[v * ways.Length + k];
                if (tell) Console.WriteLine(said);
                string like = "";
                for (int when = 0; when < 2; when++)
                {
                    Tally t = when == 0 ? a : b;
                    if (!t.Viable) dead[when]++;
                    for (int j = 0; j < k; j++)
                        if ((when == 0 ? found[v * ways.Length + j].Before : found[v * ways.Length + j].After).Parts(t) < 2) { poor[when]++; like += when == 0 ? $", was like {ways[j]}" : $", is like {ways[j]}"; }
                }
                Console.WriteLine($"  {ways[k],-8} wet {100 * a.Wet,4:F1} -> {100 * b.Wet,4:F1}%, over {a.Over,5:F2} -> {b.Over,5:F2} m3/s, high {100 * a.High,3:F0} -> {100 * b.High,3:F0}%, fed {a.Fed} -> {b.Fed}, feet {b.Feet} of {b.Tied}, homes {a.Homes}+{a.Sing} -> {b.Homes}+{b.Sing}{(b.Viable ? "" : ", NOT VIABLE")}{like}");
            }
        }
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0} s, of {voyages.Length * 3} pairs {poor[0]} -> {poor[1]} were too much alike, {dead[0]} -> {dead[1]} not viable");
        return 0;
    }

    private const int Panel = 400;

    /// <summary>A piece of a land, 25 m wide, with a line every half a metre of height.</summary>
    private static byte[] Close(Land land, Vector2 middle, House bank)
    {
        var tile = new byte[Panel * Panel * 3];
        const float wide = 25f;
        for (int y = 0; y < Panel; y++)
            for (int x = 0; x < Panel; x++)
            {
                float px = middle.X + (x + 0.5f) / Panel * wide - 0.5f * wide, pz = middle.Y + (y + 0.5f) / Panel * wide - 0.5f * wide;
                int p = (y * Panel + x) * 3;
                if (!land.Has(px, pz)) continue;
                float h = land.GroundAt(px, pz), deep = land.DepthAt(px, pz), dx = land.GroundAt(px + 0.2f, pz) - land.GroundAt(px - 0.2f, pz), dz = land.GroundAt(px, pz + 0.2f) - land.GroundAt(px, pz - 0.2f);
                float light = Math.Clamp(0.62f - 0.55f * (dx + dz) / 0.57f, 0.15f, 1.1f);
                if (MathF.Floor(2f * h) != MathF.Floor(2f * land.GroundAt(px + wide / Panel, pz)) || MathF.Floor(2f * h) != MathF.Floor(2f * land.GroundAt(px, pz + wide / Panel))) light *= 0.6f;
                Vector3 colour = new Vector3(215f, 190f, 150f) * light;
                if (deep > 0.03f) colour = Vector3.Lerp(Vector3.Lerp(colour, new Vector3(90f, 160f, 220f), 0.55f), new Vector3(10f, 40f, 120f), Math.Clamp(deep / 2f, 0f, 1f));
                (tile[p], tile[p + 1], tile[p + 2]) = ((byte)Math.Clamp(colour.X, 0f, 255f), (byte)Math.Clamp(colour.Y, 0f, 255f), (byte)Math.Clamp(colour.Z, 0f, 255f));
            }
        void Mark(Vector2 at, (byte, byte, byte) colour, int size)
        {
            int cx = (int)((at.X - middle.X + 0.5f * wide) / wide * Panel), cy = (int)((at.Y - middle.Y + 0.5f * wide) / wide * Panel);
            for (int y = Math.Max(cy - size, 0); y <= Math.Min(cy + size, Panel - 1); y++)
                for (int x = Math.Max(cx - size, 0); x <= Math.Min(cx + size, Panel - 1); x++) (tile[(y * Panel + x) * 3], tile[(y * Panel + x) * 3 + 1], tile[(y * Panel + x) * 3 + 2]) = colour;
        }
        Mark(bank.Home, (255, 60, 40), 5);
        Mark(bank.Pool, (255, 255, 80), 3);
        return tile;
    }

    /// <summary>
    /// Twice the same voyage of four lands. Then both go back to the same one of them. One cuts a new way out through its rim, the other only stands there for as long. What is compared is every land,
    /// so whatever is different further down comes from that cut and from nothing else.
    /// </summary>
    private static int Rim(ulong seed, string? save, bool tell)
    {
        (Wayfarer W, Keeper Bot) Begin()
        {
            var w = new Wayfarer(seed, 0.9f) { Opened = true };
            w.Play.Fray.Silts.Wake();
            var bot = new Keeper(w, Manner.Ponds, seed);
            bot.Run(4);
            bot.Diary.Clear();
            return (w, bot);
        }
        static Place Of(Wayfarer w, ulong land) => w.Earlier(w.Past.First(p => p.Seed == land));
        static float Flow(IEnumerable<long> units) => units.Sum() / 429497f / 10f;
        var second = Task.Run(Begin);
        var (cut, hands) = Begin();
        var (left, idler) = second.Result;
        int row = -1;
        Trench way = default;
        float most = 0f;
        for (int i = 0; i < cut.Strand.All.Count - 1; i++)
        {
            ulong which = cut.Strand.All[i].Seed;
            if (Delver.Look(() => Of(cut, which).Shard.Land) is not { } found) continue;
            float much = found.Moves / 429497f;
            if (tell) Console.WriteLine($"  row {i}: {found.Trench.Long:F0} m with {found.Trench.Much:F0} m2 in the way, from {found.Trench.From} to {found.Trench.Rim}, would let {much:F0} m3 over in 30 s that go elsewhere or nowhere now");
            if (much > most) (row, way, most) = (i, found.Trench, much);
        }
        if (row < 0) { Console.WriteLine($"Voyage {seed}: nothing here that could be cut."); return 2; }
        ulong land = cut.Strand.All[row].Seed;
        float stayed = hands.Breach(land, way);
        if (tell) Console.WriteLine(string.Join("\n", hands.Diary));
        if (stayed < 0f || idler.Breach(land, null, stayed) < 0f) { Console.WriteLine($"Voyage {seed}: it did not get back to row {row}."); return 2; }
        if (save != null) { left.Write(save + "-left.strand"); cut.Write(save + "-cut.strand"); }
        Console.WriteLine($"Voyage {seed}: {stayed:F0} s on row {row}, a cut of {way.Long:F0} m with {way.Much:F0} m2 in the way, that was to let out {most:F0} m3");
        int changed = 0;
        for (int i = 0; i < left.Strand.All.Count; i++)
        {
            ulong which = left.Strand.All[i].Seed;
            Place was = Of(left, which), now = Of(cut, which);
            Land a = was.Shard.Land, b = now.Shard.Land;
            int all = 0, wetter = 0, drier = 0, moved = 0, touched = 0;
            for (float z = -52f; z <= 52f; z += 0.5f)
                for (float x = -52f; x <= 52f; x += 0.5f)
                {
                    if (!a.Has(x, z)) continue;
                    all++;
                    float deep = b.DepthAt(x, z) - a.DepthAt(x, z), up = b.GroundAt(x, z) - a.GroundAt(x, z);
                    if (deep > 0.15f) wetter++;
                    if (deep < -0.15f) drier++;
                    if (MathF.Abs(up) > 0.15f) moved++;
                    if (MathF.Abs(deep) > 0.15f || MathF.Abs(up) > 0.15f) touched++;
                }
            Console.WriteLine($"  row {i} {was.Shard.Form,-8} {(i == row ? "cut by hand" : i < row ? "above it" : "below it"),-11} {100f * touched / all,4:F1}% of the ground is another: {wetter / 4} m2 deeper, {drier / 4} shallower, {moved / 4} dug or filled. " +
                $"Lets go of {Flow(left.Strand.All[i].Steady.Select(s => s.Units)):F1} or {Flow(cut.Strand.All[i].Steady.Select(s => s.Units)):F1} m3/s. {was.Hearths().Count(h => h.Sings)} or {now.Hearths().Count(h => h.Sings)} of {now.Hearths().Length} banks sing");
            if (i == row + 1)
                foreach (var (name, w) in new[] { ("left alone", left), ("cut", cut) })
                    Console.WriteLine($"        {name}: " + string.Join("; ", w.Strand.On(i).Select(f => $"{Flow([f.Units]):F1} m3/s at {f.X:F0},{f.Y:F0}")));
            if (i > row && touched > all / 50) changed++;
        }
        return changed > 0 ? 0 : 1;
    }
}
