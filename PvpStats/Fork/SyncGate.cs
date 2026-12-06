namespace PvpStats.Fork;

/// <summary>Debounce: a match's end is a burst of writes, and one reload should cover it.</summary>
internal sealed class SyncGate {
    internal const int DefaultLimit = 5;

    private readonly int _limit;
    private int _waited;
    private bool _pending;

    internal SyncGate(int limit = DefaultLimit) {
        _limit = limit < 1 ? 1 : limit;
    }

    /// <summary>True when a reload is due.</summary>
    internal bool Look(bool othersChanged) {
        if(othersChanged) {
            _pending = true;
            _waited++;
            if(_waited < _limit) {
                return false;
            }
        } else if(!_pending) {
            return false;
        }
        _pending = false;
        _waited = 0;
        return true;
    }
}
