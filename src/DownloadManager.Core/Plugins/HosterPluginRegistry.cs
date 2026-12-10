using DownloadManager.Core.Downloads;

namespace DownloadManager.Core.Plugins;

public sealed class HosterPluginRegistry
{
    private readonly IDownloadSourcePlugin[] _plugins;

    public static HosterPluginRegistry Default { get; } = new(new IDownloadSourcePlugin[]
    {
        new AnotepadPastePlugin(),
        new Paste2OrgPastePlugin()
    });

    public HosterPluginRegistry(IEnumerable<IDownloadSourcePlugin> plugins)
    {
        _plugins = plugins.ToArray();
    }

    public bool CanHandle(Uri source) => _plugins.Any(plugin => plugin.CanHandle(source));

    public string? GetSuggestedFileName(Uri source)
    {
        foreach (var plugin in _plugins)
        {
            if (plugin.CanHandle(source) && plugin.GetSuggestedFileName(source) is { Length: > 0 } fileName)
                return fileName;
        }

        return null;
    }

    public async Task<HttpResponseMessage?> TryCreateResponseAsync(HttpClient client, DownloadItem item,
        CancellationToken cancellationToken)
    {
        foreach (var plugin in _plugins)
        {
            if (!plugin.CanHandle(item.Source)) continue;
            var response = await plugin.TryCreateResponseAsync(client, item, cancellationToken).ConfigureAwait(false);
            if (response is not null) return response;
        }

        return null;
    }
}
