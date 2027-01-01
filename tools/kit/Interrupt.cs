using System.Globalization;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using SecretGame.Core.Util;

namespace SecretGame.Kit;

/// <summary>Start a real exported child each time. Reopen the very same book on the
/// next start. The clock on the pipe comes from completed frames, never the writer.</summary>
internal static class Interrupt
{
    public static int Run(string[] args)
    {
        string exe = args[0], home = args[1], output = args[2], mode = args[3];
        int count = int.Parse(args[4]);
        ulong seed = ulong.Parse(args[5]);
        if (mode is not ("walk" or "travel" or "ties" or "edge") || count <= 0 || Directory.Exists(home))
            throw new ArgumentException("Use a new stage home and walk, travel, ties or edge.");
        Directory.CreateDirectory(output);
        var rng = new Rng(seed);
        var folder = Path.Combine(home, "Roaming", "secret-game", "1");
        double worst = 0, total = 0, saved = 0;
        int air = 0, partial = 0, tied = 0;
        using var proof = new StreamWriter(Path.Combine(output, "results.csv")) { AutoFlush = true };
        proof.WriteLine("trial,delay_ms,last_seen,recovered,lost,phase,departure,generations,temporary");
        for (int i = 0; i <= count; i++)
        {
            var options = new List<string> { "--home", home, "--strict", "--bare", "--quiet", "--seconds", "100",
                "--log", Path.Combine(output, $"{i}.log"), "--", exe, "--audio-driver", "Dummy", "--disable-vsync",
                "--windowed", "--", "--out=" + output, "--record=1", "--pulse", "--size=960x540",
                "--play=" + (i == count ? 10 : 80), "--seed=" + seed, "--weight=1", "--drop=1200" };
            if (mode == "edge")
            {
                options.Add("--at=53,0,2,90");
                if (i == 0) options.Add("--act=pour@4-4.8");
            }
            else options.Add("--bot=" + mode switch { "travel" => "diver", "ties" => "ties", _ => "average" });
            double restored = -1, last = -1;
            int delay = mode == "edge" ? 0 : 1050 + rng.Next(2951);
            bool before = false, after = false;
            string stage = "";
            int Cut(string line)
            {
                if (line.StartsWith("restored ")) restored = double.Parse(line[9..], CultureInfo.InvariantCulture);
                if (!line.StartsWith("tick ")) return -1;
                string[] parts = line.Split(' ');
                last = double.Parse(parts[1], CultureInfo.InvariantCulture);
                stage = parts[3];
                float left = float.Parse(parts[4], CultureInfo.InvariantCulture);
                if (left is > 0 and < 1.1f) before = true;
                if (stage == "Here" && parts[5] == "1") after = true;
                if (i == count) return -1;
                if (mode != "edge") return delay;
                return (i == 0 ? before : after) ? 0 : -1;
            }

            int code = Stage.Run([.. options], Cut);
            // Read all the completed frames in the pipe, including those between arming the timer and the cut.
            if (code != (i == count ? 0 : 131) || i > 0 && restored != saved || last < 0)
                throw new InvalidDataException($"Trial {i}: exit {code}, restored {restored}, expected {saved}, last {last}.");
            var journal = new Journal(folder);
            Journey j = journal.Open() ?? throw new InvalidDataException("No save.");
            saved = j.Seconds;
            // That bot never lets go of anything. Whatever was tied in one start is still tied in the next.
            int now = j.Strand?.All.Count ?? 0;
            if (now < tied) throw new InvalidDataException($"{now} tied, and there were {tied}.");
            tied = now;
            if (i == count)
            {
                if (mode == "edge" && (j.Departures != 1 || j.Here == null)) throw new InvalidDataException("Did not land.");
                break;
            }
            int files = 0;
            for (int k = 0; k < 4; k++)
            {
                string file = Path.Combine(folder, $"{k}.dat");
                if (!File.Exists(file)) continue;
                files++;
                Journey slot = JourneyFile.Read(File.ReadAllBytes(file));
                if (slot.Here is { } h)
                {
                    var play = new Playing(h.Shard.Land, h.Shard.Start.X, h.Shard.Start.Y);
                    slot.Feet!.Restore(play.Seen);
                    h.Restore(play.Fray, true);
                    if (play.Land.Unaccounted != 0) throw new InvalidDataException("Fluid mismatch.");
                }
                foreach (Visit v in slot.Past) journal.Earlier(v);
            }
            double loss = last - saved;
            int temp = Directory.GetFiles(folder, "*.new").Length;
            proof.WriteLine(FormattableString.Invariant($"{i + 1},{delay},{last:R},{saved:R},{loss:R},{stage},{j.Departures},{files},{temp}"));
            if (loss is < -0.0001 or > 2.0) throw new InvalidDataException($"Lost {loss} seconds.");
            if (stage != "Here") air++;
            if (temp > 0) partial++;
            worst = Math.Max(loss, worst);
            total += loss;
            Console.WriteLine($"{i + 1}/{count}, {stage}, lost {loss:F4} s, worst {worst:F4} s{(mode == "ties" ? $", {tied} tied" : "")}.");
        }
        Console.WriteLine($"{count} verified, {air} in flight, {partial} temporary, mean {total / count:F4} s, max {worst:F4} s. Last quit verified.");
        return 0;
    }
}
