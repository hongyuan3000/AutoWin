namespace WinAutomator.Recording;

public static class WinTargetMatcher
{
    public static RecordedWinTarget? FindForRecording(
        IEnumerable<RecordedWinTarget> targets,
        RecordedStepContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        RecordedWinTarget[] targetArray = (targets ?? []).ToArray();
        RecordedWinTarget? byHandle = FindByTopWindowHandle(targetArray, context.TopWindow);
        if (byHandle is not null)
        {
            return byHandle;
        }

        RecordedWinTarget[] selectorMatches = targetArray
            .Where(target => target.LastKnownTopWindowHandle == 0)
            .Where(target => WindowSelectorMatcher.Matches(
                target.Selector,
                context.TopWindow,
                null,
                out _))
            .ToArray();
        return selectorMatches.Length == 1 ? selectorMatches[0] : null;
    }

    public static RecordedWinTarget? FindByTopWindowHandle(IEnumerable<RecordedWinTarget> targets, RecordedWindowSnapshot? topWindow)
    {
        if (topWindow is null || topWindow.HandleValue == 0)
        {
            return null;
        }

        return (targets ?? [])
            .FirstOrDefault(target =>
                target.LastKnownTopWindowHandle == topWindow.HandleValue
                && (target.LastKnownProcessId == 0 || target.LastKnownProcessId == topWindow.ProcessId));
    }

}
