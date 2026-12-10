using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace DownloadManager.Core.Downloads;

/// <summary>Runs a bounded, resumable set of byte ranges without exposing a partial destination.</summary>
internal sealed class SegmentedDownloadTransfer
{
    private readonly int _maximumSegments;
    private readonly GlobalRateLimiter _globalLimiter;
    private const int BufferSize = 64 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _client;
    private readonly DownloadItem _item;
    private readonly BrotherModeSettings _brotherMode;
    private readonly DateTimeOffset _brotherModeStartedAt;
    private readonly CancellationToken _token;
    private readonly Func<CancellationToken, Task> _waitIfPaused;
    private readonly Action<long?> _totalChanged;
    private readonly Action<long> _receivedChanged;
    private readonly Action<double> _rateChanged;
    private readonly Action _persist;
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly object _progressSync = new();
    private long _received;
    private long[] _chunkDone = [];
    private long[] _chunkSize = [];
    private long _rateWindowBytes;
    private readonly Stopwatch _rateClock = Stopwatch.StartNew();
    private readonly Stopwatch _persistClock = Stopwatch.StartNew();

    public SegmentedDownloadTransfer(HttpClient client, DownloadItem item, BrotherModeSettings brotherMode,
        int maximumSegments, GlobalRateLimiter globalLimiter,
        DateTimeOffset brotherModeStartedAt, CancellationToken token,
        Func<CancellationToken, Task> waitIfPaused, Action<long?> totalChanged, Action<long> receivedChanged,
        Action<double> rateChanged, Action persist)
    {
        _client = client;
        _maximumSegments = Math.Clamp(maximumSegments, 1, 20);
        _globalLimiter = globalLimiter;
        _item = item;
        _brotherMode = brotherMode;
        _brotherModeStartedAt = brotherModeStartedAt;
        _token = token;
        _waitIfPaused = waitIfPaused;
        _totalChanged = totalChanged;
        _receivedChanged = receivedChanged;
        _rateChanged = rateChanged;
        _persist = persist;
    }

    public long? TotalBytes { get; private set; }
    public long ReceivedBytes => Interlocked.Read(ref _received);

