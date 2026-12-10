using System.Text.Json;

namespace DownloadManager.NativeHost;

internal sealed record NativeMessage(
    string? Type,
    string? Id,
    string? Url,
    string? FileName,
    string? ContentType,
    string? Referrer,
    long? ExpectedBytes,
    string? Status,
    string? Message,
    bool? Connected = null)
{
    public static NativeMessage Parse(ReadOnlyMemory<byte> json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("A native message must be an object.");

        var type = ReadString(root, "type");
        var id = ReadString(root, "id");
        if (type == "status") return new NativeMessage(type, id, null, null, null, null, null, null, null);
        if (type is not ("capture" or "manual-capture"))
            return new NativeMessage(type, id, null, null, null, null, null, null, null);

        var url = ReadString(root, "url");
        var fileName = ReadString(root, "fileName");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https"))
            throw new JsonException("The captured URL must use HTTP or HTTPS.");
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 1024 || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new JsonException("The captured file name is invalid.");

        var expectedBytes = root.TryGetProperty("expectedBytes", out var bytes) && bytes.TryGetInt64(out var parsedBytes)
            ? parsedBytes
            : (long?)null;
        if (expectedBytes < 0) expectedBytes = null;

        return new NativeMessage(
            type,
            id,
            source.AbsoluteUri,
            fileName,
            ReadString(root, "contentType"),
            ReadString(root, "referrer"),
            expectedBytes,
            null,
            null);
    }

    public static NativeMessage Accepted(string? id) => new(null, id, null, null, null, null, null, "accepted", null);
    public static NativeMessage Canceled(string? id) => new(null, id, null, null, null, null, null, "canceled", null);
    public static NativeMessage Error(string? id, string message) => new(null, id, null, null, null, null, null, "error", message);
    public static NativeMessage CreateStatus(string? id, bool connected) => new("status", id, null, null, null, null, null, null, null, connected);

    private static string? ReadString(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
