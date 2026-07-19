using System.Diagnostics;
using System.Text;
using WinAutomator.Native;

namespace WinAutomator.Recording;

public sealed class WindowsManualStepCaptureProvider : IManualStepCaptureProvider
{
    public RecordedStepContext CaptureStepContext()
    {
        User32Native.GetCursorPos(out NativePoint nativePoint);
        AutomationPoint screenPoint = new(nativePoint.X, nativePoint.Y);
        IntPtr childHwnd = User32Native.WindowFromPoint(nativePoint);
        IntPtr topHwnd = ResolveTopWindow(childHwnd);
        IntPtr foregroundHwnd = User32Native.GetForegroundWindow();

        RecordedWindowSnapshot? child = CaptureWindow(childHwnd, foregroundHwnd);
        RecordedWindowSnapshot? top = CaptureWindow(topHwnd, foregroundHwnd);

        return new RecordedStepContext
        {
            MouseScreenPoint = screenPoint,
            MouseTopWindowPoint = ToRelativePoint(screenPoint, top?.Bounds),
            MouseChildWindowPoint = ToRelativePoint(screenPoint, child?.Bounds),
            ForegroundWindow = CaptureWindow(foregroundHwnd, foregroundHwnd),
            TopWindow = top,
            ChildWindow = child
        };
    }

    public RecordedStepContext CaptureForegroundStepContext()
    {
        User32Native.GetCursorPos(out NativePoint nativePoint);
        AutomationPoint screenPoint = new(nativePoint.X, nativePoint.Y);
        IntPtr foregroundHwnd = User32Native.GetForegroundWindow();
        RecordedWindowSnapshot? foreground = CaptureWindow(foregroundHwnd, foregroundHwnd);
        return new RecordedStepContext
        {
            MouseScreenPoint = screenPoint,
            MouseTopWindowPoint = ToRelativePoint(screenPoint, foreground?.Bounds),
            MouseChildWindowPoint = ToRelativePoint(screenPoint, foreground?.Bounds),
            ForegroundWindow = foreground,
            TopWindow = foreground,
            ChildWindow = foreground
        };
    }

    private static IntPtr ResolveTopWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr root = User32Native.GetAncestor(hwnd, User32Native.GaRoot);
        if (!IsTransientPopupWindow(root))
        {
            return root;
        }

        IntPtr owner = User32Native.GetWindow(root, User32Native.GwOwner);
        if (owner != IntPtr.Zero)
        {
            IntPtr ownerRoot = User32Native.GetAncestor(owner, User32Native.GaRoot);
            return ownerRoot == IntPtr.Zero ? owner : ownerRoot;
        }

        IntPtr rootOwner = User32Native.GetAncestor(root, User32Native.GaRootOwner);
        return rootOwner == IntPtr.Zero || rootOwner == root ? root : rootOwner;
    }

    private static bool IsTransientPopupWindow(IntPtr hwnd)
    {
        return hwnd != IntPtr.Zero
            && string.Equals(GetClassName(hwnd), "#32768", StringComparison.Ordinal);
    }

    private static AutomationPoint? ToRelativePoint(AutomationPoint screenPoint, AutomationRect? bounds)
    {
        return bounds is null
            ? null
            : new AutomationPoint(screenPoint.X - bounds.Value.X, screenPoint.Y - bounds.Value.Y);
    }

    private static RecordedWindowSnapshot? CaptureWindow(IntPtr hwnd, IntPtr foregroundHwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        User32Native.GetWindowThreadProcessId(hwnd, out uint processId);
        return new RecordedWindowSnapshot
        {
            HandleValue = hwnd.ToInt64(),
            ProcessId = unchecked((int)processId),
            ProcessName = GetProcessName(processId),
            ClassName = GetClassName(hwnd),
            Title = GetWindowText(hwnd),
            Bounds = GetBounds(hwnd),
            IsVisible = User32Native.IsWindowVisible(hwnd),
            IsForeground = hwnd == foregroundHwnd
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

    private static AutomationRect GetBounds(IntPtr hwnd)
    {
        return User32Native.GetWindowRect(hwnd, out NativeRect rect)
            ? new AutomationRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : AutomationRect.Empty;
    }

    private static string GetClassName(IntPtr hwnd)
    {
        StringBuilder builder = new(512);
        _ = User32Native.GetClassName(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private static string GetWindowText(IntPtr hwnd)
    {
        int length = User32Native.GetWindowTextLength(hwnd);
        StringBuilder builder = new(Math.Max(length + 1, 256));
        _ = User32Native.GetWindowText(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }
}
