namespace SystemMonitor.Models;

public sealed class AppSettings
{
    public const int MinUpdateInterval = 1;
    public const int MaxUpdateInterval = 10;

    public int UpdateInterval { get; set; } = MinUpdateInterval;
    public bool ShowCpu { get; set; } = true;
    public bool ShowMemory { get; set; } = true;
    public bool ShowNetwork { get; set; } = true;
    public bool ShowDisk { get; set; } = true;
    public bool ShowGpu { get; set; } = true;
    public bool ShowNpu { get; set; } = true;
    public bool ExpandedView { get; set; }
}
