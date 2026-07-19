namespace WinAutomator.Recording;

public sealed class RecordedStepContext
{
    public DateTimeOffset CapturedAt { get; init; } = DateTimeOffset.Now;

    public AutomationPoint MouseScreenPoint { get; init; }

    public AutomationPoint? MouseTopWindowPoint { get; init; }

    public AutomationPoint? MouseChildWindowPoint { get; init; }

    public RecordedWindowSnapshot? ForegroundWindow { get; init; }

    public RecordedWindowSnapshot? TopWindow { get; init; }

    public RecordedWindowSnapshot? ChildWindow { get; init; }

    public Guid? CursorNeighborhoodImageAssetId { get; init; }

    public Guid? ChildWindowImageAssetId { get; init; }

    public Guid? TopWindowImageAssetId { get; init; }
}
