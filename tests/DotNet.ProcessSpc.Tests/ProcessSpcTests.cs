using System;
using DotNet.ProcessSpc.Batch;
using DotNet.ProcessSpc.Reliability;
using DotNet.ProcessSpc.Spc;
using Xunit;

namespace DotNet.ProcessSpc.Tests;

public sealed class ProcessSpcTests
{
    [Fact]
    public void SpcAnalyzer_ComputesCpCpkAndGradeAccurately()
    {
        // Centered around 0 with tight spread inside [-1, +1]
        var summary = SpcAnalyzer.Analyze([0.1, -0.1, 0.05, -0.05, 0.0], lowerSpecLimit: -1.0, upperSpecLimit: 1.0);
        Assert.Equal(5, summary.SampleCount);
        Assert.Equal(0.0, summary.Mean, precision: 3);
        Assert.True(summary.Cp > 4.0);
        Assert.Equal(summary.Cp, summary.Cpk, precision: 3);
        Assert.Equal(CapabilityGrade.ClassA_Excellent, summary.Grade);
        Assert.Equal(0, summary.OutOfSpecCount);
    }

    [Fact]
    public void DosingOptimizer_RanksGiveawayByCostAndRecommendsInFlightCorrection()
    {
        var samples = new[]
        {
            new BatchDosingSample("CHEAP", "S1", 100, 102.0, 2.5, 0.10, 20),
            new BatchDosingSample("CHEAP", "S1", 100, 102.2, 2.5, 0.10, 22),
            new BatchDosingSample("EXPENSIVE", "S2", 10, 10.5, 1.0, 20.0, 45),
            new BatchDosingSample("EXPENSIVE", "S2", 10, 10.7, 1.0, 20.0, 55)
        };

        var materials = DosingOptimizer.AnalyzeMaterials(samples);
        Assert.Equal("EXPENSIVE", materials[0].MaterialCode); // Higher cost loss ranked #1
        Assert.True(materials[0].RecommendedInFlightAdjustment > 0.5);

        var bottlenecks = DosingOptimizer.AnalyzeStationBottlenecks(samples);
        Assert.Equal("S2", bottlenecks[0].StationName);
        Assert.True(bottlenecks[0].IsBottleneck);
        Assert.False(bottlenecks[1].IsBottleneck);
    }

    [Fact]
    public void ReliabilityAnalyzer_ComputesMtbfMttrParetoAndOee()
    {
        var t = DateTimeOffset.UtcNow;
        var events = new[]
        {
            new DowntimeEvent("EQ-A", t, t.AddHours(3)),
            new DowntimeEvent("EQ-A", t.AddHours(10), t.AddHours(11)), // 4h total, 2 failures -> MTBF = 96/2 = 48h, MTTR = 120m
            new DowntimeEvent("EQ-B", t.AddHours(20), t.AddHours(21)) // 1h total -> 20% share
        };

        var pareto = ReliabilityAnalyzer.AnalyzePareto(events, plannedOperatingHours: 100.0);
        Assert.Equal("EQ-A", pareto[0].EquipmentId);
        Assert.Equal(48.0, pareto[0].MtbfHours);
        Assert.Equal(120.0, pareto[0].MttrMinutes);
        Assert.Equal(80.0, pareto[0].DowntimeSharePercent);
        Assert.Equal(100.0, pareto[1].CumulativeSharePercent);

        var oee = ReliabilityAnalyzer.ComputeOee(480, 48, idealCycleTimeSeconds: 3.0, totalUnitsProduced: 7200, goodUnitsProduced: 6840);
        Assert.Equal(90.0, oee.Availability);
        Assert.Equal(83.33, oee.Performance);
        Assert.Equal(95.0, oee.Quality);
        Assert.Equal(71.25, oee.OeePercent);
    }

    [Fact]
    public void EdgeCases_SpcSampleGuardPerRowCostOverlappingDowntimeAndOeeBounds()
    {
        // Single sample or NaN must throw instead of faking Cp=2.0
        Assert.Throws<ArgumentException>(() => SpcAnalyzer.Analyze([0.5], -1.0, 1.0));
        Assert.Throws<ArgumentException>(() => SpcAnalyzer.Analyze([0.1, double.NaN], -1.0, 1.0));

        // Zero variance inside spec returns +Infinity
        var constSpc = SpcAnalyzer.Analyze([0.0, 0.0, 0.0], -1.0, 1.0);
        Assert.True(double.IsPositiveInfinity(constSpc.Cpk));

        // Per-row giveaway cost & per-row tolerance violations
        var mat = DosingOptimizer.AnalyzeMaterials([
            new BatchDosingSample("M1", "S1", 10, 11.0, 0.5, UnitCost: 100.0, 10),  // +1kg * 100 = 100 (violation)
            new BatchDosingSample("M1", "S1", 10, 10.2, 0.5, UnitCost: 10.0, 10)    // +0.2kg * 10 = 2 (in tolerance)
        ])[0];
        Assert.Equal(102.0, mat.GiveawayCost, precision: 2);
        Assert.Equal(1, mat.ToleranceViolations);

        // Overlapping downtime intervals merge cleanly (10:00..12:00 + 11:00..13:00 = 3h, NOT 4h)
        var t0 = DateTimeOffset.UtcNow;
        var pareto = ReliabilityAnalyzer.AnalyzePareto([
            new DowntimeEvent("EQ-1", t0, t0.AddHours(2)),
            new DowntimeEvent("EQ-1", t0.AddHours(1), t0.AddHours(3))
        ], plannedOperatingHours: 10.0);
        Assert.Equal(3.0, pareto[0].TotalDowntimeHours, precision: 2);
        Assert.Equal(70.0, pareto[0].AvailabilityPercent, precision: 2);

        // OEE rejects goodUnits > totalUnits or non-positive cycle time
        Assert.Throws<ArgumentOutOfRangeException>(() => ReliabilityAnalyzer.ComputeOee(480, 0, 2.0, 100, 105));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReliabilityAnalyzer.ComputeOee(480, 0, 0.0, 100, 90));
    }
}
