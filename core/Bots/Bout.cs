using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Util;

namespace SecretGame.Core.Bots;

/// <summary>What became of one fight.</summary>
/// <param name="Lost">What was knocked out of or taken from whoever is played, in m³.</param>
/// <param name="Taken">How often a blow found them, how often one went into what they had left behind, and how often they could have seen one coming that did.</param>
/// <param name="CastOff">How many of the others had nothing left, broke brimful, and fell off the land.</param>
/// <param name="Blows">How many blows the others struck.</param>
/// <param name="Dropped">Whether whoever is played fell off the land.</param>
public readonly record struct Outcome(bool Won, bool Cast, bool Dropped, float Seconds, float Lost, int Taken, int Cheated, int CastOff, int Broke, int Fell, float Weight, int Blows, string Fallen);

/// <summary>One fight: somebody, half full, on a small uneven land where some fluid stands in the hollows, and some that lie about in the ground.</summary>
public static class Bout
{
    public const float Longest = 90f;

    /// <summary>Who is met together.</summary>
    public static readonly (string Name, Kind[] Who)[] Encounters =
    [
        ("three that drink", [Kind.Ewer, Kind.Ewer, Kind.Ewer]),
        ("one too heavy", [Kind.Toller]),
        ("three hardly there", [Kind.Moult, Kind.Moult, Kind.Moult]),
        ("one of each", [Kind.Ewer, Kind.Toller, Kind.Moult]),
        ("two of each", [Kind.Ewer, Kind.Toller, Kind.Moult, Kind.Ewer, Kind.Toller, Kind.Moult]),
    ];

    /// <summary>The same further down, where weight draws weight.</summary>
    public static readonly (string Name, Kind[] Who)[] Below =
    [
        ("three rings", [Kind.Swarf, Kind.Swarf, Kind.Swarf]),
        ("on one line", [Kind.Gemel, Kind.Gemel]),
        ("two that sling", [Kind.Ladle, Kind.Ladle]),
        ("a mill, and no vessel", [Kind.Quern]),
        ("all of them there", [Kind.Quern, Kind.Swarf, Kind.Gemel, Kind.Ladle, Kind.Swarf, Kind.Gemel]),
    ];

    /// <summary>About forty metres wide, with the cells that every land has, two hollows and a raised rim.</summary>
    /// <param name="leans">Whether weight draws weight there. Then two "vessels" stand about as well, one of them nearly full.</param>
    public static Land Yard(ulong seed, int size = 112, bool leans = false, bool vessels = true)
    {
        var grid = new FlowGrid(size, size, new FlowSettings());
        Rng rng = Rng.For(seed, "yard");
        uint noise = (uint)rng.NextULong();
        float cell = grid.Settings.CellSize, half = size * cell * 0.5f, turn = rng.Range(0f, MathF.Tau);
        var a = new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * (0.45f * half);
        var b = new Vector2(MathF.Sin(turn + 2.4f), MathF.Cos(turn + 2.4f)) * (0.5f * half);
        float Hollow(float x, float z, Vector2 at, float wide) => MathF.Exp(-((x - at.X) * (x - at.X) + (z - at.Y) * (z - at.Y)) / (wide * wide));
        grid.SetGround((x, y) =>
        {
            float px = (x + 0.5f) * cell - half, pz = (y + 0.5f) * cell - half, edge = MathF.Max(MathF.Abs(px), MathF.Abs(pz)) / half;
            return 12f + 2.2f * Noise.Fractal(px * 0.05f + 3f, pz * 0.05f - 8f, noise, 3) + 0.3f * Noise.Fractal(px * 0.3f, pz * 0.3f, noise ^ 0x99u, 3)
                - 1.6f * Hollow(px, pz, a, 4.2f) - 1.3f * Hollow(px, pz, b, 3.6f) + 1.6f * TestLand.Smooth(0.82f, 0.98f, edge);
        });
        var land = new Land(grid) { Leans = leans ? 1f : 0f };
        if (leans && vessels)
        {
            Vector2 c = new Vector2(MathF.Sin(turn - 1.5f), MathF.Cos(turn - 1.5f)) * (0.32f * half);
            land.Sinkers.Add(c.X, c.Y, 1.25f, 1.9f, 22f, 0.85f, turn);
            land.Sinkers.Add(-c.X, -c.Y, 0.95f, 1.3f, 9f, 0.15f, turn);
        }
        land.Pour(a.X, a.Y, 2.5f, grid.UnitsOf(26));
        land.Pour(b.X, b.Y, 2.2f, grid.UnitsOf(16));
        for (int i = 0; i < 90; i++) land.Step();
        return land;
    }

