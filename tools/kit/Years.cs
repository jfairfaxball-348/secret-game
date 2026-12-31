using System.Globalization;
using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;

namespace SecretGame.Kit;

/// <summary>A controlled test of time spent learning. A minute per yard, real steps
/// throughout. Carry only practice between trials. No gear or gifts in this comparison.</summary>
internal static class Years
{
    private static readonly int[] Ages = [0, 1, 5, 15];
    private static readonly Skill[] Skills = [Skill.Careless, Skill.Average, Skill.Skilled];
    private static readonly Dictionary<int, byte[]> Samples = [];
    private static readonly HashSet<float> Checked = [];
    private static void Require(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }

    public static int Run(string[] args)
    {
        if (args.Length != 0) return 2;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Console.WriteLine("hours   capacity    total    " + string.Join("  ", Enum.GetNames<Use>()));
        var p = new Playing(Bout.Yard(1, 64), 0, 0);
        for (int minute = 0; minute <= 900; minute++)
        {
            Practice w = p.Who.Practice;
            if (Checked.Add(w.Capacity)) Boundaries(p.Who.Training());
            if (minute % 60 == 0 && Ages.Contains(minute / 60))
            {
                Samples.Add(minute / 60, p.Who.Training());
                Console.WriteLine($"{minute/60,5} {w.Capacity,9} {w.Total,9:F1}     " +
                    string.Join("  ", Enum.GetValues<Use>().Select(u => w.Done(u).ToString("F1"))));
            }
            if (minute == 900) break;
            Trial(p, minute);
        }
        Require(Checked.Count == 5, "Not all capacities exercised.");
        Require(Enum.GetValues<Use>().All(u => p.Who.Practice.Done(u) > 12), "An action never deepened.");
        Console.WriteLine($"1620000 land steps in {clock.Elapsed.TotalSeconds:F1} s. All capacities passed.");
        Corner();
        Compare();
        Console.WriteLine($"Passed in {clock.Elapsed.TotalSeconds:F1} s.");
        return 0;
    }

    private static void Trial(Playing p, int minute)
    {
        ulong seed = (ulong)minute + 1;
        p.Enter(Bout.Yard(seed, 64), 0, 0, 2f, seed: seed);
        p.Exchange.Carry(0.5f);
        p.Who.Begin(new(0, 15, 0));
        p.Fray.Add((Kind)(minute % 3), 0, 5, facing: MathF.PI);
        var fighter = new Fighter(Skills[minute % 2 + 1], Habit.None, seed);
        long all = p.Everything;
        for (int t = 0; t < 1800; t++)
        {
            Body b = p.Who.Body;
            if (b.Lost > 0.25f || p.Fray.Lost && b.Since > 2.3f) p.Who.Begin(new(0, 17, 0));
            if (t < 660 && p.Fray.Foes[0].There) p.Let(() => fighter.Decide(p.Fray));
            else
            {
                var (x, y) = MathF.SinCos(t / 96f);
                Vector2 to = new Vector2(x, y) * 7f - new Vector2(b.At.X, b.At.Z);
                int k = t % 210;
                Deeds press = k switch { 5 => Deeds.Jump, 26 => Deeds.Heavy, 100 => Deeds.Slip, _ => Deeds.None };
                p.Step(k > 148 ? default : new Wish(to / Math.Max(1, to.Length()), k < 27 ? Deeds.Jump : press, press,
                    Pour: k < 45 ? 1 : 0, Draw: k is >= 65 and < 145 ? 1 : 0));
            }
        }
        Require(all == p.Everything, $"Lost fluid at {minute}.");
    }

    private static Playing Level(byte[] training, float weight = 1)
    {
        var grid = new FlowGrid(64, 64, new FlowSettings { Rim = Rim.Wall });
        grid.SetGround((x, z) => 10);
        var p = new Playing(new Land(grid), 0, 0, weight: weight);
        p.Who.BeginTrial(training);
        p.For(0.3f);
        return p;
    }

    private static void Corner()
    {
        var p = Level(Samples[0]);
        long all = p.Everything;
        for (int i = 0; i < 1800; i++) p.Step(new(default, Draw: 1));
        Require(p.Who.Practice.Done(Use.Draw) == 0 && p.Who.Slope.Total == 0, "A full hand learned to draw.");
        for (int i = 0; i < 18000; i++)
            p.Step(i % 90 < 35 ? new(default, Pour: 1) : new(default, Draw: 1));
        var w = p.Who.Practice;
        Console.WriteLine($"Repeated safe exchange, 600 s: pour {w.Done(Use.Pour):F2}, draw {w.Done(Use.Draw):F2}, inside {w.Slope.Earned:F3}, {w.Slope.Water:F4} m3");
        Require(Math.Abs(w.Slope.Earned - 8) < 0.0001, "Unbounded internal water.");
        Require(w.Done(Use.Pour) == Practice.PerPlace && w.Done(Use.Draw) == Practice.PerPlace, "Farming.");
        Require(all == p.Everything, "Corner lost fluid.");
    }

