namespace AutoWin.Display;

using System;
using System.Windows;
using System.Windows.Threading;

public static class AutomationOverlayService
{
    private static WinAutomationOverlay window;
    private static DispatcherTimer messageTimer;
    private static string executingText = "";
    private static string messageText = "";
    private static long messageVersion;

    public static void ShowExecuting(string extensionMemberName)
    {
        RunOnUi(() =>
        {
            executingText = extensionMemberName?.Trim() ?? "";
            RefreshWindow();
        });
    }

    public static void ClearExecuting()
    {
        RunOnUi(() =>
        {
            executingText = "";
            RefreshWindow();
        });
    }

    public static void ShowMessage(string message, int durationMilliseconds = -1)
    {
        if (durationMilliseconds < -1)
        {
            throw new ArgumentOutOfRangeException(nameof(durationMilliseconds), "Duration must be -1 or a non-negative number of milliseconds.");
        }

        RunOnUi(() =>
        {
            messageText = message?.Trim() ?? "";
            long version = ++messageVersion;
            messageTimer?.Stop();
            messageTimer = null;
            RefreshWindow();
            if (durationMilliseconds < 0 || string.IsNullOrWhiteSpace(messageText))
            {
                return;
            }

            messageTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(Math.Max(1, durationMilliseconds))
            };
            messageTimer.Tick += (_, _) =>
            {
                messageTimer?.Stop();
                messageTimer = null;
                if (version != messageVersion)
                {
                    return;
                }

                messageText = "";
                RefreshWindow();
            };
            messageTimer.Start();
        });
    }

    public static void Hide()
    {
        RunOnUi(() =>
        {
            executingText = "";
            messageText = "";
            messageVersion++;
            messageTimer?.Stop();
            messageTimer = null;
            window?.Hide();
        });
    }

    public static void Close()
    {
        RunOnUi(() =>
        {
            messageTimer?.Stop();
            messageTimer = null;
            if (window is not null)
            {
                window.Close();
                window = null;
            }
            executingText = "";
            messageText = "";
        });
    }

    private static void RefreshWindow()
    {
        if (string.IsNullOrWhiteSpace(executingText) && string.IsNullOrWhiteSpace(messageText))
        {
            window?.Hide();
            return;
        }

        window ??= new WinAutomationOverlay();
        window.SetContent(executingText, messageText);
        if (!window.IsVisible)
        {
            window.Show();
        }
        window.UpdateLayout();
        window.PositionInWorkArea();
    }

    private static void RunOnUi(Action action)
    {
        Dispatcher dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return;
        }

        dispatcher.Invoke(action);
    }
}
