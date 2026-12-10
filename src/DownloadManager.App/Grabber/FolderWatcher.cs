using System.IO;
using System.Windows.Threading;
using DownloadManager.Core.LinkGrabber;

namespace DownloadManager.App.Grabber;

/// <summary>
/// Watches a folder for .crawljob files, like JDownloader's Folder Watch extension. Each job is handed to
/// the LinkGrabber, then the file moves to the "added" subfolder so it is not read twice.
/// </summary>
public sealed class FolderWatcher : IDisposable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Action<CrawlJob, string> _onJob;
    private readonly Action<string> _onProblem;
    private string? _folder;

    public FolderWatcher(Action<CrawlJob, string> onJob, Action<string> onProblem)
    {
        _onJob = onJob;
        _onProblem = onProblem;
        _timer.Tick += (_, _) => Scan();
    }

    public void Configure(bool enabled, string folder)
    {
        _timer.Stop();
        _folder = folder;
        if (!enabled) return;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _onProblem($"The watch folder could not be created: {exception.Message}");
            return;
        }
        _timer.Start();
    }

    private void Scan()
    {
        if (_folder is null || !Directory.Exists(_folder)) return;
        string[] files;
        try { files = Directory.GetFiles(_folder, "*.crawljob"); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return; }
        foreach (var file in files)
        {
            string content;
            try
            {
                // A file another program is still writing stays for the next scan.
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);
                using var reader = new StreamReader(stream);
                content = reader.ReadToEnd();
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            try
            {
                foreach (var job in CrawlJobParser.Parse(content)) _onJob(job, Path.GetFileName(file));
            }
            catch (System.Text.Json.JsonException exception)
            {
                _onProblem($"{Path.GetFileName(file)} is not a valid crawljob: {exception.Message}");
            }
            MoveToAdded(file);
        }
    }

    private void MoveToAdded(string file)
    {
        try
        {
            var added = Path.Combine(Path.GetDirectoryName(file)!, "added");
            Directory.CreateDirectory(added);
            var target = Path.Combine(added, $"{Path.GetFileNameWithoutExtension(file)}.{DateTime.Now:yyyyMMdd-HHmmss}{Path.GetExtension(file)}");
            File.Move(file, target, overwrite: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _onProblem($"{Path.GetFileName(file)} was added but could not be moved to the added folder: {exception.Message}");
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    public void Dispose() => _timer.Stop();
}
