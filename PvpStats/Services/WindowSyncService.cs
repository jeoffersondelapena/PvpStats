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
    private readonly SyncLoop _loop;
    private readonly Timer _timer;
    private Task _refresh = Task.CompletedTask;

    internal WindowSyncService(Plugin plugin, string folder) {
        _plugin = plugin;
        _stamps = new WindowStamps(folder, Environment.ProcessId, DateTime.UtcNow.Ticks);
        _loop = new SyncLoop(_stamps.OthersChanged, _stamps.Settle,
            () => _plugin.DataQueue.QueueDataOperation(Reload),
            e => _plugin.Log.Error(e, "Window sync failed."));
        _timer = new Timer(_ => _loop.Look(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    internal void Start() {
        _timer.Change(Every, Every);
    }

    internal void Wrote() {
        _stamps.Bump();
    }

    private void Reload() {
        if(_loop.Stopped) {
            _loop.ReloadDone();
            return;
        }
        try {
            _plugin.Log.Information("Another game window wrote to the match database: reloading.");
            _plugin.CCCache.Reload();
            _plugin.FLCache.Reload();
            _plugin.RWCache.Reload();
            _plugin.PlayerLinksService.Reload();
        } catch(Exception e) {
            _plugin.Log.Error(e, "Reload after another window's write failed; it is tried again.");
            _loop.ReloadFailed();
            return;
        }
        // chained, not awaited: this window's own match writes wait in the same queue
        _refresh = _refresh.ContinueWith(_ => Refresh(), TaskScheduler.Default).Unwrap();
        _loop.ReloadDone();
    }

    private async Task Refresh() {
        if(_loop.Stopped) {
            return;
        }
        try {
            await _plugin.WindowManager.RefreshFromOtherWindow();
        } catch(Exception e) {
            _plugin.Log.Error(e, "Refresh after another window's write failed.");
        }
    }

    public void Dispose() {
        _loop.Stop();
        _timer.Dispose();
        try {
            _refresh.Wait(TimeSpan.FromSeconds(1));
        } catch(Exception) {
        }
    }
}
