using PvpStats.Fork;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace PvpStats.Services;

/// <summary>Keeps this game window's match lists in step with what other windows write.</summary>
internal sealed class WindowSyncService : IDisposable {
    internal static readonly TimeSpan Every = TimeSpan.FromSeconds(2);

    private readonly Plugin _plugin;
    private readonly WindowStamps _stamps;
    private readonly SyncGate _gate = new();
    private readonly Timer _timer;
    private int _looking;
    private volatile bool _stopped;

    internal WindowSyncService(Plugin plugin, string folder) {
        _plugin = plugin;
        _stamps = new WindowStamps(folder, Environment.ProcessId, DateTime.UtcNow.Ticks);
        _timer = new Timer(_ => Look(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    internal void Start() {
        _timer.Change(Every, Every);
    }

    internal void Wrote() {
        _stamps.Bump();
    }

    // on a timer thread: nothing may escape it
    private void Look() {
        if(_stopped || Interlocked.Exchange(ref _looking, 1) == 1) {
            return;
        }
        try {
            _stamps.Settle();
            if(_gate.Look(_stamps.OthersChanged()) && !_stopped) {
                _plugin.Log.Information("Another game window wrote to the match database: reloading.");
                _plugin.DataQueue.QueueDataOperation(Reload);
            }
        } catch(Exception e) {
            _plugin.Log.Error(e, "Window sync failed.");
        } finally {
            Interlocked.Exchange(ref _looking, 0);
        }
    }

    private async Task Reload() {
        if(_stopped) {
            return;
        }
        _plugin.CCCache.Reload();
        _plugin.FLCache.Reload();
        _plugin.RWCache.Reload();
        _plugin.PlayerLinksService.Reload();
        await _plugin.WindowManager.RefreshAll(true);
    }

    public void Dispose() {
        _stopped = true;
        _timer.Dispose();
    }
}
