using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace PvpStats.Fork;

internal readonly record struct JobLine(string Job, int Instances, long Kills, long Deaths, long Assists, double Kda);

internal sealed record JobSet(int Matches, IReadOnlyList<JobLine> Jobs);

/// <summary>Plain JSON, so a caller needs none of this plugin's types; <c>version</c> changes with a field's meaning.</summary>
internal static class JobsAnswer {
    internal const int Version = 1;

    private sealed record JobJson(string job, int instances, long kills, long deaths, long assists, double kda);
    private sealed record SetJson(int matches, JobJson[] jobs);
    private sealed record MapJson(uint duty, string map, int matches, JobJson[] jobs);
    private sealed record FrontlineJson(SetJson all, MapJson[] maps);

    internal static string NotReady() => JsonSerializer.Serialize(new { version = Version, ready = false });

    internal static string Of(bool loadFailed, IEnumerable<string> sources, int skipped, JobSet all, IEnumerable<(uint Duty, string Map, JobSet Set)> maps)
        => JsonSerializer.Serialize(new {
            version = Version,
            ready = true,
            loadFailed,
            skipped,
            sources = sources.ToArray(),
            frontline = new FrontlineJson(
                new SetJson(all.Matches, Rows(all)),
                maps.OrderBy(map => map.Duty).Select(map => new MapJson(map.Duty, map.Map, map.Set.Matches, Rows(map.Set))).ToArray()),
        });

    private static JobJson[] Rows(JobSet set)
        => set.Jobs.Where(line => line.Instances > 0)
            .OrderBy(line => line.Job, StringComparer.Ordinal)
            .Select(line => new JobJson(line.Job, line.Instances, line.Kills, line.Deaths, line.Assists, line.Kda))
            .ToArray();
}
