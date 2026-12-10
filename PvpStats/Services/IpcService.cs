
using Dalamud.Plugin.Ipc;
using LiteDB;
using PvpStats.Fork;
using PvpStats.Types.Match;
using System;
using System.Linq;

namespace PvpStats.Services;

internal class IpcService : IDisposable {
    private readonly Plugin _plugin;
    private readonly ICallGateProvider<string, bool> _onMatchSaved;
    private readonly ICallGateProvider<string, bool> _openMatchDetailsWindow;
    private readonly FrontlineJobsIpc _frontlineJobs;

    internal IpcService(Plugin plugin) {
        _plugin = plugin;

        _onMatchSaved = _plugin.PluginInterface.GetIpcProvider<string, bool>($"{_plugin.PluginInterface.InternalName}.OnMatchSaved");
        _openMatchDetailsWindow = _plugin.PluginInterface.GetIpcProvider<string, bool>($"{_plugin.PluginInterface.InternalName}.OpenMatchDetailsWindow");

        _openMatchDetailsWindow.RegisterFunc(OpenMatchDetailsWindow);
        _frontlineJobs = new(plugin);
    }

    public void Dispose() {
        _openMatchDetailsWindow.UnregisterFunc();
        _frontlineJobs.Dispose();
    }

    private bool OpenMatchDetailsWindow(string id) {
        PvpMatch? match = TryGetPvpMatch(id);
        if(match == null) return false;
        // the window reads the match's timeline from the database: not on the caller's thread
        _plugin.DataQueue.QueueDataOperation(() => _plugin.WindowManager.OpenMatchDetailsWindow(match));
        return true;
    }

    public void OnMatchSaved(string id) {
        _onMatchSaved.SendMessage(id);
    }

    internal void FrontlineChanged() => _frontlineJobs.Changed();

    public PvpMatch? TryGetPvpMatch(string id) {
        try {
            var oid = new ObjectId(id);

            return _plugin.CCCache.Matches.FirstOrDefault(x => x.Id == oid) as PvpMatch
                ?? _plugin.FLCache.Matches.FirstOrDefault(x => x.Id == oid) as PvpMatch
                ?? _plugin.RWCache.Matches.FirstOrDefault(x => x.Id == oid);
        } catch {
            return null;
        }
    }
}
