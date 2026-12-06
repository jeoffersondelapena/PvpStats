using System;
using System.Threading;

namespace PvpStats.Fork;

/// <summary>The timer's look: queues a reload when other windows wrote, never more than one at a time.</summary>
internal sealed class SyncLoop {
    private readonly Func<bool> _othersChanged;
    private readonly Action _settle;
    private readonly Action _queueReload;
    private readonly Action<Exception> _failed;
    private readonly SyncGate _gate;
    private int _looking;
    private volatile bool _stopped;
    private volatile bool _queued;
    private volatile bool _due;
    private volatile int _failures;
    private volatile int _skip;

    internal SyncLoop(Func<bool> othersChanged, Action settle, Action queueReload, Action<Exception> failed, SyncGate? gate = null) {
        _othersChanged = othersChanged;
        _settle = settle;
        _queueReload = queueReload;
        _failed = failed;
        _gate = gate ?? new SyncGate();
    }

    internal bool Stopped => _stopped;

    // on a timer thread: an exception that escaped would take the game down
    internal void Look() {
        if(_stopped || Interlocked.Exchange(ref _looking, 1) == 1) {
            return;
        }
        try {
            _settle();
            if(_gate.Look(_othersChanged())) {
                _due = true;
            }
            if(_due && !_queued && !_stopped) {
                if(_skip > 0) {
                    _skip--;
                } else {
                    // cleared before queueing: the reload may fail, and say so, before this line is left
                    _queued = true;
                    _due = false;
                    try {
                        _queueReload();
                    } catch {
                        _due = true;
                        _queued = false;
                        throw;
                    }
                }
            }
        } catch(Exception e) {
            try {
                _failed(e);
            } catch {
            }
        } finally {
            Interlocked.Exchange(ref _looking, 0);
        }
    }

    internal void ReloadDone() {
        _failures = 0;
        _queued = false;
    }

    internal void ReloadFailed() {
        var failures = Math.Min(_failures + 1, 16);
        _failures = failures;
        _skip = LooksToSkip(failures);
        _due = true;
        _queued = false;
    }

    // a failure that does not clear is not retried every look: 0, 1, 2, 4, 8, then 16 looks apart
    internal static int LooksToSkip(int failures) {
        return failures <= 1 ? 0 : Math.Min(1 << (failures - 2), 16);
    }

    internal void Stop() {
        _stopped = true;
    }
}
