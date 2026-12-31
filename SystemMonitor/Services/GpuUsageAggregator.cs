using System;
using System.Collections.Generic;
using System.Linq;

namespace SystemMonitor.Services;

internal readonly record struct GpuSample(string? AdapterKey, double Usage, long MemoryBytes);

/// <summary>
/// Turns per-process GPU/NPU engine counters into one adapter's usage, the way Task Manager does:
/// add up all processes on each engine, then take the busiest engine.
/// </summary>
internal static class GpuUsageAggregator
{
    private const string LuidToken = "luid_";

    public static GpuSample SelectBusiest(
        IEnumerable<(string Instance, double Value)> engines,
        IEnumerable<(string Instance, double Value)> adapterMemory,
        Func<string, bool> isCandidate)
    {
        var engineTotals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (instance, value) in engines)
        {
            // pid_1_luid_0x..._0x..._phys_0_eng_3_engtype_3D -> luid_0x..._0x..._phys_0_eng_3
            var engine = Slice(instance, "_engtype");
            if (engine is not null)
            {
                engineTotals[engine] = engineTotals.GetValueOrDefault(engine) + value;
            }
        }

        var usageByAdapter = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (engine, total) in engineTotals)
        {
            var adapter = Slice(engine, "_phys");
            if (adapter is not null)
            {
                usageByAdapter[adapter] = Math.Max(usageByAdapter.GetValueOrDefault(adapter), total);
            }
        }

        var memoryByAdapter = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var (instance, value) in adapterMemory)
        {
            var adapter = Slice(instance, "_phys");
            if (adapter is not null)
            {
                memoryByAdapter[adapter] = memoryByAdapter.GetValueOrDefault(adapter) + (long)value;
            }
        }

        // Usage is compared in whole percent so that two idle adapters do not keep swapping places;
        // the one holding more dedicated memory wins a tie.
        var busiest = usageByAdapter.Keys
            .Union(memoryByAdapter.Keys, StringComparer.OrdinalIgnoreCase)
            .Where(isCandidate)
            .OrderByDescending(key => Math.Round(usageByAdapter.GetValueOrDefault(key)))
            .ThenByDescending(key => memoryByAdapter.GetValueOrDefault(key))
            .ThenBy(key => key, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        return busiest is null
            ? default
            : new GpuSample(
                busiest,
                Math.Clamp(usageByAdapter.GetValueOrDefault(busiest), 0, 100),
                memoryByAdapter.GetValueOrDefault(busiest));
    }

    private static string? Slice(string instance, string endToken)
    {
        var start = instance.IndexOf(LuidToken, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }

        var end = instance.IndexOf(endToken, start, StringComparison.OrdinalIgnoreCase);
        return end < 0 ? null : instance[start..end];
    }
}
