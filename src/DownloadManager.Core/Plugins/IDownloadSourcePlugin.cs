using DownloadManager.Core.Downloads;

namespace DownloadManager.Core.Plugins;

public interface IDownloadSourcePlugin
{
    string Id { get; }
    bool CanHandle(Uri source);
    string? GetSuggestedFileName(Uri source);
    Task<HttpResponseMessage?> TryCreateResponseAsync(HttpClient client, DownloadItem item, CancellationToken cancellationToken);
}
