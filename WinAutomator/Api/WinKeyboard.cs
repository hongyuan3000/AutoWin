namespace WinAutomator.Api;

/// <summary>
/// Keyboard operations intended for scripting and recorder playback.
/// </summary>
public static class WinKeyboard
{
    public static void SendKeys(string keys, bool wait = true)
    {
        if (wait)
        {
            System.Windows.Forms.SendKeys.SendWait(keys ?? "");
            return;
        }

        System.Windows.Forms.SendKeys.Send(keys ?? "");
    }

    public static void SendText(string text, bool wait = true)
    {
        SendKeys(EscapeSendKeysText(text), wait);
    }

    private static string EscapeSendKeysText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        System.Text.StringBuilder builder = new();
        foreach (char c in text)
        {
            builder.Append(c switch
            {
                '+' => "{+}",
                '^' => "{^}",
                '%' => "{%}",
                '~' => "{~}",
                '(' => "{(}",
                ')' => "{)}",
                '[' => "{[}",
                ']' => "{]}",
                '{' => "{{}",
                '}' => "{}}",
                _ => c.ToString()
            });
        }

        return builder.ToString();
    }
}
