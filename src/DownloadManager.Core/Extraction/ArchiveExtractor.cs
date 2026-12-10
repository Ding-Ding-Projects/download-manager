using System.Text.RegularExpressions;
using SharpCompress.Archives;
using SharpCompress.Archives.Rar;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace DownloadManager.Core.Extraction;

/// <summary>Settings for extracting archives once they are downloaded, like JDownloader's Extraction extension.</summary>
public sealed record ExtractionSettings
{
    public bool Enabled { get; init; } = true;
    public bool DeleteArchivesAfterExtraction { get; init; }
    /// <summary>When true, files go into a folder named after the archive; otherwise beside it.</summary>
    public bool ExtractIntoSubfolder { get; init; } = true;
    public IReadOnlyList<string> Passwords { get; init; } = [];
}

public sealed record ExtractionResult(bool Success, int Files, string Destination, string Message);

/// <summary>Finds archive sets on disk and extracts them with the saved passwords.</summary>
public static class ArchiveExtractor
{
    private static readonly Regex RarPart = new(@"^(?<stem>.+?)\.part(?<n>\d+)\.rar$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex OldRarVolume = new(@"^(?<stem>.+?)\.r(?<n>\d{2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly string[] SingleExtensions = [".zip", ".7z", ".rar", ".tar", ".tgz", ".gz", ".bz2", ".xz"];

    public static bool IsArchive(string path)
    {
        var name = Path.GetFileName(path);
        return RarPart.IsMatch(name) || OldRarVolume.IsMatch(name) ||
               SingleExtensions.Any(extension => name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Every volume of the set that <paramref name="path"/> belongs to, first volume first, or null when a
    /// volume is still missing on disk (for example, another part is still downloading).
    /// </summary>
    public static IReadOnlyList<FileInfo>? VolumesFor(string path, Func<string, bool> stillDownloading)
    {
        var folder = Path.GetDirectoryName(path)!;
        var name = Path.GetFileName(path);
        var part = RarPart.Match(name);
        var old = OldRarVolume.Match(name);
        string stem;
        List<FileInfo> volumes;
        if (part.Success)
        {
            stem = part.Groups["stem"].Value;
            var pattern = new Regex("^" + Regex.Escape(stem) + @"\.part(\d+)\.rar$", RegexOptions.IgnoreCase);
            volumes = Directory.EnumerateFiles(folder).Select(file => new FileInfo(file))
                .Where(file => pattern.IsMatch(file.Name))
                .OrderBy(file => int.Parse(pattern.Match(file.Name).Groups[1].Value)).ToList();
            // part numbers must run 1..n with no gap
            for (var index = 0; index < volumes.Count; index++)
                if (int.Parse(pattern.Match(volumes[index].Name).Groups[1].Value) != index + 1) return null;
        }
        else if (old.Success || name.EndsWith(".rar", StringComparison.OrdinalIgnoreCase))
        {
            stem = old.Success ? old.Groups["stem"].Value : Path.GetFileNameWithoutExtension(name);
            var first = new FileInfo(Path.Combine(folder, stem + ".rar"));
            if (!first.Exists) return null;
            var pattern = new Regex("^" + Regex.Escape(stem) + @"\.r(\d{2})$", RegexOptions.IgnoreCase);
            volumes = [first, .. Directory.EnumerateFiles(folder).Select(file => new FileInfo(file))
                .Where(file => pattern.IsMatch(file.Name)).OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)];
        }
        else
        {
            volumes = [new FileInfo(path)];
        }
        if (volumes.Count == 0 || volumes.Any(volume => !volume.Exists || stillDownloading(volume.FullName))) return null;
        return volumes;
    }

    public static string DestinationFor(FileInfo firstVolume, ExtractionSettings settings)
    {
        var folder = firstVolume.DirectoryName!;
        if (!settings.ExtractIntoSubfolder) return folder;
        var name = firstVolume.Name;
        var part = RarPart.Match(name);
        var stem = part.Success ? part.Groups["stem"].Value : name;
        foreach (var extension in new[] { ".tar.gz", ".tar.bz2", ".tar.xz" }.Concat(SingleExtensions))
            if (stem.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) { stem = stem[..^extension.Length]; break; }
        return Path.Combine(folder, stem);
    }

    /// <summary>Extracts the set, trying no password first and then each saved password.</summary>
    public static Task<ExtractionResult> ExtractAsync(IReadOnlyList<FileInfo> volumes, ExtractionSettings settings,
        IProgress<double>? progress, CancellationToken token) => Task.Run(() => Extract(volumes, settings, progress, token), token);

    private static ExtractionResult Extract(IReadOnlyList<FileInfo> volumes, ExtractionSettings settings,
        IProgress<double>? progress, CancellationToken token)
    {
        var destination = DestinationFor(volumes[0], settings);
        var root = Path.GetFullPath(destination + Path.DirectorySeparatorChar);
        string? lastError = null;
        foreach (var password in new string?[] { null }.Concat(settings.Passwords.Where(value => !string.IsNullOrEmpty(value))))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var options = new ReaderOptions { Password = password, LookForHeader = true };
                using var archive = volumes.Count > 1 || volumes[0].Name.EndsWith(".rar", StringComparison.OrdinalIgnoreCase)
                    ? RarArchive.Open(volumes, options)
                    : ArchiveFactory.Open(volumes[0], options);
                var entries = archive.Entries.Where(entry => !entry.IsDirectory).ToList();
                var total = Math.Max(1, entries.Sum(entry => entry.Size));
                long done = 0;
                Directory.CreateDirectory(destination);
                foreach (var entry in entries)
                {
                    token.ThrowIfCancellationRequested();
                    var target = Path.GetFullPath(Path.Combine(destination, entry.Key ?? "file"));
                    // Refuse entries that would land outside the destination folder.
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"The archive entry “{entry.Key}” points outside the destination folder.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    entry.WriteToFile(target, new ExtractionOptions { Overwrite = true, PreserveFileTime = true });
                    done += entry.Size;
                    progress?.Report(done / (double)total);
                }
                if (settings.DeleteArchivesAfterExtraction)
                    foreach (var volume in volumes)
                        try { volume.Delete(); } catch (IOException) { }
                return new ExtractionResult(true, entries.Count, destination, $"Extracted {entries.Count} file{(entries.Count == 1 ? "" : "s")} to {destination}");
            }
            catch (Exception exception) when (exception is CryptographicException or InvalidFormatException or ArchiveException or InvalidOperationException)
            {
                lastError = exception.Message;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return new ExtractionResult(false, 0, destination, $"Extraction failed: {exception.Message}");
            }
        }
        return new ExtractionResult(false, 0, destination, settings.Passwords.Count == 0
            ? $"Extraction failed. If the archive has a password, add it to the password list. ({lastError})"
            : $"None of the saved passwords opened the archive. ({lastError})");
    }
}
