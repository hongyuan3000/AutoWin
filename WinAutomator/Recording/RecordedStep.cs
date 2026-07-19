namespace WinAutomator.Recording;

public sealed class RecordedStep
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public int Number { get; set; }

    public ManualRecordingAction Action { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.Now;

    public DateTimeOffset? CaptureStartedAt { get; set; }

    public DateTimeOffset? CaptureCompletedAt { get; set; }

    public RecordingStepOrigin Origin { get; set; } = RecordingStepOrigin.Manual;

    public bool IsEdited { get; set; }

    public RecordedStepContext Context { get; init; } = new();

    public RecordedStepContext? EndContext { get; init; }

    public WindowSelector TargetWindow { get; set; } = new();

    public Guid? TargetId { get; set; }

    public CoordinateMode CoordinateMode { get; set; } = CoordinateMode.TopWindowTopLeft;

    public Dictionary<string, string> Parameters { get; init; } = new(StringComparer.Ordinal);

    public string? Notes { get; set; }

    public string DisplayTargetName { get; set; } = "";

    public string DisplayActionName { get; set; } = "";

    public static RecordedStep FromDraft(ManualStepDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        return new RecordedStep
        {
            Number = draft.StepNumber,
            Action = draft.SelectedAction,
            Context = draft.Context,
            EndContext = draft.EndContext,
            TargetWindow = WindowSelector.FromContext(draft.Context),
            CoordinateMode = ChooseDefaultCoordinateMode(draft.Context)
        };
    }

    private static CoordinateMode ChooseDefaultCoordinateMode(RecordedStepContext context)
    {
        if (context.TopWindow is not null && context.MouseTopWindowPoint is not null)
        {
            return CoordinateMode.TopWindowTopLeft;
        }

        if (context.ChildWindow is not null && context.MouseChildWindowPoint is not null)
        {
            return CoordinateMode.ChildWindowTopLeft;
        }

        return CoordinateMode.Screen;
    }
}
