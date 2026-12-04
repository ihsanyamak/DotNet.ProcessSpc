using System;
using System.Collections.Generic;
using System.Linq;
using DotNet.ProcessSpc.Spc;

namespace DotNet.ProcessSpc.Batch;

public sealed record BatchDosingSample(
    string MaterialCode,
    string StationName,
    double TargetWeight,
    double ActualWeight,
    double Tolerance,
    double UnitCost,
    double CycleDurationSeconds)
{
    public double Deviation => ActualWeight - TargetWeight;
}

public sealed record MaterialDosingReport(
    string MaterialCode,
    int BatchCount,
    double TotalTargetWeight,
    double TotalActualWeight,
    double MeanDeviation,
    double StandardDeviation,
    double Cp,
    double Cpk,
    CapabilityGrade Grade,
    int ToleranceViolations,
    double GiveawayWeight,
    double GiveawayCost,
    double GiveawayCostSharePercent,
    double RecommendedInFlightAdjustment);

public sealed record StationBottleneckReport(
    string StationName,
    int BatchCount,
    double AverageCycleSeconds,
    double MaxCycleSeconds,
    double TotalCycleSeconds,
    bool IsBottleneck);

/// <summary>
/// Analyzes industrial batch dosing logs for SPC capability, excess material giveaway cost (Pareto-ranked),
/// systematic free-fall (in-flight) compensation adjustments, and station cycle-time bottlenecks.
/// </summary>
public static class DosingOptimizer
{
    public static IReadOnlyList<MaterialDosingReport> AnalyzeMaterials(IEnumerable<BatchDosingSample> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var list = samples.ToList();
        if (list.Count == 0) return [];

        var rawItems = new List<MaterialDosingReport>();
        foreach (var grp in list.GroupBy(s => s.MaterialCode, StringComparer.OrdinalIgnoreCase))
        {
            var rows = grp.ToList();
            double tol = Math.Max(1e-6, rows.Average(r => Math.Abs(r.Tolerance)));
            var deviations = rows.Select(r => r.Deviation).ToList();
            var spc = SpcAnalyzer.Analyze(deviations, -tol, tol);

            double giveawayWeight = rows.Where(r => r.Deviation > 0).Sum(r => r.Deviation);
            double unitCost = rows.Average(r => r.UnitCost);
            double giveawayCost = giveawayWeight * unitCost;

            // Positive mean drift indicates cut-off happens too late -> increase in-flight cut-off by mean drift
            double inFlightAdj = Math.Abs(spc.Mean) > (tol * 0.15) ? Math.Round(spc.Mean, 3) : 0.0;

            rawItems.Add(new MaterialDosingReport(
                grp.Key,
                rows.Count,
                Math.Round(rows.Sum(r => r.TargetWeight), 3),
                Math.Round(rows.Sum(r => r.ActualWeight), 3),
                spc.Mean,
                spc.StandardDeviation,
                spc.Cp,
                spc.Cpk,
                spc.Grade,
                spc.OutOfSpecCount,
                Math.Round(giveawayWeight, 3),
                Math.Round(giveawayCost, 2),
                0.0,
                inFlightAdj));
        }

        double totalCost = rawItems.Sum(x => x.GiveawayCost);
        return rawItems
            .OrderByDescending(x => x.GiveawayCost)
            .Select(x => x with
            {
                GiveawayCostSharePercent = totalCost > 0 ? Math.Round(x.GiveawayCost / totalCost * 100.0, 2) : 0.0
            })
            .ToList();
    }

    public static IReadOnlyList<StationBottleneckReport> AnalyzeStationBottlenecks(IEnumerable<BatchDosingSample> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var grouped = samples
            .GroupBy(s => s.StationName, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var durations = g.Select(x => Math.Max(0.0, x.CycleDurationSeconds)).ToList();
                return new
                {
                    Station = g.Key,
                    Count = durations.Count,
                    Avg = durations.Average(),
                    Max = durations.Max(),
                    Sum = durations.Sum()
                };
            })
            .OrderByDescending(x => x.Avg)
            .ToList();

        if (grouped.Count == 0) return [];
        double topAvg = grouped[0].Avg;

        return grouped
            .Select(x => new StationBottleneckReport(
                x.Station,
                x.Count,
                Math.Round(x.Avg, 2),
                Math.Round(x.Max, 2),
                Math.Round(x.Sum, 2),
                IsBottleneck: Math.Abs(x.Avg - topAvg) < 1e-6 && topAvg > 0))
            .ToList();
    }
}
