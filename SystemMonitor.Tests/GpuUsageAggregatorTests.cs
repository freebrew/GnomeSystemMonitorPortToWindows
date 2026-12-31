using SystemMonitor.Services;
using Xunit;

namespace SystemMonitor.Tests;

public sealed class GpuUsageAggregatorTests
{
    private const string Discrete = "luid_0x00000000_0x0001375E";
    private const string Integrated = "luid_0x00000000_0x00012DBD";

    private static string Engine(int processId, string adapter, int engine) =>
        $"pid_{processId}_{adapter}_phys_0_eng_{engine}_engtype_3D";

    private static string Memory(string adapter) => $"{adapter}_phys_0";

    [Fact]
    public void AddsProcessesOnOneEngineThenTakesBusiestEngine()
    {
        var sample = GpuUsageAggregator.SelectBusiest(
            [(Engine(1, Discrete, 0), 30), (Engine(2, Discrete, 0), 25), (Engine(3, Discrete, 1), 40)],
            []);

        Assert.Equal(55, sample.Usage);
    }

    [Fact]
    public void ReportsDedicatedMemoryOfTheSelectedAdapter()
    {
        var sample = GpuUsageAggregator.SelectBusiest(
            [(Engine(1, Discrete, 0), 50), (Engine(1, Integrated, 0), 5)],
            [(Memory(Discrete), 7_000_000_000), (Memory(Integrated), 100)]);

        Assert.Equal(Discrete, sample.AdapterKey);
        Assert.Equal(7_000_000_000, sample.DedicatedBytes);
    }

    [Fact]
    public void IdleAdaptersResolveToTheOneHoldingMoreMemory()
    {
        var sample = GpuUsageAggregator.SelectBusiest(
            [(Engine(1, Integrated, 0), 0.3), (Engine(1, Discrete, 0), 0.1)],
            [(Memory(Discrete), 500), (Memory(Integrated), 0)]);

        Assert.Equal(Discrete, sample.AdapterKey);
    }

    [Fact]
    public void ClampsToOneHundredPercent()
    {
        var sample = GpuUsageAggregator.SelectBusiest(
            [(Engine(1, Discrete, 0), 70), (Engine(2, Discrete, 0), 70)],
            []);

        Assert.Equal(100, sample.Usage);
    }

    [Fact]
    public void IgnoresUnrecognisedInstanceNames()
    {
        var sample = GpuUsageAggregator.SelectBusiest([("garbage", 50)], [("more garbage", 1)]);

        Assert.Null(sample.AdapterKey);
        Assert.Equal(0, sample.Usage);
    }
}