    /// <summary>Puts them round about, so far away.</summary>
    public static Playing Set(Kind[] who, ulong seed, FightTuning? tuning = null, float weight = 0.5f, float away = 8.5f)
    {
        var play = new Playing(Yard(seed, leans: who.Any(k => k > Kind.Sounder), vessels: who is not [Kind.Quern]), 0f, 0f, weight: weight, fight: tuning, seed: seed);
        Rng rng = Rng.For(seed, "bout");
        float turn = rng.Range(0f, MathF.Tau);
        for (int i = 0; i < who.Length; i++)
        {
            float at = turn + i * MathF.Tau / Math.Max(3, who.Length) + rng.Range(-0.4f, 0.4f), far = away * rng.Range(0.85f, 1.15f) + (i >= 3 ? 3f : 0f);
            play.Fray.Add(who[i], MathF.Sin(at) * far, MathF.Cos(at) * far, facing: at + MathF.PI);
        }
        return play;
    }

    /// <param name="each">Called for everything that happens, with the time, and once in a second without anything.</param>
    public static Outcome Fight(Kind[] who, Skill skill, Habit habit, ulong seed, FightTuning? tuning = null, Action<float, Tale?, Fray>? each = null) => Fight(Set(who, seed, tuning), skill, habit, seed, each);

    /// <summary>The same on the toy land: somebody comes to one of the <see cref="Haunts"/> there, out of the air and from the side of the middle, as whoever plays would.</summary>
    public static Outcome Visit(Haunts.Haunt haunt, Skill skill, ulong seed, Action<float, Tale?, Fray>? each = null)
    {
        Rng rng = Rng.For(seed, "visit");
        Vector2 middle = haunt.Middle, way = Vector2.Normalize(-middle);
        var (sin, cos) = MathF.SinCos(rng.Range(-0.5f, 0.5f));
        Vector2 at = middle + new Vector2(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos) * rng.Range(9f, 11f);
        var play = new Playing(ToyLand.Make(256, 1), at.X, at.Y, above: 4f, weight: 0.5f, facing: MathF.Atan2(-way.X, -way.Y), seed: seed);
        Haunts.Fill(play.Fray, haunt, ToyLand.Start);
        return Fight(play, skill, Habit.None, seed, each);
    }

    /// <summary>
    /// Somebody comes down on a land that was made and goes to everybody who lies there, one after the other, until nobody is left or the time is over. As in play they come back whenever they were cast
    /// off or ran over an edge.
    /// </summary>
    /// <param name="Beaten">How many of the others are gone in the end.</param>
    /// <param name="First">When the first of them got up, in seconds.</param>
    /// <param name="Calm">For how much of the time nobody was awake, 0 to 1.</param>
    /// <param name="Together">The most that were awake at once, and how many lie in the largest place.</param>
    /// <param name="Left">Who is still there, and where whoever is played was in the end.</param>
    public readonly record struct Journey(int Beaten, int Of, float Seconds, float First, float Calm, int Together, int Largest, int Cast, int Dropped, float Lost, string Left);

