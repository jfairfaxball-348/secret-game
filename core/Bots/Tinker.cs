using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Core.Bots;

/// <summary>
/// Goes about a land and changes it on purpose. It has the same hands and feet as whoever plays, and nothing else. It was told where things are, but
/// has to get there and do it by itself. So whatever it can do, a person can.
/// </summary>
public sealed class Tinker(Playing play, ulong seed = 1)
{
    private readonly Crosser _legs = new(seed);

    public Playing Play { get; } = play;
    /// <summary>What it did and where it was then, for whoever wants to know what went wrong.</summary>
    public List<string> Diary { get; } = [];
    private void Note(string what) => Diary.Add($"{Play.Seconds,6:F1} s  {what}: at {Body.At.X:F1}, {Body.At.Z:F1}, {Body.At.Y:F1} high, {Play.Exchange.Weight:F2} full");
    private void Look(int sinker)
    {
        Sinker s = Play.Land.Sinkers.All[sinker];
        Diary.Add($"          number {sinker} is at {s.At.X:F1}, {s.At.Z:F1}, {s.At.Y:F1} high, {s.Full:F2} full{(s.Rests ? ", and stands" : "")}");
    }
    private Body Body => Play.Who.Body;
    private Vector2 At => new(Body.At.X, Body.At.Z);

    public void Wait(float seconds) => Play.For(seconds);

    /// <summary>Goes there. Returns whether it got there in time.</summary>
    public bool Go(Vector2 to, float near = 1.2f, float patience = 45f)
    {
        _legs.Begin(to);
        for (float t = 0f; t < patience; t += Play.Land.Grid.Settings.StepSeconds)
        {
            if ((to - At).Length() < near && Body.OnGround) { Note($"got to {to.X:F0}, {to.Y:F0}"); return true; }
            Play.Let(() => _legs.Decide(Body, Play.Who.Ground));
        }
        Note($"did not get to {to.X:F0}, {to.Y:F0}");
        return false;
    }

    /// <summary>Takes a small step that way, which is how one turns.</summary>
    public void Face(Vector2 to)
    {
        for (int i = 0; i < 30; i++)
        {
            Vector2 way = Vector2.Normalize(to - At);
            if (Vector2.Dot(way, Body.Ahead) > 0.99f) break;
            Play.Step(new Wish(way * 0.12f));
        }
    }

    public void Pour(Vector2 to, float seconds, float hard = 1f)
    {
        Face(to);
        for (float t = 0f; t < seconds && Play.Exchange.Weight > 0f; t += Play.Land.Grid.Settings.StepSeconds) Play.Step(new Wish(default, Pour: hard));
        Note("poured");
    }

    /// <summary>Draws from there until it is this full, or nothing more comes for a while.</summary>
    public void Draw(Vector2 from, float full = 1f, float patience = 12f)
    {
        Face(from);
        for (float t = 0f; t < patience && Play.Exchange.Weight < full - 1e-3f; t += Play.Land.Grid.Settings.StepSeconds) Play.Step(new Wish(default, Draw: 1f));
        Note("drew");
    }

    /// <summary>Jumps, and comes down with all it has.</summary>
    public void Slam(int times = 1)
    {
        Play.For(0.5f);
        for (int n = 0; n < times; n++)
        {
            Play.Step(new Wish(default, Deeds.Jump, Deeds.Jump));
            Play.For(0.3f, new Wish(default, Deeds.Jump));
            Play.Step(new Wish(default, Deeds.Heavy, Deeds.Heavy));
            Play.For(0.9f);
        }
        Note($"slammed {times} times");
    }

    /// <summary>Slips that way and glides on.</summary>
    public void Glide(Vector2 to, float seconds)
    {
        Vector2 way = Vector2.Normalize(to - At);
        Play.Step(new Wish(way, Deeds.Slip, Deeds.Slip));
        Play.For(seconds, new Wish(way, Deeds.Slip));
        Note("glided");
    }

    /// <summary>Runs that way, whatever is in it.</summary>
    public void Push(Vector2 to, float seconds)
    {
        for (float t = 0f; t < seconds && (to - At).Length() > 0.6f; t += Play.Land.Grid.Settings.StepSeconds) Play.Step(new Wish(Vector2.Normalize(to - At)));
        Note("pushed");
    }

