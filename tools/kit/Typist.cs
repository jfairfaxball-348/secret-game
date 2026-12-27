using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SecretGame.Kit;

/// <summary>
/// Presses keys in a program that runs on a private desktop. The program gets the same messages from Windows as from a real keyboard, so this proves that
/// it can be used, and not only that it starts. Nothing reaches the player's own desktop.
/// </summary>
internal sealed unsafe class Typist
{
    private const uint KeyDown = 0x0100, KeyUp = 0x0101;

    /// <summary>For each key its number, and where it is on the keyboard. The arrows are of the kind that was added later.</summary>
    private static readonly Dictionary<string, (int Key, int Place, bool Later)> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ESCAPE"] = (0x1B, 0x01, false), ["ENTER"] = (0x0D, 0x1C, false), ["SPACE"] = (0x20, 0x39, false),
        ["W"] = (0x57, 0x11, false), ["A"] = (0x41, 0x1E, false), ["S"] = (0x53, 0x1F, false), ["D"] = (0x44, 0x20, false),
        ["I"] = (0x49, 0x17, false), ["O"] = (0x4F, 0x18, false), ["K"] = (0x4B, 0x25, false), ["L"] = (0x4C, 0x26, false),
        ["UP"] = (0x26, 0x48, true), ["DOWN"] = (0x28, 0x50, true), ["LEFT"] = (0x25, 0x4B, true), ["RIGHT"] = (0x27, 0x4D, true),
    };

    private readonly nint _desktop;
    private readonly int _process;
    private readonly ManualResetEventSlim _begins;
    private readonly List<(double At, string Key, bool Down)> _all = [];

    /// <param name="begins">Nothing is pressed before that, and all times count from it.</param>
    public Typist(nint desktop, int process, string text, ManualResetEventSlim begins)
    {
        (_desktop, _process, _begins) = (desktop, process, begins);
        foreach (string part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] of = part.Split('@', '-');
            if (of.Length != 3 || !Keys.ContainsKey(of[0])) throw new ArgumentException($"Not a key to press: {part}");
            _all.Add((double.Parse(of[1], CultureInfo.InvariantCulture), of[0], true));
            _all.Add((double.Parse(of[2], CultureInfo.InvariantCulture), of[0], false));
        }
        _all.Sort((a, b) => a.At.CompareTo(b.At));
    }

    /// <summary>Windows passes messages only between those on the same desktop, so this has a thread of its own that goes there.</summary>
    public void Start() => new Thread(Run) { IsBackground = true }.Start();

    private struct Search { public int Process; public nint Found; }

    [UnmanagedCallersOnly]
    private static int Look(nint window, nint extra)
    {
        var search = (Search*)extra;
        Native.GetWindowThreadProcessId(window, out int process);
        if (process != search->Process || !Native.IsWindowVisible(window)) return 1;
        // Windows adds windows of its own to a program, for example to show which keyboard is in use, and some of them count as visible. The engine's is called this.
        char* name = stackalloc char[16];
        if (!new ReadOnlySpan<char>(name, Native.GetClassName(window, name, 16)).SequenceEqual("Engine")) return 1;
        search->Found = window;
        return 0;
    }

    private void Run()
    {
        if (!Native.SetThreadDesktop(_desktop))
        {
            Console.WriteLine("stage: nobody can press keys there");
            return;
        }
        nint window;
        while ((window = Window()) == 0) Thread.Sleep(50);
        _begins.Wait();
        var since = Stopwatch.StartNew();
        foreach (var (at, name, down) in _all)
        {
            double wait = at - since.Elapsed.TotalSeconds;
            if (wait > 0) Thread.Sleep(TimeSpan.FromSeconds(wait));
            var (key, place, later) = Keys[name];
            nint more = 1 | place << 16 | (later ? 1 << 24 : 0);
            if (!down) more |= unchecked((nint)0xC0000000);
            Native.PostMessage(window, down ? KeyDown : KeyUp, key, more);
        }
    }

    /// <summary>The window of the program, or 0 while it has none.</summary>
    private nint Window()
    {
        var search = new Search { Process = _process };
        Native.EnumDesktopWindows(_desktop, &Look, (nint)(&search));
        return search.Found;
    }
}
