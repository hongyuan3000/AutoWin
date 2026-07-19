namespace WinAutomator.Api;

using System.IO;
using System.Runtime.InteropServices;
using WinAutomator.Recording;

/// <summary>
/// Window discovery, activation, positioning, and sizing operations intended for scripting and recorder playback.
/// </summary>
public static class WinWindow
{
    public static WinTarget DefineWindow(
        string? windowText,
        TextMatchMode windowTextMatchMode = TextMatchMode.Partial,
        string? className = null,
        TextMatchMode classNameMatchMode = TextMatchMode.Exact,
        int firstUseTimeoutMilliseconds = 3000)
    {
        return DefineWindow(
            CreateTargetName(windowText, className, "Window"),
            windowText,
            windowTextMatchMode,
            className,
            classNameMatchMode,
            firstUseTimeoutMilliseconds);
    }

    public static WinTarget DefineWindow(
        string targetName,
        string? windowText,
        TextMatchMode windowTextMatchMode = TextMatchMode.Partial,
        string? className = null,
        TextMatchMode classNameMatchMode = TextMatchMode.Exact,
        int firstUseTimeoutMilliseconds = 3000)
    {
        if (string.IsNullOrWhiteSpace(windowText) && string.IsNullOrWhiteSpace(className))
        {
            throw new ArgumentException("Window text or class name is required.");
        }

        WindowSelector selector = CreateWindowSelector(
            windowText,
            windowTextMatchMode,
            className,
            classNameMatchMode);
        return new WinTarget(
            string.IsNullOrWhiteSpace(targetName)
                ? CreateTargetName(windowText, className, "Window")
                : targetName.Trim(),
            selector,
            0,
            firstUseTimeoutMilliseconds);
    }

    public static WinTarget FindWindow(
        string? windowText,
        TextMatchMode windowTextMatchMode = TextMatchMode.Partial,
        string? className = null,
        TextMatchMode classNameMatchMode = TextMatchMode.Exact,
        int timeoutMilliseconds = 3000)
    {
        WinTarget target = DefineWindow(
            windowText,
            windowTextMatchMode,
            className,
            classNameMatchMode,
            timeoutMilliseconds);
        WindowWaitResult result = target.WaitForAppear(timeoutMilliseconds);
        return result.Succeeded
            ? result.Target
            : throw new InvalidOperationException("Could not find window '" + target.Name + "'.");
    }

    public static bool Exists(
        string? windowText,
        TextMatchMode windowTextMatchMode = TextMatchMode.Partial,
        string? className = null,
        TextMatchMode classNameMatchMode = TextMatchMode.Exact)
    {
        if (string.IsNullOrWhiteSpace(windowText) && string.IsNullOrWhiteSpace(className))
        {
            return false;
        }

        return RuntimeWindowResolver.TryFindWindow(
            windowText,
            windowTextMatchMode,
            className,
            classNameMatchMode,
            out _);
    }

    public static WindowWaitResult WaitWindowAppear(
        string? windowText,
        TextMatchMode windowTextMatchMode = TextMatchMode.Partial,
        string? className = null,
        TextMatchMode classNameMatchMode = TextMatchMode.Exact,
        int timeoutMilliseconds = 30000)
    {
        return DefineWindow(
            windowText,
            windowTextMatchMode,
            className,
            classNameMatchMode,
            timeoutMilliseconds).WaitForAppear(timeoutMilliseconds);
    }

    public static bool WaitWindowDisappear(long hwnd, int timeoutMilliseconds = 30000)
    {
        DateTime deadline = CreateDeadline(timeoutMilliseconds);
        do
        {
            if (!IsWindowHandle(hwnd))
            {
                return true;
            }

            if (timeoutMilliseconds <= 0)
            {
                break;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.UtcNow < deadline);

        return !IsWindowHandle(hwnd);
    }

    public static WinTarget FindWindowByProcess(
        string processName,
        bool fullPath = false,
        int timeoutMilliseconds = 3000)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            throw new ArgumentException("Process name is required.", nameof(processName));
        }

        DateTime deadline = CreateDeadline(timeoutMilliseconds);
        do
        {
            if (RuntimeWindowResolver.TryFindByProcess(processName, fullPath, out RecordedWindowSnapshot topWindow))
            {
                WindowSelector selector = new()
                {
                    ProcessName = fullPath ? null : Path.GetFileNameWithoutExtension(Path.GetFileName(processName)),
                    ProcessNameMatchMode = fullPath ? TextMatchMode.Ignore : TextMatchMode.Exact,
                    ProcessPath = fullPath ? topWindow.ProcessPath ?? processName : null,
                    ProcessPathMatchMode = fullPath ? TextMatchMode.Exact : TextMatchMode.Ignore,
                    TopWindowClassNameMatchMode = TextMatchMode.Ignore,
                    TopWindowTitleMatchMode = TextMatchMode.Ignore,
                    ChildWindowClassNameMatchMode = TextMatchMode.Ignore,
                    ChildWindowTitleMatchMode = TextMatchMode.Ignore
                };
                string targetName = CreateTargetName(
                    Path.GetFileNameWithoutExtension(Path.GetFileName(processName)),
                    null,
                    "ProcessWindow");
                return new WinTarget(targetName, selector, topWindow.HandleValue);
            }

            if (timeoutMilliseconds <= 0)
            {
                break;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.UtcNow < deadline);

        throw new InvalidOperationException("Could not find a visible window for process '" + processName + "'.");
    }

