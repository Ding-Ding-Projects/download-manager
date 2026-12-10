using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using DownloadManager.Core.Extraction;
using DownloadManager.Core.Machines;
using DownloadManager.Core.Plugins;

namespace DownloadManager.Core.Downloads;

public sealed class DownloadCoordinator : IDisposable
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        Proxy = Network.AppProxy.Instance,
        UseProxy = true,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10)
    });
    private static readonly HttpClient RangeClient = new(new SocketsHttpHandler
    {
        Proxy = Network.AppProxy.Instance,
        UseProxy = true,
        AutomaticDecompression = DecompressionMethods.None,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10)
    });

    private readonly Dictionary<Guid, TransferControl> _controls = [];
    private readonly ResizableGate _slotGate = new(4);
    private readonly Dictionary<string, ResizableGate> _hostGates = new(StringComparer.OrdinalIgnoreCase);
    private readonly GlobalRateLimiter _globalLimiter = new();
    private DownloadLimits _limits = new();
    private readonly HashSet<string> _extracting = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _persistenceGate = new(1, 1);
    private readonly DownloadQueueStore _store;
    private readonly List<Task> _transfers = [];
    private readonly object _itemsSync = new();
    private bool _restoredTransfersStarted;
    private readonly object _transferSync = new();

    public DownloadCoordinator(string? queuePath = null)
    {
        _store = new DownloadQueueStore(queuePath);
        foreach (var item in _store.Load())
        {
            Items.Add(item);
            _controls[item.Id] = new TransferControl();
        }
        PersistenceError = _store.LoadError;
    }

    public ObservableCollection<DownloadItem> Items { get; } = [];
    public BrotherModeSettings BrotherMode { get; set; } = new();
    public DateTimeOffset BrotherModeStartedAt { get; set; } = DateTimeOffset.Now;
    /// <summary>Finds a configured download machine by id; set by the app from its settings.</summary>
    public Func<string, DownloadMachine?>? MachineResolver { get; set; }
    /// <summary>Reconnects for a new internet address when a host limits downloads; null turns that off.</summary>
    public Reconnect.Reconnector? Reconnector { get; set; }
    /// <summary>Raised on a worker thread when an archive set has been extracted, or extraction failed.</summary>
    public event Action<DownloadItem, global::DownloadManager.Core.Extraction.ExtractionResult>? ExtractionFinished;

    /// <summary>Automatic extraction of finished archives.</summary>
    public ExtractionSettings Extraction { get; set; } = new();

    public DownloadLimits Limits
    {
        get => _limits;
        set
        {
            _limits = value with
            {
                MaxParallelDownloads = Math.Clamp(value.MaxParallelDownloads, 1, 20),
                ChunksPerFile = Math.Clamp(value.ChunksPerFile, 1, 20),
                MaxParallelPerHost = Math.Clamp(value.MaxParallelPerHost, 0, 20)
            };
            _slotGate.SetLimit(_limits.MaxParallelDownloads);
            _globalLimiter.SetLimit(_limits.GlobalSpeedLimitBytesPerSecond);
            lock (_hostGates)
                foreach (var gate in _hostGates.Values) gate.SetLimit(_limits.MaxParallelPerHost == 0 ? 1000 : _limits.MaxParallelPerHost);
        }
    }

    private ResizableGate HostGate(string host)
    {
        lock (_hostGates)
        {
            if (!_hostGates.TryGetValue(host, out var gate))
                _hostGates[host] = gate = new ResizableGate(_limits.MaxParallelPerHost == 0 ? 1000 : _limits.MaxParallelPerHost);
            return gate;
        }
    }
    public string? PersistenceError { get; private set; }
    public event EventHandler<DownloadItem>? ItemAdded;
    public event Action<string>? PersistenceFailed;

    public void StartRestoredTransfers()
    {
        if (_restoredTransfersStarted) return;
        _restoredTransfersStarted = true;
        foreach (var item in Items.Where(item => item.State is DownloadState.Queued or DownloadState.Deferred).ToArray())
            StartTransfer(item);
    }

    public DownloadItem Enqueue(DownloadRequest request)
    {
        var item = new DownloadItem(request);
        lock (_controls) _controls[item.Id] = new TransferControl();
        lock (_itemsSync) Items.Insert(0, item);
        ItemAdded?.Invoke(this, item);
        _ = PersistAsync();
        StartTransfer(item);
        return item;
    }

    public void Pause(DownloadItem item)
    {
        lock (_controls)
        {
            if (_controls.TryGetValue(item.Id, out var control) && item.State is DownloadState.Downloading or DownloadState.Queued)
            {
                control.Pause();
                item.State = DownloadState.Paused;
            }
        }
        _ = PersistAsync();
    }

    public void Resume(DownloadItem item)
    {
        lock (_controls)
        {
            if (_controls.TryGetValue(item.Id, out var control) && item.State == DownloadState.Paused)
            {
                item.State = control.Started ? DownloadState.Downloading : DownloadState.Queued;
                control.Resume();
            }
        }
        _ = PersistAsync();
    }

    /// <summary>Starts a failed or canceled download again from its partial file.</summary>
    public void Retry(DownloadItem item)
    {
        if (item.State is not (DownloadState.Failed or DownloadState.Canceled)) return;
        lock (_controls) _controls[item.Id] = new TransferControl();
        item.Error = null;
        item.Verification = null;
        item.State = DownloadState.Queued;
        _ = PersistAsync();
        StartTransfer(item);
    }

    /// <summary>Resumes every paused download and retries every failed one.</summary>
    public void StartAll()
    {
        foreach (var item in Snapshot())
        {
            if (item.State == DownloadState.Paused) Resume(item);
            else if (item.State == DownloadState.Failed) Retry(item);
        }
    }

    /// <summary>Pauses every running and waiting download.</summary>
    public void StopAll()
    {
        foreach (var item in Snapshot().Where(item => item.State is DownloadState.Downloading or DownloadState.Queued))
            Pause(item);
    }

    /// <summary>Lets running downloads finish and holds every download that has not started.</summary>
    public int HoldWaiting()
    {
        var held = 0;
        lock (_controls)
            foreach (var item in Snapshot().Where(item => item.State == DownloadState.Queued))
                if (_controls.TryGetValue(item.Id, out var control) && !control.Started)
                {
                    control.Pause();
                    item.State = DownloadState.Paused;
                    held++;
                }
        _ = PersistAsync();
        return held;
    }

    /// <summary>Caps one download's speed; null removes the cap. Brother Mode, schedules and the global limit still apply.</summary>
    public void SetSpeedLimit(DownloadItem item, long? bytesPerSecond)
    {
        item.SpeedLimitBytesPerSecond = bytesPerSecond;
        _ = PersistAsync();
    }

    /// <summary>Renames a download that has not received any data yet. Returns a reason when it cannot.</summary>
    public string? Rename(DownloadItem item, string fileName)
    {
        var name = fileName.Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "Use a file name without \\ / : * ? \" < > |.";
        if (item.State == DownloadState.Downloading || item.ReceivedBytes > 0) return "Only downloads that have not started can be renamed.";
        item.Rename(name);
        _ = PersistAsync();
        return null;
    }

    public void SetPriority(DownloadItem item, DownloadPriority priority)
    {
        item.Priority = priority;
        _ = PersistAsync();
    }

    /// <summary>Moves an item in the list: -2 top, -1 up, 1 down, 2 bottom.</summary>
    public void Move(DownloadItem item, int direction)
    {
        lock (_itemsSync)
        {
            var index = Items.IndexOf(item);
            if (index < 0) return;
            var target = direction switch
            {
                -2 => 0,
                -1 => Math.Max(0, index - 1),
                1 => Math.Min(Items.Count - 1, index + 1),
                _ => Items.Count - 1
            };
            if (target != index) Items.Move(index, target);
        }
        _ = PersistAsync();
    }

    public void Remove(DownloadItem item)
    {
        if (item.State is DownloadState.Downloading or DownloadState.Queued or DownloadState.Paused or DownloadState.Deferred) Cancel(item);
        lock (_itemsSync) Items.Remove(item);
        _ = PersistAsync();
    }

    private DownloadItem[] Snapshot()
    {
        lock (_itemsSync) return Items.ToArray();
    }

    public void Cancel(DownloadItem item)
    {
        lock (_controls)
            if (_controls.TryGetValue(item.Id, out var control))
            {
                control.CancelByUser();
                item.State = DownloadState.Canceled;
            }
        _ = PersistAsync();
    }

    private async Task TransferAsync(DownloadItem item)
    {
        var control = _controls[item.Id];
        var temporaryPath = item.Destination + ".download-manager-part";
        var slotAcquired = false;
        var hostAcquired = false;
        ResizableGate? hostGate = null;
        try
        {
            if (item.Request.NotBefore is { } notBefore && notBefore > DateTimeOffset.Now)
            {
                item.State = DownloadState.Deferred;
                _ = PersistAsync();
                await Task.Delay(notBefore - DateTimeOffset.Now, control.Token).ConfigureAwait(false);
            }
            // A paused item gives up its place; priority decides which waiting item takes a free slot.
            while (true)
            {
                await control.WaitIfPausedAsync(control.Token).ConfigureAwait(false);
                await _slotGate.WaitAsync(control.Token, (int)item.Priority).ConfigureAwait(false);
                if (!control.IsPaused) break;
                _slotGate.Release();
            }
            slotAcquired = true;
            control.Started = true;
            hostGate = HostGate(item.Source.Host);
            await hostGate.WaitAsync(control.Token).ConfigureAwait(false);
            hostAcquired = true;
            item.State = DownloadState.Downloading;
            item.Error = null;
            _ = PersistAsync();
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await TransferAttemptAsync(item, control, temporaryPath).ConfigureAwait(false);
                    item.RetryStatus = "Checking the file";
                    var checksum = await ChecksumVerifier.VerifyAsync(item.Destination, control.Token, item.Request.ExpectedHash).ConfigureAwait(false);
                    item.Verification = checksum?.Message;
                    if (checksum is { Matches: false })
                    {
                        item.RetryStatus = null;
                        item.BytesPerSecond = 0;
                        item.Error = checksum.Message;
                        item.State = DownloadState.Failed;
                        _ = PersistAsync();
                        return;
                    }
                    item.RetryStatus = null;
                    item.BytesPerSecond = 0;
                    item.State = DownloadState.Completed;
                    _ = PersistAsync();
                    _ = ExtractIfReadyAsync(item);
                    return;
                }
                catch (Exception ex) when (ex is TransientDownloadException { IsHostLimit: true } && Reconnector is { Settings: { Enabled: true, Automatic: true } } reconnector
                                           && attempt < DownloadRetryPolicy.MaximumAttempts)
                {
                    // The host is limiting this address: ask for a new one, then try again at once.
                    item.BytesPerSecond = 0;
                    item.RetryStatus = $"{item.SourceHost} asked to wait. Reconnecting for a new internet address.";
                    _ = PersistAsync();
                    var result = await reconnector.ReconnectAsync($"{item.SourceHost} asked {item.FileName} to wait", control.Token).ConfigureAwait(false);
                    item.RetryStatus = result.Succeeded
                        ? $"Reconnected. Retrying (attempt {attempt + 1} of {DownloadRetryPolicy.MaximumAttempts})."
                        : $"{result.Message} Retrying (attempt {attempt + 1} of {DownloadRetryPolicy.MaximumAttempts}).";
                    if (!result.Succeeded && DownloadRetryPolicy.TryGetDelay(ex, attempt, control.Token, out var fallback))
                        await WaitForRetryAsync(control, fallback).ConfigureAwait(false);
                    _ = PersistAsync();
                }
                catch (Exception ex)
                {
                    if (attempt >= DownloadRetryPolicy.MaximumAttempts ||
                        !DownloadRetryPolicy.TryGetDelay(ex, attempt, control.Token, out var delay)) throw;
                    item.RetryStatus = $"Temporary network issue. Retrying in {Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds))} seconds (attempt {attempt + 1} of {DownloadRetryPolicy.MaximumAttempts}).";
                    item.BytesPerSecond = 0;
                    _ = PersistAsync();
                    await WaitForRetryAsync(control, delay).ConfigureAwait(false);
                    item.RetryStatus = $"Retrying download (attempt {attempt + 1} of {DownloadRetryPolicy.MaximumAttempts}).";
                    _ = PersistAsync();
                }
            }
        }
        catch (OperationCanceledException)
        {
            item.BytesPerSecond = 0;
            item.RetryStatus = null;
            item.State = control.CanceledByUser ? DownloadState.Canceled : DownloadState.Queued;
            _ = PersistAsync();
        }
        catch (Exception) when (control.CanceledByUser)
        {
            item.BytesPerSecond = 0;
            item.RetryStatus = null;
            item.State = DownloadState.Canceled;
            _ = PersistAsync();
        }
        catch (Exception ex)
        {
            item.Error = DownloadRetryPolicy.GetSafeErrorMessage(ex);
            item.BytesPerSecond = 0;
            item.RetryStatus = null;
            item.State = DownloadState.Failed;
            _ = PersistAsync();
        }
        finally
        {
            if (hostAcquired) hostGate?.Release();
            if (slotAcquired) _slotGate.Release();
        }
    }

    private async Task TransferAttemptAsync(DownloadItem item, TransferControl control, string temporaryPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(item.Destination)!);
        if (item.Request.MachineId is { } machineId)
        {
            var machine = MachineResolver?.Invoke(machineId) ?? throw new InvalidOperationException(
                "The download machine chosen for this file is no longer set up. Add it again or download on this PC.");
            item.ChunkProgress = [];
            await RemoteTransfer.RunAsync(item, machine, control.WaitIfPausedAsync, () => _ = PersistAsync(), control.Token)
                .ConfigureAwait(false);
            return;
        }
        if (!HosterPluginRegistry.Default.CanHandle(item.Source))
        {
            var segmented = new SegmentedDownloadTransfer(RangeClient, item, BrotherMode, _limits.ChunksPerFile, _globalLimiter,
                BrotherModeStartedAt, control.Token, control.WaitIfPausedAsync,
                value => item.TotalBytes = value,
                value => item.ReceivedBytes = value,
                value => item.BytesPerSecond = value,
                () => _ = PersistAsync());
            if (await segmented.TryRunAsync().ConfigureAwait(false))
            {
                item.TotalBytes = segmented.TotalBytes;
                item.ReceivedBytes = segmented.ReceivedBytes;
                return;
            }
        }
        item.TotalBytes = null;
        item.ChunkProgress = [];

        var existing = File.Exists(temporaryPath) ? new FileInfo(temporaryPath).Length : 0;
        using var response = await SendResumeAwareAsync(item, existing, control.Token, value => existing = value).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        item.TotalBytes = response.Content.Headers.ContentRange?.Length ??
                          (response.Content.Headers.ContentLength is long length ? existing + length : item.TotalBytes);

        await using var input = await response.Content.ReadAsStreamAsync(control.Token).ConfigureAwait(false);
        await using var output = new FileStream(temporaryPath, existing > 0 ? FileMode.Append : FileMode.Create,
            FileAccess.Write, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buffer = new byte[128 * 1024];
        var clock = Stopwatch.StartNew();
        var persistenceClock = Stopwatch.StartNew();
        var windowBytes = 0L;
        var lastPersisted = TimeSpan.Zero;
        item.ReceivedBytes = existing;
        _ = PersistAsync();

        while (true)
        {
            await control.WaitIfPausedAsync(control.Token).ConfigureAwait(false);
            var now = DateTimeOffset.Now;
            if (!control.InitialBurstDeferred && BrotherMode.GetDeferredResume(now, item.ReceivedBytes) is { } resumeAt)
            {
                control.InitialBurstDeferred = true;
                item.State = DownloadState.Deferred;
                _ = PersistAsync();
                await Task.Delay(resumeAt - now, control.Token).ConfigureAwait(false);
                item.State = DownloadState.Downloading;
            }
            int read;
            try { read = await input.ReadAsync(buffer, control.Token).ConfigureAwait(false); }
            catch (Exception ex) when (DownloadRetryPolicy.IsNetworkReadFailure(ex, control.Token))
            { throw new TransientDownloadException(null); }
            if (read == 0) break;
            await output.WriteAsync(buffer.AsMemory(0, read), control.Token).ConfigureAwait(false);
            await _globalLimiter.ConsumeAsync(read, control.Token).ConfigureAwait(false);
            await item.Limiter.ConsumeAsync(read, control.Token).ConfigureAwait(false);
            item.ReceivedBytes += read;
            windowBytes += read;

            if (clock.Elapsed >= TimeSpan.FromMilliseconds(500))
            {
                item.BytesPerSecond = windowBytes / Math.Max(clock.Elapsed.TotalSeconds, 0.001);
                windowBytes = 0;
                clock.Restart();
            }

            if (persistenceClock.Elapsed - lastPersisted >= TimeSpan.FromSeconds(2))
            {
                await output.FlushAsync(control.Token).ConfigureAwait(false);
                lastPersisted = persistenceClock.Elapsed;
                _ = PersistAsync();
            }

            var speedLimit = BrotherMode.GetSpeedLimit(DateTimeOffset.Now, BrotherModeStartedAt, item.TotalBytes, item.ReceivedBytes);
            if (speedLimit is > 0)
            {
                var expected = TimeSpan.FromSeconds(item.ReceivedBytes / (double)speedLimit.Value);
                var actual = TimeSpan.FromSeconds((DateTimeOffset.UtcNow - item.CreatedAt).TotalSeconds);
                var delay = expected - actual;
                if (delay > TimeSpan.FromMilliseconds(15)) await Task.Delay(delay, control.Token).ConfigureAwait(false);
            }
        }

        await output.FlushAsync(control.Token).ConfigureAwait(false);
        if (item.TotalBytes is { } expectedBytes && item.ReceivedBytes != expectedBytes)
            throw new InvalidDataException("The received length did not match the expected download size; the partial file was preserved.");
        output.Close();
        File.Move(temporaryPath, item.Destination, overwrite: true);
    }

    /// <summary>
    /// Extracts the archive set this finished file belongs to once every volume is on disk and no part of
    /// it is still downloading. Each set is extracted once.
    /// </summary>
    private async Task ExtractIfReadyAsync(DownloadItem item)
    {
        var settings = Extraction;
        if (!settings.Enabled || !ArchiveExtractor.IsArchive(item.Destination)) return;
        bool StillDownloading(string path)
        {
            lock (_itemsSync)
                return Items.Any(other => other.State is not (DownloadState.Completed or DownloadState.Canceled or DownloadState.Failed) &&
                                          string.Equals(other.Destination, path, StringComparison.OrdinalIgnoreCase));
        }
        IReadOnlyList<FileInfo>? volumes;
        try { volumes = ArchiveExtractor.VolumesFor(item.Destination, StillDownloading); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return; }
        if (volumes is null)
        {
            item.ExtractionStatus = "Waiting for the other parts before extracting.";
            return;
        }
        var key = volumes[0].FullName;
        lock (_extracting)
            if (!_extracting.Add(key)) return;
        try
        {
            item.ExtractionStatus = "Extracting…";
            var progress = new Progress<double>(value => item.ExtractionStatus = $"Extracting {volumes[0].Name} · {value:P0}");
            var result = await ArchiveExtractor.ExtractAsync(volumes, settings, progress, CancellationToken.None).ConfigureAwait(false);
            item.ExtractionStatus = result.Message;
            if (!result.Success) lock (_extracting) _extracting.Remove(key);
            ExtractionFinished?.Invoke(item, result);
        }
        catch (Exception exception)
        {
            item.ExtractionStatus = $"Extraction failed: {exception.Message}";
            lock (_extracting) _extracting.Remove(key);
        }
    }

    private static async Task WaitForRetryAsync(TransferControl control, TimeSpan delay)
    {
        var remaining = delay;
        while (remaining > TimeSpan.Zero)
        {
            await control.WaitIfPausedAsync(control.Token).ConfigureAwait(false);
            var slice = remaining > TimeSpan.FromMilliseconds(200) ? TimeSpan.FromMilliseconds(200) : remaining;
            var started = Stopwatch.GetTimestamp();
            await Task.Delay(slice, control.Token).ConfigureAwait(false);
            remaining -= Stopwatch.GetElapsedTime(started);
        }
    }

    private static async Task<HttpResponseMessage> SendResumeAwareAsync(DownloadItem item, long existing,
        CancellationToken cancellationToken, Action<long> actualOffset)
    {
        var response = await SendAsync(item, existing, cancellationToken).ConfigureAwait(false);
        if (existing == 0) return RequireCompleteResponse(response);
        if (!response.IsSuccessStatusCode) return response;

        var range = response.Content.Headers.ContentRange;
        var expectedContentLength = range is { From: not null, To: not null }
            ? range.To.Value - range.From.Value + 1
            : -1;
        var matches = response.StatusCode == HttpStatusCode.PartialContent && range is { From: not null, To: not null } &&
                      string.Equals(range.Unit, "bytes", StringComparison.OrdinalIgnoreCase) &&
                      range.From.Value == existing && range.To.Value >= range.From.Value &&
                      (range.Length is null || range.To.Value < range.Length.Value) &&
                      (response.Content.Headers.ContentLength is null || response.Content.Headers.ContentLength == expectedContentLength);
        if (matches) return response;

        response.Dispose();
        var partialPath = item.Destination + ".download-manager-part";
        if (File.Exists(partialPath)) File.Delete(partialPath);
        actualOffset(0);
        return RequireCompleteResponse(await SendAsync(item, 0, cancellationToken).ConfigureAwait(false));
    }

    private static HttpResponseMessage RequireCompleteResponse(HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.PartialContent) return response;
        var range = response.Content.Headers.ContentRange;
        var complete = range is { From: 0, To: not null, Length: not null } &&
                       string.Equals(range.Unit, "bytes", StringComparison.OrdinalIgnoreCase) &&
                       range.To.Value == range.Length.Value - 1 &&
                       (response.Content.Headers.ContentLength is null || response.Content.Headers.ContentLength == range.Length.Value);
        if (complete) return response;
        response.Dispose();
        throw new InvalidDataException("The server returned an incomplete response after the transfer restarted.");
    }

    private static async Task<HttpResponseMessage> SendAsync(DownloadItem item, long offset, CancellationToken cancellationToken)
    {
        var pluginResponse = await HosterPluginRegistry.Default
            .TryCreateResponseAsync(Client, item, cancellationToken).ConfigureAwait(false);
        if (pluginResponse is not null)
        {
            try
            {
                DownloadRetryPolicy.ThrowIfTransientResponse(pluginResponse);
                return pluginResponse;
            }
            catch
            {
                pluginResponse.Dispose();
                throw;
            }
        }

        using var message = new HttpRequestMessage(HttpMethod.Get, item.Source);
        if (offset > 0) message.Headers.Range = new RangeHeaderValue(offset, null);
        if (!string.IsNullOrWhiteSpace(item.Request.Referrer) && Uri.TryCreate(item.Request.Referrer, UriKind.Absolute, out var referrer))
            message.Headers.Referrer = referrer;
        Accounts.HostAccounts.Apply(message);
        var response = await Client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        try
        {
            DownloadRetryPolicy.ThrowIfTransientResponse(response);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private async Task PersistAsync()
    {
        try
        {
            await _persistenceGate.WaitAsync().ConfigureAwait(false);
            try
            {
                DownloadItem[] snapshot;
                lock (_itemsSync) snapshot = Items.ToArray();
                await _store.SaveAsync(snapshot).ConfigureAwait(false);
            }
            finally { _persistenceGate.Release(); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Persistence failures are surfaced through the queue state, never through URL-bearing logs.
            var message = PersistenceError ??= $"The download queue could not be saved: {ex.Message}";
            PersistenceFailed?.Invoke(message);
        }
    }

    private void StartTransfer(DownloadItem item)
    {
        var task = TransferAsync(item);
        lock (_transferSync) _transfers.Add(task);
    }

    public void Dispose()
    {
        lock (_controls)
        {
            foreach (var control in _controls.Values) control.StopForShutdown();
        }
        Task[] activeTransfers;
        lock (_transferSync) activeTransfers = _transfers.ToArray();
        try { Task.WaitAll(activeTransfers); }
        catch (AggregateException) { /* Individual transfer state is recorded by its own completion path. */ }
        try { PersistAsync().GetAwaiter().GetResult(); }
        catch { /* The saved file remains intact if this best-effort shutdown save cannot run. */ }
        lock (_controls)
        {
            foreach (var control in _controls.Values) control.Dispose();
            _controls.Clear();
        }
    }

    private sealed class TransferControl : IDisposable
    {
        private readonly CancellationTokenSource _source = new();
        private readonly object _sync = new();
        private TaskCompletionSource _resumeGate = CompletedGate();
        public bool InitialBurstDeferred { get; set; }
        public bool CanceledByUser { get; private set; }
        public CancellationToken Token => _source.Token;
        public void Pause()
        {
            lock (_sync)
                if (_resumeGate.Task.IsCompleted)
                    _resumeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        public void Resume()
        {
            lock (_sync) _resumeGate.TrySetResult();
        }
        public Task WaitIfPausedAsync(CancellationToken token)
        {
            Task resumeTask;
            lock (_sync) resumeTask = _resumeGate.Task;
            return resumeTask.WaitAsync(token);
        }
        public void CancelByUser() { CanceledByUser = true; _source.Cancel(); Resume(); }
        public void StopForShutdown() { _source.Cancel(); Resume(); }
        public bool Started { get; set; }
        public bool IsPaused
        {
            get { lock (_sync) return !_resumeGate.Task.IsCompleted; }
        }
        public void Dispose() => _source.Dispose();

        private static TaskCompletionSource CompletedGate()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            gate.SetResult();
            return gate;
        }
    }
}
