# DotNet.ProcessSpc

[![Build & Test](https://github.com/ihsanyamak/DotNet.ProcessSpc/actions/workflows/ci.yml/badge.svg)](https://github.com/ihsanyamak/DotNet.ProcessSpc/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4.svg)](https://dotnet.microsoft.com/)

Zero-dependency industrial **Statistical Process Control (SPC)**, batch dosing **Giveaway & In-Flight** optimizer, and plant reliability (**MTBF, MTTR, OEE, Pareto**) analytics engine for .NET 8.

---

## Modules

- **`SpcAnalyzer`**: Computes `Cp`, `Cpk`, mean/standard deviation, out-of-spec ratio, and capability grades (`ClassA_Excellent` >= 1.67 through `ClassD_Critical` < 1.00).
- **`DosingOptimizer`**: Quantifies positive over-dosing **Giveaway** weight & financial cost (Pareto-ranked), recommends systematic **In-Flight (free-fall)** cut-off corrections, and identifies cycle-time bottleneck stations.
- **`ReliabilityAnalyzer`**: Computes equipment **MTBF** (hours), **MTTR** (minutes), **Availability %**, **OEE** (`Availability × Performance × Quality`), and cumulative **Pareto** downtime shares.

---

## Quick Example

```csharp
using DotNet.ProcessSpc.Spc;
using DotNet.ProcessSpc.Reliability;

var spc = SpcAnalyzer.Analyze([0.1, -0.1, 0.05, -0.05, 0.0], lowerSpecLimit: -1.0, upperSpecLimit: 1.0);
Console.WriteLine($"Cp={spc.Cp}, Cpk={spc.Cpk}, Grade={spc.Grade}");

var oee = ReliabilityAnalyzer.ComputeOee(
    plannedProductionMinutes: 480,
    downtimeMinutes: 30,
    idealCycleTimeSeconds: 2.0,
    totalUnitsProduced: 12000,
    goodUnitsProduced: 11760);
Console.WriteLine($"OEE={oee.OeePercent}%");
```

## Build, Run Demo & Test

```bash
dotnet build --configuration Release
dotnet test --configuration Release
dotnet run --project samples/ProcessSpc.Demo
```

## License

MIT — see [LICENSE](LICENSE).

## Author

Developed by [İhsan Yamak](https://github.com/ihsanyamak).
