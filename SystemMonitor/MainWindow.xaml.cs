using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SkiaSharp;
using SystemMonitor.Interop;
using SystemMonitor.Models;
using SystemMonitor.Rendering;
using SystemMonitor.Services;

namespace SystemMonitor;

/// <summary>The popup opened from the tray icon.</summary>
[SuppressMessage("Design", "CA1001", Justification = "The metrics service is disposed when the app exits.")]
public partial class MainWindow : Window
{
    private const int ScreenMargin = 10;

    // Clicking the tray icon first deactivates the popup, so a click right after that must not reopen it.
    private static readonly TimeSpan ReopenGuard = TimeSpan.FromMilliseconds(500);

    private readonly DispatcherTimer _updateTimer = new();
    private readonly SystemMetricsService _metricsService = new();
    private readonly SettingsService _settingsService = new();

    private readonly ChartSetup.Line _cpu = new("CPU", new SKColor(96, 165, 250), ChartSetup.Percent);
    private readonly ChartSetup.Line _memory = new("Memory", new SKColor(134, 239, 172), ChartSetup.Percent);
    private readonly ChartSetup.Line _download = new("Download", new SKColor(251, 191, 36), ChartSetup.Rate);
    private readonly ChartSetup.Line _upload = new("Upload", new SKColor(248, 113, 113), ChartSetup.Rate);
    private readonly ChartSetup.Line _diskRead = new("Read", new SKColor(196, 181, 253), ChartSetup.Rate);
    private readonly ChartSetup.Line _diskWrite = new("Write", new SKColor(251, 146, 60), ChartSetup.Rate);
    private readonly ChartSetup.Line _gpu = new("GPU", new SKColor(56, 189, 248), ChartSetup.Percent);

    private readonly TaskbarTile[] _tiles;

    private SettingsWindow? _settingsWindow;
    private DateTime _shownAt;
    private DateTime _hiddenByDeactivateAt;
    private bool _isPopupOpen;
    private bool _isSampling;
    private bool _isExiting;

    public MainWindow()
    {
        InitializeComponent();

        ChartSetup.Apply(CpuChart, 100, _cpu);
        ChartSetup.Apply(MemoryChart, 100, _memory);
        ChartSetup.Apply(NetworkChart, null, _download, _upload);
        ChartSetup.Apply(DiskChart, null, _diskRead, _diskWrite);
        ChartSetup.Apply(GpuChart, 100, _gpu);

        _tiles =
        [
            new TaskbarTile("CPU", Color.FromRgb(15, 23, 42), Color.FromRgb(96, 165, 250))
            {
                Card = CpuCard,
                Value = m => m.CpuUsage,
                IsEnabled = s => s.ShowCpu,
            },
            new TaskbarTile("MEM", Color.FromRgb(20, 83, 45), Color.FromRgb(134, 239, 172))
            {
                Card = MemoryCard,
                Value = m => m.MemoryUsage,
                IsEnabled = s => s.ShowMemory,
            },
            new TaskbarTile("DSK", Color.FromRgb(88, 28, 135), Color.FromRgb(216, 180, 254))
            {
                Card = DiskCard,
                Value = m => m.DiskUsage,
                IsEnabled = s => s.ShowDisk,
            },
            new TaskbarTile("NET", Color.FromRgb(30, 41, 59), Color.FromRgb(251, 191, 36))
            {
                Card = NetworkCard,
                Value = m => m.NetworkDownload + m.NetworkUpload,
                IsEnabled = s => s.ShowNetwork,
                Maximum = null,
            },
            new TaskbarTile("GPU", Color.FromRgb(6, 78, 59), Color.FromRgb(52, 211, 153))
            {
                Card = GpuCard,
                Value = m => m.GpuUsage,
                IsEnabled = s => s.ShowGpu,
            },
        ];

        ApplySettings(_settingsService.Load());
        _updateTimer.Tick += UpdateTimer_Tick;
        _updateTimer.Start();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Alt+F4 on the popup hides it; only the tray menu's Exit ends the app.
        if (!_isExiting)
        {
            e.Cancel = true;
            HidePopup();
        }

        base.OnClosing(e);
    }

    private void ApplySettings(AppSettings settings)
    {
        _updateTimer.Interval = TimeSpan.FromSeconds(settings.UpdateInterval);
        foreach (var tile in _tiles)
        {
            tile.ApplySettings(settings);
        }
    }

