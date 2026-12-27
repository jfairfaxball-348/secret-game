using System.Numerics;
using SecretGame.Core.Flow;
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

    /// <summary>About forty metres wide, with the cells that every land has, two hollows and a raised rim.</summary>
    public static Land Yard(ulong seed, int size = 112)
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
        var land = new Land(grid);
        land.Pour(a.X, a.Y, 2.5f, grid.UnitsOf(26));
        land.Pour(b.X, b.Y, 2.2f, grid.UnitsOf(16));
        for (int i = 0; i < 90; i++) land.Step();
        return land;
    }

    /// <summary>Puts them round about, so far away.</summary>
    public static Playing Set(Kind[] who, ulong seed, FightTuning? tuning = null, float weight = 0.5f, float away = 8.5f)
    {
        var play = new Playing(Yard(seed), 0f, 0f, weight: weight, fight: tuning, seed: seed);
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
        Haunts.Fill(play.Fray, haunt);
        return Fight(play, skill, Habit.None, seed, each);
    }

    private static Outcome Fight(Playing play, Skill skill, Habit habit, ulong seed, Action<float, Tale?, Fray>? each)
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
