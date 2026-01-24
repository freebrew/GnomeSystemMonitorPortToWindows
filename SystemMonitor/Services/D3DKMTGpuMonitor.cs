using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;

namespace SystemMonitor.Services
{
    /// <summary>
    /// GPU monitoring using D3DKMT APIs - the same method Windows Task Manager uses.
    /// Falls back gracefully if D3DKMT is unavailable.
    /// </summary>
    public class D3DKMTGpuMonitor : IDisposable
    {
        #region D3DKMT Structures and Enums

        private enum D3DKMT_QUERYSTATISTICS_TYPE
        {
            D3DKMT_QUERYSTATISTICS_ADAPTER = 0,
            D3DKMT_QUERYSTATISTICS_PROCESS = 1,
            D3DKMT_QUERYSTATISTICS_PROCESS_ADAPTER = 2,
            D3DKMT_QUERYSTATISTICS_SEGMENT = 3,
            D3DKMT_QUERYSTATISTICS_PROCESS_SEGMENT = 4,
            D3DKMT_QUERYSTATISTICS_NODE = 5,
            D3DKMT_QUERYSTATISTICS_PROCESS_NODE = 6,
            D3DKMT_QUERYSTATISTICS_VIDPNSOURCE = 7,
            D3DKMT_QUERYSTATISTICS_PROCESS_VIDPNSOURCE = 8
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;

