using WinAutomator.UI;
using WinAutomator.Recording;
using WinAutomator.Api;
using System.Diagnostics;
using System.IO;
using WinAutomator.Demo;
using WinAutomator.Contracts;

namespace WinAutomator;

public partial class App : System.Windows.Application
{
    public static AutomatorRegistry? Automators { get; private set; }

    public static ContractWorkspaceLoadResult? ContractWorkspaceLoad { get; private set; }

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length == 0 && TryActivateExistingInstance())
        {
            Shutdown();
            return;
        }

        AppSettings.Load();
        ContractWorkspaceLoad = ContractWorkspaceService.LoadLastSuccessful(
            AppSettings.Current.ContractWorkspacePath);
        Automators = AutomatorRegistryStore.Load();
        InvoiceDemoInstallResult demoInstall = InvoiceDemoAutomatorInstaller.EnsureInstalled(Automators);
        if (demoInstall.Changed)
        {
            AutomatorRegistryStore.Save(Automators);
        }
        WinAutomatorExecutorWindow window = new(Automators);
        this.MainWindow = window;
        window.Show();

        string? recordingPath = e.Args.FirstOrDefault(argument =>
            argument.EndsWith(RecordingPersistenceStore.FileExtension, StringComparison.OrdinalIgnoreCase)
            && File.Exists(argument));
        if (!string.IsNullOrWhiteSpace(recordingPath))
        {
            string fullPath = Path.GetFullPath(recordingPath);
            WinAutomatorEditorWindow recorder = new(
                RecordingPersistenceStore.Load(fullPath),
                Automators,
                fullPath)
            {
                Owner = window
            };
            recorder.Show();
        }
    }

    private static bool TryActivateExistingInstance()
    {
        using Process current = Process.GetCurrentProcess();
        foreach (Process process in Process.GetProcessesByName(current.ProcessName))
        {
            using (process)
            {
                if (process.Id == current.Id || process.SessionId != current.SessionId)
                {
                    continue;
                }

                try
                {
                    DateTime deadline = DateTime.UtcNow.AddSeconds(2);
                    do
                    {
                        process.Refresh();
                        long hwnd = process.MainWindowHandle.ToInt64();
                        if (hwnd != 0)
                        {
                            if (WinWindow.SetForegroundAndWait(hwnd, timeoutMilliseconds: 2000, settleMilliseconds: 0))
                            {
                                return true;
                            }

                            break;
                        }

                        Thread.Sleep(50);
                    }
                    while (!process.HasExited && DateTime.UtcNow < deadline);
                }
                catch (InvalidOperationException)
                {
                    // The candidate exited while it was being inspected.
                }
            }
        }

        return false;
    }
}
