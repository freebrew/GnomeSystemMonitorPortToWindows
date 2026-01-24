using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using System.Collections.ObjectModel;
using SystemMonitor.Services;
using SystemMonitor.Models;
using System.Drawing;

namespace SystemMonitor
{
    public partial class MainWindow : Window
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private readonly DispatcherTimer _updateTimer;
        private readonly SystemMetricsService _metricsService;
        private readonly SettingsService _settingsService;
        private readonly ObservableCollection<double> _cpuValues;
        private readonly ObservableCollection<double> _memoryValues;
        private readonly ObservableCollection<double> _networkDownValues;
        private readonly ObservableCollection<double> _networkUpValues;
        private readonly ObservableCollection<double> _diskReadValues;
        private readonly ObservableCollection<double> _diskWriteValues;
        private readonly ObservableCollection<double> _gpuValues;
        private const int MaxDataPoints = 60;
        private const int TrayGraphPoints = 15;
        private readonly Queue<double> _trayIconCpuHistory = new Queue<double>();
        private readonly Queue<double> _trayIconMemHistory = new Queue<double>();
        private readonly Queue<double> _trayIconDiskHistory = new Queue<double>();
        private readonly Queue<double> _trayIconNetHistory = new Queue<double>();
        private readonly Queue<double> _trayIconGpuHistory = new Queue<double>();
        private TaskbarHostWindow _taskbarHostWindowCpu;
        private TaskbarHostWindow _taskbarHostWindowMem;
        private TaskbarHostWindow _taskbarHostWindowDisk;
        private TaskbarHostWindow _taskbarHostWindowNet;
        private TaskbarHostWindow _taskbarHostWindowGpu;
        private bool _isVisible = false;
        private bool _benchmarkMode = false;
        private double _benchmarkPhase = 0;
        private DateTime _ignoreDeactivateUntil;

        public Func<double, string> PercentFormatter { get; set; }
        public Func<double, string> NetworkFormatter { get; set; }
        public Func<double, string> DiskFormatter { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            _metricsService = new SystemMetricsService();
            _settingsService = new SettingsService();
            
            _cpuValues = new ObservableCollection<double>();
            _memoryValues = new ObservableCollection<double>();
            _networkDownValues = new ObservableCollection<double>();
            _networkUpValues = new ObservableCollection<double>();
            _diskReadValues = new ObservableCollection<double>();
            _diskWriteValues = new ObservableCollection<double>();
            _gpuValues = new ObservableCollection<double>();

            PercentFormatter = value => $"{value:F0}%";
            NetworkFormatter = value => FormatBytes(value) + "/s";
            DiskFormatter = value => FormatBytes(value) + "/s";

            InitializeCharts();

            _updateTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _updateTimer.Tick += UpdateTimer_Tick;
            
            LoadSettings();
            _updateTimer.Start();

            _taskbarHostWindowCpu = new TaskbarHostWindow();
            _taskbarHostWindowCpu.SetAppUserModelId("SystemMonitor.CPU");
            _taskbarHostWindowCpu.Show();

            _taskbarHostWindowMem = new TaskbarHostWindow();
            _taskbarHostWindowMem.SetAppUserModelId("SystemMonitor.MEM");
            _taskbarHostWindowMem.Show();

            _taskbarHostWindowDisk = new TaskbarHostWindow();
            _taskbarHostWindowDisk.SetAppUserModelId("SystemMonitor.DISK");
            _taskbarHostWindowDisk.Show();

            _taskbarHostWindowNet = new TaskbarHostWindow();
            _taskbarHostWindowNet.SetAppUserModelId("SystemMonitor.NET");
            _taskbarHostWindowNet.Show();

            _taskbarHostWindowGpu = new TaskbarHostWindow();
            _taskbarHostWindowGpu.SetAppUserModelId("SystemMonitor.GPU");
            _taskbarHostWindowGpu.Show();

            Hide();
            Visibility = Visibility.Hidden;
        }

