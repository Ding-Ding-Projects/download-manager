using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DownloadManager.App.Theme;

/// <summary>
/// A small ⓘ button beside a heading that opens a short explanation anchored to it. It works with the mouse, the keyboard
/// (Enter or Space opens it, Esc closes it) and screen readers, which hear the full explanation as the button's help text.
/// </summary>
public static class InfoTip
{
    public static void AddBeside(TextBlock heading, string title, IReadOnlyList<(string Label, string Text)> lines)
    {
        if (VisualTreeHelper.GetParent(heading) is not Panel parent || heading.Tag is "info") return;
        heading.Tag = "info";
        var index = parent.Children.IndexOf(heading);
        var host = new StackPanel { Orientation = Orientation.Horizontal, Margin = heading.Margin, VerticalAlignment = heading.VerticalAlignment, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var property in new[] { Grid.ColumnProperty, Grid.RowProperty, Grid.ColumnSpanProperty })
            host.SetValue(property, heading.GetValue(property));
        heading.Margin = new Thickness(0);
        parent.Children.RemoveAt(index);
        var button = new Button
        {
            Content = "",
            Style = (Style)Application.Current.FindResource("CaptionButton"),
            Focusable = true,
            Width = 24,
            Height = 22,
            FontSize = 11,
            Margin = new Thickness(6, -3, 0, 0),
            ToolTip = $"What {title} does"
        };
        var help = string.Join(" ", lines.Select(line => $"{line.Label}: {line.Text}"));
        System.Windows.Automation.AutomationProperties.SetName(button, $"About {title}");
        System.Windows.Automation.AutomationProperties.SetHelpText(button, help);
        host.Children.Add(heading);
        host.Children.Add(button);
        parent.Children.Insert(index, host);

        var body = new StackPanel { MaxWidth = 380 };
        body.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 0, 0, 6) });
        foreach (var (label, text) in lines)
        {
            var line = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
            line.Inlines.Add(new System.Windows.Documents.Run(label + ": ") { FontWeight = FontWeights.SemiBold });
            line.Inlines.Add(new System.Windows.Documents.Run(text));
            body.Children.Add(line);
        }
        var popup = new Popup
        {
            PlacementTarget = button,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new Border
            {
                Style = (Style)Application.Current.FindResource("GlassPanel"),
                Background = (Brush)Application.Current.FindResource("PopupBrush"),
                Padding = new Thickness(14),
                Child = body
            }
        };
        popup.Child.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            popup.IsOpen = false;
            button.Focus();
            e.Handled = true;
        };
        button.Click += (_, _) =>
        {
            popup.IsOpen = !popup.IsOpen;
            if (popup.IsOpen && Motion.Enabled) Motion.Entrance(popup.Child, 0, 8);
        };
    }
}
