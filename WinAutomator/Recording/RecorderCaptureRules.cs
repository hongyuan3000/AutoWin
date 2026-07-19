namespace WinAutomator.Recording;

using System.IO;
using System.Text.RegularExpressions;

public static class RecorderCaptureRules
{
    private static readonly HashSet<string> CommonControlClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Edit",
        "ComboBox",
        "ComboBoxEx32",
        "ListBox",
        "SysListView32",
        "SysTreeView32"
    };

    public static void ApplyToNewTargetSelector(
        WindowSelector selector,
        RecordedStepContext context,
        AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.RecorderUseProcessNameForMatchingTitle
            && TryGetProcessNameAsTitle(context.TopWindow, out string stableTitle))
        {
            selector.TopWindowTitle = stableTitle;
            selector.TopWindowTitleMatchMode = TextMatchMode.Partial;
        }

        if (settings.RecorderIgnoreUnstableTopWindowClassNames
            && IsProbablyUnstableClassName(selector.TopWindowClassName))
        {
            selector.TopWindowClassName = null;
            selector.TopWindowClassNameMatchMode = TextMatchMode.Ignore;
        }
    }

    public static void ApplyToStep(RecordedStep step, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(settings);

        bool useChild = ShouldUseChildWindow(step.Context.ChildWindow, settings);
        AutomationRect? bounds = useChild ? step.Context.ChildWindow?.Bounds : step.Context.TopWindow?.Bounds;
        AutomationPoint? point = useChild ? step.Context.MouseChildWindowPoint : step.Context.MouseTopWindowPoint;
        if (bounds is null || point is null)
        {
            return;
        }

        step.CoordinateMode = settings.RecorderChooseNearestCoordinateAnchor
            ? ChooseNearestAnchor(useChild, point.Value, bounds.Value)
            : useChild ? CoordinateMode.ChildWindowTopLeft : CoordinateMode.TopWindowTopLeft;
    }

    public static bool IsProbablyUnstableClassName(string? className)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return false;
        }

        return Regex.IsMatch(className, @"[0-9a-f]{8}[-_][0-9a-f]{4}[-_][0-9a-f]{4}", RegexOptions.IgnoreCase)
            || Regex.IsMatch(className, @"HwndWrapper\[[^\]]+[0-9a-f]{6,}", RegexOptions.IgnoreCase)
            || Regex.IsMatch(className, @"^WindowsForms10\..*\.app\.[0-9a-f]+", RegexOptions.IgnoreCase);
    }

    public static void GetChildClassMatch(
        string? recordedClassName,
        out string? className,
        out TextMatchMode matchMode)
    {
        className = recordedClassName;
        matchMode = string.IsNullOrWhiteSpace(recordedClassName)
            ? TextMatchMode.Ignore
            : TextMatchMode.Exact;
        if (string.IsNullOrWhiteSpace(recordedClassName)
            || !recordedClassName.StartsWith("WindowsForms10.", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        int appMarker = recordedClassName.IndexOf(".app.", StringComparison.OrdinalIgnoreCase);
        if (appMarker > 0)
        {
            className = recordedClassName[..appMarker];
            matchMode = TextMatchMode.StartsWith;
        }
    }

    private static bool TryGetProcessNameAsTitle(RecordedWindowSnapshot? top, out string stableTitle)
    {
        stableTitle = "";
        if (string.IsNullOrWhiteSpace(top?.Title) || string.IsNullOrWhiteSpace(top.ProcessName))
        {
            return false;
        }

        string processName = Path.GetFileNameWithoutExtension(top.ProcessName.Trim());
        if (string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }

        int index = top.Title.IndexOf(processName, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return false;
        }

        stableTitle = top.Title.Substring(index, processName.Length);
        return true;
    }

    private static bool ShouldUseChildWindow(RecordedWindowSnapshot? child, AppSettings settings)
    {
        if (child is null || string.IsNullOrWhiteSpace(child.ClassName))
        {
            return false;
        }

        string className = child.ClassName;
        if (settings.RecorderPreferChildWindowForButtons
            && (string.Equals(className, "Button", StringComparison.OrdinalIgnoreCase)
                || className.StartsWith("WindowsForms10.BUTTON", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return settings.RecorderPreferChildWindowForCommonControls
            && (CommonControlClasses.Contains(className)
                || CommonControlClasses.Any(control => className.Contains(control, StringComparison.OrdinalIgnoreCase)));
    }

    private static CoordinateMode ChooseNearestAnchor(bool child, AutomationPoint point, AutomationRect bounds)
    {
        bool right = point.X > bounds.Width / 2;
        bool bottom = point.Y > bounds.Height / 2;
        if (child)
        {
            return (right, bottom) switch
            {
                (true, true) => CoordinateMode.ChildWindowBottomRight,
                (true, false) => CoordinateMode.ChildWindowTopRight,
                (false, true) => CoordinateMode.ChildWindowBottomLeft,
                _ => CoordinateMode.ChildWindowTopLeft
            };
        }

        return (right, bottom) switch
        {
            (true, true) => CoordinateMode.TopWindowBottomRight,
            (true, false) => CoordinateMode.TopWindowTopRight,
            (false, true) => CoordinateMode.TopWindowBottomLeft,
            _ => CoordinateMode.TopWindowTopLeft
        };
    }
}
