using System.Text.RegularExpressions;

namespace WinAutomator.Recording;

public static class WindowSelectorMatcher
{
    public static bool Matches(WindowSelector selector, RecordedStepContext context, out string message)
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(context);

        return Matches(selector, context.TopWindow, context.ChildWindow, out message);
    }

    public static bool Matches(
        WindowSelector selector,
        RecordedWindowSnapshot? top,
        RecordedWindowSnapshot? child,
        out string message)
    {
        ArgumentNullException.ThrowIfNull(selector);

        List<string> failures = [];

        Check("process", top?.ProcessName ?? child?.ProcessName, selector.ProcessName, selector.ProcessNameMatchMode, failures);
        Check("process path", top?.ProcessPath ?? child?.ProcessPath, selector.ProcessPath, selector.ProcessPathMatchMode, failures);
        Check("top class", top?.ClassName, selector.TopWindowClassName, selector.TopWindowClassNameMatchMode, failures);
        Check("top title", top?.Title, selector.TopWindowTitle, selector.TopWindowTitleMatchMode, failures);
        Check("child class", child?.ClassName, selector.ChildWindowClassName, selector.ChildWindowClassNameMatchMode, failures);
        Check("child text", child?.Title, selector.ChildWindowTitle, selector.ChildWindowTitleMatchMode, failures);

        if (failures.Count == 0)
        {
            message = "Selector matched current window under mouse.";
            return true;
        }

        message = "Selector did not match: " + string.Join("; ", failures);
        return false;
    }

    private static void Check(
        string label,
        string? actual,
        string? expected,
        TextMatchMode mode,
        List<string> failures)
    {
        if (mode == TextMatchMode.Ignore)
        {
            return;
        }

        if (!TextMatches(actual ?? "", expected ?? "", mode))
        {
            failures.Add(label + " expected " + mode + " '" + expected + "' but was '" + actual + "'");
        }
    }

    public static bool TextMatches(string actual, string expected, TextMatchMode mode)
    {
        return mode switch
        {
            TextMatchMode.Exact => string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
            TextMatchMode.Partial => actual.Contains(expected, StringComparison.OrdinalIgnoreCase),
            TextMatchMode.StartsWith => actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase),
            TextMatchMode.RegularExpression => Regex.IsMatch(actual, expected, RegexOptions.IgnoreCase),
            TextMatchMode.Ignore => true,
            _ => false
        };
    }
}
