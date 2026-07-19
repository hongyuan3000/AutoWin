namespace WinAutomator.UI;

using System.IO;
using System.Threading;
using System.Windows;
using WinAutomator.Recording;

internal static class WindowContextCaptureService
{
    public static WindowContextDefinition Capture(
        IReadOnlyCollection<WindowContextDefinition> existingContexts,
        int countdownSeconds)
    {
        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            return dispatcher.Invoke(() => Capture(existingContexts, countdownSeconds));
        }

        ShowCountdown(Math.Max(0, countdownSeconds));
        RecordedStepContext captured = new WindowsManualStepCaptureProvider().CaptureStepContext();
        return CreateDefinition(captured, existingContexts, AppSettings.Current);
    }

    internal static WindowContextDefinition CreateDefinition(
        RecordedStepContext captured,
        IReadOnlyCollection<WindowContextDefinition> existingContexts,
        AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(captured);
        ArgumentNullException.ThrowIfNull(settings);
        RecordedWindowSnapshot topWindow = captured.TopWindow
            ?? throw new InvalidOperationException("No top-level window was found under the mouse pointer.");

        WindowSelector selector = WindowSelector.FromContextForTarget(captured);
        RecorderCaptureRules.ApplyToNewTargetSelector(selector, captured, settings);
        bool hasTitle = !string.IsNullOrWhiteSpace(selector.TopWindowTitle)
            && selector.TopWindowTitleMatchMode != TextMatchMode.Ignore;
        bool hasClass = !string.IsNullOrWhiteSpace(selector.TopWindowClassName)
            && selector.TopWindowClassNameMatchMode != TextMatchMode.Ignore;
        if (!hasTitle && !hasClass)
        {
            throw new InvalidOperationException("The captured window did not provide a usable title or class name.");
        }

        return new WindowContextDefinition
        {
            Name = CreateUniqueName(topWindow, existingContexts ?? []),
            Enabled = true,
            WindowText = hasTitle ? selector.TopWindowTitle : null,
            WindowTextMatchMode = hasTitle ? selector.TopWindowTitleMatchMode : TextMatchMode.Ignore,
            ClassName = hasClass ? selector.TopWindowClassName : null,
            ClassNameMatchMode = hasClass ? selector.TopWindowClassNameMatchMode : TextMatchMode.Ignore
        };
    }

    private static void ShowCountdown(int seconds)
    {
        WindowContextCaptureCountdownWindow? window = null;
        if (Application.Current is not null)
        {
            window = new WindowContextCaptureCountdownWindow();
            window.Show();
        }

        try
        {
            for (int remaining = seconds; remaining >= 1; remaining--)
            {
                window?.SetSecondsRemaining(remaining);
                if (window is not null)
                {
                    AutoWin.AW.DoEvents();
                }

                Thread.Sleep(1000);
            }
        }
        finally
        {
            window?.Close();
            if (window is not null)
            {
                AutoWin.AW.DoEvents();
                Thread.Sleep(100);
            }
        }
    }

    private static string CreateUniqueName(
        RecordedWindowSnapshot window,
        IReadOnlyCollection<WindowContextDefinition> existingContexts)
    {
        string baseName = Path.GetFileNameWithoutExtension(window.ProcessName ?? "");
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = window.ClassName ?? "";
        }

        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "Window";
        }

        baseName = baseName.Trim();
        if (baseName.All(char.IsLower))
        {
            baseName = char.ToUpperInvariant(baseName[0]) + baseName[1..];
        }

        HashSet<string> names = (existingContexts ?? [])
            .Select(context => context.Name ?? "")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        string uniqueName = baseName;
        int suffix = 2;
        while (!names.Add(uniqueName))
        {
            uniqueName = baseName + " " + suffix++;
        }

        return uniqueName;
    }
}
