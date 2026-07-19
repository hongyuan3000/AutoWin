namespace WinAutomator.Input;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const int ShowAutomatorsId = 1;
    private const int ContextAutomatorsId = 2;

    private readonly IntPtr windowHandle;
    private readonly HwndSource source;
    private bool showAutomatorsRegistered;
    private bool contextAutomatorsRegistered;
    private bool disposed;

    public GlobalHotkeyService(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        this.windowHandle = new WindowInteropHelper(window).Handle;
        this.source = HwndSource.FromHwnd(this.windowHandle)
            ?? throw new InvalidOperationException("Could not attach global hotkeys to the window.");
        this.source.AddHook(WindowProc);
    }

    public event EventHandler? ShowAutomatorsRequested;

    public event EventHandler? ContextAutomatorsRequested;

    public bool Register(string showAutomatorsHotkey, string contextAutomatorsHotkey, out string error)
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        Unregister();
        List<string> errors = [];
        if (TryParse(showAutomatorsHotkey, out uint showModifiers, out uint showKey, out string showError))
        {
            this.showAutomatorsRegistered = RegisterHotKey(
                this.windowHandle,
                ShowAutomatorsId,
                showModifiers | ModNoRepeat,
                showKey);
            if (!this.showAutomatorsRegistered)
            {
                errors.Add(FormatRegistrationError("show", showAutomatorsHotkey, Marshal.GetLastPInvokeError()));
            }
        }
        else
        {
            errors.Add(showError);
        }

        if (TryParse(contextAutomatorsHotkey, out uint contextModifiers, out uint contextKey, out string contextError))
        {
            this.contextAutomatorsRegistered = RegisterHotKey(
                this.windowHandle,
                ContextAutomatorsId,
                contextModifiers | ModNoRepeat,
                contextKey);
            if (!this.contextAutomatorsRegistered)
            {
                errors.Add(FormatRegistrationError("context", contextAutomatorsHotkey, Marshal.GetLastPInvokeError()));
            }
        }
        else
        {
            errors.Add(contextError);
        }

        error = string.Join(" ", errors);
        return errors.Count == 0;
    }

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }

        Unregister();
        this.source.RemoveHook(WindowProc);
        this.disposed = true;
    }

    private void Unregister()
    {
        if (this.showAutomatorsRegistered)
        {
            _ = UnregisterHotKey(this.windowHandle, ShowAutomatorsId);
            this.showAutomatorsRegistered = false;
        }

        if (this.contextAutomatorsRegistered)
        {
            _ = UnregisterHotKey(this.windowHandle, ContextAutomatorsId);
            this.contextAutomatorsRegistered = false;
        }
    }

    private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != WmHotkey)
        {
            return IntPtr.Zero;
        }

        handled = true;
        switch (wParam.ToInt32())
        {
            case ShowAutomatorsId:
                this.ShowAutomatorsRequested?.Invoke(this, EventArgs.Empty);
                break;
            case ContextAutomatorsId:
                this.ContextAutomatorsRequested?.Invoke(this, EventArgs.Empty);
                break;
        }

        return IntPtr.Zero;
    }

    internal static bool TryParse(string text, out uint modifiers, out uint virtualKey, out string error)
    {
        modifiers = 0;
        virtualKey = 0;
        error = "";
        string[] parts = (text ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            error = "A hotkey key is required, for example F8 or Ctrl+Alt+A.";
            return false;
        }

        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL": modifiers |= ModControl; break;
                case "ALT": modifiers |= ModAlt; break;
                case "SHIFT": modifiers |= ModShift; break;
                case "WIN":
                case "WINDOWS": modifiers |= ModWin; break;
                default:
                    error = "Unknown hotkey modifier '" + parts[i] + "'.";
                    return false;
            }
        }

        if (!TryParseKey(parts[^1], out Key key))
        {
            error = "Unknown hotkey key '" + parts[^1] + "'.";
            return false;
        }

        virtualKey = unchecked((uint)KeyInterop.VirtualKeyFromKey(key));
        if (virtualKey == 0)
        {
            error = "Hotkey key '" + parts[^1] + "' cannot be registered by Windows.";
            return false;
        }

        return true;
    }

    private static bool TryParseKey(string text, out Key key)
    {
        if (text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            key = (Key)((int)Key.D0 + (text[0] - '0'));
            return true;
        }

        if (text.All(char.IsAsciiDigit))
        {
            key = Key.None;
            return false;
        }

        string normalized = text.ToUpperInvariant();
        key = normalized switch
        {
            "ESC" => Key.Escape,
            "RETURN" => Key.Enter,
            "PGUP" => Key.PageUp,
            "PGDN" => Key.PageDown,
            _ => Key.None
        };
        if (key != Key.None)
        {
            return true;
        }

        return Enum.TryParse(text, true, out key)
            && Enum.IsDefined(key)
            && key != Key.None
            && key is not (Key.LeftAlt or Key.RightAlt
                or Key.LeftCtrl or Key.RightCtrl
                or Key.LeftShift or Key.RightShift
                or Key.LWin or Key.RWin);
    }

    private static string FormatRegistrationError(string purpose, string hotkey, int nativeError)
    {
        string reason = nativeError == 0
            ? "Windows did not provide an error reason."
            : new Win32Exception(nativeError).Message;
        return "Could not register " + purpose + " hotkey '" + hotkey + "': " + reason
            + " (Windows error " + nativeError + "). Another WinAutomator instance or application may already own it.";
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
