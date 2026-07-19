using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using WinAutomator.Recording;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace WinAutomator.UI;

public partial class ManualRecordingOverlayWindow : Window
{
    public ManualRecordingOverlayWindow()
    {
        InitializeComponent();
    }

    public bool IsClickThrough { get; set; } = true;

    public void SetActionChoices(IReadOnlyList<ManualRecordingAction> actions)
    {
        this.listActions.ItemsSource = (actions ?? []).Select(ManualRecordingActionDisplay.GetName).ToList();
    }

    public void ShowTransition(ManualRecorderTransition transition)
    {
        ArgumentNullException.ThrowIfNull(transition);
        ApplyStateBrushes(transition.Kind);
        this.txtTitle.Text = GetTitle(transition.Kind);
        this.txtState.Text = transition.Message;
        this.txtAction.Text = "Action: " + (transition.Action is null ? "none" : ManualRecordingActionDisplay.GetName(transition.Action.Value));
        SelectAction(transition.Action);
    }

    public void ShowCountdown(int secondsRemaining, string message)
    {
        ApplyStateBrushes(ManualRecorderTransitionKind.ChangedAction);
        this.txtTitle.Text = "Capture Countdown";
        this.txtState.Text = message + " " + secondsRemaining;
        this.txtAction.Text = "Do not move the target region.";
    }

    public void ScrollActionList(int direction)
    {
        if (this.listActions.Items.Count == 0)
        {
            return;
        }

        int current = this.listActions.SelectedIndex < 0 ? 0 : this.listActions.SelectedIndex;
        int next = Math.Clamp(current + direction, 0, this.listActions.Items.Count - 1);
        this.listActions.SelectedIndex = next;
        this.listActions.ScrollIntoView(this.listActions.Items[next]);
    }

    private void ApplyStateBrushes(ManualRecorderTransitionKind kind)
    {
        (MediaColor Background, MediaBrush Foreground, MediaBrush Border) colors = kind switch
        {
            ManualRecorderTransitionKind.StartedStep => (MediaColor.FromArgb(230, 20, 94, 48), MediaBrushes.LightGreen, MediaBrushes.LightGreen),
            ManualRecorderTransitionKind.ChangedAction => (MediaColor.FromArgb(220, 32, 56, 96), MediaBrushes.LightSkyBlue, MediaBrushes.LightSkyBlue),
            ManualRecorderTransitionKind.CommittedStep => (MediaColor.FromArgb(217, 32, 32, 32), MediaBrushes.White, MediaBrushes.White),
            ManualRecorderTransitionKind.CanceledStep => (MediaColor.FromArgb(230, 100, 64, 20), MediaBrushes.Orange, MediaBrushes.Orange),
            _ => (MediaColor.FromArgb(217, 32, 32, 32), MediaBrushes.White, MediaBrushes.White)
        };

        this.Background = new SolidColorBrush(colors.Background);
        this.txtTitle.Foreground = colors.Foreground;
        this.borderRoot.BorderBrush = colors.Border;
    }

    private static string GetTitle(ManualRecorderTransitionKind kind)
    {
        return kind switch
        {
            ManualRecorderTransitionKind.StartedStep => "Step Started",
            ManualRecorderTransitionKind.ChangedAction => "Choose Action",
            ManualRecorderTransitionKind.CommittedStep => "Ready for Next Step",
            ManualRecorderTransitionKind.CanceledStep => "Step Canceled",
            _ => "WinAutomator"
        };
    }

    private void SelectAction(ManualRecordingAction? action)
    {
        if (action is null)
        {
            return;
        }

        string actionText = ManualRecordingActionDisplay.GetName(action.Value);
        for (int i = 0; i < this.listActions.Items.Count; i++)
        {
            if (string.Equals(Convert.ToString(this.listActions.Items[i]), actionText, StringComparison.Ordinal))
            {
                this.listActions.SelectedIndex = i;
                this.listActions.ScrollIntoView(this.listActions.Items[i]);
                return;
            }
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (this.IsClickThrough)
        {
            EnableClickThrough();
        }
    }

    private void EnableClickThrough()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        int style = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, style | WsExTransparent | WsExToolWindow);
    }

    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);
}
