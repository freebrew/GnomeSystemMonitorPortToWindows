using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WPF;
using SkiaSharp;
using SystemMonitor.Services;

namespace SystemMonitor.Rendering;

internal static class ChartSetup
{
    private const int DataPoints = 60;

    internal sealed record Line(string Name, SKColor Color, Func<double, string> Format)
    {
        private readonly Queue<double> _history = new(Enumerable.Repeat(0d, DataPoints));

        /// <summary>What the chart draws. Only changes on <see cref="Refresh"/>.</summary>
        public ObservableCollection<double> Values { get; } = new(Enumerable.Repeat(0d, DataPoints));

        public void Push(double value)
        {
            _history.Enqueue(value);
            _history.Dequeue();
        }

        /// <summary>Copies the history to the chart. Skipped while hidden, because charts redraw on change.</summary>
        public void Refresh()
        {
            var index = 0;
            foreach (var value in _history)
            {
                Values[index++] = value;
            }
        }
    }

    public static string Percent(double value) => string.Create(CultureInfo.CurrentCulture, $"{value:F1}%");

    public static string Rate(double bytesPerSecond) => ByteFormatter.Format(bytesPerSecond) + "/s";

    /// <summary>Call once before the first chart is created; the library defaults to a light theme.</summary>
    public static void UseDarkTheme() => LiveCharts.Configure(settings => settings.AddDarkTheme());

    /// <summary>Styles a chart. <paramref name="maximum"/> is null for charts that scale themselves.</summary>
    public static void Apply(CartesianChart chart, double? maximum, params Line[] lines)
    {
        chart.Series = lines
            .Select(line => (ISeries)new LineSeries<double>
            {
                Name = line.Name,
                Values = line.Values,
                GeometrySize = 0,
                LineSmoothness = 0,
                Fill = new SolidColorPaint(line.Color.WithAlpha(100)),
                Stroke = new SolidColorPaint(line.Color) { StrokeThickness = 2 },
                YToolTipLabelFormatter = point => line.Format(point.Coordinate.PrimaryValue),
            })
            .ToArray();
        chart.YAxes = new[] { new Axis { MinLimit = 0, MaxLimit = maximum, IsVisible = false, ShowSeparatorLines = false } };
        chart.XAxes = new[] { new Axis { IsVisible = false, ShowSeparatorLines = false } };

        chart.Background = Brushes.Transparent;
        chart.DrawMargin = new Margin(2);

        // Animating a graph that changes every second costs CPU for no benefit.
        chart.AnimationsSpeed = TimeSpan.Zero;
    }
}
