namespace WinAutomator.Recording;

public enum AutomaticMouseButton
{
    Left,
    Right,
    Middle
}

public sealed record AutomaticMouseInput(
    AutomaticMouseButton Button,
    bool IsDown,
    AutomationPoint ScreenPoint,
    DateTimeOffset Timestamp,
    bool IsInjected = false);

public sealed record AutomaticKeyboardInput(
    int VirtualKey,
    string? Text,
    string? SendKeysPattern,
    DateTimeOffset Timestamp,
    bool IsInjected = false);
