using SecretGame.Core.Util;

namespace SecretGame.Tests;

public sealed class HelperTests
{
    [Fact]
    public void Work_is_done_once_for_each_start_and_on_another_thread()
    {
        int done = 0, where = 0;
        using var helper = new Helper("a test", () => { done++; where = Environment.CurrentManagedThreadId; });
        for (int i = 1; i <= 200; i++)
        {
            Assert.False(helper.Busy);
            helper.Start();
            Assert.True(helper.Busy);
            helper.Finish();
            Assert.Equal(i, done);
        }
        Assert.NotEqual(Environment.CurrentManagedThreadId, where);
    }

    [Fact]
    public void It_can_be_seen_when_work_is_ready()
    {
        using var gate = new ManualResetEventSlim(false);
        using var helper = new Helper("a test", gate.Wait);
        Assert.True(helper.Ready);
        helper.Start();
        Assert.False(helper.Ready);
        gate.Set();
        Assert.True(SpinWait.SpinUntil(() => helper.Ready, 5000));
        Assert.True(helper.Busy);
        helper.Finish();
        // With nothing started there is nothing to wait for.
        helper.Finish();
        Assert.False(helper.Busy);
    }

    [Fact]
    public void What_goes_wrong_there_is_thrown_here_and_the_next_piece_of_work_goes_on()
    {
        bool fails = true;
        using var helper = new Helper("a test", () => { if (fails) throw new ArgumentException("the reason"); });
        helper.Start();
        var thrown = Assert.Throws<InvalidOperationException>(helper.Finish);
        Assert.Contains("the reason", thrown.Message);
        Assert.IsType<ArgumentException>(thrown.InnerException);
        fails = false;
        helper.Start();
        helper.Finish();
    }

    [Fact]
    public void Two_pieces_of_work_at_once_are_refused()
    {
        using var gate = new ManualResetEventSlim(false);
        using var helper = new Helper("a test", gate.Wait);
        helper.Start();
        Assert.Throws<InvalidOperationException>(helper.Start);
        gate.Set();
        helper.Finish();
    }

    [Fact]
    public void It_can_be_put_away_while_it_works()
    {
        var helper = new Helper("a test", () => Thread.Sleep(30));
        helper.Start();
        helper.Dispose();
        helper.Dispose();
    }

    [Fact]
    public void Laps_belong_to_the_part_that_took_them()
    {
        var laps = new Laps("first", "second");
        laps.Begin();
        Thread.Sleep(20);
        laps.Lap(1);
        laps.Lap(0);
        Assert.InRange(laps.Taken[1], 15, 500);
        Assert.InRange(laps.Taken[0], 0, 10);
        laps.Clear();
        Assert.Equal([0.0, 0.0], laps.Taken);
    }
}
