using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace PvpStats.Fork;

internal readonly record struct JobLine(string Job, int Instances, long Kills, long Deaths, long Assists, double Kda,
                                        double Minutes = 0, int Wins = 0, int Decided = 0, int Places = 0, double DamageToPCs = 0, long DamageTaken = 0, long HPRestored = 0);

internal sealed record JobSet(int Matches, IReadOnlyList<JobLine> Jobs);

/// <summary>One of the player's own characters on one Frontline map: the matches it played to the end, and those its team came first in.</summary>
internal readonly record struct OwnLine(string Player, string World, uint Duty, int Matches, int First);

/// <summary>Plain JSON, so a caller needs none of this plugin's types; <c>version</c> changes with a field's meaning.</summary>
internal static class JobsAnswer {
    internal const int Version = 1;

    private sealed record JobJson(string job, int instances, long kills, long deaths, long assists, double kda,
                                  double minutes, int wins, int decided, int places, double damageToPCs, long damageTaken, long hpRestored);
    private sealed record SetJson(int matches, JobJson[] jobs);
    private sealed record DutyJson(uint duty, string map, int matches, JobJson[] jobs);
    private sealed record PlaceJson(string name, int matches, JobJson[] jobs);
    private sealed record OwnJson(string player, string world, uint duty, int matches, int first);
    private sealed record FrontlineJson(int skipped, SetJson all, DutyJson[] maps, OwnJson[] own);
    private sealed record PlacesJson(int skipped, SetJson all, PlaceJson[] places);

    internal static string NotReady() => JsonSerializer.Serialize(new { version = Version, ready = false });

    internal static string Of(bool loadFailed, IEnumerable<string> sources,
                              (JobSet All, int Skipped) frontline, IEnumerable<(uint Duty, string Map, JobSet Set)> maps,
                              (JobSet All, int Skipped) conflict, IEnumerable<(string Name, JobSet Set)> arenas,
                              (JobSet All, int Skipped) wings, IEnumerable<(string Name, JobSet Set)> wingMaps, IEnumerable<OwnLine>? own = null)
        => JsonSerializer.Serialize(new {
            version = Version,
            ready = true,
            loadFailed,
            sources = sources.ToArray(),
            frontline = new FrontlineJson(frontline.Skipped, Set(frontline.All),
                maps.OrderBy(map => map.Duty).Select(map => new DutyJson(map.Duty, map.Map, map.Set.Matches, Rows(map.Set))).ToArray(),
                (own ?? []).OrderBy(line => line.Player, StringComparer.Ordinal).ThenBy(line => line.World, StringComparer.Ordinal).ThenBy(line => line.Duty)
                    .Select(line => new OwnJson(line.Player, line.World, line.Duty, line.Matches, line.First)).ToArray()),
            crystallineConflict = new PlacesJson(conflict.Skipped, Set(conflict.All), Places(arenas)),
            rivalWings = new PlacesJson(wings.Skipped, Set(wings.All), Places(wingMaps)),
        });

    private static SetJson Set(JobSet set) => new(set.Matches, Rows(set));

    // in the order given: the plugin's own order of its arenas
    private static PlaceJson[] Places(IEnumerable<(string Name, JobSet Set)> places)
        => places.Select(place => new PlaceJson(place.Name, place.Set.Matches, Rows(place.Set))).ToArray();

    private static JobJson[] Rows(JobSet set)
        => set.Jobs.Where(line => line.Instances > 0)
            .OrderBy(line => line.Job, StringComparer.Ordinal)
            .Select(line => new JobJson(line.Job, line.Instances, line.Kills, line.Deaths, line.Assists, line.Kda,
                Math.Round(line.Minutes, 3), line.Wins, line.Decided, line.Places, Math.Round(line.DamageToPCs), line.DamageTaken, line.HPRestored))
            .ToArray();
}
