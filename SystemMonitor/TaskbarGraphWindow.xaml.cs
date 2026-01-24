using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using System.Collections.ObjectModel;
using SystemMonitor.Models;

namespace SystemMonitor
{
    public partial class TaskbarGraphWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const int ABM_GETTASKBARPOS = 0x00000005;

        private const int ABE_LEFT = 0;
        private const int ABE_TOP = 1;
        private const int ABE_RIGHT = 2;
        private const int ABE_BOTTOM = 3;

        private readonly ObservableCollection<double> _cpuValues;
        private readonly ObservableCollection<double> _memoryValues;
        private const int MaxDataPoints = 30;

        private double _lastGoodLeft;
        private double _lastGoodTop;

        public TaskbarGraphWindow()
        {
            try
            {
                InitializeComponent();
                
                _cpuValues = new ObservableCollection<double>();
                _memoryValues = new ObservableCollection<double>();
                
                for (int i = 0; i < MaxDataPoints; i++)
                {
                    _cpuValues.Add(0);
                    _memoryValues.Add(0);
                }
                
                CpuMiniChart.Series = new ISeries[]
                {
                    new LineSeries<double>
                    {
                        Values = _cpuValues,
                        GeometrySize = 0,
                        Fill = null,
                        Stroke = new SolidColorPaint(new SKColor(96, 165, 250)) { StrokeThickness = 2 },
                        LineSmoothness = 0.25
                    }
                };
                CpuMiniChart.YAxes = new[] { new Axis { MinLimit = 0, MaxLimit = 100, IsVisible = false, ShowSeparatorLines = false } };
                CpuMiniChart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };
                
                MemMiniChart.Series = new ISeries[]
                {
                    new LineSeries<double>
                    {
                        Values = _memoryValues,
                        GeometrySize = 0,
                        Fill = null,
                        Stroke = new SolidColorPaint(new SKColor(134, 239, 172)) { StrokeThickness = 2 },
                        LineSmoothness = 0.25
                    }
                };
                MemMiniChart.YAxes = new[] { new Axis { MinLimit = 0, MaxLimit = 100, IsVisible = false, ShowSeparatorLines = false } };
                MemMiniChart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };

                _lastGoodLeft = Left;
                _lastGoodTop = Top;
                
                System.Diagnostics.Debug.WriteLine("TaskbarGraphWindow initialized successfully");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERROR in TaskbarGraphWindow constructor: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Stack trace: {ex.StackTrace}");
                throw;
            }
        }

        public void ResetToTaskbar()
        {
            PositionOnTaskbar();
        }

        private void Overlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    DragMove();
                    EnsureOnTaskbar();
                }
            }
            catch
            {
                EnsureOnTaskbar();
            }
        }

        public void UpdateMetrics(SystemMetrics metrics)
        {
            _cpuValues.Add(metrics.CpuUsage);
            if (_cpuValues.Count > MaxDataPoints)
                _cpuValues.RemoveAt(0);
                
            _memoryValues.Add(metrics.MemoryUsage);
            if (_memoryValues.Count > MaxDataPoints)
                _memoryValues.RemoveAt(0);

        }

        private void PositionOnTaskbar()
        {
            if (TryGetTaskbarPosition(out var edge, out var taskbarRectDip))
            {
                const double margin = 6;
                const double startOffset = 120;
                const double gap = 2;

                switch (edge)
                {
                    case ABE_BOTTOM:
                    {
                        Left = Clamp(taskbarRectDip.Left + startOffset, taskbarRectDip.Left + margin, taskbarRectDip.Right - Width - margin);
                        Top = taskbarRectDip.Top - Height - gap;
                        break;
                    }
                    case ABE_TOP:
                    {
                        Left = Clamp(taskbarRectDip.Left + startOffset, taskbarRectDip.Left + margin, taskbarRectDip.Right - Width - margin);
                        Top = taskbarRectDip.Bottom + gap;
                        break;
                    }
                    case ABE_LEFT:
                    {
                        Left = taskbarRectDip.Right + gap;
                        Top = Clamp(taskbarRectDip.Top + 100, margin, taskbarRectDip.Bottom - Height - margin);
                        break;
                    }
                    case ABE_RIGHT:
                    {
                        Left = taskbarRectDip.Left - Width - gap;
                        Top = Clamp(taskbarRectDip.Top + 100, margin, taskbarRectDip.Bottom - Height - margin);
                        break;
                    }
                }

                _lastGoodLeft = Left;
                _lastGoodTop = Top;
                return;
            }

            var fallback = Screen.PrimaryScreen.WorkingArea;
            Left = fallback.Right - Width - 280;
            Top = fallback.Bottom - Height - 10;

            _lastGoodLeft = Left;
            _lastGoodTop = Top;
        }

        private void EnsureOnTaskbar()
        {
            var source = System.Windows.PresentationSource.FromVisual(this);
            if (source?.CompositionTarget == null)
            {
                Left = _lastGoodLeft;
                Top = _lastGoodTop;
                return;
            }

            var fromDevice = source.CompositionTarget.TransformFromDevice;
            var screen = Screen.FromPoint(System.Windows.Forms.Control.MousePosition);
            var wa = screen.WorkingArea;

            var waTl = fromDevice.Transform(new Point(wa.Left, wa.Top));
            var waBr = fromDevice.Transform(new Point(wa.Right, wa.Bottom));

            const double margin = 6;
            var minLeft = waTl.X + margin;
            var maxLeft = waBr.X - Width - margin;
            var minTop = waTl.Y + margin;
            var maxTop = waBr.Y - Height - margin;

            Left = Clamp(Left, minLeft, maxLeft);
            Top = Clamp(Top, minTop, maxTop);

            _lastGoodLeft = Left;
            _lastGoodTop = Top;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ApplyOverlayWindowStyles();
            PositionOnTaskbar();
        }

        private void ApplyOverlayWindowStyles()
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            var style = GetWindowLong(hwnd, GWL_EXSTYLE);
            style |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, style);
        }

        private bool TryGetTaskbarPosition(out int edge, out Rect rectDip)
        {
            edge = ABE_BOTTOM;
            rectDip = new Rect(0, 0, 0, 0);

            var abd = new APPBARDATA
            {
                cbSize = (uint)Marshal.SizeOf<APPBARDATA>(),
                hWnd = IntPtr.Zero
            };

            var result = SHAppBarMessage(ABM_GETTASKBARPOS, ref abd);
            if (result == IntPtr.Zero) return false;

            edge = (int)abd.uEdge;

            var source = System.Windows.PresentationSource.FromVisual(this);
            if (source?.CompositionTarget == null) return false;

            var fromDevice = source.CompositionTarget.TransformFromDevice;
            var tl = fromDevice.Transform(new Point(abd.rc.left, abd.rc.top));
            var br = fromDevice.Transform(new Point(abd.rc.right, abd.rc.bottom));

            rectDip = new Rect(tl, br);
            return rectDip.Width > 0 && rectDip.Height > 0;
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public int lParam;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SHAppBarMessage(int dwMessage, ref APPBARDATA pData);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);
    }
}
