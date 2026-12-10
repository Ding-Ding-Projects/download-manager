using System.IO;
using System.Net.Http;
using System.Collections.ObjectModel;
using System.Windows;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.Downloads;
using DownloadManager.Core.Machines;

namespace DownloadManager.App.Machines;

/// <summary>Lists, tests, adds, edits and removes download machines.</summary>
public partial class MachinesWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly ObservableCollection<MachineRow> _rows = [];

    public MachinesWindow(SettingsStore settings)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        MachineList.ItemsSource = _rows;
        Reload();
        Loaded += async (_, _) =>
        {
            foreach (var row in _rows.ToArray()) await TestAsync(row);
        };
    }

    private void Reload()
    {
        _rows.Clear();
        foreach (var machine in _settings.Current.Machines) _rows.Add(new MachineRow(machine));
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ApplySearch();
    }

    private void Save(IReadOnlyList<DownloadMachine> machines)
    {
        _settings.Save(_settings.Current with { Machines = machines });
        Reload();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new MachineEditDialog(null) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        Save([.. _settings.Current.Machines, dialog.Result]);
        if (_rows.LastOrDefault() is { } row) _ = TestAsync(row);
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: MachineRow row }) return;
        var dialog = new MachineEditDialog(row.Machine) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        Save(_settings.Current.Machines.Select(machine => machine.Id == row.Machine.Id ? dialog.Result : machine).ToArray());
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: MachineRow row }) return;
        Save(_settings.Current.Machines.Where(machine => machine.Id != row.Machine.Id).ToArray());
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: MachineRow row }) await TestAsync(row);
    }

    private static async Task TestAsync(MachineRow row)
    {
        row.Status = "Checking…";
        try
        {
            var status = await new MachineClient(row.Machine).GetStatusAsync(CancellationToken.None);
            row.Online = true;
            row.Status = status.ActiveJobs > 0 ? $"Busy · {status.ActiveJobs} running" : "Online";
            row.Detail = $"{status.OperatingSystem} · {GrabbedFree(status.FreeBytes)} free · agent {status.AgentVersion}";
            if (row.Machine.SupportsNordVpn && row.Machine.UseNordVpn)
                row.Vpn = !status.NordVpnInstalled ? "NordVPN not installed"
                    : status.NordVpnConnected ? $"NordVPN · {status.NordVpnCountry}" : $"NordVPN · {row.Machine.NordVpnCountry} (connects when needed)";
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or InvalidDataException or System.Text.Json.JsonException)
        {
            row.Online = false;
            row.Status = "Offline";
            row.Detail = exception is TaskCanceledException ? "The machine did not answer within 10 seconds." : exception.Message;
        }
    }

    private static string GrabbedFree(long bytes) => DownloadManager.Core.LinkGrabber.GrabbedLink.FormatBytes(bytes);

    private void Search_Changed(object sender, RoutedEventArgs e) => ApplySearch();

    private void ApplySearch()
    {
        if (SearchBox is null || SearchRegexToggle is null) return;
        var search = SearchMatcher.Create(SearchBox.Text, SearchRegexToggle.IsChecked == true);
        foreach (var row in _rows) row.Visible = search.Matches(row.Name, row.KindLabel, row.Address, row.Status, row.Vpn);
    }
}
