using System.Text.Json;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.LinkGrabber;

/// <summary>
/// One job from a JDownloader-style .crawljob file: links (in <see cref="Text"/>) plus how to add them.
/// Both crawljob formats are read: key=value lines, and a JSON array of job objects.
/// </summary>
public sealed record CrawlJob
{
    public string Text { get; init; } = string.Empty;
    public string? PackageName { get; init; }
    public string? DownloadFolder { get; init; }
    public string? FileName { get; init; }
    public bool AutoStart { get; init; }
    public bool AutoConfirm { get; init; }
    public bool Enabled { get; init; } = true;
    public bool? DeepAnalyse { get; init; }
    public IReadOnlyList<string> ExtractPasswords { get; init; } = [];
    public string? Comment { get; init; }
}

public static class CrawlJobParser
{
    private static readonly Regex Protocol = new(@"^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static IReadOnlyList<CrawlJob> Parse(string content)
    {
        var trimmed = content.TrimStart('﻿', ' ', '\t', '\r', '\n');
        return trimmed.StartsWith('[') ? ParseJson(trimmed) : ParseProperties(content);
    }

    private static IReadOnlyList<CrawlJob> ParseJson(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var jobs = new List<CrawlJob>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object) continue;
            var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            var passwords = new List<string>();
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals("extractPasswords") && property.Value.ValueKind == JsonValueKind.Array)
                    passwords.AddRange(property.Value.EnumerateArray().Select(item => item.GetString()).OfType<string>());
                else
                    values[property.Name] = property.Value.ValueKind switch
                    {
                        JsonValueKind.String => property.Value.GetString(),
                        JsonValueKind.True => "true",
                        JsonValueKind.False => "false",
                        JsonValueKind.Null => null,
                        _ => property.Value.GetRawText()
                    };
            }
            if (Build(values, passwords) is { } job) jobs.Add(job);
        }
        return jobs;
    }

    /// <summary>The key=value form: lines with links join the text, a repeated key starts a new job, resttext= takes every later line.</summary>
    private static IReadOnlyList<CrawlJob> ParseProperties(string content)
    {
        var jobs = new List<CrawlJob>();
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var rawLinks = new List<string>();
        List<string>? restText = null;

        void Flush()
        {
            if (Build(values, null) is { } job) jobs.Add(job);
            values.Clear();
        }

        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.Trim();
            if (restText is not null)
            {
                if (line.Length > 0) restText.Add(line);
                continue;
            }
            if (line.StartsWith('#')) continue;
            if (Protocol.IsMatch(line))
            {
                rawLinks.Add(line);
                continue;
            }
            var equals = line.IndexOf('=');
            if (equals <= 0)
            {
                if (values.ContainsKey("text")) Flush();
                continue;
            }
            var key = line[..equals].Trim();
            // The property form writes a backslash as two backslashes.
            var value = line[(equals + 1)..].Trim().Replace(@"\\", @"\");
            if (key.Equals("resttext", StringComparison.OrdinalIgnoreCase))
            {
                restText = new List<string>();
                if (value.Length > 0) restText.Add(value);
                continue;
            }
            if (values.ContainsKey(key) && values.ContainsKey("text")) Flush();
            values[key] = value;
        }

        var extra = new List<string>();
        if (restText is { Count: > 0 }) extra.AddRange(restText);
        extra.AddRange(rawLinks);
        if (extra.Count > 0)
            values["text"] = string.Join("\n", extra) + (values.TryGetValue("text", out var existing) && !string.IsNullOrEmpty(existing) ? "\n" + existing : string.Empty);
        Flush();
        return jobs;
    }

    private static CrawlJob? Build(Dictionary<string, string?> values, IReadOnlyList<string>? passwords)
    {
        string? Get(string key) => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) && !value.Equals("null", StringComparison.OrdinalIgnoreCase) ? value : null;
        bool Flag(string key, bool fallback) => Get(key)?.ToUpperInvariant() switch { "TRUE" => true, "FALSE" => false, _ => fallback };
        var text = Get("text");
        if (string.IsNullOrWhiteSpace(text)) return null;
        var list = passwords ?? ReadList(Get("extractPasswords"));
        return new CrawlJob
        {
            Text = text,
            PackageName = Get("packageName"),
            DownloadFolder = Get("downloadFolder"),
            FileName = Get("filename"),
            AutoStart = Flag("autoStart", false) || Flag("forcedStart", false),
            AutoConfirm = Flag("autoConfirm", false),
            Enabled = Flag("enabled", true),
            DeepAnalyse = Get("deepAnalyseEnabled") is null ? null : Flag("deepAnalyseEnabled", false),
            ExtractPasswords = list,
            Comment = Get("comment")
        };
    }

    /// <summary>Reads ["a","b"] or a,b.</summary>
    private static IReadOnlyList<string> ReadList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        if (value.StartsWith('['))
        {
            try
            {
                return JsonSerializer.Deserialize<string[]>(value)?.Where(item => !string.IsNullOrEmpty(item)).ToArray() ?? [];
            }
            catch (JsonException)
            {
            }
        }
        return value.Trim('[', ']').Split(',').Select(item => item.Trim().Trim('"')).Where(item => item.Length > 0).ToArray();
    }
}
