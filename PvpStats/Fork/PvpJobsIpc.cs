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

/// <summary>The Jobs tabs' numbers per map for another plugin, unfiltered.</summary>
internal sealed class PvpJobsIpc : IDisposable {
    internal const string JobsGate = "PvpStats.Fork.PvpJobs";
    internal const string ChangedGate = "PvpStats.Fork.PvpJobsChanged";

    private static readonly string[] Everyone = ["local player", "teammates", "opponents"];

    private readonly Plugin _plugin;
    private readonly ICallGateProvider<string> _jobs;
    private readonly ICallGateProvider<bool> _changed;

    internal PvpJobsIpc(Plugin plugin) {
        _plugin = plugin;
        _jobs = plugin.PluginInterface.GetIpcProvider<string>(JobsGate);
        _changed = plugin.PluginInterface.GetIpcProvider<bool>(ChangedGate);
        _jobs.RegisterFunc(Jobs);
    }

    public void Dispose() {
        _jobs.UnregisterFunc();
    }

    /// <summary>Sent after a Jobs tab recounts or loading ends; readers ask again.</summary>
    internal void Changed() {
        try {
            _changed.SendMessage();
        } catch(Exception e) {
            Plugin.Log2.Error(e, "PvpJobsChanged message failed");
        }
    }

    // runs on the caller's thread and reads every match: callers keep it off the frame thread
    private string Jobs() {
        if(!_plugin.Ready) {
            return JobsAnswer.NotReady();
        }
        var frontline = new FrontlinePick(_plugin).All();
        var flAll = Count(frontline, new FrontlineTally(_plugin));
        // one map, one duty: the plugin sets a match's map from its duty
        var maps = frontline.Where(match => match.Arena is not null)
            .GroupBy(match => match.Arena!.Value)
            .Select(group => (group.First().DutyId, MatchHelper.GetFrontlineArenaName(group.Key), Count(group.ToList(), new FrontlineTally(_plugin)).Set))
            .ToList();
        var conflict = new ConflictPick(_plugin).All();
        var ccAll = Count(conflict, new ConflictTally(_plugin));
        var arenas = Enum.GetValues<CrystallineConflictMap>()
            .Select(arena => (MatchHelper.GetArenaName(arena), Count(conflict.Where(match => match.Arena == arena).ToList(), new ConflictTally(_plugin)).Set))
            .ToList();
        var wings = new WingsPick(_plugin).All();
        var rwAll = Count(wings, new WingsTally(_plugin));
        var wingMaps = Enum.GetValues<RivalWingsMap>()
            .Select(map => (MatchHelper.GetArenaName(map), Count(wings.Where(match => match.Arena == map).ToList(), new WingsTally(_plugin)).Set))
            .ToList();
        if(flAll.Skipped + ccAll.Skipped + rwAll.Skipped > 0) {
            Plugin.Log2.Warning($"PvpJobs: matches that could not be counted and are left out: Frontline {flAll.Skipped}, Crystalline Conflict {ccAll.Skipped}, Rival Wings {rwAll.Skipped}");
        }
        var own = frontline.Select(match => (match.LocalPlayer, match.DutyId, Place: Place(match)))
            .Where(match => match.LocalPlayer is not null && match.Place is not null)
            .GroupBy(match => (match.LocalPlayer!.Name, match.LocalPlayer.HomeWorld, match.DutyId))
            .Select(group => new OwnLine(group.Key.Name, group.Key.HomeWorld, group.Key.DutyId, group.Count(), group.Count(match => match.Place == 0)));
        return JobsAnswer.Of(_plugin.LoadFailed, Everyone, flAll, maps, ccAll, arenas, rwAll, wingMaps, own);
    }

    // 0 for the first; null for a record without the player or their team, which the plugin counts as no result either
    private static int? Place(FrontlineMatch match) {
        try {
            return match.Result;
        } catch(KeyNotFoundException) {
            return null;
        }
    }

    private static (JobSet Set, int Skipped) Count<T>(List<T> matches, ITally<T> tally) where T : PvpMatch {
        var (lines, skipped) = tally.Count(matches);
        return (new JobSet(matches.Count - skipped, lines), skipped);
    }

