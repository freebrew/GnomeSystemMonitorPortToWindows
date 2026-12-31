using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SystemMonitor.Rendering;

/// <summary>Draws the small graphs used for taskbar button icons and their thumbnails.</summary>
internal static class SparklineRenderer
{
    private static readonly Typeface LabelFont = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.Bold,
        FontStretches.Normal);

    public static BitmapSource Render(
        IReadOnlyCollection<double> values,
        double maximum,
        Color background,
        Color stroke,
        string label,
        Size size,
        Rect graph,
        double fontSize,
        double thickness)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Frozen(background), null, new Rect(size));
            DrawGraph(context, values, maximum, stroke, graph, thickness);

            var text = new FormattedText(
                label,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                LabelFont,
                fontSize,
                Brushes.WhiteSmoke,
                pixelsPerDip: 1.0);
            context.DrawText(text, new Point(size.Width / 24, 0));
        }

        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static void DrawGraph(
        DrawingContext context,
        IReadOnlyCollection<double> values,
        double maximum,
        Color stroke,
        Rect graph,
        double thickness)
    {
        if (values.Count < 2 || maximum <= 0)
        {
            return;
        }

        var step = graph.Width / (values.Count - 1);
        var points = values
            .Select((value, index) => new Point(
                graph.Left + (step * index),
                graph.Bottom - (Math.Clamp(value / maximum, 0, 1) * graph.Height)))
            .ToArray();

        var area = new StreamGeometry();
        using (var geometry = area.Open())
        {
            geometry.BeginFigure(graph.BottomLeft, isFilled: true, isClosed: true);
            geometry.PolyLineTo(points, isStroked: false, isSmoothJoin: false);
            geometry.LineTo(graph.BottomRight, isStroked: false, isSmoothJoin: false);
        }

        var line = new StreamGeometry();
        using (var geometry = line.Open())
        {
            geometry.BeginFigure(points[0], isFilled: false, isClosed: false);
            geometry.PolyLineTo(points.Skip(1).ToArray(), isStroked: true, isSmoothJoin: true);
        }

        context.DrawGeometry(Frozen(Color.FromArgb(100, stroke.R, stroke.G, stroke.B)), null, area);
        context.DrawGeometry(null, new Pen(Frozen(stroke), thickness), line);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
