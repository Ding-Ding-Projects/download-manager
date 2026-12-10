using System.IO;
using Microsoft.Win32;

namespace DownloadManager.App.Shell;

/// <summary>Adds or removes the per-user entry that starts the app, minimized, when Windows signs in.</summary>
public static class StartupRegistration
{
    public const string MinimizedArgument = "--minimized";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DownloadManager";

    public static bool StartedMinimized =>
        Environment.GetCommandLineArgs().Any(argument => string.Equals(argument, MinimizedArgument, StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns an error message when the setting could not be written.</summary>
    public static string? Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (!enabled)
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                return null;
            }
            if (Command() is { } command) key.SetValue(ValueName, command);
            return null;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return $"Start with Windows could not be changed: {exception.Message}";
        }
    }

    private static string? Command()
    {
        if (Environment.ProcessPath is not { } exe) return null;
        // An installed copy lives in app-<version>\ beside Squirrel's Update.exe, which always starts the newest version.
        var appFolder = Path.GetDirectoryName(exe);
        var root = appFolder is null ? null : Path.GetDirectoryName(appFolder);
        var updater = root is null ? null : Path.Combine(root, "Update.exe");
        return updater is not null && File.Exists(updater)
            ? $"\"{updater}\" --processStart \"{Path.GetFileName(exe)}\" --process-start-args \"{MinimizedArgument}\""
            : $"\"{exe}\" {MinimizedArgument}";
    }
}