    /// <returns>True when the transfer was safely completed using ranges; false when the caller should use its single-connection route.</returns>
    public async Task<bool> TryRunAsync()
    {
        var probe = await ProbeAsync().ConfigureAwait(false);
        if (probe is null) return false;

        var segmentCount = (int)Math.Min(_maximumSegments, probe.Length);
        if (segmentCount < 2) return false;
        TotalBytes = probe.Length;
        _totalChanged(probe.Length);

        var manifestPath = ManifestPath;
        var manifest = await LoadOrCreateManifestAsync(manifestPath, probe, segmentCount).ConfigureAwait(false);
        var ranges = BuildRanges(probe.Length, segmentCount);
        var partPaths = Enumerable.Range(0, segmentCount).Select(PartPath).ToArray();
        var offsets = new long[segmentCount];
        for (var index = 0; index < segmentCount; index++)
        {
            if (!File.Exists(partPaths[index])) continue;
            var length = new FileInfo(partPaths[index]).Length;
            var expected = ranges[index].End - ranges[index].Start + 1;
            if (length > expected)
            {
                if (!manifest.CreatedByThisRequest)
                    throw new InvalidDataException("An existing segment file is not owned by this download request and was preserved.");
                File.Delete(partPaths[index]);
                continue;
            }
            offsets[index] = length;
        }

        Interlocked.Exchange(ref _received, offsets.Sum());
        _chunkSize = ranges.Select(range => range.End - range.Start + 1).ToArray();
        _chunkDone = offsets.ToArray();
        PublishChunks();
        _receivedChanged(ReceivedBytes);
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(_token);
        var workers = Enumerable.Range(0, segmentCount)
            .Select(async index =>
            {
                try
                {
                    await DownloadRangeAsync(index, ranges[index], partPaths[index], offsets[index],
                        probe, linkedCancellation.Token).ConfigureAwait(false);
                }
                catch (RangeRejectedException)
                {
                    linkedCancellation.Cancel();
                    throw;
                }
                catch (OperationCanceledException) when (linkedCancellation.IsCancellationRequested && !_token.IsCancellationRequested)
                {
                }
                catch
                {
                    linkedCancellation.Cancel();
                    throw;
                }
            })
            .ToArray();
        try
        {
            await Task.WhenAll(workers).ConfigureAwait(false);
        }
        catch (RangeRejectedException) when (!_token.IsCancellationRequested)
        {
            linkedCancellation.Cancel();
            try { await Task.WhenAll(workers).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (RangeRejectedException) { }
            if (manifest.CreatedByThisRequest) DeleteOwnedFiles(manifestPath, partPaths);
            return false;
        }

        _token.ThrowIfCancellationRequested();
        PublishChunks();
        var assemblyPath = _item.Destination + $".{_item.Id:N}.download-manager-assembling";
        try
        {
            await using (var output = new FileStream(assemblyPath, FileMode.Create, FileAccess.Write,
                FileShare.None, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                for (var index = 0; index < segmentCount; index++)
                {
                    var expected = ranges[index].End - ranges[index].Start + 1;
                    if (!File.Exists(partPaths[index]) || new FileInfo(partPaths[index]).Length != expected)
                        throw new InvalidDataException("A range segment is incomplete; the destination was left unchanged.");
                    await using var input = new FileStream(partPaths[index], FileMode.Open, FileAccess.Read,
                        FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    await input.CopyToAsync(output, BufferSize, _token).ConfigureAwait(false);
                }
                await output.FlushAsync(_token).ConfigureAwait(false);
                if (output.Length != probe.Length)
                    throw new InvalidDataException("The assembled download length did not match the advertised length.");
            }
            File.Move(assemblyPath, _item.Destination, overwrite: true);
            DeleteOwnedFiles(manifestPath, partPaths);
            _persist();
            return true;
        }
        finally
        {
            if (File.Exists(assemblyPath)) File.Delete(assemblyPath);
        }
    }

    private async Task<ProbeResult?> ProbeAsync()
    {
        using var request = BuildRequest();
        request.Headers.Range = new RangeHeaderValue(0, 0);
        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, _token)
            .ConfigureAwait(false);
        DownloadRetryPolicy.ThrowIfTransientResponse(response);
        response.EnsureSuccessStatusCode();
        var range = response.Content.Headers.ContentRange;
        if (response.StatusCode != HttpStatusCode.PartialContent || response.Content.Headers.ContentEncoding.Count != 0 || range is not
            { From: 0, To: 0, Length: > 1 } || !string.Equals(range.Unit, "bytes", StringComparison.OrdinalIgnoreCase) ||
            response.Content.Headers.ContentLength is not (null or 1)) return null;
        var finalUri = response.RequestMessage?.RequestUri;
        if (finalUri is null || finalUri.Scheme != _item.Source.Scheme) return null;
        var etag = response.Headers.ETag;
        var stableEtag = etag is { IsWeak: false } ? etag.ToString() : null;
        var lastModified = response.Content.Headers.LastModified?.ToString("R");
        await using var body = await response.Content.ReadAsStreamAsync(_token).ConfigureAwait(false);
        var first = new byte[1];
        int firstRead;
        int trailingRead;
        try
        {
            firstRead = await body.ReadAsync(first, _token).ConfigureAwait(false);
            trailingRead = await body.ReadAsync(first, _token).ConfigureAwait(false);
        }
        catch (Exception ex) when (DownloadRetryPolicy.IsNetworkReadFailure(ex, _token))
        {
            throw new TransientDownloadException(null);
        }
        if (firstRead != 1 || trailingRead != 0) return null;
        return new ProbeResult(finalUri, range.Length!.Value, stableEtag, lastModified,
            etag?.ToString(), lastModified);
    }

    private void PublishChunks()
    {
        var progress = new double[_chunkSize.Length];
        for (var index = 0; index < progress.Length; index++)
            progress[index] = _chunkSize[index] > 0
                ? Math.Clamp((double)Interlocked.Read(ref _chunkDone[index]) / _chunkSize[index], 0, 1)
                : 1;
        _item.ChunkProgress = progress;
    }

    private async Task DownloadRangeAsync(int chunk, ByteRange range, string path, long existing,
        ProbeResult probe, CancellationToken token)
    {
        var start = range.Start + existing;
        if (start > range.End) return;
        using var request = BuildRequest();
        request.Headers.Range = new RangeHeaderValue(start, range.End);
        if (probe.StableEtag is not null && EntityTagHeaderValue.TryParse(probe.StableEtag, out var tag))
            request.Headers.IfRange = new RangeConditionHeaderValue(tag);
        else if (DateTimeOffset.TryParse(probe.StableLastModified, out var modified))
            request.Headers.IfRange = new RangeConditionHeaderValue(modified);

        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        DownloadRetryPolicy.ThrowIfTransientResponse(response);
        response.EnsureSuccessStatusCode();
        var expectedLength = range.End - start + 1;
        var contentRange = response.Content.Headers.ContentRange;
        var valid = response.StatusCode == HttpStatusCode.PartialContent &&
            contentRange is { From: not null, To: not null, Length: not null } &&
            string.Equals(contentRange.Unit, "bytes", StringComparison.OrdinalIgnoreCase) &&
            contentRange.From.Value == start && contentRange.To.Value == range.End &&
            contentRange.Length.Value == probe.Length &&
            (response.Content.Headers.ContentLength is null || response.Content.Headers.ContentLength == expectedLength) &&
            response.RequestMessage?.RequestUri == probe.FinalUri &&
            string.Equals(response.Headers.ETag?.ToString(), probe.ResponseEtag, StringComparison.Ordinal) &&
            string.Equals(response.Content.Headers.LastModified?.ToString("R"), probe.ResponseLastModified,
                StringComparison.Ordinal);
        if (!valid) throw new RangeRejectedException();

        await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        await using var output = new FileStream(path, existing == 0 ? FileMode.Create : FileMode.Append,
            FileAccess.Write, FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buffer = new byte[BufferSize];
        long written = 0;
        while (written < expectedLength)
        {
            await _waitIfPaused(token).ConfigureAwait(false);
            int read;
            try
            {
                read = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, expectedLength - written)), token)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (DownloadRetryPolicy.IsNetworkReadFailure(ex, token))
            {
                throw new TransientDownloadException(null);
            }
            if (read == 0) throw new RangeRejectedException();
            await WriteThrottledAsync(chunk, output, buffer.AsMemory(0, read), token).ConfigureAwait(false);
            written += read;
        }
        int trailingRead;
        try { trailingRead = await input.ReadAsync(buffer.AsMemory(0, 1), token).ConfigureAwait(false); }
        catch (Exception ex) when (DownloadRetryPolicy.IsNetworkReadFailure(ex, token))
        { throw new TransientDownloadException(null); }
        if (trailingRead != 0)
            throw new RangeRejectedException();
        await output.FlushAsync(token).ConfigureAwait(false);
    }

    private async Task WriteThrottledAsync(int chunk, Stream output, ReadOnlyMemory<byte> bytes, CancellationToken token)
    {
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var nextTotal = ReceivedBytes + bytes.Length;
            var limit = _brotherMode.GetSpeedLimit(DateTimeOffset.Now, _brotherModeStartedAt, TotalBytes, nextTotal);
            if (limit is > 0)
            {
                var expected = TimeSpan.FromSeconds(nextTotal / (double)limit.Value);
                var elapsed = TimeSpan.FromSeconds(Math.Max(0, (DateTimeOffset.UtcNow - _item.CreatedAt).TotalSeconds));
                var wait = expected - elapsed;
                if (wait > TimeSpan.FromMilliseconds(10)) await Task.Delay(wait, token).ConfigureAwait(false);
            }
            await output.WriteAsync(bytes, token).ConfigureAwait(false);
            await _globalLimiter.ConsumeAsync(bytes.Length, token).ConfigureAwait(false);
            await _item.Limiter.ConsumeAsync(bytes.Length, token).ConfigureAwait(false);
            Interlocked.Add(ref _received, bytes.Length);
            Interlocked.Add(ref _chunkDone[chunk], bytes.Length);
            lock (_progressSync)
            {
                _rateWindowBytes += bytes.Length;
                if (_rateClock.Elapsed >= TimeSpan.FromMilliseconds(500))
                {
                    PublishChunks();
                    _rateChanged(_rateWindowBytes / Math.Max(_rateClock.Elapsed.TotalSeconds, 0.001));
                    _rateWindowBytes = 0;
                    _rateClock.Restart();
                }
            }
            _receivedChanged(ReceivedBytes);
            if (_persistClock.Elapsed >= TimeSpan.FromSeconds(2))
            {
                _persistClock.Restart();
                _persist();
            }
        }
        finally { _writeGate.Release(); }
    }

