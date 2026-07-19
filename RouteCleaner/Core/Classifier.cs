using System;
using System.Collections.Generic;
using System.Linq;

namespace RouteCleaner.Core;

/// <summary>Staleness and flight-grouping logic. Pure functions, no I/O.</summary>
public static class Classifier
{
    /// <summary>Two files of the same route further apart than this belong to different flights.</summary>
    private static readonly TimeSpan FlightSplitGap = TimeSpan.FromHours(48);

    /// <summary>
    /// Stale = ModifiedUtc older than (nowUtc - MaxAgeDays). A null MaxAgeDays means the
    /// policy is "everything": every file is stale.
    /// </summary>
    public static bool IsStale(ScannedFile file, PurgePolicy policy, DateTime nowUtc)
    {
        if (policy.MaxAgeDays is not int maxAgeDays)
            return true;
        return file.ModifiedUtc < nowUtc.AddDays(-maxAgeDays);
    }

    /// <summary>
    /// Groups files by RouteToken (case-insensitive). Within a token, consecutive files
    /// (by ModifiedUtc) more than 48h apart are split into separate groups — the same
    /// route flown on different days is a different flight. Groups are ordered newest
    /// first; files within a group are ordered by path.
    /// </summary>
    public static IReadOnlyList<FlightGroup> GroupByFlight(IEnumerable<ScannedFile> files)
    {
        var groups = new List<FlightGroup>();
        var byToken = (files ?? Array.Empty<ScannedFile>())
            .Where(f => f is not null)
            .GroupBy(f => f.RouteToken, StringComparer.OrdinalIgnoreCase);

        foreach (var tokenGroup in byToken)
        {
            var ordered = tokenGroup.OrderBy(f => f.ModifiedUtc).ToList();
            var cluster = new List<ScannedFile>();
            foreach (var file in ordered)
            {
                if (cluster.Count > 0 && file.ModifiedUtc - cluster[^1].ModifiedUtc > FlightSplitGap)
                {
                    groups.Add(CreateGroup(tokenGroup.Key, cluster));
                    cluster = new List<ScannedFile>();
                }
                cluster.Add(file);
            }
            if (cluster.Count > 0)
                groups.Add(CreateGroup(tokenGroup.Key, cluster));
        }

        return groups.OrderByDescending(g => g.NewestModifiedUtc).ToList();
    }

    private static FlightGroup CreateGroup(string routeToken, List<ScannedFile> cluster)
    {
        var newest = cluster.Max(f => f.ModifiedUtc);
        var orderedFiles = cluster.OrderBy(f => f.FullPath, StringComparer.OrdinalIgnoreCase).ToList();
        return new FlightGroup(routeToken, newest, orderedFiles);
    }
}
