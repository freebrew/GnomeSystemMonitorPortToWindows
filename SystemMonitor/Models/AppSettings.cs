namespace SystemMonitor.Models
{
    public class AppSettings
    {
        public bool StartWithWindows { get; set; } = false;
        public int UpdateInterval { get; set; } = 1;
        public bool ShowCpu { get; set; } = true;
        public bool ShowMemory { get; set; } = true;
        public bool ShowNetwork { get; set; } = true;
        public bool ShowDisk { get; set; } = true;
        public string PreferredGpuLuid { get; set; } = string.Empty;
        public string Theme { get; set; } = "Dark";
    }
}
