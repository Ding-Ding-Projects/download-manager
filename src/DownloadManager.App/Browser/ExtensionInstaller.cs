using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace DownloadManager.App.Browser;

/// <summary>A browser the extension can be loaded into.</summary>
public sealed record BrowserTarget(string Name, string Executable, string ExtensionsPage, string NativeHostKey);

/// <summary>What a quick install did, for the dialog to show.</summary>
public sealed record ExtensionInstallResult(string ExtensionFolder, string ExtensionId, IReadOnlyList<string> RegisteredFor, BrowserTarget? Browser, string? Problem);

/// <summary>
/// Sets up the browser extension in one click: registers the native messaging host for Chrome and Edge with the
/// extension's ID, copies the extension to a folder that survives app updates, and opens the browser's extensions
/// page with that folder ready to load. Chrome on Windows does not install CRX files from outside the Web Store,
/// so loading the unpacked folder is the one step the user does.
/// </summary>
public static class ExtensionInstaller
{
    public const string HostName = "com.dingdingprojects.download_manager";

    public static string BundledExtension => Path.Combine(AppContext.BaseDirectory, "extension");
    public static string NativeHostExecutable => Path.Combine(AppContext.BaseDirectory, "native-host", "DownloadManager.NativeHost.exe");
    public static string InstalledExtension => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager", "BrowserExtension");

    private static readonly BrowserTarget[] Browsers =
    [
        new("Google Chrome", "chrome.exe", "chrome://extensions", @"Software\Google\Chrome\NativeMessagingHosts\" + HostName),
        new("Microsoft Edge", "msedge.exe", "edge://extensions", @"Software\Microsoft\Edge\NativeMessagingHosts\" + HostName),
        new("Brave", "brave.exe", "brave://extensions", @"Software\BraveSoftware\Brave-Browser\NativeMessagingHosts\" + HostName)
    ];

    /// <summary>The ID Chrome gives the extension: from its pinned public key, or null when the manifest has none.</summary>
    public static string? ExtensionId(string folder)
    {
        try
        {
            var idFile = Path.Combine(folder, "extension-id.txt");
            if (File.Exists(idFile) && File.ReadAllText(idFile).Trim() is { Length: 32 } stored && stored.All(c => c is >= 'a' and <= 'p')) return stored;
            var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
            if (manifest?["key"]?.GetValue<string>() is not { Length: > 0 } key) return null;
            var hash = SHA256.HashData(Convert.FromBase64String(key));
            return string.Concat(Convert.ToHexString(hash, 0, 16).ToLowerInvariant().Select(c => (char)('a' + Convert.ToInt32(c.ToString(), 16))));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    public static BrowserTarget? FindBrowser()
    {
        foreach (var browser in Browsers)
            if (ExecutablePath(browser.Executable) is not null) return browser;
        return null;
    }

    public static ExtensionInstallResult Install()
    {
        var source = BundledExtension;
        if (!Directory.Exists(source))
            return new ExtensionInstallResult(InstalledExtension, string.Empty, [], null,
                "This copy of the app does not include the browser extension. Install the app from a release to get it.");
        var id = ExtensionId(source);
        if (id is null)
            return new ExtensionInstallResult(InstalledExtension, string.Empty, [], null,
                "The bundled extension has no fixed ID, so native messaging cannot be registered. Install the app from a release build.");
        try
        {
            if (Directory.Exists(InstalledExtension)) Directory.Delete(InstalledExtension, recursive: true);
            CopyFolder(source, InstalledExtension);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ExtensionInstallResult(InstalledExtension, id, [], null, "Could not copy the extension: " + exception.Message);
        }

        var registered = new List<string>();
        string? problem = null;
        if (File.Exists(NativeHostExecutable))
        {
            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager", "NativeMessaging");
                Directory.CreateDirectory(folder);
                var manifestPath = Path.Combine(folder, HostName + ".json");
                var manifest = new JsonObject
                {
                    ["name"] = HostName,
                    ["description"] = "Download Manager browser handoff",
                    ["path"] = NativeHostExecutable,
                    ["type"] = "stdio",
                    ["allowed_origins"] = new JsonArray($"chrome-extension://{id}/")
                };
                File.WriteAllText(manifestPath, manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                foreach (var browser in Browsers)
                {
                    using var key = Registry.CurrentUser.CreateSubKey(browser.NativeHostKey);
                    key.SetValue(string.Empty, manifestPath);
                    registered.Add(browser.Name);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                problem = "The extension was copied, but native messaging could not be registered: " + exception.Message;
            }
        }
        else
        {
            problem = "The native messaging host is missing from this copy of the app, so downloads cannot be handed over yet.";
        }
        return new ExtensionInstallResult(InstalledExtension, id, registered, FindBrowser(), problem);
    }

    /// <summary>Opens the browser's extensions page. Browsers accept their internal pages only as a start argument.</summary>
    public static bool OpenExtensionsPage(BrowserTarget browser)
    {
        if (ExecutablePath(browser.Executable) is not { } path) return false;
        try
        {
            Process.Start(new ProcessStartInfo(path, browser.ExtensionsPage) { UseShellExecute = false });
            return true;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    private static string? ExecutablePath(string executable)
    {
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + executable);
            if (key?.GetValue(string.Empty) is string path && File.Exists(path.Trim('"'))) return path.Trim('"');
        }
        return null;
    }

    private static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
        foreach (var folder in Directory.GetDirectories(source)) CopyFolder(folder, Path.Combine(target, Path.GetFileName(folder)));
    }
}