    internal static WinTarget FindTarget(string name, WindowSelector selector, int timeoutMilliseconds = 3000)
    {
        ArgumentNullException.ThrowIfNull(selector);
        DateTime deadline = timeoutMilliseconds <= 0
            ? DateTime.MinValue
            : DateTime.Now.AddMilliseconds(timeoutMilliseconds);
        do
        {
            if (RuntimeWindowResolver.TryFind(selector, out RecordedWindowSnapshot topWindow, out _))
            {
                return new WinTarget(name, selector, topWindow.HandleValue);
            }

            if (timeoutMilliseconds <= 0)
            {
                break;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.Now < deadline);

        throw new InvalidOperationException("Could not find target '" + name + "'.");
    }

    private static DateTime CreateDeadline(int timeoutMilliseconds)
    {
        return timeoutMilliseconds <= 0
            ? DateTime.MinValue
            : DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
    }

    private static string CreateTargetName(string? preferred, string? fallback, string defaultName)
    {
        string source = string.IsNullOrWhiteSpace(preferred)
            ? fallback ?? defaultName
            : preferred;
        string identifier = new(source
            .Select(character => char.IsLetterOrDigit(character) || character == '_' ? character : '_')
            .ToArray());
        identifier = identifier.Trim('_');
        if (identifier.Length == 0)
        {
            return defaultName;
        }

        return char.IsDigit(identifier[0]) ? "_" + identifier : identifier;
    }

    private static WindowSelector CreateWindowSelector(
        string? windowText,
        TextMatchMode windowTextMatchMode,
        string? className,
        TextMatchMode classNameMatchMode)
    {
        return new WindowSelector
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
    }

    public static bool SetForeground(long hwnd)
    {
        return SetForegroundWindow(new IntPtr(hwnd));
    }

    public static bool RequestForeground(long hwnd)
    {
        return RequestForeground(hwnd, AppSettings.Current.WindowForegroundIntervalMilliseconds);
    }

    public static bool RequestForeground(long hwnd, int settleMilliseconds)
    {
        if (hwnd == 0)
        {
            return false;
        }

        bool requested = false;
        foreach (IntPtr candidate in GetActivationCandidates(new IntPtr(hwnd)))
        {
            ShowForActivation(candidate);
            requested |= SetForegroundWindow(candidate);
        }

        if (settleMilliseconds > 0)
        {
            Thread.Sleep(settleMilliseconds);
        }

        return requested;
    }

    public static bool SetForegroundAndWait(long hwnd, int timeoutMilliseconds = 2000, int settleMilliseconds = -1)
    {
        if (hwnd == 0)
        {
            return false;
        }

        IntPtr window = new(hwnd);
        IntPtr[] activationCandidates = GetActivationCandidates(window);
        int actualSettleMilliseconds = settleMilliseconds < 0
            ? AppSettings.Current.WindowForegroundIntervalMilliseconds
            : settleMilliseconds;

        DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeoutMilliseconds));
        do
        {
            foreach (IntPtr candidate in activationCandidates)
            {
                ShowForActivation(candidate);
                _ = SetForegroundWindow(candidate);
            }

            if (IsForegroundOrRelated(window))
            {
                if (actualSettleMilliseconds > 0)
                {
                    Thread.Sleep(actualSettleMilliseconds);
                }

                return true;
            }

            Thread.Sleep(50);
        }
        while (DateTime.UtcNow < deadline);

