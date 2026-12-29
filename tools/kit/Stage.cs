using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace SecretGame.Kit;

/// <summary>
/// Runs a program on a private Windows desktop. Its windows are real and fully rendered, but they are
/// never on the player's screen, taskbar or alt-tab list, and never take the keyboard. The program and
/// everything it starts are killed when time runs out, or if the caller itself is killed.
///
///   stage [--seconds N] [--cwd DIR] [--log FILE] [--home DIR] [--fresh] [--bare] [--strict] [--quiet] [--times] [--press KEYS] [--after WORD] -- PROGRAM ARGS...
///
/// --home    keeps the program's settings and saves in DIR instead of the player's own profile
/// --fresh   empties that folder first, so this is the first launch ever
/// --bare    hides all developer tools: only Windows itself is on the path
/// --strict  also fails when the output holds an engine or script error, because the engine exits with 0 after those, or never
/// --quiet   shows only the program's errors and the closing summary
/// --times   for a run that measures time: says so in the end if something else was already at work
/// --press   presses keys on the private desktop, as if somebody sat there: "W@5-6.5 ESCAPE@7-7.1", in seconds since the program's window came up
/// --after   counts those seconds only from when the program says this word on a line of its own, for loading takes longer on a machine that is busy
/// Exit codes: the program's own, 124 for a timeout, 125 for errors in the output under --strict.
/// </summary>
internal static unsafe partial class Stage
{
    [GeneratedRegex(@"\x1b\[[0-9;]*m")]
    private static partial Regex Colour();

