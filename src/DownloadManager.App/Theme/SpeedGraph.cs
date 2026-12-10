using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DownloadManager.App.Theme;

/// <summary>A live chart of the total download speed over the last minute, with an optional speed limit line.</summary>
public sealed class SpeedGraph : FrameworkElement
{
    private const int Capacity = 60;
    private readonly Queue<double> _samples = new();

    /// <summary>A speed cap to draw as a dashed line; 0 draws none.</summary>
    public long LimitBytesPerSecond { get; set; }

    public double Peak => _samples.Count == 0 ? 0 : _samples.Max();

    public void Push(double bytesPerSecond)
    {
        _samples.Enqueue(Math.Max(0, bytesPerSecond));
        while (_samples.Count > Capacity) _samples.Dequeue();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext context)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 2 || height <= 2) return;
        var accent = TryFindResource("AccentBrush") as SolidColorBrush ?? Brushes.Teal;
        var line = TryFindResource("LineBrush") as Brush ?? Brushes.Gray;
        var muted = TryFindResource("MutedBrush") as Brush ?? Brushes.Gray;

        context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        context.DrawLine(new Pen(line, 1), new Point(0, height - 0.5), new Point(width, height - 0.5));

        var values = _samples.ToArray();
        var top = Math.Max(Math.Max(values.DefaultIfEmpty(0).Max(), LimitBytesPerSecond) * 1.15, 1024);
        double X(int index) => width - (values.Length - 1 - index) * (width / (Capacity - 1));
        double Y(double value) => height - 2 - value / top * (height - 4);

        if (LimitBytesPerSecond > 0)
        {
            var y = Y(LimitBytesPerSecond);
            var dashed = new Pen(muted, 1) { DashStyle = new DashStyle([4, 3], 0) };
            context.DrawLine(dashed, new Point(0, y), new Point(width, y));
            var label = new FormattedText("Limit " + DownloadManager.Core.LinkGrabber.GrabbedLink.FormatBytes(LimitBytesPerSecond) + "/s", CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, muted, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            context.DrawText(label, new Point(2, Math.Max(0, y - label.Height - 1)));
        }

        if (values.Length < 2) return;
        var area = new StreamGeometry();
        var stroke = new StreamGeometry();
        using (var draw = area.Open())
        {
            draw.BeginFigure(new Point(X(0), height), true, true);
            for (var index = 0; index < values.Length; index++) draw.LineTo(new Point(X(index), Y(values[index])), true, true);
            draw.LineTo(new Point(X(values.Length - 1), height), true, true);
        }
        using (var draw = stroke.Open())
        {
            draw.BeginFigure(new Point(X(0), Y(values[0])), false, false);
            for (var index = 1; index < values.Length; index++) draw.LineTo(new Point(X(index), Y(values[index])), true, true);
        }
        var fill = new SolidColorBrush(accent.Color) { Opacity = 0.18 };
        context.DrawGeometry(fill, null, area);
        context.DrawGeometry(null, new Pen(accent, 1.6) { LineJoin = PenLineJoin.Round }, stroke);
        context.DrawEllipse(accent, null, new Point(X(values.Length - 1), Y(values[^1])), 2.5, 2.5);
    }
}
