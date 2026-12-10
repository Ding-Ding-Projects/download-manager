using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace DownloadManager.App.Theme;

/// <summary>
/// Wires the caption buttons drawn inside each frameless window and keeps a maximized
/// window inside the visible screen area.
/// </summary>
public static class WindowFrame
{
    public static void Attach(Window window)
    {
        window.CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(window)));
        window.CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(window)));
        window.CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) =>
        {
            if (window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(window);
            else SystemCommands.MaximizeWindow(window);
        }));
        window.StateChanged += (_, _) => FitToScreen(window);
        window.Loaded += (_, _) =>
        {
            FitToScreen(window);
            if (window.Content is UIElement content) Motion.Entrance(content, 0, 12);
        };
    }

    private static void FitToScreen(Window window)
    {
        if (window.Content is FrameworkElement content)
            content.Margin = window.WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
    }

    public static Color ParseColor(string? hex, Color fallback)
    {
        try
        {
            return hex is null ? fallback : (Color)ColorConverter.ConvertFromString(hex);
        }
        catch (FormatException)
        {
            return fallback;
        }
    }

    /// <summary>Replaces the accent brushes for every surface that references them dynamically.</summary>
    public static void ApplyAccent(string? hex)
    {
        var color = ParseColor(hex, Color.FromRgb(0x2D, 0xD4, 0xBF));
        var resources = Application.Current.Resources;
        resources["AccentColor"] = color;
        resources["AccentBrush"] = Frozen(color);
        resources["AccentSoftBrush"] = Frozen(Color.FromArgb(0x26, color.R, color.G, color.B));
        var luminance = (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255;
        resources["OnAccentBrush"] = Frozen(luminance > 0.55 ? Color.FromRgb(0x04, 0x14, 0x1C) : Colors.White);
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
