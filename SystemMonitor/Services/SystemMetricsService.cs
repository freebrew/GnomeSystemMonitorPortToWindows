using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using SystemMonitor.Interop;
using SystemMonitor.Models;

namespace SystemMonitor.Services;

/// <summary>Samples system metrics. <see cref="Read"/> is safe to call from a background thread.</summary>
internal sealed class SystemMetricsService : IDisposable
{
    private readonly object _sync = new();
    private readonly PdhQuery _query = new();
    private readonly IntPtr _cpu;
    private readonly IntPtr _diskIdle;
    private readonly IntPtr _diskRead;
    private readonly IntPtr _diskWrite;
    private readonly IntPtr _networkReceived;
    private readonly IntPtr _networkSent;
    private readonly IntPtr _gpuEngines;
    private readonly IntPtr _gpuMemory;
    private readonly IntPtr _sharedMemory;
    private readonly HashSet<string> _unknownAdapters = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, WddmAdapter> _adapters = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public SystemMetricsService()
    {
        _cpu = _query.TryAdd(@"\Processor Information(_Total)\% Processor Time");
        _diskIdle = _query.TryAdd(@"\PhysicalDisk(_Total)\% Idle Time");
        _diskRead = _query.TryAdd(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
        _diskWrite = _query.TryAdd(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
        _networkReceived = _query.TryAdd(@"\Network Interface(*)\Bytes Received/sec");
        _networkSent = _query.TryAdd(@"\Network Interface(*)\Bytes Sent/sec");
        _gpuEngines = _query.TryAdd(@"\GPU Engine(*)\Utilization Percentage");
        _gpuMemory = _query.TryAdd(@"\GPU Adapter Memory(*)\Dedicated Usage");

        _sharedMemory = _query.TryAdd(@"\GPU Adapter Memory(*)\Shared Usage");
        LoadAdapters();
        HasNpu = _adapters.Values.Any(adapter => adapter.IsNpu);
        NpuName = _adapters.Values.FirstOrDefault(adapter => adapter.IsNpu)?.Name;

        // Rate counters need a previous sample.
        _query.Collect();
    }

    /// <summary>Whether this PC has a neural processing unit that Windows reports.</summary>
    public bool HasNpu { get; }

    public string? NpuName { get; }

    public SystemMetrics Read()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return new SystemMetrics();
            }

            _query.Collect();

            var memory = new NativeMethods.MemoryStatus { Length = (uint)Marshal.SizeOf<NativeMethods.MemoryStatus>() };
            long total = 0;
            long used = 0;
            if (NativeMethods.GlobalMemoryStatusEx(ref memory))
            {
                total = (long)memory.TotalPhysical;
                used = total - (long)memory.AvailablePhysical;
            }

            // NPUs share the GPU counters, so each card picks only from its own kind of adapter.
            var engines = PdhQuery.ReadAll(_gpuEngines);
            var dedicatedMemory = PdhQuery.ReadAll(_gpuMemory);
            LoadNewAdapters(dedicatedMemory);
            var gpu = GpuUsageAggregator.SelectBusiest(engines, dedicatedMemory, IsGpu);
            var npu = HasNpu
                ? GpuUsageAggregator.SelectBusiest(engines, PdhQuery.ReadAll(_sharedMemory), IsNpu)
                : default;
            var diskIdle = PdhQuery.Read(_diskIdle);

            return new SystemMetrics
            {
                CpuUsage = Math.Clamp(PdhQuery.Read(_cpu), 0, 100),
                MemoryTotalBytes = total,
                MemoryUsedBytes = used,
                MemoryUsage = total > 0 ? (double)used / total * 100 : 0,
                NetworkDownload = SumAdapters(_networkReceived),
                NetworkUpload = SumAdapters(_networkSent),
                DiskUsage = _diskIdle == IntPtr.Zero ? 0 : Math.Clamp(100 - diskIdle, 0, 100),
                DiskRead = PdhQuery.Read(_diskRead),
                DiskWrite = PdhQuery.Read(_diskWrite),
                GpuUsage = gpu.Usage,
                GpuName = gpu.AdapterKey is null ? null : _adapters.GetValueOrDefault(gpu.AdapterKey)?.Name,
                GpuDedicatedUsageBytes = gpu.MemoryBytes,
                NpuUsage = npu.Usage,
                NpuSharedUsageBytes = npu.MemoryBytes,
            };
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _disposed = true;
            _query.Dispose();
        }
    }

    private static double SumAdapters(IntPtr counter) =>
        PdhQuery.ReadAll(counter)
            .Where(item => !item.Instance.Contains("Loopback", StringComparison.OrdinalIgnoreCase)
                && !item.Instance.Contains("isatap", StringComparison.OrdinalIgnoreCase))
            .Sum(item => item.Value);

    private bool IsNpu(string adapterKey) => _adapters.GetValueOrDefault(adapterKey)?.IsNpu == true;

    // An adapter Windows did not list is assumed to be a GPU.
    private bool IsGpu(string adapterKey) =>
        _adapters.GetValueOrDefault(adapterKey) is not { } adapter || (!adapter.IsNpu && !adapter.IsSoftware);

    private void LoadAdapters() =>
        _adapters = WddmAdapters.Enumerate()
            .ToDictionary(adapter => adapter.Key, StringComparer.OrdinalIgnoreCase);

    // Adapter identifiers change after a driver update or when an eGPU is plugged in.
    private void LoadNewAdapters(IEnumerable<(string Instance, double Value)> memory)
    {
        var reload = false;
        foreach (var (instance, _) in memory)
        {
            var end = instance.IndexOf("_phys", StringComparison.OrdinalIgnoreCase);
            if (end > 0)
            {
                var key = instance[..end];
                reload |= !_adapters.ContainsKey(key) && _unknownAdapters.Add(key);
            }
        }

        if (reload)
        {
            LoadAdapters();
        }
    }
}
