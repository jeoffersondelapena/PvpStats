using Dalamud.Plugin.Ipc;
using PvpStats.Helpers;
using PvpStats.Managers.Stats;
using PvpStats.Types.Display;
using PvpStats.Types.Match;
using PvpStats.Types.Player;
using PvpStats.Windows.Filter;
using PvpStats.Windows.List;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Fork;

/// <summary>The Frontline Jobs tab's numbers per map for another plugin, unfiltered.</summary>
internal sealed class FrontlineJobsIpc : IDisposable {
    internal const string JobsGate = "PvpStats.Fork.FrontlineJobs";
    internal const string ChangedGate = "PvpStats.Fork.FrontlineChanged";

    private static readonly string[] Everyone = ["local player", "teammates", "opponents"];

    private readonly Plugin _plugin;
    private readonly ICallGateProvider<string> _jobs;
    private readonly ICallGateProvider<bool> _changed;

    internal FrontlineJobsIpc(Plugin plugin) {
        _plugin = plugin;
        _jobs = plugin.PluginInterface.GetIpcProvider<string>(JobsGate);
        _changed = plugin.PluginInterface.GetIpcProvider<bool>(ChangedGate);
        _jobs.RegisterFunc(Jobs);
    }

    public void Dispose() {
        _jobs.UnregisterFunc();
    }

    /// <summary>Sent after the Jobs tab recounts or loading ends; readers ask again.</summary>
    internal void Changed() {
        try {
            _changed.SendMessage();
        } catch(Exception e) {
            Plugin.Log2.Error(e, "FrontlineChanged message failed");
        }
    }

    // runs on the caller's thread and reads every match: callers keep it off the frame thread
    private string Jobs() {
        if(!_plugin.Ready) {
            return JobsAnswer.NotReady();
        }
        var matches = new MatchPick(_plugin).All();
        var (all, skipped) = Count(matches);
        // one map, one duty: the plugin sets a match's map from its duty
        var maps = matches.Where(match => match.Arena is not null)
            .GroupBy(match => match.Arena!.Value)
            .Select(group => (group.First().DutyId, MatchHelper.GetFrontlineArenaName(group.Key), Count(group.ToList()).Set))
            .ToList();
        if(skipped > 0) {
            Plugin.Log2.Warning($"FrontlineJobs: {skipped} match(es) could not be counted and are left out");
        }
        return JobsAnswer.Of(_plugin.LoadFailed, Everyone, skipped, all, maps);
    }

    private (JobSet Set, int Skipped) Count(List<FrontlineMatch> matches) {
        var (stats, skipped) = new JobTally(_plugin).Count(matches);
        return (new JobSet(matches.Count - skipped, stats.Select(entry => new JobLine(entry.Key.ToString(), entry.Value.StatsAll.Matches, entry.Value.ScoreboardTotal.Kills,
            entry.Value.ScoreboardTotal.Deaths, entry.Value.ScoreboardTotal.Assists, entry.Value.ScoreboardTotal.KDA)).ToList()), skipped);
    }

    // completed matches that are not deleted, as every window starts from
    private sealed class MatchPick : FrontlineStatsManager {
        internal MatchPick(Plugin plugin) : base(plugin) {
        }

        internal List<FrontlineMatch> All() => GetMatches();
    }

    // the Jobs tab's own counting, run once over a list with every stat source on and no player filter
    private sealed class JobTally : FrontlineJobList {
        internal JobTally(Plugin plugin) : base(plugin, new StatSourceFilter(), new OtherPlayerFilter()) {
        }

        // the tab counts each match in a task of its own, so one bad record costs that match only; the same here
        internal (Dictionary<Job, FLPlayerJobStats> Stats, int Skipped) Count(List<FrontlineMatch> matches) {
            Reset();
            var skipped = 0;
            foreach(var match in matches) {
                try {
                    ProcessMatch(match);
                } catch(Exception) {
                    skipped++;
                }
            }
            PostRefresh(matches, matches, []);
            return (StatsModel, skipped);
        }
    }
}