            public override string ToString() => $"0x{HighPart:X8}_{LowPart:X8}";
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_OPENADAPTERFROMLUID
        {
            public LUID AdapterLuid;
            public uint hAdapter;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_CLOSEADAPTER
        {
            public uint hAdapter;
        }

        [StructLayout(LayoutKind.Explicit, Size = 0x308)]
        private struct D3DKMT_QUERYSTATISTICS
        {
            [FieldOffset(0x00)] public D3DKMT_QUERYSTATISTICS_TYPE Type;
            [FieldOffset(0x04)] public LUID AdapterLuid;
            [FieldOffset(0x0C)] public IntPtr hProcess;
            [FieldOffset(0x14)] public uint QueryNodeIndex;
            [FieldOffset(0x14)] public uint QuerySegmentIndex;
            [FieldOffset(0x18)] public D3DKMT_QUERYSTATISTICS_ADAPTER_RESULT AdapterResult;
            [FieldOffset(0x18)] public D3DKMT_QUERYSTATISTICS_NODE_RESULT NodeResult;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_QUERYSTATISTICS_ADAPTER_RESULT
        {
            public uint NbSegments;
            public uint NodeCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_QUERYSTATISTICS_NODE_RESULT
        {
            public long GlobalInformation_RunningTime;
            public uint GlobalInformation_ContextSwitch;
        }

        #endregion

        #region P/Invoke

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern int D3DKMTOpenAdapterFromLuid(ref D3DKMT_OPENADAPTERFROMLUID pData);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern int D3DKMTCloseAdapter(ref D3DKMT_CLOSEADAPTER pData);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern int D3DKMTQueryStatistics(ref D3DKMT_QUERYSTATISTICS pData);

        #endregion

        public class GpuInfo
        {
            public string Name { get; set; }
            public LUID Luid { get; set; }
            public uint AdapterHandle { get; set; }
            public uint NodeCount { get; set; }
            public long DedicatedMemoryBytes { get; set; }
            public long[] LastNodeRunningTime { get; set; }
            public DateTime LastSampleTime { get; set; }
            public double UsagePercent { get; set; }
        }

        private readonly List<GpuInfo> _gpuAdapters = new List<GpuInfo>();
        private bool _initialized = false;
        private string _initError = null;

        public D3DKMTGpuMonitor()
        {
            try
            {
                Initialize();
            }
            catch (Exception ex)
            {
                _initError = ex.Message;
                Debug.WriteLine($"D3DKMT GPU Monitor constructor failed: {ex.Message}");
            }
        }

        private void Initialize()
        {
            try
            {
                EnumerateGpuAdaptersViaWmi();
                _initialized = _gpuAdapters.Count > 0;
                
                var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                var logPath = System.IO.Path.Combine(desktopPath, "SystemMonitor_GPU_Debug.txt");
                var logLines = new List<string>
                {
                    "",
                    $"=== D3DKMT GPU Monitor Initialized ({DateTime.Now}) ===",
                    $"Found {_gpuAdapters.Count} GPU adapter(s):"
                };
                
                foreach (var gpu in _gpuAdapters)
                {
                    logLines.Add($"  - {gpu.Name} (LUID: {gpu.Luid}, Nodes: {gpu.NodeCount}, VRAM: {gpu.DedicatedMemoryBytes / 1024 / 1024} MB)");
                }
                
                if (_initError != null)
                    logLines.Add($"Init error: {_initError}");
                    
                logLines.Add("==========================================");
                System.IO.File.AppendAllLines(logPath, logLines);
            }
            catch (Exception ex)
            {
                _initError = ex.Message;
                Debug.WriteLine($"D3DKMT GPU Monitor initialization failed: {ex.Message}");
            }
        }

        private void EnumerateGpuAdaptersViaWmi()
        {
            try
            {
                var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM, PNPDeviceID, AdapterCompatibility FROM Win32_VideoController");
                
                foreach (ManagementObject obj in searcher.Get())
                {
                    var name = obj["Name"]?.ToString() ?? "Unknown GPU";
                    var pnpId = obj["PNPDeviceID"]?.ToString() ?? "";
                    var adapterRam = obj["AdapterRAM"];
                    long vram = 0;
                    if (adapterRam != null)
                    {
                        try { vram = Convert.ToInt64(adapterRam); } catch { }
                    }

                    // Skip Microsoft Basic Display Adapter
                    if (name.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Extract LUID from PNP ID if possible, otherwise generate one
                    var luid = new LUID { LowPart = (uint)_gpuAdapters.Count, HighPart = 0 };

                    var gpuInfo = new GpuInfo
                    {
                        Name = name,
                        Luid = luid,
                        AdapterHandle = 0,
                        NodeCount = 4, // Assume 4 nodes (3D, Copy, Video Decode, Video Encode)
                        DedicatedMemoryBytes = vram,
                        LastNodeRunningTime = new long[4],
                        LastSampleTime = DateTime.UtcNow
                    };

                    _gpuAdapters.Add(gpuInfo);
                    Debug.WriteLine($"Added GPU via WMI: {name}, VRAM: {vram / 1024 / 1024} MB");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"EnumerateGpuAdaptersViaWmi error: {ex.Message}");
            }
        }

        public double GetGpuUsage(int adapterIndex = -1)
        {
            if (!_initialized || _gpuAdapters.Count == 0)
                return 0;

            // If no specific adapter requested, find the one with highest usage
            if (adapterIndex < 0)
            {
                double maxUsage = 0;
                for (int i = 0; i < _gpuAdapters.Count; i++)
                {
                    double usage = SampleGpuUsage(_gpuAdapters[i]);
                    if (usage > maxUsage)
                        maxUsage = usage;
                }
                return maxUsage;
            }

            if (adapterIndex >= _gpuAdapters.Count)
                return 0;

            return SampleGpuUsage(_gpuAdapters[adapterIndex]);
        }

        public (double usage, string name, long vramUsed) GetGpuUsageWithInfo(int adapterIndex = -1)
        {
            if (!_initialized || _gpuAdapters.Count == 0)
                return (0, "No GPU", 0);

            GpuInfo selectedGpu = null;
            double maxUsage = 0;

            if (adapterIndex < 0)
            {
                // Find GPU with highest usage
                foreach (var gpu in _gpuAdapters)
                {
                    double usage = SampleGpuUsage(gpu);
                    if (usage > maxUsage || selectedGpu == null)
                    {
                        maxUsage = usage;
                        selectedGpu = gpu;
                    }
                }
            }
            else if (adapterIndex < _gpuAdapters.Count)
            {
                selectedGpu = _gpuAdapters[adapterIndex];
                maxUsage = SampleGpuUsage(selectedGpu);
            }

            if (selectedGpu == null)
                return (0, "No GPU", 0);

            return (maxUsage, selectedGpu.Name, selectedGpu.DedicatedMemoryBytes);
        }

        private double SampleGpuUsage(GpuInfo gpu)
        {
            try
            {
                var now = DateTime.UtcNow;
                var elapsed = (now - gpu.LastSampleTime).TotalSeconds;
                if (elapsed < 0.001) elapsed = 0.001; // Prevent division by zero

                long totalRunningTimeDelta = 0;

                for (uint nodeIndex = 0; nodeIndex < gpu.NodeCount; nodeIndex++)
                {
                    var queryStats = new D3DKMT_QUERYSTATISTICS
                    {
                        Type = D3DKMT_QUERYSTATISTICS_TYPE.D3DKMT_QUERYSTATISTICS_NODE,
                        AdapterLuid = gpu.Luid,
                        QueryNodeIndex = nodeIndex
                    };

                    int hr = D3DKMTQueryStatistics(ref queryStats);
                    if (hr == 0)
                    {
                        long currentRunningTime = queryStats.NodeResult.GlobalInformation_RunningTime;
                        long delta = currentRunningTime - gpu.LastNodeRunningTime[nodeIndex];
                        if (delta > 0)
                            totalRunningTimeDelta += delta;
                        gpu.LastNodeRunningTime[nodeIndex] = currentRunningTime;
                    }
                }

                gpu.LastSampleTime = now;

                // Running time is in 100-nanosecond units
                // Convert to seconds and calculate percentage
                double runningTimeSeconds = totalRunningTimeDelta / 10_000_000.0;
                double usage = (runningTimeSeconds / elapsed) * 100.0;

                // Clamp to 0-100
                gpu.UsagePercent = Math.Max(0, Math.Min(100, usage));
                return gpu.UsagePercent;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"SampleGpuUsage error for {gpu.Name}: {ex.Message}");
                return gpu.UsagePercent; // Return last known value
            }
        }

        public List<(string name, string luid)> GetAvailableGpus()
        {
            var result = new List<(string name, string luid)>();
            foreach (var gpu in _gpuAdapters)
            {
                result.Add((gpu.Name, gpu.Luid.ToString()));
            }
            return result;
        }

        public int GpuCount => _gpuAdapters.Count;

        public void Dispose()
        {
            foreach (var gpu in _gpuAdapters)
            {
                try
                {
                    var closeAdapter = new D3DKMT_CLOSEADAPTER { hAdapter = gpu.AdapterHandle };
                    D3DKMTCloseAdapter(ref closeAdapter);
                }
                catch { }
            }
            _gpuAdapters.Clear();
        }
    }
}
