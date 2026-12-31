using System.Threading;
using SystemMonitor.Services;
using Xunit;

namespace SystemMonitor.Tests;

/// <summary>Runs against the real counters of the machine.</summary>
public sealed class SystemMetricsServiceTests
{
    [Fact]
    public void ReadsPlausibleValuesFromThisMachine()
    {
        using var service = new SystemMetricsService();
        Thread.Sleep(1100);

        var metrics = service.Read();

        Assert.InRange(metrics.CpuUsage, 0, 100);
        Assert.InRange(metrics.DiskUsage, 0, 100);
        Assert.InRange(metrics.GpuUsage, 0, 100);
        Assert.InRange(metrics.NpuUsage, 0, 100);
        Assert.InRange(metrics.MemoryUsage, 1, 100);
        Assert.True(metrics.MemoryTotalBytes > metrics.MemoryUsedBytes);
        Assert.True(metrics.NetworkDownload >= 0);
    }

    [Fact]
    public void ReadAfterDisposeIsHarmless()
    {
        var service = new SystemMetricsService();
        service.Dispose();

        Assert.Equal(0, service.Read().MemoryTotalBytes);
    }
}
