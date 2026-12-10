using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Onboarding;

public sealed record TourStop(FrameworkElement Target, string Title, string Text);

/// <summary>
/// A guided tour drawn over a window: the page dims except for the real element being explained, a ring highlights
/// it, and a coach card beside it shows "Step N of M" with Back, Skip this step, Next and Close. Arrow keys and
/// Enter move through it, Esc closes it, and each step is announced to screen readers.
/// </summary>
public sealed class TourOverlay : Grid
{
    private readonly IReadOnlyList<TourStop> _stops;
    private readonly Action _closed;
    private readonly Path _dim;
    private readonly Rectangle _ring;
    private readonly Rectangle _pulse;
    private readonly Border _card;
    private readonly TextBlock _counter = new() { FontSize = 11, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _title = new() { FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
    private readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13 };
    private readonly Button _back, _skip, _next;
    private int _index;

    private TourOverlay(IReadOnlyList<TourStop> stops, Action closed)
    {
        _stops = stops;
        _closed = closed;
        Focusable = true;
        Background = Brushes.Transparent;
        AutomationProperties.SetName(this, "Guided tour");
        _dim = new Path { Fill = new SolidColorBrush(Color.FromArgb(0xB0, 0x05, 0x08, 0x0E)), IsHitTestVisible = false };
        _ring = new Rectangle
        {
            Stroke = (Brush)Application.Current.FindResource("AccentBrush"),
            StrokeThickness = 3,
            RadiusX = 12,
            RadiusY = 12,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        _pulse = new Rectangle
        {
            Stroke = _ring.Stroke,
            StrokeThickness = 2,
            RadiusX = 12,
            RadiusY = 12,
            Opacity = 0,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        _counter.Foreground = (Brush)Application.Current.FindResource("AccentBrush");
        _text.Foreground = (Brush)Application.Current.FindResource("MutedBrush");
        _back = MakeButton("_Back", "GhostButton", () => Go(_index - 1));
        _skip = MakeButton("_Skip this step", "GhostButton", () => Go(_index + 1));
        _next = MakeButton("_Next", "PrimaryButton", () => Go(_index + 1));
        var close = MakeButton("", "CaptionButton", Close);
        close.Focusable = true;
        close.Width = 32;
        close.Height = 28;
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Top;
        AutomationProperties.SetName(close, "Close the tour");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(_back);
        buttons.Children.Add(_skip);
        buttons.Children.Add(_next);
        _skip.Margin = _next.Margin = new Thickness(8, 0, 0, 0);
        var body = new Grid();
        var content = new StackPanel();
        content.Children.Add(_counter);
        content.Children.Add(_title);
        content.Children.Add(_text);
        content.Children.Add(buttons);
        body.Children.Add(content);
        body.Children.Add(close);
        _card = new Border
        {
            Style = (Style)Application.Current.FindResource("GlassPanel"),
            Background = (Brush)Application.Current.FindResource("PopupBrush"),
            Padding = new Thickness(18, 14, 12, 16),
            Width = 360,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = body
        };
        AutomationProperties.SetLiveSetting(_card, AutomationLiveSetting.Assertive);
        Children.Add(_dim);
        Children.Add(_ring);
        Children.Add(_pulse);
        Children.Add(_card);
        SizeChanged += (_, _) => Place();
        PreviewKeyDown += OnKey;
    }

    /// <summary>Starts a tour over <paramref name="host"/>, skipping stops whose element is not on screen.</summary>
    public static TourOverlay? Start(Panel host, IEnumerable<TourStop> stops, Action? closed = null)
    {
        var visible = stops.Where(stop => stop.Target.IsVisible).ToList();
        if (visible.Count == 0) return null;
        TourOverlay? overlay = null;
        overlay = new TourOverlay(visible, () =>
        {
            host.Children.Remove(overlay!);
            closed?.Invoke();
        });
        Grid.SetRowSpan(overlay, 99);
        Grid.SetColumnSpan(overlay, 99);
        host.Children.Add(overlay);
        overlay.Loaded += (_, _) =>
        {
            overlay.Go(0);
            overlay._next.Focus();
        };
        return overlay;
    }

    private Button MakeButton(string content, string style, Action action)
    {
        var button = new Button { Content = content, Style = (Style)Application.Current.FindResource(style) };
        button.Click += (_, _) => action();
        return button;
    }

    private void Go(int index)
    {
        if (index >= _stops.Count)
        {
            Close();
            return;
        }
        _index = Math.Max(0, index);
        var stop = _stops[_index];
        _counter.Text = $"STEP {_index + 1} OF {_stops.Count}";
        _title.Text = stop.Title;
        _text.Text = stop.Text;
        _back.IsEnabled = _index > 0;
        _skip.Visibility = _index < _stops.Count - 1 ? Visibility.Visible : Visibility.Collapsed;
        _next.Content = _index == _stops.Count - 1 ? "_Finish" : "_Next";
        AutomationProperties.SetName(_card, $"Step {_index + 1} of {_stops.Count}. {stop.Title}. {stop.Text}");
        Place();
        if (Motion.Enabled)
        {
            Motion.Entrance(_card, 0, 12);
            Motion.Ripple(_pulse, 1.12, 900);
        }
        _next.Focus();
    }

    private void Place()
    {
        if (_stops.Count == 0 || ActualWidth <= 0) return;
        var target = _stops[_index].Target;
        Rect bounds;
        try
        {
            bounds = target.TransformToVisual(this).TransformBounds(new Rect(0, 0, target.ActualWidth, target.ActualHeight));
        }
        catch (InvalidOperationException)
        {
            bounds = new Rect(ActualWidth / 2, ActualHeight / 2, 0, 0);
        }
        bounds.Inflate(6, 6);
        _dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)), new RectangleGeometry(bounds, 12, 12));
        _ring.Width = bounds.Width;
        _ring.Height = bounds.Height;
        _ring.Margin = new Thickness(bounds.Left, bounds.Top, 0, 0);
        _pulse.Width = bounds.Width;
        _pulse.Height = bounds.Height;
        _pulse.Margin = _ring.Margin;
        _card.Measure(new Size(_card.Width, double.PositiveInfinity));
        var cardHeight = _card.DesiredSize.Height;
        double left, top;
        if (bounds.Right + 16 + _card.Width < ActualWidth) { left = bounds.Right + 16; top = bounds.Top; }
        else if (bounds.Bottom + 16 + cardHeight < ActualHeight) { left = bounds.Left; top = bounds.Bottom + 16; }
        else if (bounds.Left - 16 - _card.Width > 0) { left = bounds.Left - 16 - _card.Width; top = bounds.Top; }
        else { left = bounds.Left; top = bounds.Top - 16 - cardHeight; }
        left = Math.Clamp(left, 12, Math.Max(12, ActualWidth - _card.Width - 12));
        top = Math.Clamp(top, 12, Math.Max(12, ActualHeight - cardHeight - 12));
        _card.Margin = new Thickness(left, top, 0, 0);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.Right or Key.PageDown: Go(_index + 1); break;
            case Key.Left or Key.PageUp: Go(_index - 1); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Close() => _closed();
}
