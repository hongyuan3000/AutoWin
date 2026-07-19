namespace WinAutomator.Recording;

using System.Text.Json.Serialization;

public sealed class RecordedWindowSnapshot
{
    [JsonIgnore]
    public long HandleValue { get; init; }

    [JsonIgnore]
    public int ProcessId { get; init; }

    public string? ProcessName { get; init; }

    public string? ProcessPath { get; init; }

    public string? ClassName { get; init; }

    public string? Title { get; init; }

    public AutomationRect Bounds { get; init; }

    public bool IsVisible { get; init; }

    public bool IsForeground { get; init; }
}
