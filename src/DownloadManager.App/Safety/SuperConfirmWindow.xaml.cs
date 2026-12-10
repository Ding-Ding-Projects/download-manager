using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Safety;

/// <summary>
/// The gate in front of every destructive action: two keys that are turned separately unlock a slider, and only a
/// slide to the very end authorizes the action. Emergency exit and Esc cancel at any point. The window opens beside
/// the control that asked for it and gives focus back to that control when it closes.
/// </summary>
public partial class SuperConfirmWindow : Window
{
    private readonly FrameworkElement? _origin;
    private bool _authorized;

    private SuperConfirmWindow(FrameworkElement? origin, string action, string affected, string undo)
    {
        InitializeComponent();
        _origin = origin;
        ActionText.Text = action;
        AffectedText.Text = affected;
        UndoText.Text = undo;
        AutomationProperties_Name(action);
        Loaded += (_, _) =>
        {
            Place();
            if (Motion.Enabled) Motion.Entrance((UIElement)Content, 0, 14);
            KeyOne.Focus();
        };
        Closed += (_, _) => _origin?.Focus();
    }

    private void AutomationProperties_Name(string action) =>
        System.Windows.Automation.AutomationProperties.SetName(this, "Confirm: " + action);

    /// <summary>Shows the gate; true only when both keys were turned and the slider reached the end.</summary>
    public static bool Ask(FrameworkElement? origin, string action, string affected, string undo)
    {
        var owner = origin is null ? Application.Current.MainWindow : Window.GetWindow(origin) ?? Application.Current.MainWindow;
        var window = new SuperConfirmWindow(origin, action, affected, undo) { Owner = owner };
        return window.ShowDialog() == true;
    }

    private void Place()
    {
        if (Owner is null) return;
        var area = SystemParameters.WorkArea;
        double left, top;
        if (_origin is { IsVisible: true })
        {
            var corner = _origin.PointToScreen(new Point(0, _origin.ActualHeight));
            var source = PresentationSource.FromVisual(_origin);
            if (source?.CompositionTarget is { } target) corner = target.TransformFromDevice.Transform(corner);
            left = corner.X;
            top = corner.Y + 6;
        }
        else
        {
            left = Owner.Left + (Owner.ActualWidth - ActualWidth) / 2;
            top = Owner.Top + (Owner.ActualHeight - ActualHeight) / 2;
        }
        Left = Math.Clamp(left, area.Left, Math.Max(area.Left, area.Right - ActualWidth));
        Top = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - ActualHeight));
    }

    private void Key_Changed(object sender, RoutedEventArgs e)
    {
        KeyOneText.Text = KeyOne.IsChecked == true ? "Key 1: turned" : "Key 1: off";
        KeyTwoText.Text = KeyTwo.IsChecked == true ? "Key 2: turned" : "Key 2: off";
        KeyOneGlyph.Text = KeyOne.IsChecked == true ? "" : "";
        KeyTwoGlyph.Text = KeyTwo.IsChecked == true ? "" : "";
        var both = KeyOne.IsChecked == true && KeyTwo.IsChecked == true;
        ConfirmSlider.IsEnabled = both;
        if (!both) ConfirmSlider.Value = 0;
        SlideText.Text = both ? "Slide all the way to the right to confirm." : "The slider unlocks when both keys are turned.";
        if (both && Motion.Enabled) Motion.Ripple(DoneRing, 1.6, 600);
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        SlideTrack.Value = e.NewValue;
        Glow.Opacity = Motion.Enabled ? e.NewValue / 100 * 0.22 : 0;
        if (Motion.Enabled && e.NewValue > 0 && Content is FrameworkElement panel)
            panel.RenderTransform = new System.Windows.Media.TranslateTransform((e.NewValue % 10 < 5 ? 1 : -1) * e.NewValue / 100 * 1.5, 0);
        if (ConfirmSlider.IsEnabled && e.NewValue >= ConfirmSlider.Maximum) Authorize();
        else if (e.NewValue > 0) SlideText.Text = $"{e.NewValue:0}% — keep going to the end, or let go to cancel the slide.";
    }

    private void Slider_Released(object sender, MouseButtonEventArgs e) => Dispatcher.BeginInvoke(SnapBack, DispatcherPriority.Input);

    private void Slider_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Down or Key.Home) SnapBack();
    }

    private void SnapBack()
    {
        if (_authorized || ConfirmSlider.Value >= ConfirmSlider.Maximum) return;
        if (ConfirmSlider.Value > 0)
        {
            // A slide that stops short does not count; it springs back.
            ConfirmSlider.Value = 0;
            SlideText.Text = "The slide stopped short, so nothing happened. Slide all the way to confirm.";
        }
    }

    private void Authorize()
    {
        if (_authorized) return;
        _authorized = true;
        ConfirmSlider.IsEnabled = false;
        KeyOne.IsEnabled = KeyTwo.IsEnabled = false;
        SlideText.Text = "Confirmed.";
        if (Content is FrameworkElement panel) panel.RenderTransform = null;
        if (!Motion.Enabled)
        {
            DialogResult = true;
            return;
        }
        Glow.Opacity = 0.35;
        Motion.Ripple(DoneRing, 3, 700);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            DialogResult = true;
        };
        timer.Start();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        if (!_authorized) DialogResult = false;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_authorized)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }
}
