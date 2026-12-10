using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using DownloadManager.App.Theme;
using DownloadManager.Core.Machines;

namespace DownloadManager.App.Machines;

/// <summary>Adds or edits one download machine.</summary>
public partial class MachineEditDialog : Window
{
    private static readonly MachineKind[] Kinds = Enum.GetValues<MachineKind>();
    private static readonly string[] Countries =
    [
        "Canada", "United_States", "United_Kingdom", "Germany", "Netherlands", "France", "Switzerland", "Sweden",
        "Japan", "Hong_Kong", "Singapore", "Australia"
    ];
    private readonly DownloadMachine? _original;

    public MachineEditDialog(DownloadMachine? machine)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _original = machine;
        KindBox.ItemsSource = Kinds.Select(kind => new DownloadMachine { Kind = kind }.KindLabel).ToArray();
        CountryBox.ItemsSource = Countries;
        var current = machine ?? new DownloadMachine();
        HeadingText.Text = machine is null ? "Add a download machine" : $"Edit {machine.Name}";
        NameBox.Text = machine?.Name ?? string.Empty;
        KindBox.SelectedIndex = Array.IndexOf(Kinds, current.Kind);
        AddressBox.Text = current.Address;
        TokenBox.Password = current.AccessToken;
        VpnSwitch.IsChecked = current.UseNordVpn;
        CountryBox.Text = string.IsNullOrWhiteSpace(current.NordVpnCountry) ? "Canada" : current.NordVpnCountry;
        UpdateVpnPanel();
    }

    public DownloadMachine? Result { get; private set; }

    private MachineKind SelectedKind => KindBox.SelectedIndex >= 0 ? Kinds[KindBox.SelectedIndex] : MachineKind.DockerImage;
    private string Token => ShowTokenToggle.IsChecked == true ? TokenTextBox.Text : TokenBox.Password;

    private void KindBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateVpnPanel();

    private void UpdateVpnPanel()
    {
        if (VpnPanel is null) return;
        VpnPanel.Visibility = new DownloadMachine { Kind = SelectedKind }.SupportsNordVpn ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowToken_Changed(object sender, RoutedEventArgs e)
    {
        if (ShowTokenToggle.IsChecked == true)
        {
            TokenTextBox.Text = TokenBox.Password;
            TokenTextBox.Visibility = Visibility.Visible;
            TokenBox.Visibility = Visibility.Collapsed;
        }
        else
        {
            TokenBox.Password = TokenTextBox.Text;
            TokenBox.Visibility = Visibility.Visible;
            TokenTextBox.Visibility = Visibility.Collapsed;
        }
    }

    private DownloadMachine? Build()
    {
        ValidationText.Text = string.Empty;
        var address = AddressBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(NameBox.Text)) { ValidationText.Text = "Give the machine a name."; return null; }
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            ValidationText.Text = "Enter the agent address as http://host:port or https://host:port.";
            return null;
        }
        if (Token.Trim().Length < 16) { ValidationText.Text = "Enter the access token printed by the agent's install script."; return null; }
        var kind = SelectedKind;
        var vpn = new DownloadMachine { Kind = kind }.SupportsNordVpn && VpnSwitch.IsChecked == true;
        if (vpn && string.IsNullOrWhiteSpace(CountryBox.Text)) { ValidationText.Text = "Choose a NordVPN country."; return null; }
        return (_original ?? new DownloadMachine()) with
        {
            Name = NameBox.Text.Trim(),
            Kind = kind,
            Address = address,
            AccessToken = Token.Trim(),
            UseNordVpn = vpn,
            NordVpnCountry = vpn ? CountryBox.Text.Trim() : string.Empty
        };
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (Build() is not { } machine) return;
        TestResultText.Text = "Checking…";
        try
        {
            var status = await new MachineClient(machine).GetStatusAsync(CancellationToken.None);
            var vpn = !machine.UseNordVpn ? string.Empty
                : !status.NordVpnInstalled ? " · NordVPN is not installed there"
                : status.NordVpnConnected ? $" · NordVPN connected ({status.NordVpnCountry})" : " · NordVPN ready";
            TestResultText.Text = $"Connected to {status.Name} · {status.OperatingSystem}{vpn}";
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or InvalidDataException or System.Text.Json.JsonException)
        {
            TestResultText.Text = exception is TaskCanceledException ? "The machine did not answer within 10 seconds." : exception.Message;
            Motion.Shake(TestResultText);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Build() is not { } machine) return;
        Result = machine;
        DialogResult = true;
    }
}
