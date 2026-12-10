using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace DownloadManager.App.RegexTools;

/// <summary>
/// Adds the regex builder beside a search field's regex switch: set <c>RegexBuilder.Field</c> on the switch to the
/// search box. A builder button appears right after the switch and opens the builder anchored under that field.
/// Each field has its own builder, pattern history and saved patterns.
/// </summary>
public static class RegexBuilder
{
    public static readonly DependencyProperty FieldProperty = DependencyProperty.RegisterAttached(
        "Field", typeof(TextBox), typeof(RegexBuilder), new PropertyMetadata(null, FieldChanged));

    public static TextBox? GetField(DependencyObject element) => (TextBox?)element.GetValue(FieldProperty);

    public static void SetField(DependencyObject element, TextBox? value) => element.SetValue(FieldProperty, value);

    private static void FieldChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not ToggleButton toggle || e.NewValue is not TextBox field) return;
        if (toggle.IsLoaded) Attach(toggle, field);
        else toggle.Loaded += Loaded;

        void Loaded(object sender, RoutedEventArgs args)
        {
            toggle.Loaded -= Loaded;
            Attach(toggle, field);
        }
    }

    private static void Attach(ToggleButton toggle, TextBox field)
    {
        if (toggle.Tag is RegexBuilderBinding) return;
        if (VisualTreeHelper.GetParent(toggle) is not Panel parent) return;
        var index = parent.Children.IndexOf(toggle);
        var host = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = toggle.VerticalAlignment, HorizontalAlignment = toggle.HorizontalAlignment };
        foreach (var property in new[] { Grid.ColumnProperty, Grid.RowProperty, Grid.ColumnSpanProperty, Grid.RowSpanProperty, DockPanel.DockProperty })
            host.SetValue(property, toggle.GetValue(property));
        host.Margin = toggle.Margin;
        toggle.Margin = new Thickness(0);
        parent.Children.RemoveAt(index);
        var button = new Button
        {
            Content = "",
            Style = (Style)Application.Current.FindResource("CaptionButton"),
            Focusable = true,
            Width = 28,
            Height = 28,
            FontSize = 12,
            Margin = new Thickness(2, 0, 0, 0),
            ToolTip = "Open the regex builder for this search (Alt+R)"
        };
        System.Windows.Automation.AutomationProperties.SetName(button, "Open the regex builder for this search");
        host.Children.Add(toggle);
        host.Children.Add(button);
        parent.Children.Insert(index, host);
        var binding = new RegexBuilderBinding(field, toggle, button);
        toggle.Tag = binding;
        button.Click += (_, _) => binding.Open();
        field.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == System.Windows.Input.Key.System && args.SystemKey == System.Windows.Input.Key.R)
            {
                binding.Open();
                args.Handled = true;
            }
        };
        toggle.ToolTip ??= "Use a regular expression";
    }
}

/// <summary>One search field, its regex switch and its builder popup.</summary>
internal sealed class RegexBuilderBinding
{
    private readonly ToggleButton _toggle;
    private readonly Button _button;
    private Popup? _popup;
    private RegexBuilderPanel? _panel;

    public RegexBuilderBinding(TextBox field, ToggleButton toggle, Button button)
    {
        Field = field;
        _toggle = toggle;
        _button = button;
        var window = Window.GetWindow(field);
        Key = (window?.GetType().Name ?? "window") + "/" + (string.IsNullOrEmpty(field.Name) ? toggle.Name : field.Name);
    }

    public TextBox Field { get; }

    /// <summary>Identifies the field for its own history and saved patterns.</summary>
    public string Key { get; }

    public void Open()
    {
        if (_popup is null)
        {
            _panel = new RegexBuilderPanel(this);
            _popup = new Popup
            {
                Child = _panel,
                PlacementTarget = Field,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 6,
                StaysOpen = false,
                AllowsTransparency = true,
                PopupAnimation = Theme.Motion.Enabled ? PopupAnimation.Fade : PopupAnimation.None
            };
            _popup.Closed += (_, _) => RegexHistoryStore.Instance.Remember(Key, Field.Text);
        }
        else _panel!.Load();
        if (_toggle.IsChecked != true && Field.Text.Length > 0) _toggle.IsChecked = true;
        _popup.IsOpen = true;
        _panel!.Dispatcher.BeginInvoke(_panel.FocusPattern, System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>Writes the pattern into the field; the field's own search runs as usual.</summary>
    public void Apply(string pattern)
    {
        if (_toggle.IsChecked != true) _toggle.IsChecked = true;
        Field.Text = pattern;
    }

    public void Close(bool plainText)
    {
        if (plainText) _toggle.IsChecked = false;
        if (_popup is not null) _popup.IsOpen = false;
        Field.Focus();
        Field.CaretIndex = Field.Text.Length;
    }
}
