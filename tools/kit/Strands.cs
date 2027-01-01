using System.Diagnostics;
using SecretGame.Core.Bots;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;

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
}
