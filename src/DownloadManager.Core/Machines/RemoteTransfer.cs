using System.Diagnostics;
using DownloadManager.Core.Downloads;

namespace DownloadManager.Core.Machines;

/// <summary>
/// Runs one download on a download machine in two stages: the machine fetches the file, then the
/// manager copies it back, resuming from any partial copy, to the destination the user chose.
/// </summary>
internal static class RemoteTransfer
{
    public static async Task RunAsync(DownloadItem item, DownloadMachine machine,
        Func<CancellationToken, Task> waitIfPaused, Action persist, CancellationToken token)
    {
        var client = new MachineClient(machine);
        var country = machine.SupportsNordVpn && machine.UseNordVpn && !string.IsNullOrWhiteSpace(machine.NordVpnCountry)
            ? machine.NordVpnCountry
            : null;
        var vpn = country is null ? string.Empty : $" through NordVPN ({country})";

        // Stage 1: the machine downloads from the source. The agent reuses a job for the same address and
        // file name, so a restart or retry continues instead of starting over.
        item.RetryStatus = $"Downloading on {machine.Name}{vpn}";
        var job = await client.StartJobAsync(new MachineJobRequest(item.Source.AbsoluteUri, item.FileName, item.Request.Referrer, country), token)
            .ConfigureAwait(false);
        while (job.State is "queued" or "connecting" or "downloading")
        {
            await waitIfPaused(token).ConfigureAwait(false);
            item.TotalBytes = job.TotalBytes;
            item.ReceivedBytes = job.ReceivedBytes;
            item.BytesPerSecond = job.BytesPerSecond;
            await Task.Delay(TimeSpan.FromSeconds(1), token).ConfigureAwait(false);
            job = await client.GetJobAsync(job.Id, token).ConfigureAwait(false);
        }
        if (job.State != "completed")
            throw new InvalidOperationException($"{machine.Name} could not download the file: {job.Error ?? job.State}.");

        // Stage 2: copy the finished file back to this computer.
        item.RetryStatus = $"Copying back from {machine.Name}";
        Directory.CreateDirectory(Path.GetDirectoryName(item.Destination)!);
        var partial = item.Destination + ".download-manager-part";
        var existing = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        if (job.TotalBytes is { } total && existing > total) { File.Delete(partial); existing = 0; }
        item.TotalBytes = job.TotalBytes;
        item.ReceivedBytes = existing;
        using (var response = await client.OpenFileAsync(job.Id, existing, token).ConfigureAwait(false))
        {
            if (existing > 0 && response.StatusCode != System.Net.HttpStatusCode.PartialContent) existing = 0;
            await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            await using var output = new FileStream(partial, existing > 0 ? FileMode.Append : FileMode.Create,
                FileAccess.Write, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            item.ReceivedBytes = existing;
            var buffer = new byte[128 * 1024];
            var clock = Stopwatch.StartNew();
            var window = 0L;
            var persistClock = Stopwatch.StartNew();
            while (true)
            {
                await waitIfPaused(token).ConfigureAwait(false);
                var read = await input.ReadAsync(buffer, token).ConfigureAwait(false);
                if (read == 0) break;
                await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                item.ReceivedBytes += read;
                window += read;
                if (clock.Elapsed >= TimeSpan.FromMilliseconds(500))
                {
                    item.BytesPerSecond = window / Math.Max(clock.Elapsed.TotalSeconds, 0.001);
                    window = 0;
                    clock.Restart();
                }
                if (persistClock.Elapsed >= TimeSpan.FromSeconds(2))
                {
                    persistClock.Restart();
                    persist();
                }
            }
            await output.FlushAsync(token).ConfigureAwait(false);
        }
        if (job.TotalBytes is { } expected && new FileInfo(partial).Length != expected)
            throw new InvalidDataException("The copy from the download machine is incomplete; the partial file was kept for a retry.");
        File.Move(partial, item.Destination, overwrite: true);
        item.RetryStatus = null;
        try { await client.DeleteJobAsync(job.Id, CancellationToken.None).ConfigureAwait(false); }
        catch (HttpRequestException) { }
    }
}
