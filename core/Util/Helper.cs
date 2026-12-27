namespace SecretGame.Core.Util;

/// <summary>
/// A thread that does one piece of work at a time while the main thread goes on. The two never touch the same things at once:
/// between <see cref="Start"/> and <see cref="Finish"/> everything the work uses belongs to it, and after that to the caller again.
/// </summary>
public sealed class Helper : IDisposable
{
    private readonly Thread _thread;
    private readonly Action _work;
    private readonly SemaphoreSlim _go = new(0);
    private readonly ManualResetEventSlim _done = new(true);
    private Exception? _failure;
    private volatile bool _leaving;

    /// <param name="work">What to do each time. Always the same, so that nothing is allocated for it.</param>
    /// <param name="priority">Whoever holds up a picture if it is late comes before others. What has time for minutes gives way to everybody.</param>
    public Helper(string name, Action work, ThreadPriority priority = ThreadPriority.AboveNormal)
    {
        _work = work;
        _thread = new Thread(Live) { IsBackground = true, Name = name, Priority = priority };
        _thread.Start();
    }

    /// <summary>Whether work was started and has not been taken back with <see cref="Finish"/>.</summary>
    public bool Busy { get; private set; }

    /// <summary>Whether <see cref="Finish"/> would return at once.</summary>
    public bool Ready => _done.IsSet;

    public void Start()
    {
        if (Busy) throw new InvalidOperationException("The last piece of work has not been taken back yet.");
        Busy = true;
        _done.Reset();
        _go.Release();
    }

    /// <summary>Waits until the work is done. If it failed, this throws what it threw.</summary>
    public void Finish()
    {
        if (!Busy) return;
        _done.Wait();
        Busy = false;
        if (_failure is not { } failure) return;
        _failure = null;
        throw new InvalidOperationException($"{_thread.Name} failed: {failure.Message}", failure);
    }

    private void Live()
    {
        while (true)
        {
            _go.Wait();
            if (_leaving) return;
            try { _work(); }
            catch (Exception e) { _failure = e; }
            _done.Set();
        }
    }

    public void Dispose()
    {
        if (_leaving) return;
        _leaving = true;
        _go.Release();
        _thread.Join();
        _go.Dispose();
        _done.Dispose();
    }
}
