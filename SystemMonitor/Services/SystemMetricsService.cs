using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Collections.Generic;
using SystemMonitor.Models;

namespace SystemMonitor.Services
{
    public class SystemMetricsService
    {
        private PerformanceCounter _cpuCounter;
        private PerformanceCounter _ramCounter;
        private PerformanceCounter[] _networkDownCounters;
        private PerformanceCounter[] _networkUpCounters;
        private PerformanceCounter _diskReadCounter;
        private PerformanceCounter _diskWriteCounter;
        private PerformanceCounter _diskUsageCounter;
        private PerformanceCounter[] _gpuCounters;
        private Dictionary<string, List<PerformanceCounter>> _gpuCountersByLuid;
        private Dictionary<string, PerformanceCounter> _gpuDedicatedUsageByLuid;
        private Dictionary<string, bool> _gpuIsNvidiaByLuid;
        private Dictionary<string, bool> _gpuIsIntelByLuid;
        private Dictionary<string, bool> _gpuIsAmdByLuid;
        private long _totalMemory;
        private D3DKMTGpuMonitor _d3dkmtMonitor;

        public string PreferredGpuLuid { get; set; }

        public SystemMetricsService()
        {
            InitializeCounters();
            GetTotalMemory();
            
            // D3DKMT monitor disabled - using perf counters instead
            _d3dkmtMonitor = null;
        }

