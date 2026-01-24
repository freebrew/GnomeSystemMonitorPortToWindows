namespace SystemMonitor.Models
{
    public class SystemMetrics
    {
        public double CpuUsage { get; set; }
        public double MemoryUsage { get; set; }
        public double GpuUsage { get; set; }
        public string GpuAdapterLuid { get; set; }
        public long GpuDedicatedUsageBytes { get; set; }
        public long MemoryUsedBytes { get; set; }
        public long MemoryTotalBytes { get; set; }
        public double NetworkDownload { get; set; }
        public double NetworkUpload { get; set; }
        public double DiskUsage { get; set; }
        public double DiskRead { get; set; }
        public double DiskWrite { get; set; }
    }
}
