namespace Tavrn.LoadGenerator;

/// <summary>What the measured program needed.</summary>
internal sealed record UsageResult(double MemoryMegabytes, double CpuPercentOfOneCore);
