namespace WinAutomator.Api;

/// <summary>
/// Clipboard operations intended for scripting and recorder playback.
/// </summary>
public static class WinClipboard
{
    public static void SetText(string text)
    {
        System.Windows.Forms.Clipboard.SetText(text ?? "");
    }

    public static string GetText()
    {
        return System.Windows.Forms.Clipboard.ContainsText()
            ? System.Windows.Forms.Clipboard.GetText()
            : "";
    }
}