    private async void UpdateTimer_Tick(object? sender, EventArgs e)
    {
        // Sampling runs off the UI thread; skip the tick if the last one has not finished.
        if (_isSampling)
        {
            return;
        }

        _isSampling = true;
        try
        {
            var metrics = await Task.Run(_metricsService.Read);
            if (!_isExiting)
            {
                Show(metrics);
            }
        }
        catch (Exception ex)
        {
            // An async void handler must not let exceptions escape.
            Log.Error("Could not update the metrics", ex);
        }
        finally
        {
            _isSampling = false;
        }
    }

    private void Show(SystemMetrics metrics)
    {
        _cpu.Push(metrics.CpuUsage);
        _memory.Push(metrics.MemoryUsage);
        _download.Push(metrics.NetworkDownload);
        _upload.Push(metrics.NetworkUpload);
        _diskRead.Push(metrics.DiskRead);
        _diskWrite.Push(metrics.DiskWrite);
        _gpu.Push(metrics.GpuUsage);

        CpuText.Text = $"{metrics.CpuUsage:F1}%";
        MemoryText.Text = $"{metrics.MemoryUsage:F1}% ({ByteFormatter.Format(metrics.MemoryUsedBytes)} / {ByteFormatter.Format(metrics.MemoryTotalBytes)})";
        NetworkText.Text = $"↓ {ByteFormatter.Format(metrics.NetworkDownload)}/s  ↑ {ByteFormatter.Format(metrics.NetworkUpload)}/s";
        DiskText.Text = $"{metrics.DiskUsage:F1}%  Read: {ByteFormatter.Format(metrics.DiskRead)}/s  Write: {ByteFormatter.Format(metrics.DiskWrite)}/s";
        GpuText.Text = $"{metrics.GpuUsage:F1}%";
        GpuDetailText.Text = $"{metrics.GpuName ?? "No GPU counters"}  •  {ByteFormatter.Format(metrics.GpuDedicatedUsageBytes)} dedicated memory";
        UpdateTimeText.Text = $"Last updated: {DateTime.Now:HH:mm:ss}";

        foreach (var tile in _tiles)
        {
            tile.Update(metrics);
        }
    }

    private void ShowPopup()
    {
        _isPopupOpen = true;
        _shownAt = DateTime.UtcNow;

        Show();
        WindowPlacement.MoveToCursorMonitorCorner(this, ScreenMargin);
        Activate();
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
    }

    private void HidePopup()
    {
        if (!_isPopupOpen)
        {
            return;
        }

        _isPopupOpen = false;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) =>
        {
            // The popup may have been reopened while it was fading out.
            if (!_isPopupOpen)
            {
                Hide();
            }
        };
        BeginAnimation(OpacityProperty, fade);
    }

    private void TrayIcon_TrayLeftMouseUp(object sender, RoutedEventArgs e)
    {
        if (_isPopupOpen)
        {
            HidePopup();
        }
        else if (DateTime.UtcNow - _hiddenByDeactivateAt > ReopenGuard)
        {
            ShowPopup();
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        if (!_isPopupOpen || DateTime.UtcNow - _shownAt < ReopenGuard)
        {
            return;
        }

        _hiddenByDeactivateAt = DateTime.UtcNow;
        HidePopup();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => HidePopup();

    private void MenuOpen_Click(object sender, RoutedEventArgs e) => ShowPopup();

    private void TrayMenu_Opened(object sender, RoutedEventArgs e) =>
        StartupMenuItem.IsChecked = StartupRegistration.IsEnabled();

    private void MenuStartup_Click(object sender, RoutedEventArgs e)
    {
        if (!StartupRegistration.TrySet(StartupMenuItem.IsChecked))
        {
            StartupMenuItem.IsChecked = StartupRegistration.IsEnabled();
            ShowError("Could not change the Start with Windows setting.");
        }
    }

    private void MenuSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        HidePopup();
        try
        {
            _settingsWindow = new SettingsWindow(_settingsService);
            if (_settingsWindow.ShowDialog() == true)
            {
                ApplySettings(_settingsService.Load());
            }
        }
        catch (Exception ex)
        {
            Log.Error("Could not open settings", ex);
            ShowError($"Could not open settings: {ex.Message}");
        }
        finally
        {
            _settingsWindow = null;
        }
    }

    private static void ShowError(string message) =>
        MessageBox.Show(message, "System Monitor", MessageBoxButton.OK, MessageBoxImage.Error);

    private void MenuExit_Click(object sender, RoutedEventArgs e)
    {
        _isExiting = true;
        _updateTimer.Stop();
        foreach (var tile in _tiles)
        {
            tile.Close();
        }

        TrayIcon.Dispose();
        _metricsService.Dispose();
        Application.Current.Shutdown();
    }
}