    private static void Boundaries(byte[] learned)
    {
        foreach (bool room in new[] { false, true })
        {
            Playing p = Level(learned);
            double start = p.Who.Slope.Earned;
            if (room) p.For(1.25f, new(default, Pour: 1));
            p.For(0.6f);
            Foe foe = p.Fray.Add(Kind.Toller, 0, 3.55f, awake: true, facing: MathF.PI);
            long all = p.Everything;
            for (int k = 0; k < 60 && foe.Tell < 0.56f; k++) p.Step(default);
            Require(foe.Mood == Mood.Gathers && !foe.Other, "No high bell.");
            for (int k = 0; k < 25 && foe.Mood == Mood.Gathers; k++) p.Step(new(default, Draw: 1));
            Require(room == (foe.Mood == Mood.Open), "Lost the choice to make room.");
            if (!room)
            {
                Require(start == p.Who.Slope.Earned, "Credit through a full vessel.");
                continue;
            }
            var copy = Restore(p);
            long was = p.Exchange.Carried;
            p.Step(default);
            copy.Step(default);
            float took = (float)p.Land.Grid.CubicMetresOf(p.Exchange.Carried - was);
            Require(took >= 7.9999f && took <= 8.31f && p.Exchange.Carried == copy.Exchange.Carried &&
                p.Everything == all && copy.Everything == all && State(p).SequenceEqual(State(copy)), "Rush lost on reopening.");
            double before = p.Who.Slope.Earned;
            var paid = Restore(copy);
            foreach (var trial in new[] { p, copy, paid }) trial.Step(default);
            double credit = p.Who.Slope.Earned - before;
            Require(credit >= 7.19 && credit < 7.51 && State(p).SequenceEqual(State(paid)) &&
                State(p).SequenceEqual(State(copy)), "Wrong rush credit.");
            var dive = new Dive(88, 1200, p.Exchange);
            for (int t = 0; t < 95; t++) dive.Step(new(Vector2.UnitX, Pour: 1));
            Dive next = Dive.Load(dive.Save(), copy.Exchange);
            Require(next.Thread > 0, "Dry thread.");
            while (!dive.Done) { dive.Step(default); next.Step(default); }
            Require(next.Save().SequenceEqual(dive.Save()), "Changed descent.");
            Console.WriteLine($"  {p.Exchange.Most:F0} full resisted, spent caught, resumed {took:F4} incl. ordinary draw, credit {credit:F4}, thread {next.Thread}");
        }
    }

    private static byte[] State(Playing p) => Fields.Write(s => p.Fray.Keep(s));

    private static Playing Restore(Playing p)
    {
        var here = Place.Take(new Shard(p.Land, 9, Form.Shell, 1), p.Fray, true);
        var feet = FootingTime.Take(p.Seen, 0, false, p.Land.Grid.Steps, new MemoryStream());
        var j = JourneyFile.Read(JourneyFile.Write(new(1, 0, 9, Form.Shell, 0, Passage.Here, 0, [], [], here, feet, null), 1));
        var copy = new Playing(j.Here!.Shard.Land, 0, 0);
        j.Feet!.Restore(copy.Seen);
        j.Here.Restore(copy.Fray, true);
        return copy;
    }

    private static void Compare()
    {
        const int n = 60;
        var results = new Outcome[Ages.Length * Skills.Length * n];
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
        {
            ulong seed = 1 + (ulong)(i % n / 5);
            var play = Bout.Set(Bout.Encounters[i % 5].Who, seed);
            play.Who.BeginTrial(Samples[Ages[i / n / Skills.Length]]);
            results[i] = Bout.Fight(play, Skills[i / n % Skills.Length], Habit.None, seed);
        });
        float[] costs = new float[3];
        float first = 0, previous = 0;
        for (int a = 0; a < Ages.Length; a++)
        {
            var p = Level(Samples[Ages[a]], 0.5f);
            float floor = p.Who.Body.At.Y, apex = floor;
            for (int i = 0; i < 50; i++)
            {
                p.Step(new(default, Deeds.Jump, i == 0 ? Deeds.Jump : 0));
                apex = Math.Max(apex, p.Who.Body.At.Y);
            }
            Require(apex - floor > previous, "No gain in jump.");
            previous = apex - floor;
            Console.WriteLine($"{Ages[a]} h   jump {previous:F3} m");
            for (int s = 0; s < Skills.Length; s++)
            {
                Outcome[] group = results.Skip((a * Skills.Length + s) * n).Take(n).ToArray();
                costs[s] = group.Average(o => o.Lost);
                Console.WriteLine($"  {Skills[s].Name,-10} {group.Count(o => o.Won)}/{n}  {group.Average(o => o.Seconds):F2} s  {costs[s]:F2} lost");
            }
            if (a == 0) first = costs[2];
            Require(costs[2] < 0.85f * costs[1] && costs[1] < costs[0] && first < costs[0], "Skill gap closed.");
        }
    }
}