    // ---- what it does to the toy land ------------------------------------------------------------------

    /// <summary>Something that it changes, and the number that says so.</summary>
    /// <param name="Settles">How long it takes until that shows, in seconds.</param>
    /// <param name="Least">By how much that number has to differ from what it would have been, or nothing was changed.</param>
    public sealed record Change(string Name, string Of, Action<Tinker> Do, Func<Land, double> Measure, float Settles, double Least);

    /// <summary>How much fluid is within a circle, in m³.</summary>
    public static double Fluid(Land land, Vector2 middle, float radius) => Sum(land, middle, radius, i => land.Grid.Depth[i]);
    /// <summary>How much loose matter lies there, in m³.</summary>
    public static double Loose(Land land, Vector2 middle, float radius) => Sum(land, middle, radius, i => land.Grid.Loose[i]);

    private static double Sum(Land land, Vector2 middle, float radius, Func<int, float> what)
    {
        FlowGrid g = land.Grid;
        float cell = g.Settings.CellSize;
        double sum = 0;
        for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                float dx = (x + 0.5f - g.Width * 0.5f) * cell - middle.X, dy = (y + 0.5f - g.Height * 0.5f) * cell - middle.Y;
                if (dx * dx + dy * dy < radius * radius) sum += what(g.At(x, y));
            }
        return sum * cell * cell;
    }

    private static Vector2 Of(Land land, int sinker) => new(land.Sinkers.All[sinker].At.X, land.Sinkers.All[sinker].At.Z);

    private static readonly Vector2 Shore = new(0.5f, 5f), Plain = new(-14f, 2f), Upstream = new(-39f, -7f);

    public static readonly Change[] Changes =
    [
        new("digs a hole and fills it", "m³ of fluid on dry ground", t =>
        {
            t.Go(Shore);
            t.Draw(ToyLand.Pond);
            t.Go(Plain);
            t.Slam(2);
            t.Go(Plain + new Vector2(4.5f, 0f));
            t.Pour(Plain, 3f, 0.7f);
        }, land => Fluid(land, Plain, 3f), 4f, 2),
        new("lets the lake out", "m³ in the lake", t =>
        {
            t.Pour(Plain, 4f);
            t.Go(ToyLand.Gate + 5.5f * ToyLand.Outwards, 0.6f);
            t.Look(14);
            t.Draw(ToyLand.Gate);
            t.Look(14);
        }, land => Fluid(land, ToyLand.Lake, 13f), 20f, 50),
        new("pulls the plug out of the pond", "m³ drained", t =>
        {
            t.Go(Shore);
            t.Pour(Shore + new Vector2(-6f, 0f), 4f);
            t.Go(ToyLand.Pond + new Vector2(-2.5f, 0f), 1f, 12f);
            t.Draw(ToyLand.Pond);
        }, land => land.Grid.CubicMetresOf(land.DrainedUnits), 10f, 50),
        new("stops the river in the gorge", "m³ behind it", t =>
        {
            t.Go(Shore);
            t.Draw(ToyLand.Pond);
            t.Go(new Vector2(-46f, -8f), 2f, 60f);
            t.Go(new Vector2(-46f, 4.2f), 1f, 60f);
            t.Look(8);
            t.Push(new Vector2(-35f, 4.8f), 5f);
            t.Look(8);
        }, land => Fluid(land, Upstream, 9f), 14f, 12),
        new("brings one down that hangs", "m how high it is", t =>
        {
            t.Go(Shore);
            t.Draw(ToyLand.Pond);
            t.Go(new Vector2(-0.5f, 24f));
            t.Look(3);
            t.Pour(Of(t.Play.Land, 3), 3f);
            t.Look(3);
        }, land => land.Sinkers.All[3].At.Y, 5f, 1),
        new("lifts one of two", "m how high it hangs", t =>
        {
            t.Pour(Plain, 4f);
            t.Go(ToyLand.Scales + new Vector2(-6f, 5f), 1.2f, 60f);
            t.Look(6);
            t.Look(7);
            t.Draw(Of(t.Play.Land, 7), 1f, 2f);
            t.Look(6);
            t.Look(7);
        }, land => land.Sinkers.All[7].At.Y, 6f, 2),
    ];
}
