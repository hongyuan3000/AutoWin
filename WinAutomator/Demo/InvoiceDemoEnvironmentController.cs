namespace WinAutomator.Demo;

using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WinAutomator.Api;

public sealed class InvoiceDemoEnvironmentController
{
    private static readonly Lazy<InvoiceDemoEnvironmentController> LazyCurrent = new(() => new InvoiceDemoEnvironmentController());
    private readonly Dictionary<InvoiceDemoToolKind, InvoiceDemoToolWindow> windows = [];

    private InvoiceDemoEnvironmentController()
    {
        string root = Path.Combine(AppSettingsStore.SettingsDirectory, "Demo", "NorthstarInvoiceDesk");
        this.Workflow = new InvoiceDemoWorkflow(root);
        this.Workflow.Changed += (_, _) => RefreshAll();
    }

    public static InvoiceDemoEnvironmentController Current => LazyCurrent.Value;

    public static void CloseCurrentIfCreated()
    {
        if (LazyCurrent.IsValueCreated)
        {
            LazyCurrent.Value.CloseEnvironment();
        }
    }

    public static IReadOnlyList<string> ToolTitles { get; } =
    [
        "Inbox",
        "Invoice Viewer",
        "Purchasing Portal",
        "Receiving Register",
        "Approval Portal",
        "Case Archive"
    ];

    public InvoiceDemoWorkflow Workflow { get; }

    public InvoiceDemoSession LaunchEnvironment()
    {
        InvoiceDemoSession session = this.Workflow.EnsureInitialized();
        RunOnUi(() =>
        {
            foreach (InvoiceDemoToolKind kind in Enum.GetValues<InvoiceDemoToolKind>())
            {
                if (!this.windows.TryGetValue(kind, out InvoiceDemoToolWindow? window) || !window.IsLoaded)
                {
                    window = new InvoiceDemoToolWindow(kind, this, this.Workflow);
                    InvoiceDemoToolKind capturedKind = kind;
                    window.Closed += (_, _) => this.windows.Remove(capturedKind);
                    this.windows[kind] = window;
                }

                if (!window.IsVisible)
                {
                    window.Show();
                }

                if (window.WindowState == WindowState.Minimized)
                {
                    window.WindowState = WindowState.Normal;
                }
                window.RefreshView();
            }

            ArrangeWindows();
            ActivateTool(InvoiceDemoToolKind.Inbox);
        });
        return session;
    }

    public void ActivateTool(InvoiceDemoToolKind kind)
    {
        RunOnUi(() =>
        {
            if (!this.windows.TryGetValue(kind, out InvoiceDemoToolWindow? window) || !window.IsLoaded)
            {
                _ = LaunchEnvironment();
                window = this.windows[kind];
            }

            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }
            _ = window.Activate();
            long hwnd = new WindowInteropHelper(window).Handle.ToInt64();
            if (hwnd != 0)
            {
                _ = WinWindow.SetForegroundAndWait(hwnd, timeoutMilliseconds: 1200, settleMilliseconds: -1);
            }
        });
    }

    public void RefreshAll()
    {
        RunOnUi(() =>
        {
            foreach (InvoiceDemoToolWindow window in this.windows.Values.ToArray())
            {
                if (window.IsLoaded)
                {
                    window.RefreshView();
                }
            }
        });
    }

    public string AutomateSearchAndCopy(InvoiceDemoToolKind kind, string query)
    {
        string result = "";
        RunOnUi(() =>
        {
            ActivateTool(kind);
            result = GetOpenWindow(kind).AutomateSearchAndCopy(query);
        });
        return result;
    }

    public string CopyDisplayedValue(InvoiceDemoToolKind kind)
    {
        string result = "";
        RunOnUi(() =>
        {
            ActivateTool(kind);
            result = GetOpenWindow(kind).CopyDisplayedValue();
        });
        return result;
    }

    public void AutomateDecision(InvoiceDemoDecisionKind decision)
    {
        RunOnUi(() =>
        {
            ActivateTool(InvoiceDemoToolKind.ApprovalPortal);
            GetOpenWindow(InvoiceDemoToolKind.ApprovalPortal).AutomateDecision(decision);
        });
    }

    public void CloseEnvironment()
    {
        RunOnUi(() =>
        {
            foreach (InvoiceDemoToolWindow window in this.windows.Values.ToArray())
            {
                window.Close();
            }
            this.windows.Clear();
        });
    }

    private void ArrangeWindows()
    {
        Rect area = SystemParameters.WorkArea;
        const double horizontalStep = 42;
        const double verticalStep = 32;
        int windowCount = Enum.GetValues<InvoiceDemoToolKind>().Length;
        double width = Math.Clamp(area.Width * 0.58, 560, 760);
        double height = Math.Clamp(area.Height * 0.58, 380, 560);
        double cascadeWidth = width + (horizontalStep * (windowCount - 1));
        double cascadeHeight = height + (verticalStep * (windowCount - 1));
        double startLeft = area.Left + Math.Max(8, (area.Width - cascadeWidth) / 2);
        double startTop = area.Top + Math.Max(8, (area.Height - cascadeHeight) / 2);
        foreach ((InvoiceDemoToolKind kind, InvoiceDemoToolWindow window) in this.windows.OrderBy(item => item.Key))
        {
            int index = (int)kind;
            window.Width = Math.Min(width, area.Width);
            window.Height = Math.Min(height, area.Height);
            window.Left = startLeft + (index * horizontalStep);
            window.Top = startTop + (index * verticalStep);
        }
    }

    private InvoiceDemoToolWindow GetOpenWindow(InvoiceDemoToolKind kind)
    {
        if (!this.windows.TryGetValue(kind, out InvoiceDemoToolWindow? window) || !window.IsLoaded)
        {
            _ = LaunchEnvironment();
            window = this.windows[kind];
        }
        return window;
    }

    private static void RunOnUi(Action action)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return;
        }

        dispatcher.Invoke(action);
    }
}
