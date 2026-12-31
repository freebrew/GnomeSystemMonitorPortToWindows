namespace SystemMonitor.Models;

/// <summary>One sample. Usage values are percentages (0-100), rates are bytes per second.</summary>
public sealed record SystemMetrics
{
    public double CpuUsage { get; init; }
    public double MemoryUsage { get; init; }
    public long MemoryUsedBytes { get; init; }
    public long MemoryTotalBytes { get; init; }
    public double NetworkDownload { get; init; }
    public double NetworkUpload { get; init; }
    public double DiskUsage { get; init; }
    public double DiskRead { get; init; }
    public double DiskWrite { get; init; }
    public double GpuUsage { get; init; }
    public string? GpuName { get; init; }
    public long GpuDedicatedUsageBytes { get; init; }
    public double NpuUsage { get; init; }
    public long NpuSharedUsageBytes { get; init; }
}