        return IsForegroundOrRelated(window);
    }

    public static bool IsForeground(long hwnd)
    {
        return hwnd != 0 && IsForegroundOrRelated(new IntPtr(hwnd));
    }

    public static bool IsWindowHandle(long hwnd)
    {
        return hwnd != 0 && IsWindow(new IntPtr(hwnd));
    }

    public static AutomationRect GetBounds(long hwnd)
    {
        return GetWindowRect(new IntPtr(hwnd), out NativeRect rect)
            ? new AutomationRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : AutomationRect.Empty;
    }

    public static bool Move(long hwnd, int x, int y)
    {
        AutomationRect bounds = GetBounds(hwnd);
        return SetWindowPos(new IntPtr(hwnd), IntPtr.Zero, x, y, bounds.Width, bounds.Height, SwpNoZOrder);
    }

    public static bool Resize(long hwnd, int width, int height)
    {
        AutomationRect bounds = GetBounds(hwnd);
        return SetWindowPos(new IntPtr(hwnd), IntPtr.Zero, bounds.X, bounds.Y, width, height, SwpNoZOrder);
    }

    public static bool SetBounds(long hwnd, int x, int y, int width, int height)
    {
        return hwnd != 0
            && width > 0
            && height > 0
            && SetWindowPos(
                new IntPtr(hwnd),
                IntPtr.Zero,
                x,
                y,
                width,
                height,
                SwpNoZOrder | SwpNoActivate);
    }

    public static bool SetTopMost(long hwnd, bool topMost)
    {
        return SetWindowPos(
            new IntPtr(hwnd),
            topMost ? HwndTopMost : HwndNotTopMost,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize);
    }

    public static bool Maximize(long hwnd)
    {
        return ShowWindow(new IntPtr(hwnd), ShowWindowCommand.Maximize);
    }

    public static bool Minimize(long hwnd)
    {
        return ShowWindow(new IntPtr(hwnd), ShowWindowCommand.Minimize);
    }

    public static bool Iconize(long hwnd)
    {
        return ShowWindow(new IntPtr(hwnd), ShowWindowCommand.ShowMinimized);
    }

    public static bool Restore(long hwnd)
    {
        return ShowWindow(new IntPtr(hwnd), ShowWindowCommand.Restore);
    }

    public static bool Hide(long hwnd)
    {
        return ShowWindow(new IntPtr(hwnd), ShowWindowCommand.Hide);
    }

    public static bool Show(long hwnd)
    {
        return ShowWindow(new IntPtr(hwnd), ShowWindowCommand.Show);
    }

    public static bool Close(long hwnd)
    {
        IntPtr window = new(hwnd);
        return PostMessage(window, WmClose, IntPtr.Zero, IntPtr.Zero)
            || SendMessage(window, WmSysCommand, new IntPtr(ScClose), IntPtr.Zero) != IntPtr.Zero;
    }

    private static readonly IntPtr HwndTopMost = new(-1);
    private static readonly IntPtr HwndNotTopMost = new(-2);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint WmClose = 0x0010;
    private const uint WmSysCommand = 0x0112;
    private const int ScClose = 0xF060;
    private const uint GwOwner = 4;

    private static IntPtr[] GetActivationCandidates(IntPtr window)
    {
        List<IntPtr> candidates = [window];
        AddCandidate(candidates, GetWindow(window, GwOwner));
        AddCandidate(candidates, GetAncestor(window, GetAncestorFlags.Root));
        AddCandidate(candidates, GetAncestor(window, GetAncestorFlags.RootOwner));

        foreach (IntPtr candidate in candidates.ToArray())
        {
            AddCandidate(candidates, GetWindow(candidate, GwOwner));
            AddCandidate(candidates, GetAncestor(candidate, GetAncestorFlags.RootOwner));
        }

        return [.. candidates];
    }

    private static void AddCandidate(List<IntPtr> candidates, IntPtr candidate)
    {
        if (candidate != IntPtr.Zero && !candidates.Contains(candidate))
        {
            candidates.Add(candidate);
        }
    }

    private static void ShowForActivation(IntPtr window)
    {
        if (IsIconic(window))
        {
            _ = ShowWindow(window, ShowWindowCommand.Restore);
        }
        else
        {
            _ = ShowWindow(window, ShowWindowCommand.Show);
        }
    }

    private static bool IsForegroundOrRelated(IntPtr window)
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || window == IntPtr.Zero)
        {
            return false;
        }

        if (foreground == window)
        {
            return true;
        }

        IntPtr foregroundRoot = GetAncestor(foreground, GetAncestorFlags.Root);
        IntPtr windowRoot = GetAncestor(window, GetAncestorFlags.Root);
        IntPtr foregroundRootOwner = GetAncestor(foreground, GetAncestorFlags.RootOwner);
        IntPtr windowRootOwner = GetAncestor(window, GetAncestorFlags.RootOwner);
        return foregroundRoot == window
            || foregroundRoot == windowRoot
            || foregroundRoot == windowRootOwner
            || foregroundRootOwner == window
            || foregroundRootOwner == windowRoot
            || foregroundRootOwner == windowRootOwner
            || HasOwnerRelationship(foreground, window)
            || HasOwnerRelationship(window, foreground)
            || IsChild(window, foreground)
            || IsChild(foreground, window);
    }

    private static bool HasOwnerRelationship(IntPtr first, IntPtr second)
    {
        for (IntPtr owner = GetWindow(first, GwOwner); owner != IntPtr.Zero; owner = GetWindow(owner, GwOwner))
        {
            if (owner == second)
            {
                return true;
            }
        }

        return false;
    }

    private enum ShowWindowCommand
    {
        Hide = 0,
        ShowMinimized = 2,
        Maximize = 3,
        Show = 5,
        Minimize = 6,
        Restore = 9
    }

    private enum GetAncestorFlags
    {
        Parent = 1,
        Root = 2,
        RootOwner = 3
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, GetAncestorFlags flags);

    [DllImport("user32.dll")]
    private static extern bool IsChild(IntPtr hwndParent, IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr hwndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShowWindow(IntPtr hwnd, ShowWindowCommand command);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeRect
    {
        public readonly int Left;
        public readonly int Top;
        public readonly int Right;
        public readonly int Bottom;
    }
}
