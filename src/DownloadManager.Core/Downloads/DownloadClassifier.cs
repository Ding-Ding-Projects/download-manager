namespace DownloadManager.Core.Downloads;

public static class DownloadClassifier
{
    private static readonly IReadOnlyDictionary<string, DownloadCategory> Extensions =
        new Dictionary<string, DownloadCategory>(StringComparer.OrdinalIgnoreCase)
        {
            [".exe"] = DownloadCategory.Software, [".msi"] = DownloadCategory.Software,
            [".msix"] = DownloadCategory.Software, [".zip"] = DownloadCategory.Archives,
            [".7z"] = DownloadCategory.Archives, [".rar"] = DownloadCategory.Archives,
            [".tar"] = DownloadCategory.Archives, [".gz"] = DownloadCategory.Archives,
            [".pdf"] = DownloadCategory.Documents, [".doc"] = DownloadCategory.Documents,
            [".docx"] = DownloadCategory.Documents, [".txt"] = DownloadCategory.Documents,
            [".epub"] = DownloadCategory.Documents, [".mp4"] = DownloadCategory.Video,
            [".mkv"] = DownloadCategory.Video, [".webm"] = DownloadCategory.Video,
            [".mov"] = DownloadCategory.Video, [".mp3"] = DownloadCategory.Audio,
            [".flac"] = DownloadCategory.Audio, [".wav"] = DownloadCategory.Audio,
            [".m4a"] = DownloadCategory.Audio, [".jpg"] = DownloadCategory.Images,
            [".jpeg"] = DownloadCategory.Images, [".png"] = DownloadCategory.Images,
            [".webp"] = DownloadCategory.Images, [".gif"] = DownloadCategory.Images
        };

    public static DownloadCategory From(DownloadCandidate candidate)
    {
        var extension = Path.GetExtension(candidate.FileName);
        if (Extensions.TryGetValue(extension, out var category)) return category;
        var contentType = candidate.ContentType ?? string.Empty;
        if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)) return DownloadCategory.Video;
        if (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)) return DownloadCategory.Audio;
        if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return DownloadCategory.Images;
        if (contentType.Contains("pdf", StringComparison.OrdinalIgnoreCase) || contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)) return DownloadCategory.Documents;
        if (contentType.Contains("zip", StringComparison.OrdinalIgnoreCase) || contentType.Contains("compressed", StringComparison.OrdinalIgnoreCase)) return DownloadCategory.Archives;
        return DownloadCategory.Other;
    }

    public static string GetDefaultFolder(DownloadCategory category, string root) => Path.Combine(root, category switch
    {
        DownloadCategory.Software => "Software",
        DownloadCategory.Video => "Video",
        DownloadCategory.Audio => "Audio",
        DownloadCategory.Documents => "Documents",
        DownloadCategory.Archives => "Archives",
        DownloadCategory.Images => "Images",
        _ => "Other"
    });
}
