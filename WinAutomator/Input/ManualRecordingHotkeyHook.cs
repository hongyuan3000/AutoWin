using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinAutomator.Input;

public sealed class ManualRecordingHotkeyHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeydown = 0x0100;
    private const int WmSyskeydown = 0x0104;
    private const int VkCapsLock = 0x14;
    private const int VkLShift = 0xA0;
    private const int VkRShift = 0xA1;

    private readonly LowLevelKeyboardProc proc;
    private IntPtr hook;
    private bool disposed;

    public ManualRecordingHotkeyHook()
    {
        this.proc = HookCallback;
    }

    public event EventHandler? CaptureOrCommitRequested;

    public event EventHandler? NextActionRequested;

    public event EventHandler? PreviousActionRequested;

    public bool SuppressHandledKeys { get; set; } = true;

    public bool EnableShiftActions { get; set; } = true;

    public bool IsInstalled => this.hook != IntPtr.Zero;

    public void Install()
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        if (this.hook != IntPtr.Zero)
        {
            return;
        }

        this.hook = SetWindowsHookEx(WhKeyboardLl, this.proc, GetModuleHandle(null), 0);
        if (this.hook == IntPtr.Zero)
        {
            throw new InvalidOperationException("Failed to install manual recording keyboard hook.");
        }
    }

    public void Uninstall()
    {
        if (this.hook == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(this.hook);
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
        if (nCode >= 0 && IsKeyDownMessage(wParam))
        {
            int virtualKey = Marshal.ReadInt32(lParam);
            if (HandleVirtualKey(virtualKey) && this.SuppressHandledKeys)
            {
                return 1;
            }
        }

        return CallNextHookEx(this.hook, nCode, wParam, lParam);
    }

    private bool HandleVirtualKey(int virtualKey)
    {
        switch (virtualKey)
        {
            case VkCapsLock:
                this.CaptureOrCommitRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case VkLShift:
                if (!this.EnableShiftActions)
                {
                    return false;
                }

                this.NextActionRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case VkRShift:
                if (!this.EnableShiftActions)
                {
                    return false;
                }

                this.PreviousActionRequested?.Invoke(this, EventArgs.Empty);
                return true;
            default:
                return false;
        }
    }

    private static bool IsKeyDownMessage(IntPtr message)
    {
        int value = message.ToInt32();
        return value is WmKeydown or WmSyskeydown;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc callback, IntPtr hInstance, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
