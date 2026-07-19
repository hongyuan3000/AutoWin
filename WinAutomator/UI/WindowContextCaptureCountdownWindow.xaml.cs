namespace WinAutomator.UI;

using System.Windows;

public partial class WindowContextCaptureCountdownWindow : Window
{
    public WindowContextCaptureCountdownWindow()
        : this("Capture window context", "Move the pointer over the target window.")
    {
    }

    public WindowContextCaptureCountdownWindow(string heading, string instruction)
    {
        InitializeComponent();
        this.txtHeading.Text = heading;
        this.txtInstruction.Text = instruction;
        Rect workArea = SystemParameters.WorkArea;
        this.Left = workArea.Right - this.Width - 16;
        this.Top = workArea.Bottom - this.Height - 16;
    }

    public void SetSecondsRemaining(int seconds)
    {
        this.txtSeconds.Text = Math.Max(0, seconds).ToString();
    }
}
