using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DownloadManager.App.Theme;

/// <summary>
/// Filters every context menu with the search box in its template: items whose header, shortcut or any submenu
/// item matches stay; separators hide while a search is active. Down moves to the first match, Escape clears.
/// </summary>
public static class MenuSearch
{
    private static readonly DependencyProperty HookedProperty =
        DependencyProperty.RegisterAttached("Hooked", typeof(bool), typeof(MenuSearch), new PropertyMetadata(false));

    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(OnOpened));

    private static void OnOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu || menu.Template?.FindName("PART_MenuSearch", menu) is not TextBox box) return;
        if (!(bool)menu.GetValue(HookedProperty))
        {
            menu.SetValue(HookedProperty, true);
            box.TextChanged += (_, _) => Apply(menu, box.Text);
            box.PreviewKeyDown += (_, args) =>
            {
                if (args.Key == Key.Down && FirstVisible(menu) is { } first)
                {
                    first.Focus();
                    args.Handled = true;
                }
                else if (args.Key == Key.Escape && box.Text.Length > 0)
                {
                    box.Clear();
                    args.Handled = true;
                }
            };
            menu.Closed += (_, _) => box.Clear();
        }
        box.Clear();
        Apply(menu, string.Empty);
    }

    private static MenuItem? FirstVisible(ItemsControl menu) =>
        menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Visibility == Visibility.Visible && item.IsEnabled);

    private static void Apply(ContextMenu menu, string query)
    {
        var search = SearchMatcher.Create(query, false);
        var any = Filter(menu, search, query.Length > 0);
        if (menu.Template?.FindName("PART_MenuEmpty", menu) is FrameworkElement empty)
            empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Returns whether any item stays visible.</summary>
    private static bool Filter(ItemsControl parent, SearchMatcher search, bool searching)
    {
        var any = false;
        foreach (var child in parent.Items)
        {
            switch (child)
            {
                case Separator separator:
                    separator.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
                    break;
                case MenuItem item:
                    var selfMatch = search.Matches(item.Header as string, item.InputGestureText);
                    bool visible;
                    if (item.HasItems)
                    {
                        // A matching submenu title keeps all its entries; otherwise only matching entries stay.
                        var childMatch = Filter(item, selfMatch ? SearchMatcher.Everything : search, searching && !selfMatch);
                        visible = selfMatch || childMatch;
                    }
                    else visible = selfMatch;
                    item.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                    any |= visible;
                    break;
            }
        }
        return any;
    }
}
