namespace WinAutomator.UI;

using System.Threading;

internal static class WindowWorkspaceCaptureService
{
    public static WorkingWindowSnapshot? CaptureUnderCursor(
        WindowWorkspaceManager manager,
        int countdownSeconds = 5)
    {
        WindowContextCaptureCountdownWindow? countdown = null;
        try
        {
            countdown = new WindowContextCaptureCountdownWindow(
                "Capture workspace window",
                "Move the pointer over the window to capture.");
            countdown.Show();
            for (int remaining = Math.Max(0, countdownSeconds); remaining >= 1; remaining--)
            {
                countdown.SetSecondsRemaining(remaining);
                AutoWin.AW.DoEvents();
                Thread.Sleep(1000);
            }
        }
        finally
        {
            countdown?.Close();
            if (countdown is not null)
            {
                AutoWin.AW.DoEvents();
                Thread.Sleep(100);
            }
        }
        return manager.CaptureWindowUnderCursor();
    }
}
