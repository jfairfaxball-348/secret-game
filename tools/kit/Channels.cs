using System.Globalization;
using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Play;

namespace SecretGame.Kit;

/// <summary>Give every habit the same history and budget. Make its actual
/// build by pouring, wait, reopen, then take it into the same fights.</summary>
internal static class Channels
{
    private sealed record Habitual(string Name, Gift[] Order);
    private sealed record Build(string Name, int Active, byte[] Training);
    private static readonly Habitual[] Habits =
    [
        new("aloft", [Gift.Float, Gift.Hoist, Gift.Vault, Gift.Slip]),
        new("skater", [Gift.Glide, Gift.Decoy, Gift.Vault, Gift.Leap]),
        new("digger", [Gift.Quarry, Gift.Shock, Gift.Split, Gift.Pour]),
        new("flood", [Gift.Drench, Gift.Recoil, Gift.Siphon, Gift.Plunge]),
        new("angler", [Gift.Tow, Gift.Siphon, Gift.Hoist, Gift.Run]),
        new("maul", [Gift.Lift, Gift.Split, Gift.Shock, Gift.Root]),
        new("brace", [Gift.Shell, Gift.Recover, Gift.Siphon, Gift.Strike]),
        new("runner", [Gift.Wade, Gift.Vault, Gift.Glide, Gift.Draw]),
        new("small pours", [Gift.Run, Gift.Leap, Gift.Slip, Gift.Strike, Gift.Pour, Gift.Plunge, Gift.Draw, Gift.Root]),
        new("one pour", [Gift.Shell]),
    ];

    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    private static Land Bank()
    {
        var g = new FlowGrid(48, 48, new FlowSettings { Rim = Rim.Wall });
        g.SetGround((_, _) => 10);
        return new(g);
    }

    private static Playing Trained(ulong seed)
    {
        var play = new Playing(Bank(), 0, 0, weight: 1, seed: seed);
        for (int i = 0; i < 120; i++)
        {
            if (i != 0) play.Enter(Bank(), 0, 0);
            play.Exchange.Carry(1);
            long all = play.Everything;
            play.For(1.8f, new(default, Pour: 1));
            play.For(0.25f);
            Check(all == play.Everything, "Lost a payment.");
        }
        return play;
    }

    private static Build Shape(byte[] history, Habitual habit)
    {
        var play = new Playing(Bank(), 0, 0);
        play.Who.BeginTrial(history);
        play.For(0.3f);
        Tinker t = new(play);
        Slope s = play.Who.Slope;
        t.LookWithin();
        long before = s.Ready;
        foreach (Gift mark in habit.Order)
        {
            float time = habit.Name == "one pour" ? 14f : (int)mark % 3 == 0 ? 0.90f : 3.55f;
            t.Feed(mark, time);
            t.Wait(3.2f);
        }
        t.Wait(10.1f);
        Check(s.Hill!.Grid.FluidUnits() == s.Spent && s.Spent + s.Ready == before, "Lost water.");
        t.LookWithin();
        play.Enter(Bank(), 0, 0); // BeginTrial leaves the local accounts behind too
        var training = play.Who.Training();
        var copy = new Playing(Bank(), 0, 0);
        copy.Who.BeginTrial(training);
        Check(copy.Who.Training().SequenceEqual(training), "Changed on reopening.");
        Console.WriteLine($"  {habit.Name,-13} {s.Spent / 1048576.0,6:F2}  {s.Awake:X6}  " +
            string.Join(" ", Enum.GetValues<Gift>().Where(s.Has)));
        return new Build(habit.Name, s.Awake, training);
    }

    internal static byte[][] Comparisons()
    {
        var history = Trained(1).Who.Training();
        return [history, Shape(history, Habits[^2]).Training, Shape(history, Habits[^1]).Training];
    }

    public static int Run(string[] args)
    {
        if (args is not [_] && args is not [_, "--short"]) return 2;
        Directory.CreateDirectory(args[0]);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var builds = new List<Build>();
        foreach (ulong seed in new ulong[] { 1, 2, 5 })
        {
            var play = Trained(seed);
            Console.WriteLine($"Seed {seed}  {play.Who.Slope.Water:F3} m3 from {play.Who.Slope.Earned:F2}");
            byte[] history = play.Who.Training();
            File.WriteAllBytes(Path.Combine(args[0], $"practice-{seed}.bin"), history);
            if (seed == 1) builds.Add(new("bare", 0, history));
            var habits = Habits.Select(h => Shape(history, h)).ToArray();
            Check(habits.Select(b => b.Active).Distinct().Count() == habits.Length, "Duplicate habits.");
            Check(habits.Take(8).All(b => BitOperations.PopCount((uint)b.Active) >= 4), "No combination.");
            if (seed == 1)
            {
                builds.AddRange(habits);
                // Every first bowl alone and both possible pairs in each fork.
                foreach (Gift mark in Enum.GetValues<Gift>())
                {
                    Build b = Shape(history, new(mark.ToString(), [mark]));
                    int first = (int)mark / 3 * 3;
                    Check(b.Active == ((1 << first) | (1 << (int)mark)), "Wrong outlet.");
                    builds.Add(b);
                }
            }
        }
        if (args.Length == 1) Spar(builds);
        return 0;
    }

    private static void Spar(List<Build> builds)
    {
        // Five encounters, six seeds, both skills. Apply the same pass marks
        // even to doing nothing and pouring everything down one channel.
        const int n = 30;
        var results = new Outcome[builds.Count * 2 * n];
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 10 }, i =>
        {
            ulong seed = 101 + (ulong)(i % n / 5);
            var play = Bout.Set(Bout.Encounters[i % 5].Who, seed);
            Build b = builds[i / (2 * n)];
            play.Who.BeginTrial(b.Training);
            long all = play.Everything;
            results[i] = Bout.Fight(play, i / n % 2 == 0 ? Skill.Careless : Skill.Skilled, Habit.None, seed);
            Check(all == play.Everything && play.Who.Slope.Awake == b.Active, "Changed build or missing fluid.");
        });
        Console.WriteLine($"Fights {results.Length}, out of {n} each. Wins / mean lost m3 / mean seconds.");
        bool passed = true;
        for (int i = 0; i < builds.Count; i++)
        {
            Outcome[] a = results[(2*i*n)..((2*i+1)*n)], b = results[((2*i+1)*n)..((2*i+2)*n)];
            static string Show(Outcome[] r) => $"{r.Count(o => o.Won),2} {r.Average(o => o.Lost),6:F2} {r.Average(o => o.Seconds),5:F2}";
            bool ok = a.Any(o => !o.Won) && b.Count(o => o.Won) >= 24 && b.Average(o => o.Lost) < 0.6 * a.Average(o => o.Lost);
            Console.WriteLine($"  {builds[i].Name,-13} {Show(a)}   {Show(b)} {(ok ? "" : "failed")}");
            passed &= ok;
        }
        Check(passed, "At least one build failed.");
    }
}
