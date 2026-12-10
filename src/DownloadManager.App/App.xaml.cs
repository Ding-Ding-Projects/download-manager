using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace DownloadManager.App;

/// <summary>
/// Starts one copy of the app. A second launch asks the running copy to show its window and exits.
/// Unexpected errors are written to a crash log and shown, instead of closing the app.
/// </summary>
public partial class App : Application
{
    private const string InstanceName = "DownloadManager.SingleInstance.v1";
    private const string ShowEventName = "DownloadManager.ShowWindow.v1";
    private Mutex? _instance;
    private EventWaitHandle? _showSignal;

    public static string CrashLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager", "logs", "crash.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        _instance = new Mutex(true, InstanceName, out var first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        if (!first)
        {
            // Another copy is running, often hidden in the notification area: bring it forward instead.
            _showSignal.Set();
            Shutdown();
            return;
        }
        Theme.MenuSearch.Register();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception, "Background error");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log(args.Exception, "Unobserved task error");
            args.SetObserved();
        };
        var signal = _showSignal;
        var listener = new Thread(() =>
        {
            while (signal.WaitOne())
                Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.ShowFromOtherInstance());
        }) { IsBackground = true, Name = "Single instance listener" };
        listener.Start();
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log(e.Exception, "Interface error");
        e.Handled = true;
        try
        {
            MessageBox.Show(
                $"Something went wrong, but your downloads are safe and the app keeps running.\n\n{e.Exception.GetType().Name}: {e.Exception.Message}\n\nThe details are saved in {CrashLogPath}. Please include them when you report this.",
                "Download Manager", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (InvalidOperationException)
        {
            // The dispatcher is shutting down; the log still has the details.
        }
    }

    /// <summary>Appends an error with its full stack trace to the crash log. Never throws.</summary>
    public static void Log(Exception? exception, string kind)
    {
        if (exception is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CrashLogPath)!);
            var text = new StringBuilder()
                .AppendLine($"=== {DateTimeOffset.Now:O} · {kind} · version {typeof(App).Assembly.GetName().Version}")
                .AppendLine(exception.ToString())
                .AppendLine();
            File.AppendAllText(CrashLogPath, text.ToString());
        }
        catch (Exception logError) when (logError is IOException or UnauthorizedAccessException)
        {
        }
    }
}
