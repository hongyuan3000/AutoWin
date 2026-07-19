using System.Runtime.InteropServices;

namespace WinAutomator.Input;

public sealed class ManualRecordingMouseWheelHook : IDisposable
{
    private const int WhMouseLl = 14;
    private const int WmMousewheel = 0x020A;

    private readonly LowLevelMouseProc proc;
    private IntPtr hook;
    private bool disposed;

    public ManualRecordingMouseWheelHook()
    {
        this.proc = HookCallback;
    }

    public event EventHandler? WheelUpRequested;

    public event EventHandler? WheelDownRequested;

    public bool SuppressHandledWheel { get; set; } = true;

    public bool IsInstalled => this.hook != IntPtr.Zero;

    public void Install()
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        if (this.hook != IntPtr.Zero)
        {
            return;
        }

        this.hook = SetWindowsHookEx(WhMouseLl, this.proc, GetModuleHandle(null), 0);
        if (this.hook == IntPtr.Zero)
        {
            throw new InvalidOperationException("Failed to install manual recording mouse wheel hook.");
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
        if (nCode >= 0 && wParam.ToInt32() == WmMousewheel)
        {
            MouseHookStruct hookStruct = Marshal.PtrToStructure<MouseHookStruct>(lParam);
            short wheelDelta = unchecked((short)((hookStruct.MouseData >> 16) & 0xffff));
            if (wheelDelta > 0)
            {
                this.WheelUpRequested?.Invoke(this, EventArgs.Empty);
                return this.SuppressHandledWheel ? 1 : CallNextHookEx(this.hook, nCode, wParam, lParam);
            }

            if (wheelDelta < 0)
            {
                this.WheelDownRequested?.Invoke(this, EventArgs.Empty);
                return this.SuppressHandledWheel ? 1 : CallNextHookEx(this.hook, nCode, wParam, lParam);
            }
        }

        return CallNextHookEx(this.hook, nCode, wParam, lParam);
    }

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct MouseHookStruct
    {
        public readonly int X;
        public readonly int Y;
        public readonly int MouseData;
        public readonly int Flags;
        public readonly int Time;
        public readonly IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr hInstance, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
