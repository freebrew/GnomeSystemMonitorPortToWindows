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
    private readonly HashSet<string> _unnamedAdapters = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _adapterNames = new(StringComparer.OrdinalIgnoreCase);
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

        // Rate counters need a previous sample.
        _query.Collect();
    }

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

            var gpu = GpuUsageAggregator.SelectBusiest(PdhQuery.ReadAll(_gpuEngines), PdhQuery.ReadAll(_gpuMemory));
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
                GpuName = FindAdapterName(gpu.AdapterKey),
                GpuDedicatedUsageBytes = gpu.DedicatedBytes,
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

    private string? FindAdapterName(string? adapterKey)
    {
        if (adapterKey is null)
        {
            return null;
        }

        if (_adapterNames.TryGetValue(adapterKey, out var name))
        {
            return name;
        }

        // Enumerate again only for an adapter not seen before (first run, eGPU plugged in).
        if (_unnamedAdapters.Add(adapterKey))
        {
            _adapterNames = DxgiAdapters.GetNames();
        }

        return _adapterNames.GetValueOrDefault(adapterKey);
    }
}
