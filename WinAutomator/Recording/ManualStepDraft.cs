namespace WinAutomator.Recording;

public sealed class ManualStepDraft
{
    public ManualStepDraft(
        int stepNumber,
        RecordedStepContext context,
        ManualRecordingAction selectedAction)
    {
        this.StepNumber = stepNumber;
        this.Context = context ?? throw new ArgumentNullException(nameof(context));
        this.SelectedAction = selectedAction;
    }

    public int StepNumber { get; }

    public DateTimeOffset StartedAt { get; } = DateTimeOffset.Now;

    public RecordedStepContext Context { get; }

    public RecordedStepContext? EndContext { get; internal set; }

    public ManualRecordingAction SelectedAction { get; internal set; }
}
