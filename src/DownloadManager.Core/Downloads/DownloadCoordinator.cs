using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;

namespace DownloadManager.Core.Downloads;

public sealed class DownloadCoordinator : IDisposable
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10)
    });

    private readonly Dictionary<Guid, TransferControl> _controls = [];
    private readonly SemaphoreSlim _slotGate = new(4, 4);

    public ObservableCollection<DownloadItem> Items { get; } = [];
    public BrotherModeSettings BrotherMode { get; set; } = new();
    public DateTimeOffset BrotherModeStartedAt { get; set; } = DateTimeOffset.Now;
    public event EventHandler<DownloadItem>? ItemAdded;

    public DownloadItem Enqueue(DownloadRequest request)
    {
        var item = new DownloadItem(request);
        lock (_controls) _controls[item.Id] = new TransferControl();
        Items.Insert(0, item);
        ItemAdded?.Invoke(this, item);
        _ = TransferAsync(item);
        return item;
    }

    public void Pause(DownloadItem item)
    {
        lock (_controls)
        {
            if (_controls.TryGetValue(item.Id, out var control) && item.State == DownloadState.Downloading)
            {
                control.Pause();
                item.State = DownloadState.Paused;
            }
        }
    }

    public void Resume(DownloadItem item)
    {
        lock (_controls)
        {
            if (_controls.TryGetValue(item.Id, out var control) && item.State == DownloadState.Paused)
            {
                item.State = DownloadState.Downloading;
                control.Resume();
            }
        }
    }

    public void Cancel(DownloadItem item)
    {
        lock (_controls)
            if (_controls.TryGetValue(item.Id, out var control)) control.Cancel();
    }

    private async Task TransferAsync(DownloadItem item)
    {
        var control = _controls[item.Id];
        var temporaryPath = item.Destination + ".download-manager-part";
        var slotAcquired = false;
        try
        {
            if (item.Request.NotBefore is { } notBefore && notBefore > DateTimeOffset.Now)
            {
                item.State = DownloadState.Deferred;
                await Task.Delay(notBefore - DateTimeOffset.Now, control.Token);
            }
            await _slotGate.WaitAsync(control.Token);
            slotAcquired = true;
            item.State = DownloadState.Downloading;
            Directory.CreateDirectory(Path.GetDirectoryName(item.Destination)!);
            var existing = File.Exists(temporaryPath) ? new FileInfo(temporaryPath).Length : 0;
            using var message = new HttpRequestMessage(HttpMethod.Get, item.Source);
            if (existing > 0) message.Headers.Range = new RangeHeaderValue(existing, null);
            if (!string.IsNullOrWhiteSpace(item.Request.Referrer) && Uri.TryCreate(item.Request.Referrer, UriKind.Absolute, out var referrer))
                message.Headers.Referrer = referrer;

            using var response = await Client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, control.Token);
            if (existing > 0 && response.StatusCode != HttpStatusCode.PartialContent)
            {
                existing = 0;
                File.Delete(temporaryPath);
            }
            response.EnsureSuccessStatusCode();
            item.TotalBytes = response.Content.Headers.ContentRange?.Length ??
                              (response.Content.Headers.ContentLength is long length ? existing + length : item.TotalBytes);

            await using var input = await response.Content.ReadAsStreamAsync(control.Token);
            await using var output = new FileStream(temporaryPath, existing > 0 ? FileMode.Append : FileMode.Create,
                FileAccess.Write, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            var buffer = new byte[128 * 1024];
            var clock = Stopwatch.StartNew();
            var windowBytes = 0L;
            item.ReceivedBytes = existing;

            while (true)
            {
                await control.WaitIfPausedAsync(control.Token);
                var now = DateTimeOffset.Now;
                if (!control.InitialBurstDeferred && BrotherMode.GetDeferredResume(now, item.ReceivedBytes) is { } resumeAt)
                {
                    control.InitialBurstDeferred = true;
                    item.State = DownloadState.Deferred;
                    await Task.Delay(resumeAt - now, control.Token);
                    item.State = DownloadState.Downloading;
                }
                var read = await input.ReadAsync(buffer, control.Token);
                if (read == 0) break;
                await output.WriteAsync(buffer.AsMemory(0, read), control.Token);
                item.ReceivedBytes += read;
                windowBytes += read;

                if (clock.Elapsed >= TimeSpan.FromMilliseconds(500))
                {
                    item.BytesPerSecond = windowBytes / Math.Max(clock.Elapsed.TotalSeconds, 0.001);
                    windowBytes = 0;
                    clock.Restart();
                }

                var speedLimit = BrotherMode.GetSpeedLimit(DateTimeOffset.Now, BrotherModeStartedAt, item.TotalBytes, item.ReceivedBytes);
                if (speedLimit is > 0)
                {
                    var expected = TimeSpan.FromSeconds(item.ReceivedBytes / (double)speedLimit.Value);
                    var actual = TimeSpan.FromSeconds((DateTimeOffset.UtcNow - item.CreatedAt).TotalSeconds);
                    var delay = expected - actual;
                    if (delay > TimeSpan.FromMilliseconds(15)) await Task.Delay(delay, control.Token);
                }
            }

            await output.FlushAsync(control.Token);
            output.Close();
            File.Move(temporaryPath, item.Destination, overwrite: true);
            item.BytesPerSecond = 0;
            item.State = DownloadState.Completed;
        }
        catch (OperationCanceledException)
        {
            item.State = DownloadState.Canceled;
        }
        catch (Exception ex)
        {
            item.Error = ex.Message;
            item.State = DownloadState.Failed;
        }
        finally
        {
            if (slotAcquired) _slotGate.Release();
        }
    }

    public void Dispose()
    {
        lock (_controls)
        {
            foreach (var control in _controls.Values) control.Dispose();
            _controls.Clear();
        }
        _slotGate.Dispose();
    }

    private sealed class TransferControl : IDisposable
    {
        private readonly CancellationTokenSource _source = new();
        private readonly object _sync = new();
        private TaskCompletionSource _resumeGate = CompletedGate();
        public bool InitialBurstDeferred { get; set; }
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
        public void Cancel() { _source.Cancel(); Resume(); }
        public void Dispose() => _source.Dispose();

        private static TaskCompletionSource CompletedGate()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            gate.SetResult();
            return gate;
        }
    }
}
