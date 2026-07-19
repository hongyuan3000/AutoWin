namespace WinAutomator.Recording;

public enum RecordingCaptureMode
{
    Manual,
    Automatic
}

public enum RecordingInsertMode
{
    Append,
    InsertBefore,
    InsertAfter,
    ReplaceSelected
}

public enum RecordingStepOrigin
{
    Manual,
    Automatic,
    Generated
}
