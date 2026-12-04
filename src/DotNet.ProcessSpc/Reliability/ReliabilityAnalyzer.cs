using System;
using System.Collections.Generic;
using System.Linq;

namespace DotNet.ProcessSpc.Reliability;

public sealed record DowntimeEvent(string EquipmentId, DateTimeOffset StartUtc, DateTimeOffset EndUtc, string? Reason = null)
{
    public double DurationHours => Math.Max(0.0, (EndUtc - StartUtc).TotalHours);
}

public sealed record EquipmentReliabilityReport(
    string EquipmentId,
    int FailureCount,
    double TotalPlannedHours,
    double TotalUptimeHours,
    double TotalDowntimeHours,
    double AvailabilityPercent,
    double? MtbfHours,
    double MttrMinutes,
    double DowntimeSharePercent,
    double CumulativeSharePercent);

public sealed record OeeReport(
    double Availability,
    double Performance,
    double Quality,
    double OeePercent);

/// <summary>
/// Calculates industrial plant reliability metrics: MTBF, MTTR, Availability %, OEE,
/// and 80/20 Pareto downtime bad-actor rankings (with overlapping interval merging).
/// </summary>
public static class ReliabilityAnalyzer
{
    public static IReadOnlyList<EquipmentReliabilityReport> AnalyzePareto(
        IEnumerable<DowntimeEvent> events,
        double plannedOperatingHours)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (!double.IsFinite(plannedOperatingHours) || plannedOperatingHours <= 0)
            throw new ArgumentOutOfRangeException(nameof(plannedOperatingHours), "Planned operating hours must be positive.");

        var perEquipment = events
            .GroupBy(e => e.EquipmentId, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var validEvents = g.Where(x => x.EndUtc > x.StartUtc).ToList();
                int failures = validEvents.Count;
                double mergedHours = ComputeMergedDowntimeHours(validEvents);
                double downtime = Math.Min(plannedOperatingHours, mergedHours);
                double uptime = Math.Max(0.0, plannedOperatingHours - downtime);
                double availability = uptime / plannedOperatingHours * 100.0;
                double? mtbf = failures > 0 ? uptime / failures : null;
                double mttrMin = failures > 0 ? (downtime * 60.0) / failures : 0.0;
                return new { Id = g.Key, failures, downtime, uptime, availability, mtbf, mttrMin };
            })
            .OrderByDescending(x => x.downtime)
            .ToList();

        double totalDowntime = perEquipment.Sum(x => x.downtime);
        double cumulative = 0.0;
        var results = new List<EquipmentReliabilityReport>(perEquipment.Count);

        foreach (var item in perEquipment)
        {
            double share = totalDowntime > 0 ? (item.downtime / totalDowntime) * 100.0 : 0.0;
            cumulative += share;
            results.Add(new EquipmentReliabilityReport(
                item.Id,
                item.failures,
                Math.Round(plannedOperatingHours, 2),
                Math.Round(item.uptime, 2),
                Math.Round(item.downtime, 2),
                Math.Round(item.availability, 2),
                item.mtbf.HasValue ? Math.Round(item.mtbf.Value, 2) : null,
                Math.Round(item.mttrMin, 2),
                Math.Round(share, 2),
                Math.Round(Math.Min(100.0, cumulative), 2)));
        }

        return results;
    }

    public static OeeReport ComputeOee(
        double plannedProductionMinutes,
        double downtimeMinutes,
        double idealCycleTimeSeconds,
        int totalUnitsProduced,
        int goodUnitsProduced)
    {
        if (!double.IsFinite(plannedProductionMinutes) || plannedProductionMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(plannedProductionMinutes));
        if (!double.IsFinite(idealCycleTimeSeconds) || idealCycleTimeSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(idealCycleTimeSeconds), "Ideal cycle time must be positive.");
        if (totalUnitsProduced < 0)
            throw new ArgumentOutOfRangeException(nameof(totalUnitsProduced));
        if (goodUnitsProduced < 0 || goodUnitsProduced > totalUnitsProduced)
            throw new ArgumentOutOfRangeException(nameof(goodUnitsProduced), "Good units must be between 0 and totalUnitsProduced.");

        double runTimeMinutes = Math.Max(0.0, plannedProductionMinutes - Math.Max(0.0, downtimeMinutes));
        double availability = Math.Clamp(runTimeMinutes / plannedProductionMinutes, 0.0, 1.0);
        double performance = runTimeMinutes > 0
            ? Math.Clamp((idealCycleTimeSeconds * totalUnitsProduced) / (runTimeMinutes * 60.0), 0.0, 1.0)
            : 0.0;
        double quality = totalUnitsProduced > 0
            ? Math.Clamp((double)goodUnitsProduced / totalUnitsProduced, 0.0, 1.0)
            : 0.0;

        return new OeeReport(
            Math.Round(availability * 100.0, 2),
            Math.Round(performance * 100.0, 2),
            Math.Round(quality * 100.0, 2),
            Math.Round(availability * performance * quality * 100.0, 2));
    }

    private static double ComputeMergedDowntimeHours(List<DowntimeEvent> events)
    {
        if (events.Count == 0) return 0.0;
        var ordered = events.OrderBy(e => e.StartUtc).ToList();
        var curStart = ordered[0].StartUtc;
        var curEnd = ordered[0].EndUtc;
        double totalHours = 0.0;

        for (int i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].StartUtc <= curEnd)
            {
                if (ordered[i].EndUtc > curEnd)
                    curEnd = ordered[i].EndUtc;
            }
            else
            {
                totalHours += (curEnd - curStart).TotalHours;
                curStart = ordered[i].StartUtc;
                curEnd = ordered[i].EndUtc;
            }
        }

        totalHours += (curEnd - curStart).TotalHours;
        return totalHours;
    }
}