    /// <param name="each">Called once in a second, with what the bot is about.</param>
    public static Journey Tour(Shard shard, Skill skill, ulong seed, float longest = 300f, Action<float, string, Fray>? each = null, Habit habit = Habit.None)
    {
        var play = new Playing(shard.Land, shard.Start.X, shard.Start.Y, above: 6f, weight: 0.5f, facing: shard.Facing, seed: seed);
        Fray fray = play.Fray;
        foreach (Haunts.Haunt haunt in shard.Haunts) Haunts.Fill(fray, haunt, shard.Start);
        var bot = new Fighter(skill, habit, seed) { Scout = new Scout(shard.Land) };
        Vector3 safe = play.Who.Body.At;
        float first = -1f, calm = 0f, lost = 0f, back = 0f;
        int cast = 0, dropped = 0, together = 0;
        while (play.Seconds < longest && fray.Foes.Any(f => f.There))
        {
            play.Let(() =>
            {
                foreach (Tale t in fray.News) if (t.Who == Fray.Player) lost += t.Much;
                return bot.Decide(fray);
            });
            if (each != null && (int)(play.Seconds * 30f + 0.5f) % 30 == 0) each(play.Seconds, bot.Now, fray);
            Body body = play.Who.Body;
            int awake = fray.Foes.Count(f => f.Awake);
            if (awake > 0 && first < 0f) first = play.Seconds;
            if (awake == 0) calm += shard.Land.Grid.Settings.StepSeconds;
            together = Math.Max(together, awake);
            if (body.OnGround && body.Lost <= 0f && !fray.Lost && shard.Land.Inside(body.At.X, body.At.Z) > 3f && (int)(play.Seconds * 30f) % 30 == 0) safe = body.At;
            back = fray.Lost || body.Lost > 0f ? back + shard.Land.Grid.Settings.StepSeconds : 0f;
            if (back < (fray.Lost ? 2.3f : 1.3f)) continue;
            if (fray.Lost) cast++; else dropped++;
            back = 0f;
            play.Who.Begin(safe + new Vector3(0f, 22f, 0f), facing: body.Facing);
        }
        string left = string.Join(" ", fray.Foes.Where(f => f.There).Select(f => $"{f.Kind}:{f.Mood}@{f.At.X:F0},{f.At.Z:F0},{f.At.Y:F0}")) + $" me@{play.Who.Body.At.X:F0},{play.Who.Body.At.Z:F0},{play.Who.Body.At.Y:F0}";
        return new Journey(fray.Foes.Count(f => !f.There), fray.Foes.Count, play.Seconds, first, calm / play.Seconds, together, shard.Haunts.Count > 0 ? shard.Haunts.Max(h => h.Who.Length) : 0, cast, dropped, lost, left);
    }

    public static Outcome Fight(Playing play, Skill skill, Habit habit, ulong seed, Action<float, Tale?, Fray>? each = null)
    {
        var bot = new Fighter(skill, habit, seed);
        int many = play.Fray.Foes.Count;
        Fray fray = play.Fray;
        float lost = 0f, time = 0f;
        int taken = 0, cheated = 0, cast = 0, broke = 0, blows = 0;
        var strikes = new bool[many];
        while (time < Longest && !fray.Lost && play.Who.Body.Lost < 0.5f && fray.Foes.Any(f => f.There))
        {
            play.Let(() =>
            {
                foreach (Tale t in fray.News)
                {
                    each?.Invoke(time, t, fray);
                    if (t.Who == Fray.Player) { lost += t.Much; taken++; }
                    else if (t.What == What.Cheated) cheated++;
                    else if (t.What == What.CastOff) cast++;
                    else if (t.What == What.Broke) broke++;
                }
                foreach (Foe foe in fray.Foes)
                {
                    bool now = foe.Mood == Mood.Strikes;
                    if (now && !strikes[foe.Which]) blows++;
                    strikes[foe.Which] = now;
                }
                return bot.Decide(fray);
            });
            if (MathF.Floor(play.Seconds) > MathF.Floor(time)) each?.Invoke(play.Seconds, null, fray);
            time = play.Seconds;
        }
        int gone = fray.Foes.Count(f => !f.There);
        string fallen = string.Concat(fray.Foes.Where(f => f.Mood == Mood.Gone && f.FellOff).Select(f => f.Kind.ToString()[0]));
        return new Outcome(!fray.Lost && gone == many, fray.Lost, play.Who.Body.Lost >= 0.5f, time, lost, taken, cheated, cast, broke, Math.Max(gone - cast - broke, 0), play.Exchange.Weight, blows, fallen);
    }
}
