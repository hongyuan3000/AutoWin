namespace WinAutomator.Recording;

public sealed class AutomaticStepRecorder
{
    private readonly Func<bool, RecordedStepContext> captureContext;
    private readonly Action<RecordedStep> publishStep;
    private readonly Dictionary<AutomaticMouseButton, MouseDownState> mouseDown = [];
    private readonly TimeSpan keyboardGroupingInterval;
    private readonly TimeSpan doubleClickInterval;
    private readonly int dragThresholdPixels;
    private PendingClick? pendingClick;
    private string keyboardText = "";
    private RecordedStepContext? keyboardContext;
    private DateTimeOffset keyboardFirstInput;
    private DateTimeOffset keyboardLastInput;

    public AutomaticStepRecorder(
        Func<bool, RecordedStepContext> captureContext,
        Action<RecordedStep> publishStep,
        TimeSpan keyboardGroupingInterval,
        TimeSpan? doubleClickInterval = null,
        int dragThresholdPixels = 6)
    {
        this.captureContext = captureContext ?? throw new ArgumentNullException(nameof(captureContext));
        this.publishStep = publishStep ?? throw new ArgumentNullException(nameof(publishStep));
        this.keyboardGroupingInterval = keyboardGroupingInterval;
        this.doubleClickInterval = doubleClickInterval ?? TimeSpan.FromMilliseconds(500);
        this.dragThresholdPixels = Math.Max(1, dragThresholdPixels);
    }

    public void HandleMouse(AutomaticMouseInput input)
    {
        if (input.IsInjected)
        {
            return;
        }

        FlushKeyboard();
        FlushExpired(input.Timestamp);
        if (input.Button != AutomaticMouseButton.Left)
        {
            FlushPendingClick();
        }
        if (input.IsDown)
        {
            this.mouseDown[input.Button] = new MouseDownState(input.ScreenPoint, input.Timestamp, this.captureContext(false));
            return;
        }

        if (!this.mouseDown.Remove(input.Button, out MouseDownState? down))
        {
            return;
        }

        RecordedStepContext endContext = this.captureContext(false);
        if (input.Button == AutomaticMouseButton.Left && IsDrag(down.Point, input.ScreenPoint))
        {
            FlushPendingClick();
            RecordedStep drag = CreateStep(ManualRecordingAction.MouseDrag, down.Context, endContext, down.Timestamp, input.Timestamp);
            drag.Parameters["DragSpeedPixelsPerSecond"] = "4000";
            this.publishStep(drag);
            return;
        }

        ManualRecordingAction action = input.Button switch
        {
            AutomaticMouseButton.Right => ManualRecordingAction.MouseRightClick,
            AutomaticMouseButton.Middle => ManualRecordingAction.MouseMiddleClick,
            _ => ManualRecordingAction.MouseLeftClick
        };
        RecordedStep click = CreateStep(action, endContext, null, input.Timestamp, input.Timestamp);
        if (input.Button != AutomaticMouseButton.Left)
        {
            this.publishStep(click);
            return;
        }

        if (this.pendingClick is not null
            && input.Timestamp - this.pendingClick.Timestamp <= this.doubleClickInterval
            && DistanceSquared(this.pendingClick.Point, input.ScreenPoint) <= this.dragThresholdPixels * this.dragThresholdPixels)
        {
            RecordedStep doubleClick = CreateStep(
                ManualRecordingAction.MouseDoubleClick,
                endContext,
                null,
                this.pendingClick.Timestamp,
                input.Timestamp);
            this.pendingClick = null;
            this.publishStep(doubleClick);
            return;
        }

        FlushPendingClick();
        this.pendingClick = new PendingClick(click, input.ScreenPoint, input.Timestamp);
    }

    public void HandleKeyboard(AutomaticKeyboardInput input)
    {
        if (input.IsInjected)
        {
            return;
        }

        FlushPendingClick();
        FlushExpired(input.Timestamp);
        if (!string.IsNullOrEmpty(input.Text) && string.IsNullOrEmpty(input.SendKeysPattern))
        {
            RecordedStepContext current = this.captureContext(true);
            bool sameTarget = this.keyboardContext?.TopWindow?.HandleValue == current.TopWindow?.HandleValue;
            if (this.keyboardText.Length > 0
                && (!sameTarget || input.Timestamp - this.keyboardLastInput > this.keyboardGroupingInterval))
            {
                FlushKeyboard();
            }

            this.keyboardContext ??= current;
            if (this.keyboardText.Length == 0)
            {
                this.keyboardFirstInput = input.Timestamp;
            }
            this.keyboardText += input.Text;
            this.keyboardLastInput = input.Timestamp;
            return;
        }

        FlushKeyboard();
        if (!string.IsNullOrWhiteSpace(input.SendKeysPattern))
        {
            RecordedStep step = CreateStep(
                ManualRecordingAction.KeyboardSendKey,
                this.captureContext(true),
                null,
                input.Timestamp,
                input.Timestamp);
            step.Parameters["KeyboardInput"] = input.SendKeysPattern;
            this.publishStep(step);
        }
    }

    public void FlushExpired(DateTimeOffset now)
    {
        if (this.keyboardText.Length > 0 && now - this.keyboardLastInput > this.keyboardGroupingInterval)
        {
            FlushKeyboard();
        }
        if (this.pendingClick is not null && now - this.pendingClick.Timestamp > this.doubleClickInterval)
        {
            FlushPendingClick();
        }
    }

    public void Flush()
    {
        FlushKeyboard();
        FlushPendingClick();
        this.mouseDown.Clear();
    }

    private void FlushKeyboard()
    {
        if (this.keyboardText.Length == 0 || this.keyboardContext is null)
        {
            return;
        }

        RecordedStep step = CreateStep(
            ManualRecordingAction.KeyboardSendText,
            this.keyboardContext,
            null,
            this.keyboardFirstInput,
            this.keyboardLastInput);
        step.Parameters["KeyboardInput"] = this.keyboardText;
        this.keyboardText = "";
        this.keyboardContext = null;
        this.publishStep(step);
    }

    private void FlushPendingClick()
    {
        if (this.pendingClick is null)
        {
            return;
        }

        this.publishStep(this.pendingClick.Step);
        this.pendingClick = null;
    }

    private RecordedStep CreateStep(
        ManualRecordingAction action,
        RecordedStepContext context,
        RecordedStepContext? endContext = null,
        DateTimeOffset? startedAt = null,
        DateTimeOffset? completedAt = null)
    {
        return new RecordedStep
        {
            Action = action,
            Context = context,
            EndContext = endContext,
            CaptureStartedAt = startedAt ?? context.CapturedAt,
            CaptureCompletedAt = completedAt ?? endContext?.CapturedAt ?? context.CapturedAt,
            CoordinateMode = context.TopWindow is null ? CoordinateMode.Screen : CoordinateMode.TopWindowTopLeft,
            Origin = RecordingStepOrigin.Automatic
        };
    }

    private bool IsDrag(AutomationPoint start, AutomationPoint end)
        => DistanceSquared(start, end) >= this.dragThresholdPixels * this.dragThresholdPixels;

    private static int DistanceSquared(AutomationPoint first, AutomationPoint second)
    {
        int dx = first.X - second.X;
        int dy = first.Y - second.Y;
        return dx * dx + dy * dy;
    }

    private sealed record MouseDownState(AutomationPoint Point, DateTimeOffset Timestamp, RecordedStepContext Context);

    private sealed record PendingClick(RecordedStep Step, AutomationPoint Point, DateTimeOffset Timestamp);
}
