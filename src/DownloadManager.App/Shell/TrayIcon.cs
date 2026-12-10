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
        menu.Items.Add("Open Download Manager", null, (_, _) => open());
        menu.Items.Add("Add link…", null, (_, _) => addLink());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Pause all", null, (_, _) => pauseAll());
        menu.Items.Add("Resume all", null, (_, _) => resumeAll());
        _brotherItem = new ToolStripMenuItem("Brother Mode", null, (_, _) => toggleBrother());
        menu.Items.Add(_brotherItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => exit());
        menu.Opening += (_, _) => _brotherItem.Checked = _brotherEnabled();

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
        _icon.BalloonTipClicked += (_, _) => open();
    }

    public void Notify(string title, string text) => _icon.ShowBalloonTip(4000, title, text, ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
