namespace WinAutomator.Api;

using System.Text.Json;

public sealed class ChromiumTabInput
{
    private readonly ChromiumFrame? frame;

    internal ChromiumTabInput(ChromiumTab tab, ChromiumFrame? frame = null)
    {
        this.Tab = tab ?? throw new ArgumentNullException(nameof(tab));
        this.frame = frame;
    }

    public ChromiumTab Tab { get; }

    public void TypeText(string text)
        => _ = Send("Input.insertText", new { text = text ?? "" });

    public void PressKey(string key)
        => DispatchKey(key, 0);

    public void SendShortcut(string shortcut)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(shortcut);
        string[] parts = shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            throw new ArgumentException("The shortcut must contain a key.", nameof(shortcut));
        }

        int modifiers = 0;
        foreach (string modifier in parts[..^1])
        {
            modifiers |= modifier.ToLowerInvariant() switch
            {
                "alt" => 1,
                "ctrl" or "control" => 2,
                "meta" or "win" or "windows" => 4,
                "shift" => 8,
                _ => throw new ArgumentException("Unknown shortcut modifier: " + modifier + ".", nameof(shortcut))
            };
        }
        DispatchKey(parts[^1], modifiers);
    }

    public void Scroll(double deltaX, double deltaY)
    {
        JsonElement viewport = this.frame is null
            ? this.Tab.Evaluate("({x:window.innerWidth/2,y:window.innerHeight/2})")
            : this.frame.Evaluate("({x:window.innerWidth/2,y:window.innerHeight/2})");
        ChromiumInputPoint offset = this.frame?.GetViewportOffset() ?? default;
        ScrollAt(
            viewport.GetProperty("x").GetDouble() + offset.X,
            viewport.GetProperty("y").GetDouble() + offset.Y,
            deltaX,
            deltaY);
    }

    internal void Move(double x, double y, int buttons = 0)
    {
        (x, y) = NormalizeMousePoint(x, y);
        _ = Send("Input.dispatchMouseEvent", new
        {
            type = "mouseMoved",
            x,
            y,
            button = "none",
            buttons
        });
    }

    internal void MouseDown(double x, double y, string button, int buttons, int clickCount)
    {
        (x, y) = NormalizeMousePoint(x, y);
        _ = Send("Input.dispatchMouseEvent", new
        {
            type = "mousePressed",
            x,
            y,
            button,
            buttons,
            clickCount
        });
    }

    internal void MouseUp(double x, double y, string button, int clickCount)
    {
        (x, y) = NormalizeMousePoint(x, y);
        _ = Send("Input.dispatchMouseEvent", new
        {
            type = "mouseReleased",
            x,
            y,
            button,
            buttons = 0,
            clickCount
        });
    }

    internal void ScrollAt(double x, double y, double deltaX, double deltaY)
    {
        (x, y) = NormalizeMousePoint(x, y);
        _ = Send("Input.dispatchMouseEvent", new
        {
            type = "mouseWheel",
            x,
            y,
            button = "none",
            deltaX,
            deltaY
        });
    }

    private void DispatchKey(string keyName, int modifiers)
    {
        ChromiumKeyDefinition key = ChromiumKeyDefinition.Resolve(keyName, modifiers);
        _ = Send("Input.dispatchKeyEvent", new
        {
            type = "keyDown",
            modifiers,
            key = key.Key,
            code = key.Code,
            text = modifiers is 0 or 8 ? key.Text : "",
            unmodifiedText = key.Text,
            windowsVirtualKeyCode = key.VirtualKeyCode,
            nativeVirtualKeyCode = key.VirtualKeyCode
        });
        _ = Send("Input.dispatchKeyEvent", new
        {
            type = "keyUp",
            modifiers,
            key = key.Key,
            code = key.Code,
            windowsVirtualKeyCode = key.VirtualKeyCode,
            nativeVirtualKeyCode = key.VirtualKeyCode
        });
    }

    private JsonElement Send(string method, object? parameters = null, int timeoutMilliseconds = 30000)
        => this.frame is null
            ? this.Tab.Send(method, parameters, timeoutMilliseconds)
            : this.frame.SendInput(method, parameters, timeoutMilliseconds);

    private (double X, double Y) NormalizeMousePoint(double x, double y)
    {
        if (this.frame is null || !this.frame.UsesDedicatedInputTarget())
        {
            return (x, y);
        }
        ChromiumInputPoint offset = this.frame.GetInputSessionOffset();
        return (x - offset.X, y - offset.Y);
    }

    private sealed record ChromiumKeyDefinition(string Key, string Code, int VirtualKeyCode, string Text)
    {
        private static readonly Dictionary<string, ChromiumKeyDefinition> Named = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Enter"] = new("Enter", "Enter", 13, "\r"),
            ["Tab"] = new("Tab", "Tab", 9, ""),
            ["Escape"] = new("Escape", "Escape", 27, ""),
            ["Esc"] = new("Escape", "Escape", 27, ""),
            ["Backspace"] = new("Backspace", "Backspace", 8, ""),
            ["Delete"] = new("Delete", "Delete", 46, ""),
            ["Insert"] = new("Insert", "Insert", 45, ""),
            ["Home"] = new("Home", "Home", 36, ""),
            ["End"] = new("End", "End", 35, ""),
            ["PageUp"] = new("PageUp", "PageUp", 33, ""),
            ["PageDown"] = new("PageDown", "PageDown", 34, ""),
            ["ArrowLeft"] = new("ArrowLeft", "ArrowLeft", 37, ""),
            ["Left"] = new("ArrowLeft", "ArrowLeft", 37, ""),
            ["ArrowUp"] = new("ArrowUp", "ArrowUp", 38, ""),
            ["Up"] = new("ArrowUp", "ArrowUp", 38, ""),
            ["ArrowRight"] = new("ArrowRight", "ArrowRight", 39, ""),
            ["Right"] = new("ArrowRight", "ArrowRight", 39, ""),
            ["ArrowDown"] = new("ArrowDown", "ArrowDown", 40, ""),
            ["Down"] = new("ArrowDown", "ArrowDown", 40, ""),
            ["Space"] = new(" ", "Space", 32, " ")
        };

        public static ChromiumKeyDefinition Resolve(string keyName, int modifiers)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(keyName);
            string trimmed = keyName.Trim();
            if (Named.TryGetValue(trimmed, out ChromiumKeyDefinition? named))
            {
                return named;
            }
            if (trimmed.Length > 1 && trimmed[0] is 'F' or 'f'
                && int.TryParse(trimmed[1..], out int functionNumber)
                && functionNumber is >= 1 and <= 24)
            {
                return new ChromiumKeyDefinition(
                    "F" + functionNumber,
                    "F" + functionNumber,
                    111 + functionNumber,
                    "");
            }
            if (trimmed.Length != 1)
            {
                throw new ArgumentException("Unknown key: " + keyName + ".", nameof(keyName));
            }

            char source = trimmed[0];
            bool shift = (modifiers & 8) != 0;
            if (char.IsLetter(source))
            {
                char upper = char.ToUpperInvariant(source);
                char text = shift ? upper : char.ToLowerInvariant(source);
                return new ChromiumKeyDefinition(text.ToString(), "Key" + upper, upper, text.ToString());
            }
            if (char.IsDigit(source))
            {
                return new ChromiumKeyDefinition(source.ToString(), "Digit" + source, source, source.ToString());
            }
            return new ChromiumKeyDefinition(source.ToString(), "", source, source.ToString());
        }
    }
}
