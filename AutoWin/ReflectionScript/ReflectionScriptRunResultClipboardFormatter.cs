using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.Display;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptRunResultClipboardFormatter
{
    public const int DefaultMaxPreviewLength = 300;

    public static string Format(ResultHistoryService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        return Format(service.GetSnapshot(), service.MaxResults);
    }

    public static string Format(IReadOnlyList<RunResult> snapshot, int maxResults, int maxPreviewLength = DefaultMaxPreviewLength)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (maxPreviewLength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPreviewLength), "Preview length cannot be negative.");
        }

        List<string> lines = new()
        {
            "RunResult clipboard: " + snapshot.Count + " / " + maxResults
        };
        int index = 1;
        lines.AddRange(snapshot.Select(result =>
            "#" + index++
            + " | " + result.Name
            + " | " + FormatTypeName(result.ResultType)
            + " | " + FormatResultPreview(result.Result, maxPreviewLength)
            + (string.IsNullOrWhiteSpace(result.Note) ? "" : " | " + result.Note)));
        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatResultPreview(object value, int maxPreviewLength)
    {
        string text = FormatResult(value)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
        return text.Length <= maxPreviewLength
            ? text
            : text[..maxPreviewLength] + "...";
    }

    private static string FormatResult(object value)
    {
        return value is null ? "null" : value.ToString();
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? "null";
    }
}