    // the damage as the "Per Min" column has it: in Frontline the tab's total is worked out from another map's afterwards
    private static JobLine Line(Job job, int instances, ScoreboardTally total, TimeTally time, int wins, int decided, int places, double damagePerMin) {
        var minutes = time.ToTimeSpan().TotalMinutes;
        return new(job.ToString(), instances, total.Kills, total.Deaths, total.Assists, total.KDA,
            minutes, wins, decided, places, double.IsFinite(damagePerMin) ? damagePerMin * minutes : 0, total.DamageTaken, total.HPRestored);
    }

    private static JobLine Line(Job job, CCAggregateStats all, ScoreboardTally total, TimeTally time, double damagePerMin)
        => Line(job, all.Matches, total, time, all.Wins, all.Wins + all.Losses, all.Wins + 2 * all.Losses, damagePerMin);

    // the tabs count each match in a task of its own, so one bad record costs that match only; the same here
    private static int Each<T>(List<T> matches, Action<T> count) {
        var skipped = 0;
        foreach(var match in matches) {
            try {
                count(match);
            } catch(Exception) {
                skipped++;
            }
        }
        return skipped;
    }

    private interface ITally<T> where T : PvpMatch {
        (List<JobLine> Lines, int Skipped) Count(List<T> matches);
    }

    // completed matches that are not deleted, as each window starts from
    private sealed class FrontlinePick(Plugin plugin) : FrontlineStatsManager(plugin) {
        internal List<FrontlineMatch> All() => GetMatches();
    }

    private sealed class ConflictPick(Plugin plugin) : CrystallineConflictStatsManager(plugin) {
        internal List<CrystallineConflictMatch> All() => GetMatches();
    }

    private sealed class WingsPick(Plugin plugin) : RivalWingsStatsManager(plugin) {
        internal List<RivalWingsMatch> All() => GetMatches();
    }

    // each tab's own counting, run once over a list with every stat source on and no player filter
    private sealed class FrontlineTally(Plugin plugin) : FrontlineJobList(plugin, new StatSourceFilter(), new OtherPlayerFilter()), ITally<FrontlineMatch> {
        public (List<JobLine> Lines, int Skipped) Count(List<FrontlineMatch> matches) {
            Reset();
            var skipped = Each(matches, match => ProcessMatch(match));
            PostRefresh(matches, matches, []);
            return (StatsModel.Select(entry => {
                var all = entry.Value.StatsAll;
                return Line(entry.Key, all.Matches, entry.Value.ScoreboardTotal, _jobTimes[entry.Key], all.FirstPlaces, all.Matches,
                    all.FirstPlaces + 2 * all.SecondPlaces + 3 * all.ThirdPlaces, entry.Value.ScoreboardPerMin.DamageToPCs);
            }).ToList(), skipped);
        }
    }

    private sealed class ConflictTally(Plugin plugin) : CrystallineConflictJobList(plugin, new StatSourceFilter(), new OtherPlayerFilter()), ITally<CrystallineConflictMatch> {
        public (List<JobLine> Lines, int Skipped) Count(List<CrystallineConflictMatch> matches) {
            Reset();
            var skipped = Each(matches, match => ProcessMatch(match));
            PostRefresh(matches, matches, []);
            return (StatsModel.Select(entry => Line(entry.Key, entry.Value.StatsAll, entry.Value.ScoreboardTotal, _jobTimes[entry.Key], entry.Value.ScoreboardPerMin.DamageDealt)).ToList(), skipped);
        }
    }

    private sealed class WingsTally(Plugin plugin) : RivalWingsJobList(plugin, new StatSourceFilter(), new OtherPlayerFilter()), ITally<RivalWingsMatch> {
        public (List<JobLine> Lines, int Skipped) Count(List<RivalWingsMatch> matches) {
            Reset();
            var skipped = Each(matches, match => ProcessMatch(match));
            PostRefresh(matches, matches, []);
            return (StatsModel.Select(entry => Line(entry.Key, entry.Value.StatsAll, entry.Value.ScoreboardTotal, _jobTimes[entry.Key], entry.Value.ScoreboardPerMin.DamageToPCs)).ToList(), skipped);
        }
    }
}