    [GeneratedRegex(@"^\s*(SCRIPT ERROR|USER ERROR|USER SCRIPT ERROR|ERROR|Unhandled exception|Fatal error|SHADER ERROR)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Trouble();

    public static int Run(string[] args, Func<string, int>? interrupt = null)
    {
        int seconds = 120;
        string? directory = null, log = null;
        string? home = null, press = null, after = null;
        bool strict = false, quiet = false, fresh = false, bare = false, times = false;
        int i = 0;
        for (; i < args.Length && args[i] != "--"; i++)
            switch (args[i])
            {
                case "--seconds": seconds = int.Parse(args[++i]); break;
                case "--cwd": directory = args[++i]; break;
                case "--log": log = args[++i]; break;
                case "--home": home = args[++i]; break;
                case "--fresh": fresh = true; break;
                case "--bare": bare = true; break;
                case "--strict": strict = true; break;
                case "--quiet": quiet = true; break;
                case "--times": times = true; break;
                case "--press": press = args[++i]; break;
                case "--after": after = args[++i]; break;
                default: throw new ArgumentException($"Unknown option {args[i]}");
            }
        string[] command = args[Math.Min(i + 1, args.Length)..];
        if (command.Length == 0) throw new ArgumentException("Nothing to run");

        string? busy = times ? MachineState.Busy() : null;
        if (home is not null) MoveHome(home, fresh);
        if (bare) HideTools();

        string name = $"secret-game-{Environment.ProcessId}";
        nint desktop = Check(Native.CreateDesktop(name, 0, 0, 0, Native.GenericAll, 0));
        nint job = Check(Native.CreateJobObject(0, 0));
        // Extended limits, kind 9: kill everything when the last handle to the job closes.
        var limits = new Native.JobLimits { Flags = 0x2000 };
        Check(Native.SetInformationJobObject(job, 9, &limits, sizeof(Native.JobLimits)));

        var inherit = new Native.SecurityAttributes { Length = sizeof(Native.SecurityAttributes), Inherit = 1 };
        Check(Native.CreatePipe(out nint read, out nint write, ref inherit, 1 << 16));
        Check(Native.SetHandleInformation(read, Native.HandleFlagInherit, 0));

        string place = $"{StationName()}\\{name}";
        var started = Stopwatch.StartNew();
        Native.ProcessInformation process;
        fixed (char* placePointer = place)
        fixed (char* line = CommandLine(command) + '\0')
        {
            var startup = new Native.StartupInfo
            {
                Size = sizeof(Native.StartupInfo),
                Desktop = (nint)placePointer,
                Flags = Native.StartfUseStdHandles,
                StdOutput = write,
                StdError = write,
            };
            Check(Native.CreateProcess(null, line, 0, 0, true, Native.CreateSuspended | Native.CreateNoWindow, 0, directory, ref startup, out process));
        }
        Native.CloseHandle(write);
        Check(Native.AssignProcessToJobObject(job, process.Process));
        Native.ResumeThread(process.Thread);

        // Only the test child and its descendants are in this job. A timed interruption
        // may hit the writer between two frames, including inside Flush or Move.
        using var timer = new Timer(_ => Native.TerminateJobObject(job, 131), null, Timeout.Infinite, Timeout.Infinite);
        bool armed = false;
        var trouble = new List<string>();
        // Never disposed of, for whoever types may still be waiting for it when the program has ended.
        var said = new ManualResetEventSlim(after is null);
        using var logWriter = log is null ? null : new StreamWriter(log, false, new UTF8Encoding(false));
        var pump = new Thread(() =>
        {
            using var reader = new StreamReader(new FileStream(new SafeFileHandle(read, true), FileAccess.Read), Encoding.UTF8);
            while (reader.ReadLine() is { } raw)
            {
                string text = Colour().Replace(raw, "");
                logWriter?.WriteLine(text);
                if (text.Trim() == after) said.Set();
                if (interrupt != null && interrupt(text) is int delay && delay >= 0 && !armed)
                {
                    armed = true;
                    if (delay == 0) Native.TerminateJobObject(job, 131);
                    else timer.Change(delay, Timeout.Infinite);
                }
                bool bad = Trouble().IsMatch(text);
                if (!quiet || bad) Console.WriteLine(text);
                if (bad) lock (trouble) trouble.Add(text);
            }
        }) { IsBackground = true };
        pump.Start();
        if (press is not null) new Typist(desktop, process.ProcessId, press, said).Start();

        // After an error the engine often carries on with an empty scene. A strict run has failed by then, so it gets a moment to
        // say the rest and is stopped, instead of sitting there until its time is up.
        bool finished = false, failed = false;
        for (double until = seconds; !finished && started.Elapsed.TotalSeconds < until;)
        {
            finished = Native.WaitForSingleObject(process.Process, 100) == 0;
            if (failed || !strict) continue;
            lock (trouble) failed = trouble.Count > 0;
            if (failed) until = Math.Min(until, started.Elapsed.TotalSeconds + 3);
        }
        uint code = failed ? 125u : 124u;
        if (finished) Native.GetExitCodeProcess(process.Process, out code);
        var peak = new Native.JobLimits();
        Native.QueryInformationJobObject(job, 9, &peak, sizeof(Native.JobLimits), 0);
        Native.TerminateJobObject(job, 1);
        pump.Join(5000);
        timer.Change(Timeout.Infinite, Timeout.Infinite);
        Native.CloseHandle(process.Thread);
        Native.CloseHandle(process.Process);
        Native.CloseDesktop(desktop);
        Native.CloseHandle(job);

        Console.WriteLine($"stage: {(finished ? $"exit {(int)code}" : failed ? "stopped because of an error" : $"stopped after {seconds} s")}, {started.Elapsed.TotalSeconds:F1} s, peak {peak.PeakJobMemory / 1048576} MB");
        if (busy != null) Console.WriteLine(busy);
        if (!finished && !failed) return 124;
        if (strict && (code == 0 || !finished || interrupt != null) && trouble.Count > 0)
        {
            Console.WriteLine($"stage: {trouble.Count} error line(s) in the output");
            foreach (string t in trouble.Take(10)) Console.WriteLine("  " + t);
            return 125;
        }
        return (int)code;
    }

    /// <summary>The engine and Windows both find the profile through these variables, and a child inherits ours.</summary>
    private static void MoveHome(string home, bool fresh)
    {
        home = Path.GetFullPath(home);
        // Emptying a folder is only ever allowed inside a repository's own ignored .local folder.
        if (fresh && Directory.Exists(home))
        {
            if (!home.Contains($"{Path.DirectorySeparatorChar}.local{Path.DirectorySeparatorChar}")) throw new ArgumentException("--fresh needs a home inside .local");
            Directory.Delete(home, true);
        }
        foreach ((string variable, string folder) in ((string, string)[])[("APPDATA", "Roaming"), ("LOCALAPPDATA", "Local")])
        {
            string path = Path.Combine(home, folder);
            Directory.CreateDirectory(path);
            Environment.SetEnvironmentVariable(variable, path);
        }
    }

    private static void HideTools()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Environment.SetEnvironmentVariable("PATH", $@"{windows}\System32;{windows}");
        foreach (string key in Environment.GetEnvironmentVariables().Keys.Cast<string>().ToArray())
            if (key.StartsWith("DOTNET", StringComparison.OrdinalIgnoreCase) || key.StartsWith("NUGET", StringComparison.OrdinalIgnoreCase) || key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase))
                Environment.SetEnvironmentVariable(key, null);
    }

    private static string StationName()
    {
        char* buffer = stackalloc char[128];
        return Native.GetUserObjectInformation(Native.GetProcessWindowStation(), 2, buffer, 256, out _) ? new string(buffer) : "WinSta0";
    }

    /// <summary>Quotes arguments by the rules the C runtime uses to split them again.</summary>
    private static string CommandLine(IEnumerable<string> parts)
    {
        var line = new StringBuilder();
        foreach (string part in parts)
        {
            if (line.Length > 0) line.Append(' ');
            if (part.Length > 0 && !part.Any(c => c is ' ' or '\t' or '"')) { line.Append(part); continue; }
            line.Append('"');
            int slashes = 0;
            foreach (char c in part)
            {
                if (c == '\\') { slashes++; continue; }
                line.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
                slashes = 0;
            }
            line.Append('\\', slashes * 2).Append('"');
        }
        return line.ToString();
    }

    private static nint Check(nint handle) => handle != 0 ? handle : throw new Win32Exception(Marshal.GetLastPInvokeError());

    private static void Check(bool ok)
    {
        if (!ok) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }
}
