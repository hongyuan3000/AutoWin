namespace WinAutomator.Recording;

public sealed class ManualRecorderTransition
{
    public ManualRecorderTransitionKind Kind { get; init; }

    public ManualRecorderState State { get; init; }

    public ManualStepDraft? Draft { get; init; }

    public RecordedStep? Step { get; init; }

    public ManualRecordingAction? Action { get; init; }

    public string Message { get; init; } = "";

    public static ManualRecorderTransition Started(ManualStepDraft draft)
    {
        return new ManualRecorderTransition
        {
            Kind = ManualRecorderTransitionKind.StartedStep,
            State = ManualRecorderState.SelectingAction,
            Draft = draft,
            Action = draft.SelectedAction,
            Message = "Step started. Cycle action, then commit."
        };
    }

    public static ManualRecorderTransition Changed(ManualStepDraft draft)
    {
        return new ManualRecorderTransition
        {
            Kind = ManualRecorderTransitionKind.ChangedAction,
            State = ManualRecorderState.SelectingAction,
            Draft = draft,
            Action = draft.SelectedAction,
            Message = "Action changed."
        };
    }

    public static ManualRecorderTransition Committed(RecordedStep step)
    {
        return new ManualRecorderTransition
        {
            Kind = ManualRecorderTransitionKind.CommittedStep,
            State = ManualRecorderState.Idle,
            Step = step,
            Action = step.Action,
            Message = "Step committed."
        };
    }

    public static ManualRecorderTransition Canceled()
    {
        return new ManualRecorderTransition
        {
            Kind = ManualRecorderTransitionKind.CanceledStep,
            State = ManualRecorderState.Idle,
            Action = ManualRecordingAction.Cancel,
            Message = "Step canceled."
        };
    }

    public static ManualRecorderTransition NoActiveStep()
    {
        return new ManualRecorderTransition
        {
            Kind = ManualRecorderTransitionKind.NoActiveStep,
            State = ManualRecorderState.Idle,
            Message = "No active step."
        };
    }
}
