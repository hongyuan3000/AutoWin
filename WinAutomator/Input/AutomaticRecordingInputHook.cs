namespace WinAutomator.Input;

using System.Runtime.InteropServices;
using System.Text;
using WinAutomator.Recording;

public sealed class AutomaticRecordingInputHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int WmMButtonDown = 0x0207;
    private const int WmMButtonUp = 0x0208;
    private const int LlkhfInjected = 0x10;
    private const int LlmhfInjected = 0x01;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;

    private readonly LowLevelKeyboardProc keyboardProc;
    private readonly LowLevelMouseProc mouseProc;
    private IntPtr keyboardHook;
    private IntPtr mouseHook;
    private bool disposed;

    public AutomaticRecordingInputHook()
    {
        this.keyboardProc = KeyboardCallback;
        this.mouseProc = MouseCallback;
    }

    public event Action<AutomaticKeyboardInput>? KeyboardInput;

    public event Action<AutomaticMouseInput>? MouseInput;

    public bool IsInstalled => this.keyboardHook != IntPtr.Zero && this.mouseHook != IntPtr.Zero;

    public void Install()
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        if (this.IsInstalled)
        {
            return;
        }

        IntPtr module = GetModuleHandle(null);
        this.keyboardHook = SetKeyboardHook(WhKeyboardLl, this.keyboardProc, module, 0);
        this.mouseHook = SetMouseHook(WhMouseLl, this.mouseProc, module, 0);
        if (this.keyboardHook == IntPtr.Zero || this.mouseHook == IntPtr.Zero)
        {
            Uninstall();
            throw new InvalidOperationException("Failed to install automatic recording input hooks.");
        }
    }

    public void Uninstall()
    {
        if (this.keyboardHook != IntPtr.Zero)
        {
            _ = UnhookWindowsHookEx(this.keyboardHook);
            this.keyboardHook = IntPtr.Zero;
        }
        if (this.mouseHook != IntPtr.Zero)
        {
            _ = UnhookWindowsHookEx(this.mouseHook);
            this.mouseHook = IntPtr.Zero;
        }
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

    private IntPtr KeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam.ToInt32() is WmKeyDown or WmSysKeyDown)
        {
            KeyboardHookStruct data = Marshal.PtrToStructure<KeyboardHookStruct>(lParam);
            int virtualKey = unchecked((int)data.VirtualKey);
            if (!IsModifier(virtualKey))
            {
                bool control = IsKeyDown(VkControl);
                bool alt = IsKeyDown(VkMenu);
                bool shift = IsKeyDown(VkShift);
                string? text = control || alt ? null : TranslateText(data);
                string? pattern = text is null ? ToSendKeysPattern(virtualKey, control, alt, shift) : null;
                this.KeyboardInput?.Invoke(new AutomaticKeyboardInput(
                    virtualKey,
                    text,
                    pattern,
                    DateTimeOffset.Now,
                    (data.Flags & LlkhfInjected) != 0));
            }
        }

        return CallNextHookEx(this.keyboardHook, nCode, wParam, lParam);
    }

    private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && TryMapMouseMessage(wParam.ToInt32(), out AutomaticMouseButton button, out bool isDown))
        {
            MouseHookStruct data = Marshal.PtrToStructure<MouseHookStruct>(lParam);
            this.MouseInput?.Invoke(new AutomaticMouseInput(
                button,
                isDown,
                new AutomationPoint(data.X, data.Y),
                DateTimeOffset.Now,
                (data.Flags & LlmhfInjected) != 0));
        }

        return CallNextHookEx(this.mouseHook, nCode, wParam, lParam);
    }

    private static string? TranslateText(KeyboardHookStruct data)
    {
        byte[] keyboardState = new byte[256];
        if (!GetKeyboardState(keyboardState))
        {
            return null;
        }
        if (data.VirtualKey < keyboardState.Length)
        {
            keyboardState[data.VirtualKey] |= 0x80;
        }
        SetKeyState(keyboardState, VkShift);
        SetKeyState(keyboardState, VkControl);
        SetKeyState(keyboardState, VkMenu);

        StringBuilder buffer = new(8);
        int count = ToUnicode(
            data.VirtualKey,
            data.ScanCode,
            keyboardState,
            buffer,
            buffer.Capacity,
            0);
        return count > 0 ? buffer.ToString(0, count) : null;
    }

    private static string? ToSendKeysPattern(int virtualKey, bool control, bool alt, bool shift)
    {
        string? key = virtualKey switch
        {
            0x08 => "{BACKSPACE}",
            0x09 => "{TAB}",
            0x0D => "{ENTER}",
            0x14 => "{CAPSLOCK}",
            0x1B => "{ESC}",
            0x21 => "{PGUP}",
            0x22 => "{PGDN}",
            0x23 => "{END}",
            0x24 => "{HOME}",
            0x25 => "{LEFT}",
            0x26 => "{UP}",
            0x27 => "{RIGHT}",
            0x28 => "{DOWN}",
            0x2D => "{INSERT}",
            0x2E => "{DELETE}",
            >= 0x70 and <= 0x7B => "{F" + (virtualKey - 0x6F) + "}",
            >= 0x30 and <= 0x39 => ((char)virtualKey).ToString(),
            >= 0x41 and <= 0x5A => char.ToLowerInvariant((char)virtualKey).ToString(),
            _ => null
        };
        if (key is null)
        {
            return null;
        }

        return (control ? "^" : "") + (alt ? "%" : "") + (shift ? "+" : "") + key;
    }

    private static bool TryMapMouseMessage(int message, out AutomaticMouseButton button, out bool isDown)
    {
        (button, isDown) = message switch
        {
            WmLButtonDown => (AutomaticMouseButton.Left, true),
            WmLButtonUp => (AutomaticMouseButton.Left, false),
            WmRButtonDown => (AutomaticMouseButton.Right, true),
            WmRButtonUp => (AutomaticMouseButton.Right, false),
            WmMButtonDown => (AutomaticMouseButton.Middle, true),
            WmMButtonUp => (AutomaticMouseButton.Middle, false),
            _ => default
        };
        return message is WmLButtonDown or WmLButtonUp or WmRButtonDown or WmRButtonUp or WmMButtonDown or WmMButtonUp;
    }

    private static bool IsModifier(int virtualKey) => virtualKey is VkShift or VkControl or VkMenu or VkLWin or VkRWin
        or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5;

    private static bool IsKeyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private static void SetKeyState(byte[] keyboardState, int virtualKey)
    {
        if (IsKeyDown(virtualKey))
        {
            keyboardState[virtualKey] |= 0x80;
        }
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct KeyboardHookStruct
    {
        public readonly uint VirtualKey;
        public readonly uint ScanCode;
        public readonly int Flags;
        public readonly uint Time;
        public readonly IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct MouseHookStruct
    {
        public readonly int X;
        public readonly int Y;
        public readonly int MouseData;
        public readonly int Flags;
        public readonly uint Time;
        public readonly IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static extern IntPtr SetKeyboardHook(int idHook, LowLevelKeyboardProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static extern IntPtr SetMouseHook(int idHook, LowLevelMouseProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern bool GetKeyboardState(byte[] state);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicode(uint virtualKey, uint scanCode, byte[] keyboardState, StringBuilder buffer, int bufferSize, uint flags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
