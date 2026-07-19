using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WinAutomator.Recording;

public static class RuntimeWindowResolver
{
    public static IReadOnlyList<RecordedWindowSnapshot> FindDirectChildren(
        long parentWindowHandle,
        string? windowText,
        TextMatchMode windowTextMatchMode,
        string? className,
        TextMatchMode classNameMatchMode,
        bool visibleOnly = true)
    {
        IntPtr parentHwnd = new(parentWindowHandle);
        if (parentHwnd == IntPtr.Zero)
        {
            return [];
        }

        WindowSelector childSelector = new()
        {
            ProcessNameMatchMode = TextMatchMode.Ignore,
            ProcessPathMatchMode = TextMatchMode.Ignore,
            TopWindowClassNameMatchMode = TextMatchMode.Ignore,
            TopWindowTitleMatchMode = TextMatchMode.Ignore,
            ChildWindowClassName = className,
            ChildWindowClassNameMatchMode = string.IsNullOrWhiteSpace(className)
                ? TextMatchMode.Ignore
                : classNameMatchMode,
            ChildWindowTitle = windowText,
            ChildWindowTitleMatchMode = string.IsNullOrWhiteSpace(windowText)
                ? TextMatchMode.Ignore
                : windowTextMatchMode
        };

        List<RecordedWindowSnapshot> children = [];
        IntPtr childHwnd = GetWindow(parentHwnd, GwChild);
        while (childHwnd != IntPtr.Zero)
        {
            RecordedWindowSnapshot? child = CaptureWindow(childHwnd);
            if (child is not null
                && (!visibleOnly || child.IsVisible)
                && WindowSelectorMatcher.Matches(childSelector, null, child, out _))
            {
                children.Add(child);
            }

            childHwnd = GetWindow(childHwnd, GwHwndNext);
        }

        return children;
    }

    public static bool TryFindWindow(
        string? windowText,
        TextMatchMode windowTextMatchMode,
        string? className,
        TextMatchMode classNameMatchMode,
        out RecordedWindowSnapshot topWindow)
    {
        WindowSelector selector = new()
        {
            ProcessNameMatchMode = TextMatchMode.Ignore,
            ProcessPathMatchMode = TextMatchMode.Ignore,
            TopWindowClassName = className,
            TopWindowClassNameMatchMode = string.IsNullOrWhiteSpace(className)
                ? TextMatchMode.Ignore
                : classNameMatchMode,
            TopWindowTitle = windowText,
            TopWindowTitleMatchMode = string.IsNullOrWhiteSpace(windowText)
                ? TextMatchMode.Ignore
                : windowTextMatchMode,
            ChildWindowClassNameMatchMode = TextMatchMode.Ignore,
            ChildWindowTitleMatchMode = TextMatchMode.Ignore
        };
        return TryFind(selector, out topWindow, out _);
    }

    public static bool TryFindByProcess(
        string processName,
        bool fullPath,
        out RecordedWindowSnapshot topWindow)
    {
        topWindow = null!;
        string requested = fullPath
            ? NormalizeProcessPath(processName)
            : NormalizeProcessFileName(processName);
        if (string.IsNullOrWhiteSpace(requested))
        {
            return false;
        }

        IntPtr foregroundHwnd = GetForegroundWindow();
        RecordedWindowSnapshot? foreground = CaptureWindow(foregroundHwnd);
        if (foreground is not null && foreground.IsVisible && ProcessMatches(foreground, requested, fullPath))
        {
            topWindow = foreground;
            return true;
        }

        foreach (IntPtr hwnd in EnumerateTopLevelWindows())
        {
            if (hwnd == foregroundHwnd)
            {
                continue;
            }

            RecordedWindowSnapshot? candidate = CaptureWindow(hwnd);
            if (candidate is not null && candidate.IsVisible && ProcessMatches(candidate, requested, fullPath))
            {
                topWindow = candidate;
                return true;
            }
        }

        return false;
    }

