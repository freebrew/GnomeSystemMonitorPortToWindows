using System.Windows;
using System.Windows.Controls;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView.WPF;

namespace SystemMonitor.Controls;

/// <summary>
/// One metric: title, value, detail and graph. Compact puts the graph beside the text;
/// expanded puts a taller graph underneath.
/// </summary>
public partial class MetricCard : UserControl
{
    private const double CompactTextWidth = 160;
    private const double CompactChartHeight = 54;
    private const double ExpandedChartHeight = 100;

    public MetricCard()
    {
        InitializeComponent();
        SetExpanded(false);
    }

    public string Title
    {
        get => TitleText.Text;
        set => TitleText.Text = value;
    }

    public CartesianChart Chart => ChartView;

    public void SetValues(string value, string detail)
    {
        ValueText.Text = value;
        DetailText.Text = detail;
        DetailText.ToolTip = detail;
    }

    public void SetExpanded(bool expanded)
    {
        TextColumn.Width = expanded ? new GridLength(1, GridUnitType.Star) : new GridLength(CompactTextWidth);
        ChartColumn.Width = expanded ? new GridLength(0) : new GridLength(1, GridUnitType.Star);

        Grid.SetColumnSpan(Texts, expanded ? 2 : 1);
        Grid.SetRow(ChartView, expanded ? 1 : 0);
        Grid.SetColumn(ChartView, expanded ? 0 : 1);
        Grid.SetColumnSpan(ChartView, expanded ? 2 : 1);
        ChartView.Height = expanded ? ExpandedChartHeight : CompactChartHeight;

        // There is no room for a tooltip over the small graph.
        ChartView.TooltipPosition = expanded ? TooltipPosition.Auto : TooltipPosition.Hidden;
    }
}
