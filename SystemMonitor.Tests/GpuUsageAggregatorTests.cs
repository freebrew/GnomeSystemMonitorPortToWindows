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
            [],
            _ => true);

        Assert.Equal(55, sample.Usage);
    }

    [Fact]
    public void ReportsDedicatedMemoryOfTheSelectedAdapter()
    {
        var sample = GpuUsageAggregator.SelectBusiest(
            [(Engine(1, Discrete, 0), 50), (Engine(1, Integrated, 0), 5)],
            [(Memory(Discrete), 7_000_000_000), (Memory(Integrated), 100)],
            _ => true);

        Assert.Equal(Discrete, sample.AdapterKey);
        Assert.Equal(7_000_000_000, sample.MemoryBytes);
    }

    [Fact]
    public void IdleAdaptersResolveToTheOneHoldingMoreMemory()
    {
        var sample = GpuUsageAggregator.SelectBusiest(
            [(Engine(1, Integrated, 0), 0.3), (Engine(1, Discrete, 0), 0.1)],
            [(Memory(Discrete), 500), (Memory(Integrated), 0)],
            _ => true);

        Assert.Equal(Discrete, sample.AdapterKey);
    }

    [Fact]
    public void ClampsToOneHundredPercent()
    {
        var sample = GpuUsageAggregator.SelectBusiest(
            [(Engine(1, Discrete, 0), 70), (Engine(2, Discrete, 0), 70)],
            [],
            _ => true);

        Assert.Equal(100, sample.Usage);
    }

    [Fact]
    public void IgnoresUnrecognisedInstanceNames()
    {
        var sample = GpuUsageAggregator.SelectBusiest([("garbage", 50)], [("more garbage", 1)], _ => true);

        Assert.Null(sample.AdapterKey);
        Assert.Equal(0, sample.Usage);
    }

    [Fact]
    public void GpuAndNpuArePickedFromTheirOwnAdapters()
    {
        const string neural = "luid_0x00000000_0x000169E2";
        (string, double)[] engines = [(Engine(1, neural, 0), 90), (Engine(1, Discrete, 0), 10)];

        var gpu = GpuUsageAggregator.SelectBusiest(engines, [], key => key != neural);
        var npu = GpuUsageAggregator.SelectBusiest(engines, [(Memory(neural), 42)], key => key == neural);

        Assert.Equal(10, gpu.Usage);
        Assert.Equal(90, npu.Usage);
        Assert.Equal(42, npu.MemoryBytes);
    }
}
