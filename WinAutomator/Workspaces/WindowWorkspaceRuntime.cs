namespace WinAutomator;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using WinAutomator.Api;
using WinAutomator.Recording;

internal sealed record WorkingWindowSnapshot(
    long Hwnd,
    int ProcessId,
    string? ProcessName,
    string? ProcessPath,
    string? ClassName,
    string? Title,
    AutomationRect NormalBounds,
    bool IsMinimized,
    bool IsMaximized);

internal interface IWindowWorkspaceRuntime
{
    long ForegroundWindowHandle { get; }

    IReadOnlyList<WorkingWindowSnapshot> CaptureWorkingWindows();

    WorkingWindowSnapshot? CaptureWindow(long hwnd);

    WorkingWindowSnapshot? CaptureWindowUnderCursor();

    bool RestoreBounds(long hwnd, AutomationRect bounds);

    bool ApplyState(long hwnd, WorkspaceWindowState state);

    bool HighlightWindow(long hwnd);

    void TryRestoreForeground(long hwnd);
}

internal sealed class WindowsWindowWorkspaceRuntime : IWindowWorkspaceRuntime
{
    private static readonly HashSet<string> ExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "DV2ControlHost"
    };

    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExAppWindow = 0x00040000L;
    private const int DwmwaCloaked = 14;
    private const uint GwOwner = 4;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint FlashWindowCaption = 0x00000001;
    private const uint FlashWindowTray = 0x00000002;

    public long ForegroundWindowHandle => GetForegroundWindow().ToInt64();

    public IReadOnlyList<WorkingWindowSnapshot> CaptureWorkingWindows()
    {
        List<WorkingWindowSnapshot> windows = [];
        uint ownProcessId = unchecked((uint)Environment.ProcessId);
        _ = EnumWindows((hwnd, _) =>
        {
            WorkingWindowSnapshot? captured = Capture(hwnd, requireWorkingWindow: true, ownProcessId);
            if (captured is not null)
            {
                windows.Add(captured);
            }
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    public WorkingWindowSnapshot? CaptureWindow(long hwnd)
        => Capture(new IntPtr(hwnd), requireWorkingWindow: false, unchecked((uint)Environment.ProcessId));

    public WorkingWindowSnapshot? CaptureWindowUnderCursor()
    {
        if (!Native.User32Native.GetCursorPos(out Native.NativePoint point))
        {
            return null;
        }
        IntPtr leaf = Native.User32Native.WindowFromPoint(point);
        IntPtr root = Native.User32Native.GetAncestor(leaf, Native.User32Native.GaRoot);
        WorkingWindowSnapshot? captured = Capture(
            root == IntPtr.Zero ? leaf : root,
            requireWorkingWindow: false,
            unchecked((uint)Environment.ProcessId));
        return captured is not null && captured.ProcessId != Environment.ProcessId
            ? captured
            : null;
    }

    public bool RestoreBounds(long hwnd, AutomationRect bounds)
    {
        if (hwnd == 0 || bounds.Width <= 0 || bounds.Height <= 0 || !IsWindow(new IntPtr(hwnd)))
        {
            return false;
        }
        _ = WinWindow.Restore(hwnd);
        Thread.Sleep(20);
        return WinWindow.SetBounds(hwnd, bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    public bool ApplyState(long hwnd, WorkspaceWindowState state)
    {
        if (!WinWindow.IsWindowHandle(hwnd))
        {
            return false;
        }
        _ = state switch
        {
            WorkspaceWindowState.Maximized => WinWindow.Maximize(hwnd),
            WorkspaceWindowState.Minimized => WinWindow.Minimize(hwnd),
            WorkspaceWindowState.Normal => WinWindow.Restore(hwnd),
            _ => true
        };
        return true;
    }

    public bool HighlightWindow(long hwnd)
    {
        if (hwnd == 0 || !IsWindow(new IntPtr(hwnd)))
        {
            return false;
        }
        FlashWindowInfo info = new()
        {
            Size = unchecked((uint)Marshal.SizeOf<FlashWindowInfo>()),
            Hwnd = new IntPtr(hwnd),
            Flags = FlashWindowCaption | FlashWindowTray,
            Count = 3,
            Timeout = 150
        };
        _ = FlashWindowEx(ref info);
        return true;
    }

    public void TryRestoreForeground(long hwnd)
    {
        if (hwnd != 0 && WinWindow.IsWindowHandle(hwnd))
        {
            _ = WinWindow.SetForeground(hwnd);
        }
    }

    private static WorkingWindowSnapshot? Capture(
        IntPtr hwnd,
        bool requireWorkingWindow,
        uint ownProcessId)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
        {
            return null;
        }

        _ = GetWindowThreadProcessId(hwnd, out uint processId);
        string className = GetClass(hwnd);
        string title = GetTitle(hwnd);
        if (requireWorkingWindow
            && (!IsWindowVisible(hwnd)
                || processId == 0
                || processId == ownProcessId
                || string.IsNullOrWhiteSpace(title)
                || ExcludedClasses.Contains(className)
                || GetWindow(hwnd, GwOwner) != IntPtr.Zero
                || IsCloaked(hwnd)
                || IsToolWindowOnly(hwnd)))
        {
            return null;
        }

        AutomationRect bounds = GetNormalBounds(hwnd);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return null;
        }
        return new WorkingWindowSnapshot(
            hwnd.ToInt64(),
            unchecked((int)processId),
            GetProcessName(processId),
            GetProcessPath(processId),
            className,
            title,
            bounds,
            IsIconic(hwnd),
            IsZoomed(hwnd));
    }

    private static AutomationRect GetNormalBounds(IntPtr hwnd)
    {
        WindowPlacement placement = new() { Length = Marshal.SizeOf<WindowPlacement>() };
        if (GetWindowPlacement(hwnd, ref placement)
            && (IsIconic(hwnd) || IsZoomed(hwnd))
            && placement.NormalPosition.Right > placement.NormalPosition.Left
            && placement.NormalPosition.Bottom > placement.NormalPosition.Top)
        {
            return new AutomationRect(
                placement.NormalPosition.Left,
                placement.NormalPosition.Top,
                placement.NormalPosition.Right - placement.NormalPosition.Left,
                placement.NormalPosition.Bottom - placement.NormalPosition.Top);
        }
        return GetWindowRect(hwnd, out NativeRect rect)
            ? new AutomationRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : AutomationRect.Empty;
    }

    private static bool IsToolWindowOnly(IntPtr hwnd)
    {
        long style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        return (style & WsExToolWindow) != 0 && (style & WsExAppWindow) == 0;
    }

    private static bool IsCloaked(IntPtr hwnd)
    {
        try
        {
            return DwmGetWindowAttribute(hwnd, DwmwaCloaked, out int cloaked, sizeof(int)) == 0
                && cloaked != 0;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
    }

    private static string GetClass(IntPtr hwnd)
    {
        StringBuilder value = new(512);
        _ = GetClassName(hwnd, value, value.Capacity);
        return value.ToString();
    }

    private static string GetTitle(IntPtr hwnd)
    {
        int length = GetWindowTextLength(hwnd);
        StringBuilder value = new(Math.Max(256, length + 1));
        _ = GetWindowText(hwnd, value, value.Capacity);
        return value.ToString();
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
        catch (Exception)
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
            return QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString() : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private delegate bool EnumWindowProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FlashWindowInfo info);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern IntPtr GetWindowLong32(IntPtr hwnd, int index);

    private static IntPtr GetWindowLongPtr(IntPtr hwnd, int index)
        => IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, index) : GetWindowLong32(hwnd, index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int Length;
        public int Flags;
        public int ShowCommand;
        public NativePoint MinimumPosition;
        public NativePoint MaximumPosition;
        public NativeRect NormalPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FlashWindowInfo
    {
        public uint Size;
        public IntPtr Hwnd;
        public uint Flags;
        public uint Count;
        public uint Timeout;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
