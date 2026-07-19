namespace WinAutomator.Api;

using System.Diagnostics;

public static class WinBrowser
{
    public static void OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            throw new ArgumentException("A valid absolute URL is required.", nameof(url));
        }

        _ = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }
}
