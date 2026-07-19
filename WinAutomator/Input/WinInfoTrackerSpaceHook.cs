namespace WinAutomator.Input;

using System.Runtime.InteropServices;

internal sealed class WinInfoTrackerSpaceHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int VkSpace = 0x20;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;

    private readonly LowLevelKeyboardProc callback;
    private IntPtr hook;
    private bool disposed;

    public WinInfoTrackerSpaceHook()
    {
        this.callback = HookCallback;
    }

    public event EventHandler? FreezeRequested;

    public void Install()
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        if (this.hook != IntPtr.Zero)
        {
            return;
        }

        this.hook = SetWindowsHookEx(WhKeyboardLl, this.callback, GetModuleHandle(null), 0);
        if (this.hook == IntPtr.Zero)
        {
            throw new InvalidOperationException("Failed to install the WinInfoTracker Space hook.");
        }
    }

    public void Uninstall()
    {
        if (this.hook == IntPtr.Zero)
        {
            return;
        }

        _ = UnhookWindowsHookEx(this.hook);
        this.hook = IntPtr.Zero;
    }

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }

        Uninstall();
        this.disposed = true;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0
            && wParam.ToInt32() is WmKeyDown or WmSysKeyDown
            && Marshal.ReadInt32(lParam) == VkSpace
            && !AnyModifierDown())
        {
            this.FreezeRequested?.Invoke(this, EventArgs.Empty);
            return 1;
        }

        return CallNextHookEx(this.hook, nCode, wParam, lParam);
    }

    private static bool AnyModifierDown()
        => IsKeyDown(VkShift)
            || IsKeyDown(VkControl)
            || IsKeyDown(VkMenu)
            || IsKeyDown(VkLWin)
            || IsKeyDown(VkRWin);

    private static bool IsKeyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
