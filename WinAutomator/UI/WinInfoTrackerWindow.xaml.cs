namespace WinAutomator.UI;

using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using AutoWin.Display;
using WinAutomator.Input;

public partial class WinInfoTrackerWindow : Window
{
    private readonly DispatcherTimer timer;
    private readonly WinInfoTrackerSpaceHook spaceHook = new();
    private WinInfoTrackerSnapshot? snapshot;
    private long ownHwnd;

    public WinInfoTrackerWindow()
    {
        InitializeComponent();
        this.timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, Timer_Tick, this.Dispatcher);
        this.spaceHook.FreezeRequested += SpaceHook_FreezeRequested;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        this.ownHwnd = new WindowInteropHelper(this).Handle.ToInt64();
        StartTracking();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        this.timer.Stop();
        this.spaceHook.Dispose();
        base.OnClosing(e);
    }

    private void Track_Checked(object sender, RoutedEventArgs e)
    {
        if (this.ownHwnd != 0)
        {
            StartTracking();
        }
    }

    private void Track_Unchecked(object sender, RoutedEventArgs e)
    {
        StopTracking();
    }

    private void StartTracking()
    {
        this.timer.Start();
        try
        {
            this.spaceHook.Install();
            this.txtStatus.Text = "Tracking. Move the mouse over a window or press Space to freeze.";
        }
        catch (InvalidOperationException ex)
        {
            this.txtStatus.Text = ex.Message + " Use the checkbox to freeze.";
        }
        CaptureNow();
    }

    private void StopTracking()
    {
        this.timer.Stop();
        this.spaceHook.Uninstall();
        this.txtStatus.Text = this.snapshot is null
            ? "Tracking stopped. No external window has been captured yet."
            : "Snapshot frozen. Space is now passed to the foreground application normally.";
    }

    private void SpaceHook_FreezeRequested(object? sender, EventArgs e)
    {
        _ = this.Dispatcher.BeginInvoke(() =>
        {
            if (this.chkTrack.IsChecked.GetValueOrDefault())
            {
                this.chkTrack.IsChecked = false;
            }
        });
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        CaptureNow();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        CaptureNow();
    }

    private void CaptureNow()
    {
        WinInfoTrackerSnapshot? captured = WinInfoTrackerSnapshotService.Capture(this.ownHwnd);
        if (captured is null)
        {
            return;
        }

        this.snapshot = captured;
        this.txtSnapshotSummary.Text = captured.Summary;
        this.itemsLevels.ItemsSource = captured.Levels;
    }

    private void CopyTarget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: WinInfoTrackerLevel level })
        {
            return;
        }

        Clipboard.SetText(level.TargetCode);
        this.txtStatus.Text = level.Header + " WinTarget code copied.";
    }

    private void CopySimpleScript_Click(object sender, RoutedEventArgs e)
    {
        if (this.snapshot is null
            || sender is not Button { DataContext: WinInfoTrackerLevel level, Tag: string operation })
        {
            this.txtStatus.Text = "Freeze a captured window snapshot before generating a script.";
            return;
        }

        try
        {
            string script = WinInfoTrackerCodeBuilder.BuildSimpleScript(this.snapshot.Levels, level, operation);
            Clipboard.SetText(script);
            this.txtStatus.Text = level.Header + " " + operation + " script copied.";
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not generate script: " + ex.Message;
        }
    }

    private void CopyAll_Click(object sender, RoutedEventArgs e)
    {
        if (this.snapshot is null)
        {
            this.txtStatus.Text = "There is no captured window information to copy.";
            return;
        }

        Clipboard.SetText(string.Join(Environment.NewLine, this.snapshot.Levels.Select(level => level.TargetCode)));
        this.txtStatus.Text = "WinTarget code for all displayed levels copied.";
    }

    private void TreeView_Click(object sender, RoutedEventArgs e)
    {
        if (this.snapshot is null)
        {
            this.txtStatus.Text = "There is no captured window snapshot to display.";
            return;
        }

        WinInfoTrackerSnapshot fixedSnapshot = AutoWin.SerializeExt.DeepClone(this.snapshot);
        WinTreeDisplayer window = new()
        {
            Owner = this,
            Title = "WinInfoTracker Snapshot - Tree View"
        };
        window.AddNamedRoots(new ObjectRootSpec(fixedSnapshot, "WinInfoTracker Snapshot"));
        window.Show();
        this.txtStatus.Text = "Opened the current fixed snapshot in TreeDisplayer.";
    }

    private void ListView_Click(object sender, RoutedEventArgs e)
    {
        if (this.snapshot is null)
        {
            this.txtStatus.Text = "There is no captured window snapshot to display.";
            return;
        }

        List<WinInfoTrackerLevel> fixedLevels = AutoWin.SerializeExt.DeepClone(this.snapshot.Levels);
        WinListDisplayer window = new(
            fixedLevels,
            title: "WinInfoTracker Snapshot - List View",
            hostName: "Window Levels")
        {
            Owner = this
        };
        window.Show();
        this.txtStatus.Text = "Opened the current fixed hierarchy in ListDisplayer.";
    }
}
