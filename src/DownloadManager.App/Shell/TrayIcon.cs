using System.Drawing;
using System.Windows.Forms;

namespace DownloadManager.App.Shell;

/// <summary>The notification-area icon that keeps the app reachable while its window is hidden.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _brotherItem;
    private readonly Func<bool> _brotherEnabled;

    public TrayIcon(Action open, Action addLink, Action pauseAll, Action resumeAll, Action toggleBrother,
        Func<bool> brotherEnabled, Action exit)
    {
        _brotherEnabled = brotherEnabled;
        var menu = new ContextMenuStrip();
        // Like every menu in the app, the tray menu starts with a search box that filters its items.
        var search = new ToolStripTextBox { AutoSize = false, Width = 200, ToolTipText = "Search this menu" };
        search.TextBox.PlaceholderText = "Search";
        search.TextChanged += (_, _) => FilterMenu(menu, search);
        search.KeyDown += (_, args) =>
        {
            if (args.KeyCode == Keys.Enter && menu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(item => item.Visible) is { } first)
            {
                menu.Close();
                first.PerformClick();
                args.SuppressKeyPress = true;
            }
        };
        menu.Items.Add(search);
        menu.Items.Add("Open Download Manager", null, (_, _) => open());
        menu.Items.Add("Add link…", null, (_, _) => addLink());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Pause all", null, (_, _) => pauseAll());
        menu.Items.Add("Resume all", null, (_, _) => resumeAll());
        _brotherItem = new ToolStripMenuItem("Brother Mode", null, (_, _) => toggleBrother());
        menu.Items.Add(_brotherItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => exit());
        menu.Opening += (_, _) =>
        {
            _brotherItem.Checked = _brotherEnabled();
            search.Text = string.Empty;
        };
        menu.Opened += (_, _) => search.Focus();

        Icon? appIcon = null;
        try
        {
            if (Environment.ProcessPath is { } path) appIcon = Icon.ExtractAssociatedIcon(path);
        }
        catch (ArgumentException)
        {
        }

        _icon = new NotifyIcon
        {
            Icon = appIcon ?? SystemIcons.Application,
            Text = "Download Manager",
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.DoubleClick += (_, _) => open();
        _icon.MouseClick += (_, args) =>
        {
            if (args.Button == MouseButtons.Left) open();
        };
        _icon.BalloonTipClicked += (_, _) => open();
    }

    private static void FilterMenu(ContextMenuStrip menu, ToolStripTextBox search)
    {
        var query = search.Text.Trim();
        foreach (ToolStripItem item in menu.Items)
        {
            if (item == search) continue;
            item.Visible = item is ToolStripSeparator
                ? query.Length == 0
                : query.Length == 0 || item.Text?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
        }
    }

    public void Notify(string title, string text) => _icon.ShowBalloonTip(4000, title, text, ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