    public static bool TryFindByProcessAndBounds(
        string processName,
        AutomationRect expectedBounds,
        int tolerancePixels,
        out RecordedWindowSnapshot topWindow)
    {
        topWindow = null!;
        string requested = NormalizeProcessFileName(processName);
        int tolerance = Math.Max(0, tolerancePixels);
        foreach (IntPtr hwnd in EnumerateTopLevelWindows())
        {
            RecordedWindowSnapshot? candidate = CaptureWindow(hwnd);
            if (candidate is not null
                && candidate.IsVisible
                && ProcessMatches(candidate, requested, fullPath: false)
                && Math.Abs(candidate.Bounds.X - expectedBounds.X) <= tolerance
                && Math.Abs(candidate.Bounds.Y - expectedBounds.Y) <= tolerance
                && Math.Abs(candidate.Bounds.Width - expectedBounds.Width) <= tolerance
                && Math.Abs(candidate.Bounds.Height - expectedBounds.Height) <= tolerance)
            {
                topWindow = candidate;
                return true;
            }
        }
        return false;
    }

    public static bool TryFindChild(
        long topWindowHandle,
        RecordedWindowSnapshot recordedChild,
        out RecordedWindowSnapshot childWindow)
    {
        ArgumentNullException.ThrowIfNull(recordedChild);
        return TryFindChild(
            topWindowHandle,
            recordedChild.HandleValue,
            recordedChild.ClassName,
            recordedChild.Title,
            string.IsNullOrWhiteSpace(recordedChild.ClassName) ? TextMatchMode.Ignore : TextMatchMode.Exact,
            string.IsNullOrWhiteSpace(recordedChild.Title) ? TextMatchMode.Ignore : TextMatchMode.Exact,
            out childWindow);
    }

    public static bool TryFindChild(
        long topWindowHandle,
        string? className,
        string? title,
        TextMatchMode classMatchMode,
        TextMatchMode titleMatchMode,
        out RecordedWindowSnapshot childWindow)
    {
        return TryFindChild(
            topWindowHandle,
            0,
            className,
            title,
            classMatchMode,
            titleMatchMode,
            out childWindow);
    }

    public static bool TryFind(RecordedWinTarget target, out RecordedWindowSnapshot topWindow, out RecordedWindowSnapshot? childWindow)
    {
        ArgumentNullException.ThrowIfNull(target);
        topWindow = null!;
        childWindow = null;

        if (target.LastKnownTopWindowHandle != 0)
        {
            RecordedWindowSnapshot? top = CaptureWindow(new IntPtr(target.LastKnownTopWindowHandle));
            if (top is not null
                && top.IsVisible
                && (target.LastKnownProcessId == 0 || top.ProcessId == target.LastKnownProcessId)
                && TopWindowMatchesIgnoringTitle(target.Selector, top))
            {
                topWindow = top;
                if (SelectorNeedsChild(target.Selector))
                {
                    foreach (IntPtr childHwnd in EnumerateChildWindows(new IntPtr(target.LastKnownTopWindowHandle)))
                    {
                        RecordedWindowSnapshot? child = CaptureWindow(childHwnd);
                        if (child is not null && WindowSelectorMatcher.Matches(target.Selector, top, child, out _))
                        {
                            childWindow = child;
                            return true;
                        }
                    }
                }

                childWindow = top;
                return true;
            }
        }

        return TryFind(target.Selector, out topWindow, out childWindow);
    }

