using System;
using System.Runtime;
using System.Threading;

namespace SecretGame.Game.World;

/// <summary>
/// When memory that nobody uses any more is cleared away: never while a scene is being built or taken apart. Building hands hundreds of things to the engine, whose C# layer forgets each of them a moment
/// before the engine has taken hold of it (see <see cref="Handing"/>). In taking apart, the thread that clears and the one that takes apart would both be at things that know each other, and
/// the engine is not made for that. It used to be cleared about four times during a start, and of 90 starts one crashed. Now it is cleared
/// once, when all is built and nobody is using anything. That takes no longer.
/// </summary>
internal static class Rubbish
{
    /// <summary>
    /// How much building may ask for in things of more than 85 KB, and altogether, before it is cleared all the same. In Session 07 it asked for 172 to 178 MB in all, one try at the first land with it, and for 130 to 160 of that in
    /// large things. In Session 16 it was 189 to 207, and in one of some thirty starts it was cleared once although it had asked for no more than the others. So there is a little more room now. The report of every run says how much it was.
    /// What was set aside and not needed is given back afterwards.
    /// </summary>
    private const long Large = 240L << 20, All = 352L << 20;
    private static readonly Lock Round = new();
    private static volatile bool _waits;
    private static int _before;
    private static long _asked;

    /// <summary>How often it was cleared while a scene was being built. If this is not 0, the two numbers above are too small. "sg run" and "sg export" tell.</summary>
    public static int ClearedTooEarly { get; private set; }

    /// <summary>How much building asked for, in MB, everything that other threads did meanwhile with it.</summary>
    public static int Asked { get; private set; }

    /// <summary>From here on nothing is cleared away. Call before anything is built or taken apart.</summary>
    public static void Wait()
    {
        _waits = true;
        lock (Round)
        {
            if (GCSettings.LatencyMode != GCLatencyMode.NoGCRegion) GC.TryStartNoGCRegion(All, Large);
            // To set so much aside it may have cleared something just now.
            GC.WaitForPendingFinalizers();
            _before = GC.CollectionCount(0);
            _asked = GC.GetTotalAllocatedBytes();
        }
    }

    /// <summary>Returns once nothing is being built. For another thread, before it asks for a great deal that was not reckoned with.</summary>
    public static void Quiet()
    {
        while (_waits) Thread.Sleep(1);
    }

    /// <summary>Clears everything now and waits for it. From here on that happens whenever it has to.</summary>
    public static void Clear()
    {
        ClearedTooEarly += GC.CollectionCount(0) - _before;
        Asked = (int)(GC.GetTotalAllocatedBytes() - _asked >> 20);
        if (GCSettings.LatencyMode == GCLatencyMode.NoGCRegion) GC.EndNoGCRegion();
        // 10 ms more than an ordinary one, and the program is 50 MB smaller from then on.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        _waits = false;
    }

    /// <summary>
    /// Clears all the time from now on, except between <see cref="Wait"/> and <see cref="Clear"/>, to find out whether something is let go of while the engine still uses it. What would otherwise
    /// fail in one run of a hundred then fails in the first. Only the exported program lets go of things as early as they can be, so only there does it prove anything.
    /// </summary>
    /// <param name="pause">So many milliseconds in between. With 0 a picture takes half a second, which is too slow to get anywhere.</param>
    /// <param name="now">Whether something goes on that needs it without any pause.</param>
    public static void AllTheTime(int pause, Func<bool> now) => new Thread(() =>
    {
        while (true)
        {
            Thread.Sleep(_waits ? 1 : now() ? 0 : pause);
            lock (Round)
            {
                if (_waits) continue;
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }
    }) { IsBackground = true, Name = "rubbish" }.Start();
}