        private void InitializeCharts()
        {
            for (int i = 0; i < MaxDataPoints; i++)
            {
                _cpuValues.Add(0);
                _memoryValues.Add(0);
                _networkDownValues.Add(0);
                _networkUpValues.Add(0);
                _diskReadValues.Add(0);
                _diskWriteValues.Add(0);
                _gpuValues.Add(0);
            }

            CpuChart.Series = new ISeries[]
            {
                new LineSeries<double>
                {
                    Name = "CPU",
                    Values = _cpuValues,
                    GeometrySize = 0,
                    Fill = new SolidColorPaint(new SKColor(96, 165, 250, 100)),
                    Stroke = new SolidColorPaint(new SKColor(96, 165, 250)) { StrokeThickness = 2 },
                    LineSmoothness = 0
                }
            };
            CpuChart.YAxes = new[] { new Axis { MinLimit = 0, MaxLimit = 100, ShowSeparatorLines = false, IsVisible = false } };
            CpuChart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };

            MemoryChart.Series = new ISeries[]
            {
                new LineSeries<double>
                {
                    Name = "Memory",
                    Values = _memoryValues,
                    GeometrySize = 0,
                    Fill = new SolidColorPaint(new SKColor(134, 239, 172, 100)),
                    Stroke = new SolidColorPaint(new SKColor(134, 239, 172)) { StrokeThickness = 2 },
                    LineSmoothness = 0
                }
            };
            MemoryChart.YAxes = new[] { new Axis { MinLimit = 0, MaxLimit = 100, ShowSeparatorLines = false, IsVisible = false } };
            MemoryChart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };

            NetworkChart.Series = new ISeries[]
            {
                new LineSeries<double>
                {
                    Name = "Download",
                    Values = _networkDownValues,
                    GeometrySize = 0,
                    Fill = new SolidColorPaint(new SKColor(251, 191, 36, 100)),
                    Stroke = new SolidColorPaint(new SKColor(251, 191, 36)) { StrokeThickness = 2 },
                    LineSmoothness = 0
                },
                new LineSeries<double>
                {
                    Name = "Upload",
                    Values = _networkUpValues,
                    GeometrySize = 0,
                    Fill = new SolidColorPaint(new SKColor(248, 113, 113, 100)),
                    Stroke = new SolidColorPaint(new SKColor(248, 113, 113)) { StrokeThickness = 2 },
                    LineSmoothness = 0
                }
            };
            NetworkChart.YAxes = new[] { new Axis { ShowSeparatorLines = false, IsVisible = false } };
            NetworkChart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };

            DiskChart.Series = new ISeries[]
            {
                new LineSeries<double>
                {
                    Name = "Read",
                    Values = _diskReadValues,
                    GeometrySize = 0,
                    Fill = new SolidColorPaint(new SKColor(196, 181, 253, 100)),
                    Stroke = new SolidColorPaint(new SKColor(196, 181, 253)) { StrokeThickness = 2 },
                    LineSmoothness = 0
                },
                new LineSeries<double>
                {
                    Name = "Write",
                    Values = _diskWriteValues,
                    GeometrySize = 0,
                    Fill = new SolidColorPaint(new SKColor(251, 146, 60, 100)),
                    Stroke = new SolidColorPaint(new SKColor(251, 146, 60)) { StrokeThickness = 2 },
                    LineSmoothness = 0
                }
            };
            DiskChart.YAxes = new[] { new Axis { ShowSeparatorLines = false, IsVisible = false } };
            DiskChart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };

            GpuChart.Series = new ISeries[]
            {
                new LineSeries<double>
                {
                    Name = "GPU",
                    Values = _gpuValues,
                    GeometrySize = 0,
                    Fill = new SolidColorPaint(new SKColor(56, 189, 248, 100)),
                    Stroke = new SolidColorPaint(new SKColor(56, 189, 248)) { StrokeThickness = 2 },
                    LineSmoothness = 0
                }
            };
            GpuChart.YAxes = new[] { new Axis { MinLimit = 0, MaxLimit = 100, ShowSeparatorLines = false, IsVisible = false } };
            GpuChart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };
        }

        private void UpdateTimer_Tick(object sender, EventArgs e)
        {
            var metrics = _benchmarkMode
                ? BuildBenchmarkMetrics(_metricsService.GetCurrentMetrics())
                : _metricsService.GetCurrentMetrics();

            AddDataPoint(_cpuValues, metrics.CpuUsage);
            AddDataPoint(_memoryValues, metrics.MemoryUsage);
            AddDataPoint(_networkDownValues, metrics.NetworkDownload);
            AddDataPoint(_networkUpValues, metrics.NetworkUpload);
            AddDataPoint(_diskReadValues, metrics.DiskRead);
            AddDataPoint(_diskWriteValues, metrics.DiskWrite);
            AddDataPoint(_gpuValues, metrics.GpuUsage);

            CpuText.Text = $"{metrics.CpuUsage:F1}%";
            MemoryText.Text = $"{metrics.MemoryUsage:F1}% ({FormatBytes(metrics.MemoryUsedBytes)} / {FormatBytes(metrics.MemoryTotalBytes)})";
            NetworkText.Text = $"↓ {FormatBytes(metrics.NetworkDownload)}/s  ↑ {FormatBytes(metrics.NetworkUpload)}/s";
            DiskText.Text = $"{metrics.DiskUsage:F1}%  Read: {FormatBytes(metrics.DiskRead)}/s  Write: {FormatBytes(metrics.DiskWrite)}/s";
            GpuText.Text = $"{metrics.GpuUsage:F1}%";
            GpuDebugText.Text = $"LUID: {metrics.GpuAdapterLuid ?? "n/a"}  VRAM: {FormatBytes(metrics.GpuDedicatedUsageBytes)}";
            
            UpdateTimeText.Text = $"Last updated: {DateTime.Now:HH:mm:ss}";

            UpdateTrayIconWithStats(metrics);
            UpdateTaskbarButtonIcon(metrics);
        }

        private void AddDataPoint(ObservableCollection<double> values, double value)
        {
            values.Add(value);
            if (values.Count > MaxDataPoints)
            {
                values.RemoveAt(0);
            }
        }

        private void UpdateTrayIconWithStats(SystemMetrics metrics)
        {
            try
            {
                IntPtr iconHandle = IntPtr.Zero;
                try
                {
                    using (var bitmap = new System.Drawing.Bitmap(16, 16))
                    using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                    {
                        graphics.Clear(System.Drawing.Color.FromArgb(37, 37, 38));
                        
                        var font = new System.Drawing.Font("Arial", 7, System.Drawing.FontStyle.Bold);
                        graphics.DrawString("SM", font, System.Drawing.Brushes.White, 1, 3);
                        
                        iconHandle = bitmap.GetHicon();
                        using (var icon = System.Drawing.Icon.FromHandle(iconHandle))
                        {
                            TrayIcon.Icon = icon.Clone() as System.Drawing.Icon;
                            TrayIcon.Visibility = Visibility.Visible;
                        }
                    }
                }
                finally
                {
                    if (iconHandle != IntPtr.Zero)
                        DestroyIcon(iconHandle);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error updating tray icon: {ex.Message}");
            }
        }

        private void UpdateTaskbarButtonIcon(SystemMetrics metrics)
        {
            if (_taskbarHostWindowCpu == null || _taskbarHostWindowMem == null || _taskbarHostWindowDisk == null || _taskbarHostWindowNet == null || _taskbarHostWindowGpu == null)
                return;

            const int iconSize = 48;
            const int maxPoints = 20;

            _trayIconCpuHistory.Enqueue(metrics.CpuUsage);
            while (_trayIconCpuHistory.Count > maxPoints)
                _trayIconCpuHistory.Dequeue();

            _trayIconMemHistory.Enqueue(metrics.MemoryUsage);
            while (_trayIconMemHistory.Count > maxPoints)
                _trayIconMemHistory.Dequeue();

            _trayIconDiskHistory.Enqueue(Math.Clamp(metrics.DiskUsage, 0, 100));
            while (_trayIconDiskHistory.Count > maxPoints)
                _trayIconDiskHistory.Dequeue();

            var networkActivity = metrics.NetworkDownload + metrics.NetworkUpload;
            _trayIconNetHistory.Enqueue(networkActivity > 100 ? Math.Min(100, networkActivity / 1024) : networkActivity);
            while (_trayIconNetHistory.Count > maxPoints)
                _trayIconNetHistory.Dequeue();

            _trayIconGpuHistory.Enqueue(metrics.GpuUsage);
            while (_trayIconGpuHistory.Count > maxPoints)
                _trayIconGpuHistory.Dequeue();

            UpdateHostIcon(_taskbarHostWindowCpu, _trayIconCpuHistory, System.Drawing.Color.FromArgb(15, 23, 42), System.Drawing.Color.FromArgb(96, 165, 250), "CPU", iconSize);
            UpdateHostIcon(_taskbarHostWindowMem, _trayIconMemHistory, System.Drawing.Color.FromArgb(20, 83, 45), System.Drawing.Color.FromArgb(134, 239, 172), "MEM", iconSize);
            UpdateHostIcon(_taskbarHostWindowDisk, _trayIconDiskHistory, System.Drawing.Color.FromArgb(88, 28, 135), System.Drawing.Color.FromArgb(216, 180, 254), "DSK", iconSize);
            UpdateHostIcon(_taskbarHostWindowNet, _trayIconNetHistory, System.Drawing.Color.FromArgb(30, 41, 59), System.Drawing.Color.FromArgb(251, 191, 36), "NET", iconSize);
            UpdateHostIcon(_taskbarHostWindowGpu, _trayIconGpuHistory, System.Drawing.Color.FromArgb(6, 78, 59), System.Drawing.Color.FromArgb(52, 211, 153), "GPU", iconSize);
        }

        private void UpdateHostIcon(TaskbarHostWindow host, Queue<double> values, System.Drawing.Color background, System.Drawing.Color stroke, string label, int iconSize)
        {
            IntPtr iconHandle = IntPtr.Zero;
            IntPtr previewHBitmap = IntPtr.Zero;
            try
            {
                using (var bitmap = new System.Drawing.Bitmap(iconSize, iconSize))
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                using (var pen = new System.Drawing.Pen(stroke, 3))
                using (var labelBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(245, 245, 245)))
                using (var font = new System.Drawing.Font("Segoe UI", 6f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
                {
                    graphics.Clear(background);
                    graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                    DrawSparkline(graphics, values, pen, iconSize, 4, iconSize - 6);
                    graphics.DrawString(label, font, labelBrush, 1, 1);

                    iconHandle = bitmap.GetHicon();
                    var source = Imaging.CreateBitmapSourceFromHIcon(iconHandle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(iconSize, iconSize));
                    source.Freeze();
                    host.Icon = source;
                }

                var previewSource = BuildPreviewBitmap(values, background, stroke, label, out previewHBitmap);
                if (previewSource != null)
                {
                    previewSource.Freeze();
                    host.UpdatePreviewImage(previewSource);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error updating taskbar icon: {ex.Message}");
            }
            finally
            {
                if (iconHandle != IntPtr.Zero)
                    DestroyIcon(iconHandle);

                if (previewHBitmap != IntPtr.Zero)
                    DeleteObject(previewHBitmap);
            }
        }

        private BitmapSource BuildPreviewBitmap(Queue<double> values, System.Drawing.Color background, System.Drawing.Color stroke, string label, out IntPtr hBitmap)
        {
            const int previewWidth = 320;
            const int previewHeight = 160;

            hBitmap = IntPtr.Zero;

            using (var bitmap = new System.Drawing.Bitmap(previewWidth, previewHeight))
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            using (var pen = new System.Drawing.Pen(stroke, 4))
            using (var labelBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(245, 245, 245)))
            using (var font = new System.Drawing.Font("Segoe UI", 16f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
            {
                graphics.Clear(background);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                graphics.DrawString(label, font, labelBrush, 14, 10);
                DrawSparkline(graphics, values, pen, previewWidth - 24, 50, previewHeight - 70, 12);

                hBitmap = bitmap.GetHbitmap();
return Imaging.CreateBitmapSourceFromHBitmap(hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(previewWidth, previewHeight));            }
        }

        private static void DrawSparkline(System.Drawing.Graphics graphics, Queue<double> values, System.Drawing.Pen pen, int width, int offsetY, int height, int offsetX = 0)
        {
            if (values.Count < 2)
                return;

            var points = values.ToArray();
            var step = (float)(width - 1) / (points.Length - 1);
            var scaleY = (float)(height - 2) / 100f;

            var pathPoints = new System.Collections.Generic.List<System.Drawing.PointF>();
            
            for (int i = 0; i < points.Length; i++)
            {
                float x = offsetX + (step * i);
                float y = offsetY + height - 1 - (float)(points[i] * scaleY);
                pathPoints.Add(new System.Drawing.PointF(x, y));
            }
            
            pathPoints.Add(new System.Drawing.PointF(offsetX + width - 1, offsetY + height - 1));
            pathPoints.Add(new System.Drawing.PointF(offsetX, offsetY + height - 1));
            
            using (var fillBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(100, pen.Color)))
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                path.AddPolygon(pathPoints.ToArray());
                graphics.FillPath(fillBrush, path);
            }

            float prevX = offsetX;
            float prevY = offsetY + height - 1 - (float)(points[0] * scaleY);

            for (int i = 1; i < points.Length; i++)
            {
                float x = offsetX + (step * i);
                float y = offsetY + height - 1 - (float)(points[i] * scaleY);
                graphics.DrawLine(pen, prevX, prevY, x, y);
                prevX = x;
                prevY = y;
            }
        }

        private string FormatBytes(double bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            int order = 0;
            while (bytes >= 1024 && order < sizes.Length - 1)
            {
                order++;
                bytes /= 1024;
            }
            return $"{bytes:F2} {sizes[order]}";
        }

        private void TrayIcon_TrayLeftMouseUp(object sender, RoutedEventArgs e)
        {
            ToggleWindow();
        }

        private void TrayIcon_TrayMouseDoubleClick(object sender, RoutedEventArgs e)
        {
            ToggleWindow();
        }

        private void ToggleWindow()
        {
            if (_isVisible)
            {
                HideWindow();
            }
            else
            {
                ShowWindow();
            }
        }

        private void ShowWindow()
        {
            try
            {
                var screen = Screen.FromPoint(System.Windows.Forms.Cursor.Position);
                var workingArea = screen.WorkingArea;

                Left = workingArea.Right - Width - 10;
                Top = workingArea.Bottom - Height - 10;

                Visibility = Visibility.Visible;
                Show();
                Activate();
                Focus();

                _ignoreDeactivateUntil = DateTime.UtcNow.AddMilliseconds(500);
                
                var fadeIn = (Storyboard)FindResource("FadeIn");
                fadeIn?.Begin(this);
                
                _isVisible = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error showing window: {ex.Message}");
            }
        }

        private void HideWindow()
        {
            try
            {
                var fadeOut = (Storyboard)FindResource("FadeOut");
                if (fadeOut != null)
                {
                    fadeOut.Completed += (s, args) =>
                    {
                        Hide();
                        Visibility = Visibility.Hidden;
                    };
                    fadeOut.Begin(this);
                }
                else
                {
                    Hide();
                    Visibility = Visibility.Hidden;
                }
                
                _isVisible = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error hiding window: {ex.Message}");
                Hide();
                Visibility = Visibility.Hidden;
                _isVisible = false;
            }
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            if (DateTime.UtcNow < _ignoreDeactivateUntil)
                return;

            HideWindow();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            HideWindow();
        }

        private void MenuOpen_Click(object sender, RoutedEventArgs e)
        {
            ShowWindow();
        }

        private void MenuSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var settingsWindow = new SettingsWindow(_settingsService, _metricsService.GetGpuAdapterOptions());

                if (IsVisible)
                {
                    settingsWindow.Owner = this;
                    settingsWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                }
                else
                {
                    settingsWindow.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                }

                settingsWindow.ShowDialog();
                LoadSettings();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error opening settings: {ex.Message}");
                System.Windows.MessageBox.Show($"Error opening settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MenuResetOverlay_Click(object sender, RoutedEventArgs e)
        {
            try
            {
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error resetting overlay position: {ex.Message}");
            }
        }

        private void MenuExit_Click(object sender, RoutedEventArgs e)
        {
            _updateTimer.Stop();
            _taskbarHostWindowCpu?.Close();
            _taskbarHostWindowMem?.Close();
            _taskbarHostWindowDisk?.Close();
            _taskbarHostWindowNet?.Close();
            _taskbarHostWindowGpu?.Close();
            TrayIcon.Dispose();
            System.Windows.Application.Current.Shutdown();
        }

        private void MenuBenchmark_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem)
            {
                _benchmarkMode = menuItem.IsChecked;
                _benchmarkPhase = 0;
            }
        }

        private SystemMetrics BuildBenchmarkMetrics(SystemMetrics baseMetrics)
        {
            _benchmarkPhase += 0.2;

            var cpu = 50 + (Math.Sin(_benchmarkPhase) * 45);
            var mem = 40 + (Math.Sin(_benchmarkPhase * 0.6 + 1.2) * 35);
            var gpu = 35 + (Math.Sin(_benchmarkPhase * 1.4 + 2.1) * 45);

            var netWave = Math.Abs(Math.Sin(_benchmarkPhase * 1.7));
            var diskWave = Math.Abs(Math.Sin(_benchmarkPhase * 1.2 + 0.8));

            var maxNet = 60 * 1024 * 1024.0;
            var maxDisk = 80 * 1024 * 1024.0;

            var metrics = new SystemMetrics
            {
                CpuUsage = Math.Clamp(cpu, 0, 100),
                MemoryUsage = Math.Clamp(mem, 0, 100),
                MemoryTotalBytes = baseMetrics.MemoryTotalBytes > 0 ? baseMetrics.MemoryTotalBytes : 16L * 1024 * 1024 * 1024,
                MemoryUsedBytes = 0,
                NetworkDownload = maxNet * netWave,
                NetworkUpload = maxNet * (1 - netWave) * 0.7,
                DiskRead = maxDisk * diskWave,
                DiskWrite = maxDisk * (1 - diskWave) * 0.5,
                DiskUsage = Math.Clamp(25 + (Math.Sin(_benchmarkPhase * 1.1 + 0.2) * 65), 0, 100),
                GpuUsage = Math.Clamp(gpu, 0, 100)
            };

            metrics.MemoryUsedBytes = (long)(metrics.MemoryTotalBytes * (metrics.MemoryUsage / 100.0));
            return metrics;
        }


        private void LoadSettings()
        {
            var settings = _settingsService.LoadSettings();
            StartupMenuItem.IsChecked = settings.StartWithWindows;
            _updateTimer.Interval = TimeSpan.FromSeconds(settings.UpdateInterval);
            _metricsService.PreferredGpuLuid = settings.PreferredGpuLuid;
        }

        protected override void OnClosed(EventArgs e)
        {
            TrayIcon.Dispose();
            _taskbarHostWindowCpu?.Close();
            _taskbarHostWindowMem?.Close();
            _taskbarHostWindowDisk?.Close();
            _taskbarHostWindowNet?.Close();
            _taskbarHostWindowGpu?.Close();
            base.OnClosed(e);
        }
    }
}
