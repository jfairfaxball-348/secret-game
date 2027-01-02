using System.Numerics;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>
/// A longer look at a land than whoever makes it can afford: what has become of it after some minutes, whether bots get from anywhere to anywhere on it, and what it looks like in small, to compare it with
/// others.
/// </summary>
internal sealed class Trial
{
    /// <summary>Squares along each side of the small map.</summary>
    private const int Small = 25;
    private static readonly float[] Weights = [0f, 0.5f, 1f];

    /// <summary>What is wrong with it, or null.</summary>
    public string? Wrong { get; private set; }
    public Verdict Later { get; private set; }
    /// <summary>How much of what welled up in the last half minute has left the land in the same time, and by how many metres a minute the rest would raise all that is under fluid.</summary>
    public float Left { get; private set; }
    public float Rises { get; private set; }
    /// <summary>For how much longer it had to go on until its lakes were as good as full, in seconds, for most have them full long before.</summary>
    public float Fills { get; private set; }
    /// <summary>
    /// Who lies there and got up in that time although nobody came near them, of how many. And how far away somebody ended who came down there as in play, as heavy as can be, and then did nothing.
    /// </summary>
    public string[] Woke { get; private set; } = [];
    public int Lie { get; private set; }
    public float Strayed { get; private set; }
    /// <summary>Whether weight draws weight there.</summary>
    private bool Leans { get; init; }
    /// <summary>All trips, by weight, before the two minutes and after.</summary>
    public List<(float Weight, Walk.Trip Trip)> Trips { get; } = [];
    /// <summary>Of every square of the small map: whether there is land, how high it is, 0 to 1, and how much of it is wet.</summary>
    private Vector3[] _small = [];

    /// <param name="seconds">For how long it goes on.</param>
    public static Trial Of(Shard shard, float seconds)
    {
        var t = new Trial { _small = InSmall(shard.Land.Grid), Leans = shard.Land.Leans > 0f };
        Land land = shard.Land;
        t.Cross(shard, 1);
        long sprung = 0, left = 0;
        long Gone() => land.DrainedUnits + land.Grid.SpilledUnits;
        var play = new Playing(land, shard.Start.X, shard.Start.Y, weight: 1f, seed: shard.Seed);
        play.Arrive(shard.Start.X, shard.Start.Y, shard.Facing);
        foreach (Haunts.Haunt haunt in shard.Haunts) Haunts.Fill(play.Fray, haunt, shard.Start);
        for (int i = 0; i < seconds * 30f; i++)
        {
            if (i == (int)((seconds - 30f) * 30f)) (sprung, left) = (land.SprungUnits, Gone());
            play.Step(default);
        }
        t.Lie = play.Fray.Foes.Count;
        t.Woke = [.. play.Fray.Foes.Where(f => f.Mood != Mood.Sleeps).Select(f => $"{f.Kind} at {f.Home.X:F0},{f.Home.Z:F0}, {land.DepthAt(f.Home.X, f.Home.Z):F2} deep")];
        t.Strayed = Vector2.Distance(new Vector2(play.Who.Body.At.X, play.Who.Body.At.Z), shard.Start);
        void Measure()
        {
            t.Left = (Gone() - left) / MathF.Max(land.SprungUnits - sprung, 1f);
            float area = 0f, cell = land.Grid.Settings.CellSize;
            for (int y = 0; y < land.Grid.Height; y++) for (int x = 0; x < land.Grid.Width; x++) if (land.Grid.Is(x, y) && land.Grid.Depth[land.Grid.At(x, y)] > 0.05f) area += cell * cell;
            t.Rises = 2f * (land.SprungUnits - sprung - Gone() + left) / FlowGrid.PerUnit * cell * cell / MathF.Max(area, 1f);
        }
        Measure();
        // Lakes and long beds take a while to fill, but it has to become less and less. If one still rises fast, only going on can show whether that ends, and what the land is like then.
        bool Rising() => t.Rises * (seconds + t.Fills) > 21f;
        for (; Rising() && t.Fills < 600f; t.Fills += 30f)
        {
            (sprung, left) = (land.SprungUnits, Gone());
            play.For(30f);
            Measure();
        }
        t.Later = shard.Look(later: true);
        t.Cross(shard, 11);
        if (land.Unaccounted != 0) t.Wrong = "fluid was lost";
        else if (t.Later.Wrong != null) t.Wrong = t.Later.Wrong;
        else if (Rising()) t.Wrong = $"still rises by {t.Rises:F2} m a minute after {seconds + t.Fills:F0} s";
        // Whoever runs over an edge comes back, so that is no fault of the land unless it happens often.
        else if (t.Trips.Any(j => !j.Trip.Arrived && !j.Trip.Fell)) t.Wrong = string.Join(", ", t.Trips.Where(j => !j.Trip.Arrived && !j.Trip.Fell).Select(j => $"weight {j.Weight:F1} did not arrive, stood at {j.Trip.StopAt.X:F0},{j.Trip.StopAt.Y:F0}"));
        return t;
    }

