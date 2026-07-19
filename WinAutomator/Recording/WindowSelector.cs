namespace WinAutomator.Recording;

public sealed class WindowSelector
{
    public string? ProcessName { get; set; }

    public TextMatchMode ProcessNameMatchMode { get; set; } = TextMatchMode.Exact;

    public string? ProcessPath { get; set; }

    public TextMatchMode ProcessPathMatchMode { get; set; } = TextMatchMode.Ignore;

    public string? TopWindowClassName { get; set; }

    public TextMatchMode TopWindowClassNameMatchMode { get; set; } = TextMatchMode.Exact;

    public string? TopWindowTitle { get; set; }

    public TextMatchMode TopWindowTitleMatchMode { get; set; } = TextMatchMode.Exact;

    public string? ChildWindowClassName { get; set; }

    public TextMatchMode ChildWindowClassNameMatchMode { get; set; } = TextMatchMode.Ignore;

    public string? ChildWindowTitle { get; set; }

    public TextMatchMode ChildWindowTitleMatchMode { get; set; } = TextMatchMode.Ignore;

    public AutomationRect? RecordedTopWindowBounds { get; set; }

    public AutomationRect? RecordedChildWindowBounds { get; set; }

    public static WindowSelector FromContext(RecordedStepContext context)
    {
        return FromContext(context, includeChildMatchers: true);
    }

    public static WindowSelector FromContextForTarget(RecordedStepContext context)
    {
        return FromContext(context, includeChildMatchers: false);
    }

    private static WindowSelector FromContext(RecordedStepContext context, bool includeChildMatchers)
    {
        RecordedWindowSnapshot? topWindow = context.TopWindow;
        RecordedWindowSnapshot? childWindow = context.ChildWindow;
        return new WindowSelector
        {
            ProcessName = topWindow?.ProcessName ?? childWindow?.ProcessName,
            ProcessNameMatchMode = string.IsNullOrWhiteSpace(topWindow?.ProcessName ?? childWindow?.ProcessName)
                ? TextMatchMode.Ignore
                : TextMatchMode.Exact,
            TopWindowClassName = topWindow?.ClassName,
            TopWindowClassNameMatchMode = string.IsNullOrWhiteSpace(topWindow?.ClassName)
                ? TextMatchMode.Ignore
                : TextMatchMode.Exact,
            TopWindowTitle = topWindow?.Title,
            TopWindowTitleMatchMode = string.IsNullOrWhiteSpace(topWindow?.Title)
                ? TextMatchMode.Ignore
                : TextMatchMode.Partial,
            ChildWindowClassName = childWindow?.ClassName,
            ChildWindowClassNameMatchMode = !includeChildMatchers || string.IsNullOrWhiteSpace(childWindow?.ClassName)
                ? TextMatchMode.Ignore
                : TextMatchMode.Exact,
            ChildWindowTitle = childWindow?.Title,
            ChildWindowTitleMatchMode = !includeChildMatchers || string.IsNullOrWhiteSpace(childWindow?.Title)
                ? TextMatchMode.Ignore
                : TextMatchMode.Partial,
            RecordedTopWindowBounds = topWindow?.Bounds,
            RecordedChildWindowBounds = childWindow?.Bounds
        };
    }
}
