namespace WinAutomator.Recording;

using System.Text.Json.Serialization;

public sealed class RecordedWinTarget
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; set; } = "WindowTarget";

    public bool IsUserNamed { get; set; }

    public WindowSelector Selector { get; set; } = new();

    [JsonIgnore]
    public long LastKnownTopWindowHandle { get; set; }

    [JsonIgnore]
    public int LastKnownProcessId { get; set; }

    public AutomationRect? LastKnownBounds { get; set; }

    public List<Guid> SourceStepIds { get; } = [];
}