    private void Cross(Shard shard, ulong seed)
    {
        SeenLand seen = SeenLand.Of(shard.Land);
        foreach (float weight in Weights)
        {
            var reach = new Reach(shard.Land.Grid, weight);
            int start = reach.Near(shard.Start);
            int[] there = reach.From(start), back = reach.From(start, backwards: true);
            int[] places = Enumerable.Range(0, there.Length).Where(i => there[i] >= 0 && back[i] >= 0 && reach.Stands(i) && shard.Land.Inside(reach.Middle(i).X, reach.Middle(i).Y) > 1.5f).ToArray();
            if (places.Length == 0) continue;
            Trips.Add((weight, Walk.Cross(seen, weight, seed, reach, places)));
        }
    }

    private static Vector3[] InSmall(FlowGrid grid)
    {
        var small = new Vector3[Small * Small];
        var many = new int[Small * Small];
        float low = 999f, high = -999f;
        for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                int s = y * Small / grid.Height * Small + x * Small / grid.Width, i = grid.At(x, y);
                many[s]++;
                if (!grid.Is(x, y)) continue;
                (low, high) = (MathF.Min(low, grid.Ground[i]), MathF.Max(high, grid.Ground[i]));
                small[s] += new Vector3(1f, grid.Ground[i], grid.Depth[i] > 0.05f ? 1f : 0f);
            }
        for (int s = 0; s < small.Length; s++)
        {
            float land = small[s].X;
            small[s] = land == 0f ? default : new Vector3(land / many[s], (small[s].Y / land - low) / MathF.Max(high - low, 1f), small[s].Z / land);
        }
        return small;
    }

    /// <summary>How different two lands look in small, 0 to about 1, however they are turned and even in a mirror.</summary>
    private static float Apart(Trial one, Trial two)
    {
        float least = float.MaxValue;
        for (int turn = 0; turn < 8; turn++)
        {
            float sum = 0f;
            for (int y = 0; y < Small; y++)
                for (int x = 0; x < Small; x++)
                {
                    var (u, v) = (turn & 3) switch { 0 => (x, y), 1 => (Small - 1 - y, x), 2 => (Small - 1 - x, Small - 1 - y), _ => (y, Small - 1 - x) };
                    if (turn >= 4) u = Small - 1 - u;
                    Vector3 a = one._small[y * Small + x], b = two._small[v * Small + u];
                    float both = MathF.Min(a.X, b.X);
                    sum += MathF.Abs(a.X - b.X) + both * (MathF.Abs(a.Y - b.Y) + 0.7f * MathF.Abs(a.Z - b.Z));
                }
            least = MathF.Min(least, sum);
        }
        // For every square that either of them has.
        float all = 0f;
        for (int s = 0; s < one._small.Length; s++) all += 0.5f * (one._small[s].X + two._small[s].X);
        return least / all;
    }

    /// <summary>Prints what was found out about all of them together. False if anything is wrong.</summary>
    public static bool Sum(Trial[] all, string[] names)
    {
        const float alike = 0.12f;
        Console.WriteLine();
        Console.WriteLine($"After that time: {all.Count(t => t.Wrong == null)} of {all.Length} still good. Under fluid {100f * all.Average(t => t.Later.Wet):F0}% on average, {100f * all.Max(t => t.Later.Wet):F0}% at most. Deepest lake {all.Max(t => t.Later.Deepest):F1} m. Of what wells up {100f * all.Average(t => t.Left):F0}% gets away, {100f * all.Min(t => t.Left):F0}% where it is least, and fluid rises by {all.Average(t => t.Rises):F2} m a minute, {all.Max(t => t.Rises):F2} at most.");
        Console.WriteLine("weight   arrived   pace: median, slowest in ten   longest stop: median, one in a hundred, worst   had to get lighter");
        foreach (float weight in Weights)
        {
            Walk.Trip[] of = all.SelectMany(t => t.Trips).Where(j => j.Weight == weight).Select(j => j.Trip).ToArray();
            float[] pace = of.Select(t => t.Far / t.Seconds).Order().ToArray(), stop = of.Select(t => t.Stop).Order().ToArray();
            Console.WriteLine($"{weight,6:F2} {of.Count(t => t.Arrived),5}/{of.Length,-5} {pace[pace.Length / 2],9:F1} {pace[pace.Length / 10],8:F1} {stop[stop.Length / 2],27:F1} s {stop[stop.Length * 99 / 100],6:F1} s {stop[^1],6:F1} s {of.Count(t => t.Pours > 0),19}");
        }
        Walk.Look[] looks = all.SelectMany(t => t.Trips).Select(j => j.Trip.Look).ToArray();
        int fell = all.Sum(t => t.Trips.Count(j => j.Trip.Fell)), trips = all.Sum(t => t.Trips.Count);
        int[] blind = Enumerable.Range(0, all.Length).OrderByDescending(i => all[i].Trips.Max(j => j.Trip.Look.Longest)).Take(4).ToArray();
        Console.WriteLine($"{fell} of {trips} fell off on the way. The eye did not see whoever went there for {100f * looks.Average(l => l.Hidden):F2}% of the time, and longest on {string.Join(", ", blind.Select(i => $"{names[i]} ({all[i].Trips.Max(j => j.Trip.Look.Longest):F1} s)"))}.");
        if (fell > 0)
        {
            var falls = all.SelectMany((trial, i) => trial.Trips.Where(j => j.Trip.Fell)
                .Select(j => $"{names[i]} at weight {j.Weight:F2} after {j.Trip.Seconds:F2} s"));
            Console.WriteLine($"Falls on {string.Join(", ", falls.Take(12))}.");
        }
        int[] woke = Enumerable.Range(0, all.Length).Where(i => all[i].Woke.Length > 0).ToArray(), strayed = Enumerable.Range(0, all.Length).Where(i => all[i].Strayed > 2f).ToArray();
        Console.WriteLine($"{all.Sum(t => t.Woke.Length)} of {all.Sum(t => t.Lie)} got up although nobody came: {string.Join("; ", woke.Take(12).Select(i => $"{names[i]} {string.Join(", ", all[i].Woke)}"))}");
        Console.WriteLine($"Whoever came down as heavy as can be and then did nothing ended more than 2 m away on {strayed.Length}: {string.Join(", ", strayed.OrderByDescending(i => all[i].Strayed).Take(12).Select(i => $"{names[i]} {all[i].Strayed:F1} m"))}");
        int[] late = Enumerable.Range(0, all.Length).Where(i => all[i].Fills > 0f).ToArray();
        if (late.Length > 0) Console.WriteLine($"On {late.Length} it took longer until all was full: {string.Join(", ", late.Take(12).Select(i => $"{names[i]} {all[i].Fills:F0} s longer, then {all[i].Later.Deepest:F1} m deep and {all[i].Later.Wet:P0} wet"))}.");
        foreach (var form in Enumerable.Range(0, all.Length).GroupBy(i => names[i].Split(' ')[1]))
            Console.WriteLine($"  {form.Key,-9} hidden {100f * form.Average(i => all[i].Trips.Average(j => j.Trip.Look.Hidden)):F2}%, for more than half a second on {form.Count(i => all[i].Trips.Any(j => j.Trip.Look.Longest > 0.5f))} of {form.Count()}, wet {100f * form.Average(i => all[i].Later.Wet):F0}%, at most {100f * form.Max(i => all[i].Later.Wet):F0}%, deepest {form.Max(i => all[i].Later.Deepest):F1} m");
        // Where weight draws weight, one or another draws a lake to where it lies, and gets up. That is the rule at work and no mistake, as long as it is not common.
        float few = all.Any(t => t.Leans) ? 0.025f : 0.01f;
        bool good = all.All(t => t.Wrong == null) && fell <= 0.01f * trips && all.Sum(t => t.Woke.Length) <= few * all.Sum(t => t.Lie) && all.All(t => t.Strayed < 4f);
        if (all.Length == 1) return good;
        // Every land with every other.
        var nearest = new (float Apart, int Other)[all.Length];
        Parallel.For(0, all.Length, i =>
        {
            nearest[i] = (float.MaxValue, -1);
            for (int j = 0; j < all.Length; j++)
                if (j != i && Apart(all[i], all[j]) is var apart && apart < nearest[i].Apart) nearest[i] = (apart, j);
        });
        int[] order = Enumerable.Range(0, all.Length).OrderBy(i => nearest[i].Apart).ToArray();
        Console.WriteLine($"How different the most similar other one is: {nearest[order[all.Length / 2]].Apart:F2} in the middle, {nearest[order[0]].Apart:F2} at least. Below {alike:F2} two would pass for the same: {order.Count(i => nearest[i].Apart < alike)} do.");
        foreach (int i in order.Where(i => i < nearest[i].Other || nearest[nearest[i].Other].Other != i).Take(12)) Console.WriteLine($"  {names[i]} and {names[nearest[i].Other]}: {nearest[i].Apart:F2}");
        return good && order.All(i => nearest[i].Apart >= alike);
    }
}