    private async Task<ManifestState> LoadOrCreateManifestAsync(string path, ProbeResult probe, int segments)
    {
        var expected = new SegmentManifest(_item.Id, _item.Source.AbsoluteUri, probe.FinalUri.AbsoluteUri,
            probe.Length, probe.StableEtag, probe.StableLastModified, segments);
        if (File.Exists(path))
        {
            SegmentManifest? existing;
            try { existing = JsonSerializer.Deserialize<SegmentManifest>(await File.ReadAllTextAsync(path, _token).ConfigureAwait(false), JsonOptions); }
            catch (JsonException ex) { throw new InvalidDataException("The existing segment manifest is unreadable and was preserved.", ex); }
            if (existing != expected)
                throw new InvalidDataException("The existing segment manifest does not match this download representation and was preserved.");
            return new ManifestState(true);
        }
        foreach (var pathCandidate in Enumerable.Range(0, segments).Select(PartPath))
            if (File.Exists(pathCandidate))
                throw new InvalidDataException("A segment file exists without its matching manifest and was preserved.");
        var temp = path + ".tmp";
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(expected, JsonOptions), _token).ConfigureAwait(false);
        File.Move(temp, path);
        return new ManifestState(true);
    }

    private HttpRequestMessage BuildRequest()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, _item.Source);
        request.Headers.AcceptEncoding.ParseAdd("identity");
        if (!string.IsNullOrWhiteSpace(_item.Request.Referrer) &&
            Uri.TryCreate(_item.Request.Referrer, UriKind.Absolute, out var referrer))
            request.Headers.Referrer = referrer;
        Accounts.HostAccounts.Apply(request);
        return request;
    }

    private string ManifestPath => _item.Destination + $".{_item.Id:N}.download-manager-segments.json";
    private string PartPath(int index) => _item.Destination + $".{_item.Id:N}.download-manager-segment-{index}.part";

    private static ByteRange[] BuildRanges(long length, int count)
    {
        var result = new ByteRange[count];
        var baseLength = length / count;
        var remainder = length % count;
        long start = 0;
        for (var index = 0; index < count; index++)
        {
            var size = baseLength + (index < remainder ? 1 : 0);
            result[index] = new ByteRange(start, start + size - 1);
            start += size;
        }
        return result;
    }

    private static void DeleteOwnedFiles(string manifestPath, IEnumerable<string> partPaths)
    {
        foreach (var path in partPaths.Append(manifestPath))
            if (File.Exists(path)) File.Delete(path);
    }

    private sealed record ProbeResult(Uri FinalUri, long Length, string? StableEtag,
        string? StableLastModified, string? ResponseEtag, string? ResponseLastModified);
    private sealed record SegmentManifest(Guid Id, string Source, string FinalUri, long Length,
        string? ETag, string? LastModified, int SegmentCount);
    private sealed record ManifestState(bool CreatedByThisRequest);
    private readonly record struct ByteRange(long Start, long End);
    private sealed class RangeRejectedException : IOException { }
}
