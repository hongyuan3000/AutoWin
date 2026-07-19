namespace WinAutomator.Recording;

public static class StepActivationPolicy
{
    public const string ActivateTargetBeforeRunParameter = "ActivateTargetBeforeRun";

    public static bool ShouldActivateByDefault(ManualRecordingAction action)
    {
        return action is ManualRecordingAction.MouseLeftClick
            or ManualRecordingAction.MouseRightClick
            or ManualRecordingAction.MouseMiddleClick
            or ManualRecordingAction.MouseDoubleClick
            or ManualRecordingAction.MouseMove
            or ManualRecordingAction.MouseLeftDown
            or ManualRecordingAction.MouseLeftUp
            or ManualRecordingAction.MouseRightDown
            or ManualRecordingAction.MouseRightUp
            or ManualRecordingAction.MouseDrag
            or ManualRecordingAction.ImageAction
            or ManualRecordingAction.KeyboardSendKey
            or ManualRecordingAction.KeyboardSendText
            or ManualRecordingAction.ClipboardSetText
            or ManualRecordingAction.OCR_ClickText;
    }
}
