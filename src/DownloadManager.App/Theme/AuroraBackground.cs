using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DownloadManager.App.Theme;

/// <summary>
/// A slow-moving field of soft colour behind the glass panels. It stops moving whenever
/// motion is turned off and stays as a still gradient.
/// </summary>
public sealed class AuroraBackground : Grid
{
    private readonly (FrameworkElement Blob, TranslateTransform Shift, double Dx, double Dy, double Seconds)[] _blobs;

    public AuroraBackground()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        Background = (Brush)Application.Current.Resources["CanvasBrush"];
        _blobs =
        [
            Add(Color.FromArgb(0x55, 0x14, 0xB8, 0xA6), 760, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(-220, -260, 0, 0), 140, 90, 26),
            Add(Color.FromArgb(0x40, 0x38, 0xBD, 0xF8), 680, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -200, -180, 0), -120, 110, 32),
            Add(Color.FromArgb(0x2E, 0xF5, 0x9E, 0x0B), 640, HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(0, 0, 0, -320), 110, -80, 22)
        ];
        Loaded += (_, _) =>
        {
            Motion.Changed += Motion_Changed;
            UpdateMotion();
        };
        Unloaded += (_, _) => Motion.Changed -= Motion_Changed;
    }

    private (FrameworkElement, TranslateTransform, double, double, double) Add(Color color, double size,
        HorizontalAlignment horizontal, VerticalAlignment vertical, Thickness margin, double dx, double dy, double seconds)
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop(color, 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
        var shift = new TranslateTransform();
        var blob = new System.Windows.Shapes.Ellipse
        {
            Width = size,
            Height = size,
            Fill = brush,
            HorizontalAlignment = horizontal,
            VerticalAlignment = vertical,
            Margin = margin,
            RenderTransform = shift
        };
        Children.Add(blob);
        return (blob, shift, dx, dy, seconds);
    }

    private void Motion_Changed(object? sender, EventArgs e) => Dispatcher.BeginInvoke(UpdateMotion);

    private void UpdateMotion()
    {
        foreach (var (_, shift, dx, dy, seconds) in _blobs)
        {
            if (!Motion.Enabled)
            {
                shift.BeginAnimation(TranslateTransform.XProperty, null);
                shift.BeginAnimation(TranslateTransform.YProperty, null);
                continue;
            }
            var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            var duration = TimeSpan.FromSeconds(seconds);
            shift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(0, dx, duration) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
            shift.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, dy, TimeSpan.FromSeconds(seconds * 0.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
        }
    }
}
