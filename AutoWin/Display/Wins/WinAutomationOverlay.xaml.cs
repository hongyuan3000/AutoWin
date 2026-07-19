namespace AutoWin.Display;

using System;
using System.Windows;

public partial class WinAutomationOverlay : Window
{
    public WinAutomationOverlay()
    {
        InitializeComponent();
    }

    internal void SetContent(string executing, string message)
    {
        this.txtExecuting.Text = string.IsNullOrWhiteSpace(executing) ? "" : "Executing: " + executing.Trim();
        this.txtExecuting.Visibility = string.IsNullOrWhiteSpace(executing)
            ? Visibility.Collapsed
            : Visibility.Visible;
        this.txtMessage.Text = message?.Trim() ?? "";
        this.txtMessage.Visibility = string.IsNullOrWhiteSpace(message)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    internal void PositionInWorkArea()
    {
        Rect area = SystemParameters.WorkArea;
        this.MaxWidth = Math.Max(320, Math.Min(560, area.Width - 32));
        this.Left = area.Right - this.ActualWidth - 20;
        this.Top = area.Bottom - this.ActualHeight - 20;
    }
}
