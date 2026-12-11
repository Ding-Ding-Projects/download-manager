using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DownloadManager.App.Theme;

/// <summary>
/// Central switch for every animation in the application. Motion runs only when the user
/// setting allows it and Windows reports that client-area animation is enabled.
/// </summary>
public static class Motion
{
    private static bool _userEnabled = true;
    private static bool _listening;
    private static bool _lowStimulation;

    public static event EventHandler? Changed;

    public static bool UserEnabled => _userEnabled;
    public static bool Enabled => _userEnabled && !_lowStimulation && SystemParameters.ClientAreaAnimation;

    /// <summary>Low stimulation mode stops motion without changing the user's own animation setting.</summary>
    public static void SetLowStimulation(bool on)
    {
        if (_lowStimulation == on) return;
        _lowStimulation = on;
        Apply();
    }

    public static void Initialize(bool userEnabled)
    {
        _userEnabled = userEnabled;
        if (!_listening)
        {
            SystemParameters.StaticPropertyChanged += SystemParameters_StaticPropertyChanged;
            _listening = true;
        }
        Apply();
    }

    public static void SetUserEnabled(bool enabled)
    {
        if (_userEnabled == enabled) return;
        _userEnabled = enabled;
        Apply();
    }

    private static void SystemParameters_StaticPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation)) Apply();
    }

    private static void Apply()
    {
        if (Application.Current is { } app)
            app.Resources["MotionVisibility"] = Enabled ? Visibility.Visible : Visibility.Collapsed;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static IEasingFunction EaseOut => new CubicEase { EasingMode = EasingMode.EaseOut };

    /// <summary>Fades an element in while it rises into place.</summary>
    public static void Entrance(UIElement element, int delayMilliseconds = 0, double offsetY = 18)
    {
        if (!Enabled)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = 1;
            return;
        }

        var shift = new TranslateTransform(0, offsetY);
        element.RenderTransform = shift;
        element.Opacity = 0;
        var begin = TimeSpan.FromMilliseconds(delayMilliseconds);
        element.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { BeginTime = begin, EasingFunction = EaseOut });
        shift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(offsetY, 0, TimeSpan.FromMilliseconds(460)) { BeginTime = begin, EasingFunction = EaseOut });
    }

    /// <summary>Staggers the entrance of several elements.</summary>
    public static void Cascade(params UIElement[] elements)
    {
        for (var index = 0; index < elements.Length; index++)
            Entrance(elements[index], index * 70);
    }

    /// <summary>A short horizontal shake for an element that needs attention.</summary>
    public static void Shake(UIElement element)
    {
        if (!Enabled) return;
        var shift = new TranslateTransform();
        element.RenderTransform = shift;
        var frames = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(460) };
        double[] offsets = [0, -12, 10, -7, 5, -2, 0];
        for (var index = 0; index < offsets.Length; index++)
            frames.KeyFrames.Add(new EasingDoubleKeyFrame(offsets[index],
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(index * 460.0 / (offsets.Length - 1)))));
        shift.BeginAnimation(TranslateTransform.XProperty, frames);
    }

    /// <summary>Scales an element up from small with a gentle overshoot.</summary>
    public static void Pop(UIElement element, int delayMilliseconds = 0)
    {
        if (!Enabled)
        {
            element.Opacity = 1;
            return;
        }
        var scale = new ScaleTransform(0.4, 0.4);
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        element.RenderTransform = scale;
        var begin = TimeSpan.FromMilliseconds(delayMilliseconds);
        var grow = new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(520))
        {
            BeginTime = begin,
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 }
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        element.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { BeginTime = begin });
    }

    /// <summary>An expanding ring that fades out, used for completion and pulse signals.</summary>
    public static void Ripple(UIElement ring, double to = 2.2, int durationMilliseconds = 900, bool forever = false)
    {
        if (!Enabled)
        {
            ring.BeginAnimation(UIElement.OpacityProperty, null);
            ring.Opacity = 0;
            return;
        }
        var scale = new ScaleTransform(1, 1);
        ring.RenderTransformOrigin = new Point(0.5, 0.5);
        ring.RenderTransform = scale;
        var duration = TimeSpan.FromMilliseconds(durationMilliseconds);
        var repeat = forever ? RepeatBehavior.Forever : new RepeatBehavior(1);
        var grow = new DoubleAnimation(1, to, duration) { EasingFunction = EaseOut, RepeatBehavior = repeat };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        ring.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0.9, 0, duration) { EasingFunction = EaseOut, RepeatBehavior = repeat });
    }

    /// <summary>Fades an element out and collapses it when the fade ends.</summary>
    public static void FadeOut(UIElement element, Action? completed = null)
    {
        if (!Enabled)
        {
            element.Visibility = Visibility.Collapsed;
            completed?.Invoke();
            return;
        }
        var fade = new DoubleAnimation(element.Opacity, 0, TimeSpan.FromMilliseconds(220));
        fade.Completed += (_, _) =>
        {
            element.Visibility = Visibility.Collapsed;
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = 1;
            completed?.Invoke();
        };
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