        private void InitializeCounters()
        {
            try
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _ramCounter = new PerformanceCounter("Memory", "Available MBytes");

                var category = new PerformanceCounterCategory("Network Interface");
                var instanceNames = category.GetInstanceNames()
                    .Where(name => !name.Contains("Loopback") && !name.Contains("isatap"))
                    .ToArray();

                _networkDownCounters = instanceNames
                    .Select(name => new PerformanceCounter("Network Interface", "Bytes Received/sec", name))
                    .ToArray();

                _networkUpCounters = instanceNames
                    .Select(name => new PerformanceCounter("Network Interface", "Bytes Sent/sec", name))
                    .ToArray();

                _diskReadCounter = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
                _diskWriteCounter = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");
                _diskUsageCounter = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total");

                var gpuCategory = new PerformanceCounterCategory("GPU Engine");
                var gpuInstances = gpuCategory.GetInstanceNames();

                var gpuMemoryCategory = new PerformanceCounterCategory("GPU Adapter Memory");
                var gpuMemoryInstances = gpuMemoryCategory.GetInstanceNames();

                try
                {
                    var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    var logPath = Path.Combine(desktopPath, "SystemMonitor_GPU_Debug.txt");
                    var logLines = new System.Collections.Generic.List<string>();
                    
                    logLines.Add($"Desktop Path: {desktopPath}");
                    logLines.Add($"Log Path: {logPath}");
                    logLines.Add($"Timestamp: {DateTime.Now}");
                    logLines.Add("");
                    logLines.Add("=== GPU Engine Instance Names ===");
                    foreach (var inst in gpuInstances.Take(5))
                    {
                        logLines.Add($"  {inst}");
                    }
                    logLines.Add($"  ... ({gpuInstances.Length} total)");
                    logLines.Add("=== GPU Adapter Memory Instance Names ===");
                    foreach (var inst in gpuMemoryInstances)
                    {
                        logLines.Add($"  {inst}");
                    }
                    logLines.Add("=================================");
                    
                    File.WriteAllLines(logPath, logLines);
                    Debug.WriteLine($"GPU debug log written to: {logPath}");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Failed to write GPU debug log: {ex.Message}");
                }

                _gpuCounters = gpuInstances
                    .Select(name => new PerformanceCounter("GPU Engine", "Utilization Percentage", name))
                    .ToArray();

                _gpuCountersByLuid = new Dictionary<string, List<PerformanceCounter>>(StringComparer.OrdinalIgnoreCase);
                _gpuIsNvidiaByLuid = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                _gpuIsIntelByLuid = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                _gpuIsAmdByLuid = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                
                foreach (var instanceName in gpuInstances)
                {
                    var luidKey = ExtractGpuLuidKey(instanceName) ?? "luid_unknown";
                    if (!_gpuCountersByLuid.TryGetValue(luidKey, out var counters))
                    {
                        counters = new List<PerformanceCounter>();
                        _gpuCountersByLuid[luidKey] = counters;
                    }

                    counters.Add(new PerformanceCounter("GPU Engine", "Utilization Percentage", instanceName));
                    if (IsNvidiaInstance(instanceName))
                    {
                        _gpuIsNvidiaByLuid[luidKey] = true;
                    }
                    if (IsIntelInstance(instanceName))
                    {
                        _gpuIsIntelByLuid[luidKey] = true;
                    }
                    if (IsAmdInstance(instanceName))
                    {
                        _gpuIsAmdByLuid[luidKey] = true;
                    }
                }

                _gpuDedicatedUsageByLuid = new Dictionary<string, PerformanceCounter>(StringComparer.OrdinalIgnoreCase);
                foreach (var instanceName in gpuMemoryInstances)
                {
                    var luidKey = ExtractGpuLuidKey(instanceName) ?? "luid_unknown";
                    
                    if (IsNvidiaInstance(instanceName) && !_gpuIsNvidiaByLuid.ContainsKey(luidKey))
                    {
                        _gpuIsNvidiaByLuid[luidKey] = true;
                    }
                    if (IsIntelInstance(instanceName) && !_gpuIsIntelByLuid.ContainsKey(luidKey))
                    {
                        _gpuIsIntelByLuid[luidKey] = true;
                    }
                    if (IsAmdInstance(instanceName) && !_gpuIsAmdByLuid.ContainsKey(luidKey))
                    {
                        _gpuIsAmdByLuid[luidKey] = true;
                    }

                    if (!instanceName.Contains("Dedicated", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!_gpuDedicatedUsageByLuid.ContainsKey(luidKey))
                    {
                        _gpuDedicatedUsageByLuid[luidKey] = new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", instanceName);
                    }
                }

                DetectGpuVendorsViaWmi();

                try
                {
                    var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    var logPath = Path.Combine(desktopPath, "SystemMonitor_GPU_Debug.txt");
                    var logLines = new System.Collections.Generic.List<string>();
                    
                    logLines.Add("");
                    logLines.Add("=== GPU Adapter Detection (Final) ===");
                    foreach (var luid in _gpuCountersByLuid.Keys)
                    {
                        var isNvidia = _gpuIsNvidiaByLuid.TryGetValue(luid, out var nv) && nv;
                        var isIntel = _gpuIsIntelByLuid.TryGetValue(luid, out var intel) && intel;
                        var isAmd = _gpuIsAmdByLuid.TryGetValue(luid, out var amd) && amd;
                        logLines.Add($"LUID: {luid} - NVIDIA: {isNvidia}, Intel: {isIntel}, AMD: {isAmd}");
                    }
                    logLines.Add("=============================");
                    
                    File.AppendAllLines(logPath, logLines);
                }
                catch { }

                _cpuCounter.NextValue();
                _ramCounter.NextValue();
                foreach (var counter in _networkDownCounters) counter.NextValue();
                foreach (var counter in _networkUpCounters) counter.NextValue();
                _diskReadCounter.NextValue();
                _diskWriteCounter.NextValue();
                _diskUsageCounter.NextValue();
                if (_gpuCounters != null)
                {
                    foreach (var counter in _gpuCounters) counter.NextValue();
                }
                if (_gpuCountersByLuid != null)
                {
                    foreach (var counters in _gpuCountersByLuid.Values)
                    {
                        foreach (var counter in counters) counter.NextValue();
                    }
                }
                if (_gpuDedicatedUsageByLuid != null)
                {
                    foreach (var counter in _gpuDedicatedUsageByLuid.Values) counter.NextValue();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error initializing performance counters: {ex.Message}");
            }
        }

        private void GetTotalMemory()
        {
            try
            {
                var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
                foreach (ManagementObject obj in searcher.Get())
                {
                    _totalMemory = Convert.ToInt64(obj["TotalPhysicalMemory"]);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error getting total memory: {ex.Message}");
                _totalMemory = 16L * 1024 * 1024 * 1024;
            }
        }

        public SystemMetrics GetCurrentMetrics()
        {
            var metrics = new SystemMetrics();

            try
            {
                metrics.CpuUsage = _cpuCounter?.NextValue() ?? 0;
                
                var availableMemoryMB = _ramCounter?.NextValue() ?? 0;
                var availableMemoryBytes = (long)(availableMemoryMB * 1024 * 1024);
                metrics.MemoryUsedBytes = _totalMemory - availableMemoryBytes;
                metrics.MemoryTotalBytes = _totalMemory;
                metrics.MemoryUsage = _totalMemory > 0 ? (double)metrics.MemoryUsedBytes / _totalMemory * 100 : 0;

                metrics.NetworkDownload = _networkDownCounters?.Sum(c => c.NextValue()) ?? 0;
                metrics.NetworkUpload = _networkUpCounters?.Sum(c => c.NextValue()) ?? 0;

                metrics.DiskRead = _diskReadCounter?.NextValue() ?? 0;
                metrics.DiskWrite = _diskWriteCounter?.NextValue() ?? 0;
                metrics.DiskUsage = _diskUsageCounter?.NextValue() ?? 0;

                // Use D3DKMT (Task Manager method) for GPU usage
                if (_d3dkmtMonitor != null && _d3dkmtMonitor.GpuCount > 0)
                {
                    var (usage, name, vram) = _d3dkmtMonitor.GetGpuUsageWithInfo();
                    metrics.GpuUsage = usage;
                    metrics.GpuAdapterLuid = name;
                    metrics.GpuDedicatedUsageBytes = vram;
                }
                else
                {
                    // Fallback to perf counters
                    metrics.GpuUsage = GetMostActiveGpuUsage(out var activeLuid, out var dedicatedUsageBytes);
                    metrics.GpuAdapterLuid = activeLuid;
                    metrics.GpuDedicatedUsageBytes = dedicatedUsageBytes;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error getting metrics: {ex.Message}");
            }

            return metrics;
        }

        public void Dispose()
        {
            _cpuCounter?.Dispose();
            _ramCounter?.Dispose();
            if (_networkDownCounters != null)
            {
                foreach (var counter in _networkDownCounters) counter?.Dispose();
            }
            if (_networkUpCounters != null)
            {
                foreach (var counter in _networkUpCounters) counter?.Dispose();
            }
            _diskReadCounter?.Dispose();
            _diskWriteCounter?.Dispose();
            _diskUsageCounter?.Dispose();
            if (_gpuCounters != null)
            {
                foreach (var counter in _gpuCounters) counter?.Dispose();
            }
            if (_gpuCountersByLuid != null)
            {
                foreach (var counters in _gpuCountersByLuid.Values)
                {
                    foreach (var counter in counters) counter?.Dispose();
                }
            }
            if (_gpuDedicatedUsageByLuid != null)
            {
                foreach (var counter in _gpuDedicatedUsageByLuid.Values) counter?.Dispose();
            }
            _d3dkmtMonitor?.Dispose();
        }

        private double GetMostActiveGpuUsage(out string activeLuid, out long dedicatedUsageBytes)
        {
            activeLuid = null;
            dedicatedUsageBytes = 0;

            if (_gpuCountersByLuid == null || _gpuCountersByLuid.Count == 0)
            {
                if (_gpuCounters == null || _gpuCounters.Length == 0)
                    return 0;

                var fallbackTotal = _gpuCounters.Sum(counter => counter.NextValue());
                return Math.Clamp(fallbackTotal, 0, 100);
            }

            if (!string.IsNullOrWhiteSpace(PreferredGpuLuid)
                && _gpuCountersByLuid.TryGetValue(PreferredGpuLuid, out var preferredCounters))
            {
                activeLuid = PreferredGpuLuid;
                dedicatedUsageBytes = GetDedicatedUsageBytes(PreferredGpuLuid);
                var values = preferredCounters.Select(c => c.NextValue()).ToList();
                var preferredMaxUsage = values.Count > 0 ? values.Max() : 0;
                var avgUsage = values.Count > 0 ? values.Average() : 0;
                var nonZeroCount = values.Count(v => v > 1);

                Debug.WriteLine($"GPU Tracking: Preferred={PreferredGpuLuid}, Counters={preferredCounters.Count}, Max={preferredMaxUsage:F1}%, Avg={avgUsage:F1}%, NonZero={nonZeroCount}");
                if (nonZeroCount > 0)
                {
                    var topValues = string.Join(", ", values.Where(v => v > 5).OrderByDescending(v => v).Take(5).Select(v => $"{v:F1}%"));
                    Debug.WriteLine($"  Top active engines: {topValues}");
                }

                return Math.Clamp(preferredMaxUsage, 0, 100);
            }

            var usage = SelectActiveGpuAdapter(out activeLuid, out dedicatedUsageBytes);
            return Math.Clamp(usage, 0, 100);
        }

        private double SelectActiveGpuAdapter(out string activeLuid, out long dedicatedUsageBytes)
        {
            activeLuid = null;
            dedicatedUsageBytes = 0;

            // Refresh GPU counters every 5 seconds to pick up new processes
            if (_lastGpuCounterRefresh == null || (DateTime.Now - _lastGpuCounterRefresh.Value).TotalSeconds > 5)
            {
                RefreshGpuCounters();
                _lastGpuCounterRefresh = DateTime.Now;
            }

            if (_gpuCountersByLuid == null || _gpuCountersByLuid.Count == 0)
                return 0;

            double bestUsage = -1;
            var logLines = new List<string>();

            foreach (var entry in _gpuCountersByLuid)
            {
                double maxVal = 0;
                int nonZero = 0;
                int total = entry.Value.Count;
                
                foreach (var counter in entry.Value)
                {
                    try
                    {
                        var val = counter.NextValue();
                        if (val > maxVal) maxVal = val;
                        if (val > 0.1) nonZero++;
                    }
                    catch { }
                }
                
                // Log per-LUID stats
                logLines.Add($"  {entry.Key}: max={maxVal:F1}%, nonZero={nonZero}/{total}");
                
                if (maxVal > bestUsage)
                {
                    bestUsage = maxVal;
                    activeLuid = entry.Key;
                }
            }

            if (!string.IsNullOrWhiteSpace(activeLuid))
            {
                dedicatedUsageBytes = GetDedicatedUsageBytes(activeLuid);
            }

            // Write to log file every 10 seconds
            if (_lastGpuLogTime == null || (DateTime.Now - _lastGpuLogTime.Value).TotalSeconds > 10)
            {
                _lastGpuLogTime = DateTime.Now;
                try
                {
                    var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    var logPath = Path.Combine(desktopPath, "SystemMonitor_GPU_Debug.txt");
                    var allLines = new List<string>
                    {
                        "",
                        $"=== GPU Sample ({DateTime.Now:HH:mm:ss}) ==="
                    };
                    allLines.AddRange(logLines);
                    allLines.Add($"Selected: {activeLuid}, Usage: {bestUsage:F1}%");
                    File.AppendAllLines(logPath, allLines);
                }
                catch { }
            }

            return bestUsage < 0 ? 0 : bestUsage;
        }
        
        private DateTime? _lastGpuLogTime;
        private DateTime? _lastGpuCounterRefresh;

        private void RefreshGpuCounters()
        {
            try
            {
                var gpuCategory = new PerformanceCounterCategory("GPU Engine");
                var gpuInstances = gpuCategory.GetInstanceNames();

                // Build a set of current instance names
                var currentInstances = new HashSet<string>(gpuInstances, StringComparer.OrdinalIgnoreCase);

                // For each LUID, remove counters for instances that no longer exist
                // and add counters for new instances
                foreach (var luidKey in _gpuCountersByLuid.Keys.ToList())
                {
                    var counters = _gpuCountersByLuid[luidKey];
                    
                    // Remove stale counters
                    for (int i = counters.Count - 1; i >= 0; i--)
                    {
                        if (!currentInstances.Contains(counters[i].InstanceName))
                        {
                            try { counters[i].Dispose(); } catch { }
                            counters.RemoveAt(i);
                        }
                    }
                }

                // Track existing instance names
                var existingInstances = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var counters in _gpuCountersByLuid.Values)
                {
                    foreach (var c in counters)
                        existingInstances.Add(c.InstanceName);
                }

                // Add new instances
                foreach (var instanceName in gpuInstances)
                {
                    if (existingInstances.Contains(instanceName))
                        continue;

                    var luidKey = ExtractGpuLuidKey(instanceName) ?? "luid_unknown";
                    if (!_gpuCountersByLuid.TryGetValue(luidKey, out var counters))
                    {
                        counters = new List<PerformanceCounter>();
                        _gpuCountersByLuid[luidKey] = counters;
                    }

                    try
                    {
                        var counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", instanceName);
                        counter.NextValue(); // Prime the counter
                        counters.Add(counter);
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"RefreshGpuCounters error: {ex.Message}");
            }
        }

        private long GetDedicatedUsageBytes(string luid)
        {
            if (string.IsNullOrWhiteSpace(luid) || _gpuDedicatedUsageByLuid == null)
                return 0;

            return _gpuDedicatedUsageByLuid.TryGetValue(luid, out var counter)
                ? (long)counter.NextValue()
                : 0;
        }

        public List<GpuAdapterOption> GetGpuAdapterOptions()
        {
            var options = new List<GpuAdapterOption>
            {
                new GpuAdapterOption { Luid = string.Empty, DisplayName = "Auto (Most active)" }
            };

            if (_gpuCountersByLuid == null || _gpuCountersByLuid.Count == 0)
                return options;

            foreach (var luid in _gpuCountersByLuid.Keys)
            {
                var label = GetGpuLabel(luid);
                options.Add(new GpuAdapterOption
                {
                    Luid = luid,
                    DisplayName = label
                });
            }

            return options;
        }

        private string GetGpuLabel(string luid)
        {
            var label = "GPU";
            if (!string.IsNullOrWhiteSpace(luid))
            {
                if (_gpuIsNvidiaByLuid != null
                    && _gpuIsNvidiaByLuid.TryGetValue(luid, out var isNvidia)
                    && isNvidia)
                {
                    label = "NVIDIA";
                }
                else if (_gpuIsIntelByLuid != null
                    && _gpuIsIntelByLuid.TryGetValue(luid, out var isIntel)
                    && isIntel)
                {
                    label = "Intel";
                }
                else if (_gpuIsAmdByLuid != null
                    && _gpuIsAmdByLuid.TryGetValue(luid, out var isAmd)
                    && isAmd)
                {
                    label = "AMD";
                }
            }

            var suffix = string.IsNullOrWhiteSpace(luid) ? "" : $" ({ShortLuid(luid)})";
            return $"{label} GPU{suffix}";
        }

        private static bool IsNvidiaInstance(string instanceName)
        {
            return instanceName.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase)
                || instanceName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsIntelInstance(string instanceName)
        {
            return instanceName.Contains("VEN_8086", StringComparison.OrdinalIgnoreCase)
                || instanceName.Contains("Intel", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAmdInstance(string instanceName)
        {
            return instanceName.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase)
                || instanceName.Contains("AMD", StringComparison.OrdinalIgnoreCase)
                || instanceName.Contains("Radeon", StringComparison.OrdinalIgnoreCase);
        }

        private static string ShortLuid(string luid)
        {
            if (string.IsNullOrWhiteSpace(luid) || luid.Length <= 8)
                return luid;

            return luid.Substring(luid.Length - 8);
        }

        private void DetectGpuVendorsViaWmi()
        {
            try
            {
                var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                var logPath = Path.Combine(desktopPath, "SystemMonitor_GPU_Debug.txt");
                var logLines = new System.Collections.Generic.List<string>();
                
                logLines.Add("");
                logLines.Add("=== WMI GPU Detection ===");
                
                var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM, PNPDeviceID FROM Win32_VideoController");
                var gpuIndex = 0;
                var luids = _gpuCountersByLuid.Keys.OrderBy(k => k).ToList();

                foreach (ManagementObject obj in searcher.Get())
                {
                    var name = obj["Name"]?.ToString() ?? "";
                    var pnpId = obj["PNPDeviceID"]?.ToString() ?? "";
                    
                    logLines.Add($"GPU {gpuIndex}: {name}");
                    logLines.Add($"  PNP ID: {pnpId}");
                    
                    if (gpuIndex < luids.Count)
                    {
                        var luid = luids[gpuIndex];
                        logLines.Add($"  Mapped to LUID: {luid}");
                        
                        if (name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
                            pnpId.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase))
                        {
                            _gpuIsNvidiaByLuid[luid] = true;
                            logLines.Add($"  -> Detected as NVIDIA");
                        }
                        else if (name.Contains("Intel", StringComparison.OrdinalIgnoreCase) ||
                                 pnpId.Contains("VEN_8086", StringComparison.OrdinalIgnoreCase))
                        {
                            _gpuIsIntelByLuid[luid] = true;
                            logLines.Add($"  -> Detected as Intel");
                        }
                        else if (name.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
                                 name.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
                                 pnpId.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase))
                        {
                            _gpuIsAmdByLuid[luid] = true;
                            logLines.Add($"  -> Detected as AMD");
                        }
                        else
                        {
                            logLines.Add($"  -> Unknown vendor");
                        }
                        
                        gpuIndex++;
                    }
                }
                
                logLines.Add("=========================");
                File.AppendAllLines(logPath, logLines);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"WMI GPU vendor detection failed: {ex.Message}");
            }
        }

        private static string ExtractGpuLuidKey(string instanceName)
        {
            if (string.IsNullOrWhiteSpace(instanceName))
                return null;

            const string luidToken = "luid_";
            var luidIndex = instanceName.IndexOf(luidToken, StringComparison.OrdinalIgnoreCase);
            if (luidIndex < 0)
                return null;

            var start = luidIndex;
            var end = instanceName.IndexOf("_phys", start, StringComparison.OrdinalIgnoreCase);
            if (end < 0)
                end = instanceName.IndexOf("_engtype", start, StringComparison.OrdinalIgnoreCase);
            if (end < 0)
                end = instanceName.Length;

            return instanceName.Substring(start, end - start);
        }
    }
}
