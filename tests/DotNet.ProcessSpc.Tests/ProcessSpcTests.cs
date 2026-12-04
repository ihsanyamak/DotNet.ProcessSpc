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
}
