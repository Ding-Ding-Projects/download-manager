using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Celebrate;

/// <summary>
/// The full-screen moment for an installation success or an installation failure: a confetti burst and a
/// drawing check ring for success, a red shockwave and a shaking card for failure. With animations off (the
/// app's Motion switch or Windows' reduced-motion setting) the same card simply appears, with nothing moving.
/// </summary>
public partial class CelebrationWindow : Window
{
    private static readonly Color[] Confetti =
    [
        Color.FromRgb(0x2D, 0xD4, 0xBF), Color.FromRgb(0x38, 0xBD, 0xF8), Color.FromRgb(0xF5, 0x9E, 0x0B),
        Color.FromRgb(0xFB, 0x71, 0x85), Color.FromRgb(0x4A, 0xDE, 0x80), Color.FromRgb(0xA7, 0x8B, 0xFA)
    ];

    private readonly bool _success;
    private readonly System.Windows.Threading.DispatcherTimer _autoClose;

    private CelebrationWindow(bool success, string title, string detail)
    {
        InitializeComponent();
        _success = success;
        var accent = success ? Color.FromRgb(0x4A, 0xDE, 0x80) : Color.FromRgb(0xFB, 0x71, 0x85);
        Ring.Stroke = new SolidColorBrush(accent);
        Shockwave.Stroke = new SolidColorBrush(accent);
        Glyph.Foreground = new SolidColorBrush(accent);
        Glyph.Text = success ? "" : "";
        TitleText.Text = title;
        DetailText.Text = detail;
        // A success clears itself; a failure stays until the user has seen it.
        _autoClose = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(success ? 4.5 : 30) };
        _autoClose.Tick += (_, _) => Finish();
        Loaded += (_, _) => Play();
    }

    /// <summary>Shows the success moment, for example after the app was installed or updated.</summary>
    public static void Success(string title, string detail) => new CelebrationWindow(true, title, detail).Show();

    /// <summary>Shows the failure moment for an installation that did not complete.</summary>
    public static void Failure(string title, string detail) => new CelebrationWindow(false, title, detail).Show();

    private void Play()
    {
        _autoClose.Start();
        if (!Motion.Enabled)
        {
            Scrim.Opacity = 1;
            Card.Opacity = 1;
            CardScale.ScaleX = CardScale.ScaleY = 1;
            return;
        }
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Scrim.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        Card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { BeginTime = TimeSpan.FromMilliseconds(120) });
        var pop = new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(620)) { EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 4 }, BeginTime = TimeSpan.FromMilliseconds(120) };
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        Shockwave.BeginAnimation(OpacityProperty, new DoubleAnimation(0.9, 0, TimeSpan.FromMilliseconds(900)) { EasingFunction = ease });
        var grow = new DoubleAnimation(1, _success ? 40 : 55, TimeSpan.FromMilliseconds(900)) { EasingFunction = ease };
        ShockScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        ShockScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);

        // The ring draws itself round like a stroke being traced.
        var circumference = Math.PI * 152 / Ring.StrokeThickness;
        Ring.StrokeDashArray = [circumference, circumference];
        Ring.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(circumference, 0, TimeSpan.FromMilliseconds(700)) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(200) });

        if (_success) BurstConfetti();
        else Shake();
    }

    private void BurstConfetti()
    {
        var random = new Random();
        var centre = new Point(ActualWidth / 2, ActualHeight / 2);
        for (var index = 0; index < 140; index++)
        {
            var piece = new Rectangle
            {
                Width = random.Next(6, 14),
                Height = random.Next(10, 22),
                RadiusX = 2,
                RadiusY = 2,
                Fill = new SolidColorBrush(Confetti[random.Next(Confetti.Length)]),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new RotateTransform(random.Next(360))
            };
            Canvas.SetLeft(piece, centre.X);
            Canvas.SetTop(piece, centre.Y);
            Particles.Children.Add(piece);
            var angle = random.NextDouble() * Math.PI * 2;
            var speed = 300 + random.NextDouble() * 520;
            var duration = TimeSpan.FromMilliseconds(1400 + random.Next(900));
            var targetX = centre.X + Math.Cos(angle) * speed;
            var targetY = centre.Y + Math.Sin(angle) * speed * 0.7 + 380; // gravity pulls everything down
            piece.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(centre.X, targetX, duration) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            piece.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(centre.Y, targetY, duration) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } });
            piece.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, duration) { BeginTime = TimeSpan.FromMilliseconds(300) });
            ((RotateTransform)piece.RenderTransform).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, random.Next(-720, 720), duration));
        }
    }

    private void Shake()
    {
        var shake = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(380) };
        double[] offsets = [0, -28, 24, -18, 12, -6, 0];
        for (var index = 0; index < offsets.Length; index++)
            shake.KeyFrames.Add(new EasingDoubleKeyFrame(offsets[index], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(index * 70))));
        CardShift.BeginAnimation(TranslateTransform.XProperty, shake);
        // A red flash across the whole screen.
        var flash = new ColorAnimation(Color.FromArgb(0xE6, 0x4C, 0x0B, 0x16), Color.FromArgb(0xE6, 0x06, 0x0A, 0x10), TimeSpan.FromMilliseconds(900));
        var brush = new SolidColorBrush(Color.FromArgb(0xE6, 0x4C, 0x0B, 0x16));
        Scrim.Fill = brush;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, flash);
    }

    private void Finish()
    {
        _autoClose.Stop();
        if (!Motion.Enabled)
        {
            Close();
            return;
        }
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260));
        fade.Completed += (_, _) => Close();
        Root.BeginAnimation(OpacityProperty, fade);
    }

    private void Window_MouseDown(object sender, MouseButtonEventArgs e) => Finish();

    private void Window_KeyDown(object sender, KeyEventArgs e) => Finish();
}
