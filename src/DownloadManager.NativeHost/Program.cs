using System.Buffers.Binary;
using System.Text.Json;
using DownloadManager.NativeHost;

const int MaximumMessageBytes = 1024 * 1024;
var input = Console.OpenStandardInput();
var output = Console.OpenStandardOutput();
var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

while (true)
{
    var frame = await NativeMessagingProtocol.ReadFrameAsync(input, MaximumMessageBytes);
    if (frame is null) break;

    NativeMessage response;
    try
    {
        var request = NativeMessage.Parse(frame);
        response = request.Type is "capture" or "manual-capture" or "status"
            ? await CapturePipeClient.SendAsync(request)
            : NativeMessage.Error(request.Id, "Unsupported message type.");
    }
    catch (JsonException)
    {
        response = NativeMessage.Error(null, "The extension sent invalid JSON.");
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"Native host request failed: {exception.GetType().Name}: {exception.Message}");
        response = NativeMessage.Error(null, "The download manager could not receive this download.");
    }

    await NativeMessagingProtocol.WriteFrameAsync(output, JsonSerializer.SerializeToUtf8Bytes(response, jsonOptions));
}

internal static class NativeMessagingProtocol
{
    public static async Task<byte[]?> ReadFrameAsync(Stream input, int maximumMessageBytes)
    {
        var prefix = new byte[sizeof(uint)];
        var prefixBytes = await ReadExactlyAsync(input, prefix, allowCleanEof: true);
        if (prefixBytes == 0) return null;
        if (prefixBytes != prefix.Length) throw new InvalidDataException("The native message length prefix was incomplete.");

        var length = BinaryPrimitives.ReadUInt32LittleEndian(prefix);
        if (length == 0 || length > maximumMessageBytes)
            throw new InvalidDataException("The native message size is outside the supported range.");

        var message = new byte[checked((int)length)];
        var received = await ReadExactlyAsync(input, message, allowCleanEof: false);
        if (received != message.Length) throw new InvalidDataException("The native message body was incomplete.");
        return message;
    }

    public static async Task WriteFrameAsync(Stream output, byte[] message)
    {
        var prefix = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(prefix, checked((uint)message.Length));
        await output.WriteAsync(prefix);
        await output.WriteAsync(message);
        await output.FlushAsync();
    }

    private static async Task<int> ReadExactlyAsync(Stream input, byte[] buffer, bool allowCleanEof)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var count = await input.ReadAsync(buffer.AsMemory(read));
            if (count == 0)
            {
                if (read == 0 && allowCleanEof) return 0;
                break;
            }
            read += count;
        }
        return read;
    }
}