    public static bool TryFind(WindowSelector selector, out RecordedWindowSnapshot topWindow, out RecordedWindowSnapshot? childWindow)
    {
        ArgumentNullException.ThrowIfNull(selector);
        topWindow = null!;
        childWindow = null;
        foreach (IntPtr hwnd in EnumerateTopLevelWindows())
        {
            RecordedWindowSnapshot? top = CaptureWindow(hwnd);
            if (top is null || !top.IsVisible)
            {
                continue;
            }

            if (WindowSelectorMatcher.Matches(selector, top, top, out _))
            {
                topWindow = top;
                childWindow = top;
                return true;
            }

            if (SelectorNeedsChild(selector))
            {
                foreach (IntPtr childHwnd in EnumerateChildWindows(hwnd))
                {
                    RecordedWindowSnapshot? child = CaptureWindow(childHwnd);
                    if (child is not null && WindowSelectorMatcher.Matches(selector, top, child, out _))
                    {
                        topWindow = top;
                        childWindow = child;
                        return true;
                    }
                }
            }

            if (WindowSelectorMatcher.Matches(selector, top, null, out _))
            {
                topWindow = top;
                return true;
            }

            if (TopWindowMatches(selector, top))
            {
                topWindow = top;
                return true;
            }
        }

        return false;
    }

    private static bool TopWindowMatchesIgnoringTitle(WindowSelector selector, RecordedWindowSnapshot top)
    {
        WindowSelector topOnly = new()
        {
            ProcessName = selector.ProcessName,
            ProcessNameMatchMode = selector.ProcessNameMatchMode,
            ProcessPath = selector.ProcessPath,
            ProcessPathMatchMode = selector.ProcessPathMatchMode,
            TopWindowClassName = selector.TopWindowClassName,
            TopWindowClassNameMatchMode = selector.TopWindowClassNameMatchMode,
            TopWindowTitleMatchMode = TextMatchMode.Ignore,
            ChildWindowClassNameMatchMode = TextMatchMode.Ignore,
            ChildWindowTitleMatchMode = TextMatchMode.Ignore
        };
        return WindowSelectorMatcher.Matches(topOnly, top, null, out _);
    }

    private static bool TopWindowMatches(WindowSelector selector, RecordedWindowSnapshot top)
    {
        WindowSelector topOnly = new()
        {
            ProcessName = selector.ProcessName,
            ProcessNameMatchMode = selector.ProcessNameMatchMode,
            ProcessPath = selector.ProcessPath,
            ProcessPathMatchMode = selector.ProcessPathMatchMode,
            TopWindowClassName = selector.TopWindowClassName,
            TopWindowClassNameMatchMode = selector.TopWindowClassNameMatchMode,
            TopWindowTitle = selector.TopWindowTitle,
            TopWindowTitleMatchMode = selector.TopWindowTitleMatchMode,
            ChildWindowClassNameMatchMode = TextMatchMode.Ignore,
            ChildWindowTitleMatchMode = TextMatchMode.Ignore
        };
        return WindowSelectorMatcher.Matches(topOnly, top, null, out _);
    }

    private static bool SelectorNeedsChild(WindowSelector selector)
    {
        return selector.ChildWindowClassNameMatchMode != TextMatchMode.Ignore
            || selector.ChildWindowTitleMatchMode != TextMatchMode.Ignore;
    }

