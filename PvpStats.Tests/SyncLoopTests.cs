using PvpStats.Fork;
using Xunit;

public class SyncLoopTests {
    private readonly Queue<bool> _changes = new();
    private readonly List<Exception> _failures = [];
    private int _queued;
    private int _settled;

    private SyncLoop Loop(Action? queue = null, Func<bool>? changed = null, Action? settle = null, Action<Exception>? failed = null)
        => new(changed ?? (() => _changes.Count > 0 && _changes.Dequeue()), settle ?? (() => _settled++), queue ?? (() => _queued++), failed ?? _failures.Add);

    private void Looks(SyncLoop loop, params bool[] changes) {
        foreach(var change in changes) {
            _changes.Enqueue(change);
            loop.Look();
        }
    }

    [Fact]
    public void A_write_in_another_window_queues_one_reload_once_it_has_gone_quiet() {
        var loop = Loop();
        Looks(loop, false, true);
        Assert.Equal(0, _queued);
        Looks(loop, false);
        Assert.Equal(1, _queued);
        Looks(loop, false, false);
        Assert.Equal(1, _queued);
        Assert.Equal(5, _settled);
    }

    [Fact]
    public void A_second_reload_waits_for_the_first_to_finish_and_is_not_lost() {
        var loop = Loop();
        Looks(loop, true, false);
        Assert.Equal(1, _queued);
        Looks(loop, true, false, false, false);
        Assert.Equal(1, _queued);
        loop.ReloadDone();
        Looks(loop, false);
        Assert.Equal(2, _queued);
    }

    [Fact]
    public void After_a_reload_finished_nothing_is_queued_without_a_new_change() {
        var loop = Loop();
        Looks(loop, true, false);
        loop.ReloadDone();
        Looks(loop, false, false, false);
        Assert.Equal(1, _queued);
    }

    [Fact]
    public void A_look_that_throws_is_reported_and_the_next_look_works() {
        var fail = true;
        var loop = Loop(changed: () => fail ? throw new IOException("busy") : _changes.Dequeue());
        loop.Look();
        Assert.IsType<IOException>(Assert.Single(_failures));
        fail = false;
        Looks(loop, true, false);
        Assert.Equal(1, _queued);
    }

    [Fact]
    public void A_reload_that_could_not_be_queued_is_tried_again() {
        var broken = true;
        var loop = Loop(queue: () => { if(broken) { throw new InvalidOperationException("queue gone"); } _queued++; });
        Looks(loop, true, false);
        Assert.Single(_failures);
        Assert.Equal(0, _queued);
        broken = false;
        Looks(loop, false);
        Assert.Equal(1, _queued);
    }

    [Fact]
    public void Nothing_escapes_even_when_reporting_the_failure_fails() {
        var loop = Loop(settle: () => throw new IOException("busy"), failed: _ => throw new InvalidOperationException("log gone"));
        loop.Look();
        loop.Look();
    }

    [Fact]
    public void After_stop_nothing_is_looked_at_or_queued() {
        var loop = Loop();
        Looks(loop, true);
        loop.Stop();
        Assert.True(loop.Stopped);
        Looks(loop, false, true, false);
        Assert.Equal(0, _queued);
        Assert.Equal(1, _settled);
    }

    [Fact]
    public void A_look_started_from_inside_a_look_does_nothing() {
        SyncLoop? loop = null;
        loop = Loop(queue: () => { _queued++; loop!.Look(); });
        Looks(loop, true, false);
        Assert.Equal(1, _queued);
        Assert.Equal(2, _settled);
    }

    [Fact]
    public void A_reload_that_failed_is_queued_again_at_the_next_look() {
        var loop = Loop();
        Looks(loop, true, false);
        Assert.Equal(1, _queued);
        loop.ReloadFailed();
        Looks(loop, false);
        Assert.Equal(2, _queued);
        loop.ReloadDone();
        Looks(loop, false, false);
        Assert.Equal(2, _queued);
    }
}
