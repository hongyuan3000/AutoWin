namespace WinAutomator.Recording;

public sealed class ManualStepRecorder
{
    private static readonly ManualRecordingAction[] DefaultActionCycle =
    [
        ManualRecordingAction.MouseLeftClick,
        ManualRecordingAction.MouseRightClick,
        ManualRecordingAction.MouseMiddleClick,
        ManualRecordingAction.MouseDoubleClick,
        ManualRecordingAction.MouseMove,
        ManualRecordingAction.MouseLeftDown,
        ManualRecordingAction.MouseLeftUp,
        ManualRecordingAction.MouseRightDown,
        ManualRecordingAction.MouseRightUp,
        ManualRecordingAction.MouseDrag,
        ManualRecordingAction.KeyboardSendKey,
        ManualRecordingAction.KeyboardSendText,
        ManualRecordingAction.ClipboardSetText,
        ManualRecordingAction.WindowMove,
        ManualRecordingAction.WindowResize,
        ManualRecordingAction.WindowAction,
        ManualRecordingAction.Wait,
        ManualRecordingAction.WaitWindowAppear,
        ManualRecordingAction.WaitWindowDisappear,
        ManualRecordingAction.FindImage,
        ManualRecordingAction.ImageAction,
        ManualRecordingAction.OCR_WaitTextAppear,
        ManualRecordingAction.OCR_WaitTextDisappear,
        ManualRecordingAction.OCR_ClickText,
        ManualRecordingAction.OCR_ReadText,
        ManualRecordingAction.OCR_AssertText,
        ManualRecordingAction.OCR_CaptureRegion,
        ManualRecordingAction.ScreenCapture,
        ManualRecordingAction.Cancel
    ];

    private readonly IManualStepCaptureProvider captureProvider;
    private readonly List<ManualRecordingAction> actionCycle;

    public ManualStepRecorder(
        IManualStepCaptureProvider captureProvider,
        RecordedAutomation? recording = null,
        IEnumerable<ManualRecordingAction>? actionCycle = null)
    {
        this.captureProvider = captureProvider ?? throw new ArgumentNullException(nameof(captureProvider));
        this.Recording = recording ?? new RecordedAutomation();
        this.actionCycle = NormalizeActionCycle(actionCycle);
    }

    public RecordedAutomation Recording { get; }

    public ManualRecorderState State { get; private set; }

    public ManualStepDraft? CurrentDraft { get; private set; }

    public IReadOnlyList<ManualRecordingAction> ActionCycle => this.actionCycle;

    public ManualRecorderTransition BeginOrCommitStep()
    {
        if (this.State == ManualRecorderState.Idle)
        {
            return BeginStep();
        }

        return CommitCurrentStep();
    }

    public ManualRecorderTransition CycleNextAction()
    {
        return CycleAction(1);
    }

    public ManualRecorderTransition CyclePreviousAction()
    {
        return CycleAction(-1);
    }

    public ManualRecorderTransition SelectAction(ManualRecordingAction action)
    {
        if (this.CurrentDraft is null)
        {
            return ManualRecorderTransition.NoActiveStep();
        }

        this.CurrentDraft.SelectedAction = action;
        return ManualRecorderTransition.Changed(this.CurrentDraft);
    }

    public ManualRecorderTransition CancelCurrentStep()
    {
        this.CurrentDraft = null;
        this.State = ManualRecorderState.Idle;
        return ManualRecorderTransition.Canceled();
    }

    private ManualRecorderTransition BeginStep()
    {
        RecordedStepContext context = this.captureProvider.CaptureStepContext();
        ManualStepDraft draft = new(this.Recording.NextStepNumber, context, this.actionCycle[0]);
        this.CurrentDraft = draft;
        this.State = ManualRecorderState.SelectingAction;
        return ManualRecorderTransition.Started(draft);
    }

    private ManualRecorderTransition CommitCurrentStep()
    {
        if (this.CurrentDraft is null)
        {
            this.State = ManualRecorderState.Idle;
            return ManualRecorderTransition.NoActiveStep();
        }

        if (this.CurrentDraft.SelectedAction is ManualRecordingAction.Cancel or ManualRecordingAction.None)
        {
            return CancelCurrentStep();
        }

        if (IsTwoPointAction(this.CurrentDraft.SelectedAction))
        {
            this.CurrentDraft.EndContext = this.captureProvider.CaptureStepContext();
        }

        RecordedStep step = RecordedStep.FromDraft(this.CurrentDraft);
        this.Recording.Steps.Add(step);
        this.CurrentDraft = null;
        this.State = ManualRecorderState.Idle;
        return ManualRecorderTransition.Committed(step);
    }

    private static bool IsTwoPointAction(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.MouseDrag
            or ManualRecordingAction.ScreenCapture
            or ManualRecordingAction.FindImage
            or ManualRecordingAction.OCR_CaptureRegion;
    }

    private ManualRecorderTransition CycleAction(int direction)
    {
        if (this.CurrentDraft is null)
        {
            return ManualRecorderTransition.NoActiveStep();
        }

        int currentIndex = this.actionCycle.IndexOf(this.CurrentDraft.SelectedAction);
        if (currentIndex < 0)
        {
            currentIndex = 0;
        }

        int nextIndex = (currentIndex + direction) % this.actionCycle.Count;
        if (nextIndex < 0)
        {
            nextIndex += this.actionCycle.Count;
        }

        this.CurrentDraft.SelectedAction = this.actionCycle[nextIndex];
        return ManualRecorderTransition.Changed(this.CurrentDraft);
    }

    private static List<ManualRecordingAction> NormalizeActionCycle(IEnumerable<ManualRecordingAction>? actionCycle)
    {
        List<ManualRecordingAction> normalized = (actionCycle ?? DefaultActionCycle)
            .Where(action => action != ManualRecordingAction.None)
            .Distinct()
            .ToList();

        if (normalized.Count == 0)
        {
            throw new ArgumentException("Action cycle must contain at least one action.", nameof(actionCycle));
        }

        if (!normalized.Contains(ManualRecordingAction.Cancel))
        {
            normalized.Add(ManualRecordingAction.Cancel);
        }

        return normalized;
    }
}
