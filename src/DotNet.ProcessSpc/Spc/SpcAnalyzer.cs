using System;
using System.Collections.Generic;
using System.Linq;

namespace DotNet.ProcessSpc.Spc;

public enum CapabilityGrade
{
    ClassA_Excellent, // Cpk >= 1.67
    ClassB_Capable,   // 1.33 <= Cpk < 1.67
    ClassC_Marginal,  // 1.00 <= Cpk < 1.33
    ClassD_Critical   // Cpk < 1.00
}

public sealed record SpcSummary(
    int SampleCount,
    double Mean,
    double StandardDeviation,
    double LowerSpecLimit,
    double UpperSpecLimit,
    double Cp,
    double Cpk,
    int OutOfSpecCount,
    double OutOfSpecPercent,
    CapabilityGrade Grade);

/// <summary>
/// Statistical Process Control (SPC) capability calculator (<c>Cp</c>, <c>Cpk</c>, out-of-spec rate, capability grading).
/// </summary>
public static class SpcAnalyzer
{
    public static SpcSummary Analyze(IReadOnlyCollection<double> values, double lowerSpecLimit, double upperSpecLimit)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (upperSpecLimit <= lowerSpecLimit)
            throw new ArgumentException("UpperSpecLimit must be greater than LowerSpecLimit.");
        if (values.Count == 0)
            throw new ArgumentException("At least one sample is required.", nameof(values));

        int n = values.Count;
        double mean = values.Average();
        double variance = n > 1 ? values.Sum(v => Math.Pow(v - mean, 2)) / (n - 1) : 0.0;
        double stdDev = Math.Sqrt(variance);

        double cp = stdDev > 1e-6 ? (upperSpecLimit - lowerSpecLimit) / (6.0 * stdDev) : 2.0;
        double cpk = stdDev > 1e-6
            ? Math.Min((upperSpecLimit - mean) / (3.0 * stdDev), (mean - lowerSpecLimit) / (3.0 * stdDev))
            : (mean >= lowerSpecLimit && mean <= upperSpecLimit ? 2.0 : 0.0);

        int outOfSpec = values.Count(v => v < lowerSpecLimit || v > upperSpecLimit);
        double oosPct = (double)outOfSpec / n * 100.0;

        return new SpcSummary(
            n,
            Math.Round(mean, 4),
            Math.Round(stdDev, 4),
            lowerSpecLimit,
            upperSpecLimit,
            Math.Round(cp, 3),
            Math.Round(cpk, 3),
            outOfSpec,
            Math.Round(oosPct, 2),
            ClassifyCpk(cpk));
    }

    public static CapabilityGrade ClassifyCpk(double cpk) => cpk switch
    {
        >= 1.67 => CapabilityGrade.ClassA_Excellent,
        >= 1.33 => CapabilityGrade.ClassB_Capable,
        >= 1.00 => CapabilityGrade.ClassC_Marginal,
        _ => CapabilityGrade.ClassD_Critical
    };
}