    private static IEnumerable<IntPtr> EnumerateTopLevelWindows()
    {
        List<IntPtr> windows = [];
        EnumWindows((hwnd, _) =>
        {
            windows.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    private static IEnumerable<IntPtr> EnumerateChildWindows(IntPtr parent)
    {
        List<IntPtr> windows = [];
        EnumChildWindows(parent, (hwnd, _) =>
        {
            windows.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    private static bool TryFindChild(
        long topWindowHandle,
        long preferredChildHandle,
        string? className,
        string? title,
        TextMatchMode classMatchMode,
        TextMatchMode titleMatchMode,
        out RecordedWindowSnapshot childWindow)
    {
        childWindow = null!;
        IntPtr topHwnd = new(topWindowHandle);
        if (topHwnd == IntPtr.Zero)
        {
            return false;
        }

        WindowSelector childSelector = new()
        {
            ProcessNameMatchMode = TextMatchMode.Ignore,
            TopWindowClassNameMatchMode = TextMatchMode.Ignore,
            TopWindowTitleMatchMode = TextMatchMode.Ignore,
            ChildWindowClassName = className,
            ChildWindowClassNameMatchMode = string.IsNullOrWhiteSpace(className) ? TextMatchMode.Ignore : classMatchMode,
            ChildWindowTitle = title,
            ChildWindowTitleMatchMode = string.IsNullOrWhiteSpace(title) ? TextMatchMode.Ignore : titleMatchMode
        };

        if (preferredChildHandle != 0)
        {
            IntPtr preferredHwnd = new(preferredChildHandle);
            RecordedWindowSnapshot? preferred = CaptureWindow(preferredHwnd);
            if (preferred is not null
                && IsChild(topHwnd, preferredHwnd)
                && WindowSelectorMatcher.Matches(childSelector, null, preferred, out _))
            {
                childWindow = preferred;
                return true;
            }
        }

        foreach (IntPtr childHwnd in EnumerateChildWindows(topHwnd))
        {
            RecordedWindowSnapshot? candidate = CaptureWindow(childHwnd);
            if (candidate is not null
                && WindowSelectorMatcher.Matches(childSelector, null, candidate, out _))
            {
                childWindow = candidate;
                return true;
            }
        }

        return false;
    }

    private static RecordedWindowSnapshot? CaptureWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        GetWindowThreadProcessId(hwnd, out uint processId);
        return new RecordedWindowSnapshot
        {
            HandleValue = hwnd.ToInt64(),
            ProcessId = unchecked((int)processId),
            ProcessName = GetProcessName(processId),
            ProcessPath = GetProcessPath(processId),
            ClassName = GetClassName(hwnd),
            Title = GetWindowText(hwnd),
            Bounds = GetBounds(hwnd),
            IsVisible = IsWindowVisible(hwnd),
            IsForeground = hwnd == GetForegroundWindow()
        };
    }

    private static string? GetProcessName(uint processId)
    {
        if (processId == 0)
        {
            return null;
        }

        try
        {
            using Process process = Process.GetProcessById(unchecked((int)processId));
            return process.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string? GetProcessPath(uint processId)
    {
        if (processId == 0)
        {
            return null;
        }

        IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            StringBuilder path = new(32768);
            int size = path.Capacity;
            return QueryFullProcessImageName(process, 0, path, ref size)
                ? NormalizeProcessPath(path.ToString())
                : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private static bool ProcessMatches(RecordedWindowSnapshot window, string requested, bool fullPath)
    {
        if (fullPath)
        {
            return !string.IsNullOrWhiteSpace(window.ProcessPath)
                && string.Equals(NormalizeProcessPath(window.ProcessPath), requested, StringComparison.OrdinalIgnoreCase);
        }

        string candidate = NormalizeProcessFileName(window.ProcessPath ?? window.ProcessName);
        return string.Equals(candidate, requested, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeProcessFileName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return "";
        }

        string fileName = Path.GetFileName(processName.Trim().Trim('"'));
        return Path.GetFileNameWithoutExtension(fileName);
    }

    private static string NormalizeProcessPath(string? processPath)
    {
        if (string.IsNullOrWhiteSpace(processPath))
        {
            return "";
        }

        try
        {
            string expanded = Environment.ExpandEnvironmentVariables(processPath.Trim().Trim('"'));
            return Path.GetFullPath(expanded).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return "";
        }
    }

    private static AutomationRect GetBounds(IntPtr hwnd)
    {
        return GetWindowRect(hwnd, out NativeRect rect)
            ? new AutomationRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : AutomationRect.Empty;
    }

    private static string GetClassName(IntPtr hwnd)
    {
        StringBuilder builder = new(512);
        _ = GetClassName(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private static string GetWindowText(IntPtr hwnd)
    {
        int length = GetWindowTextLength(hwnd);
        StringBuilder builder = new(Math.Max(length + 1, 256));
        _ = GetWindowText(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private delegate bool EnumWindowProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hwndParent, EnumWindowProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll")]
    private static extern bool IsChild(IntPtr parentHwnd, IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint GwHwndNext = 2;
    private const uint GwChild = 5;

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeRect
    {
        public readonly int Left;
        public readonly int Top;
        public readonly int Right;
        public readonly int Bottom;
    }
}
