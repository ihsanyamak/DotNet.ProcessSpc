using System;
using DotNet.ProcessSpc.Batch;
using DotNet.ProcessSpc.Reliability;

Console.WriteLine("=== DotNet.ProcessSpc Demo ===\n");

var samples = new[]
{
    new BatchDosingSample("MAT-CORN", "Station-A", 500, 501.4, 2.0, 0.35, 38),
    new BatchDosingSample("MAT-CORN", "Station-A", 500, 501.2, 2.0, 0.35, 41),
    new BatchDosingSample("MAT-CORN", "Station-A", 500, 501.6, 2.0, 0.35, 39),
    new BatchDosingSample("MAT-PREMIX", "Station-B", 10, 10.18, 0.25, 4.80, 52),
    new BatchDosingSample("MAT-PREMIX", "Station-B", 10, 10.22, 0.25, 4.80, 55),
    new BatchDosingSample("MAT-PREMIX", "Station-B", 10, 10.15, 0.25, 4.80, 50)
};

foreach (var m in DosingOptimizer.AnalyzeMaterials(samples))
    Console.WriteLine($"[SPC] {m.MaterialCode,-10} Cpk={m.Cpk,5:F2} ({m.Grade}) Giveaway={m.GiveawayWeight:F2}kg (${m.GiveawayCost:F2}) InFlightAdj={m.RecommendedInFlightAdjustment:+0.000;-0.000}");

Console.WriteLine();
foreach (var b in DosingOptimizer.AnalyzeStationBottlenecks(samples))
    Console.WriteLine($"[Cycle] {b.StationName,-10} Avg={b.AverageCycleSeconds}s Max={b.MaxCycleSeconds}s Bottleneck={b.IsBottleneck}");

var t0 = DateTimeOffset.UtcNow;
var downtimes = new[]
{
    new DowntimeEvent("M101-Mixer", t0, t0.AddHours(1.5)),
    new DowntimeEvent("M101-Mixer", t0.AddHours(10), t0.AddHours(10.5)),
    new DowntimeEvent("C204-Conveyor", t0.AddHours(5), t0.AddHours(5.5))
};
Console.WriteLine();
foreach (var eq in ReliabilityAnalyzer.AnalyzePareto(downtimes, plannedOperatingHours: 100))
    Console.WriteLine($"[Pareto] {eq.EquipmentId,-14} Avail={eq.AvailabilityPercent:F1}% MTBF={eq.MtbfHours:F1}h MTTR={eq.MttrMinutes:F0}m Share={eq.DowntimeSharePercent:F1}%");

var oee = ReliabilityAnalyzer.ComputeOee(480, 30, idealCycleTimeSeconds: 2.0, totalUnitsProduced: 12000, goodUnitsProduced: 11760);
Console.WriteLine($"\n[OEE] Avail={oee.Availability}% Perf={oee.Performance}% Qual={oee.Quality}% => OEE={oee.OeePercent}%");
