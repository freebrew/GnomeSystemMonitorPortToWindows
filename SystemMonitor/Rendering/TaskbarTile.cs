using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using SystemMonitor.Models;

namespace SystemMonitor.Rendering;

/// <summary>One metric: its card in the popup and its live taskbar button.</summary>
internal sealed class TaskbarTile
{
    private const int HistoryLength = 20;

    private readonly Queue<double> _history = new();
    private readonly TaskbarHostWindow _host;
    private readonly string _label;
    private readonly Color _background;
    private readonly Color _stroke;

    public TaskbarTile(string label, Color background, Color stroke)
    {
        _label = label;
        _background = background;
        _stroke = stroke;
        _host = new TaskbarHostWindow($"SystemMonitor.{label}") { Title = $"System Monitor - {label}" };
    }

    public required FrameworkElement Card { get; init; }
    public required Func<SystemMetrics, double> Value { get; init; }
    public required Func<AppSettings, bool> IsEnabled { get; init; }

    /// <summary>Top of the graph; null scales to the recent peak (for byte rates).</summary>
    public double? Maximum { get; init; } = 100;

    public void ApplySettings(AppSettings settings)
    {
        if (IsEnabled(settings))
        {
            Card.Visibility = Visibility.Visible;
            _host.Show();
        }
        else
        {
            Card.Visibility = Visibility.Collapsed;
            _host.Hide();
        }
    }

    public void Update(SystemMetrics metrics)
    {
        _history.Enqueue(Value(metrics));
        while (_history.Count > HistoryLength)
        {
            _history.Dequeue();
        }

        if (!_host.IsVisible)
        {
            return;
        }

        // The floor stops background chatter from filling an auto-scaled graph.
        var maximum = Maximum ?? Math.Max(_history.Max(), 100 * 1024);
        var icon = SparklineRenderer.Render(
            _history, maximum, _background, _stroke, _label,
            new Size(48, 48), new Rect(2, 18, 44, 28), fontSize: 15, thickness: 3);
        var preview = SparklineRenderer.Render(
            _history, maximum, _background, _stroke, _label,
            new Size(320, 160), new Rect(12, 50, 296, 90), fontSize: 18, thickness: 4);
        _host.Update(icon, preview);
    }

    public void Close()
    {
        _host.AllowClose = true;
        _host.Close();
    }
}
