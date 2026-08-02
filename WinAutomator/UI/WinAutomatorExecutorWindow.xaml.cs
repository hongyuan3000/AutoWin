namespace WinAutomator.UI;

using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using AutoWin.Display;
using AutoWin.ReflectionScript;
using WinAutomator.Api;
using WinAutomator.Input;
using WinAutomator.Recording;
using WinAutomator.Demo;
using WinAutomator.Contracts;

public partial class WinAutomatorExecutorWindow : Window
{
    private static readonly string[] RunnerExcludedMethodNames =
    [
        nameof(Automator.AddContext),
        nameof(Automator.CaptureWindowContext),
        nameof(Automator.RemoveContext)
    ];

    private readonly AutomatorRegistry registry;
    private readonly WindowWorkspaceManager windowWorkspaces;
    private GlobalHotkeyService? globalHotkeys;
    private WindowWorkspaceManagerWindow? workspaceManagerWindow;
    private WinInfoTrackerWindow? winInfoTracker;
    private DomAnalyzerWindow? domAnalyzer;

    public WinAutomatorExecutorWindow(AutomatorRegistry registry)
    {
        InitializeComponent();
        this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
        this.windowWorkspaces = WindowWorkspaceStore.Load();
        this.registry.AutoSaveEnabled = this.menuAutoSaveRegistry.IsChecked;
        RefreshAutomators();
        if (App.ContractWorkspaceLoad is { HasCompiledLibrary: true } contractLoad)
        {
            this.txtStatus.Text = contractLoad.Message;
        }
    }

    private Automator? SelectedAutomator =>
        (this.listAutomators.SelectedItem as AutomatorListItem)?.Automator;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        this.globalHotkeys = new GlobalHotkeyService(this);
        this.globalHotkeys.ShowAutomatorsRequested += (_, _) => ShowRunningMode();
        this.globalHotkeys.ContextAutomatorsRequested += (_, _) => ShowContextAutomators();
        if (!this.globalHotkeys.Register(
            AppSettings.Current.ShowAutomatorsHotkey,
            AppSettings.Current.ContextAutomatorsHotkey,
            out string error))
        {
            this.txtStatus.Text = error;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        this.globalHotkeys?.Dispose();
        InvoiceDemoEnvironmentController.CloseCurrentIfCreated();
        AutomationOverlayService.Close();
        this.registry.SaveIfAutoSaveEnabled();
        try
        {
            this.windowWorkspaces.Save();
        }
        catch (Exception)
        {
        }
        base.OnClosed(e);
    }

    private void RefreshAutomators()
    {
        this.listAutomators.ItemsSource = this.registry.Automators
            .Select((automator, index) => new AutomatorListItem(
                automator,
                GetShortcut(index),
                FormatContextSummary(automator)))
            .ToList();
        this.txtStatus.Text = this.registry.Automators.Count + " Automator(s).";
        UpdateRecorderAvailability();
        UpdateEditMenu();
    }

    private void ListAutomators_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateRecorderAvailability();
        UpdateEditMenu();
    }

    private void UpdateRecorderAvailability()
    {
        if (this.btnRecord is null)
        {
            return;
        }

        Automator? automator = this.SelectedAutomator;
        this.btnRecord.IsEnabled = automator is not null;
        this.btnRecord.ToolTip = automator is null
            ? "Select an Automator before recording"
            : "Record automation for " + automator.Name;
    }

    private void Automator_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not AutomatorListItem item)
        {
            return;
        }

        this.listAutomators.SelectedItem = item;
        if (this.chkEditMode.IsChecked.GetValueOrDefault())
        {
            OpenAutomatorEditor(item.Automator);
            return;
        }

        RunAutomator(item.Automator);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (this.chkEditMode.IsChecked.GetValueOrDefault()
            || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        int index = GetShortcutIndex(e.Key);
        if (index < 0 || index >= this.registry.Automators.Count)
        {
            return;
        }

        e.Handled = true;
        Automator automator = this.registry.Automators[index];
        RunAutomator(automator);
    }

    private void RunAutomator(Automator automator)
    {
        AutoWin.AW.RunHosts(
            [automator.Host],
            automator.Name,
            RunnerExcludedMethodNames,
            continueWithResult: automator.ContinueWithResults,
            showExecutionOverlay: automator.ShowExecutionOverlay);
        this.WindowState = WindowState.Minimized;
    }

    private void EditModeChanged(object sender, RoutedEventArgs e)
    {
        if (this.menuEdit is null)
        {
            return;
        }

        bool editMode = this.chkEditMode.IsChecked.GetValueOrDefault();
        this.menuEdit.Visibility = editMode ? Visibility.Visible : Visibility.Collapsed;
        this.txtStatus.Text = editMode
            ? "Edit mode. Use Registry, Automator, Automator EMs, or Settings."
            : "Running mode. Click an Automator or press its shortcut.";
        UpdateEditMenu();
    }

    private void Registry_Click(object sender, RoutedEventArgs e)
    {
        Guid? selectedId = this.SelectedAutomator?.Id;
        OpenTreeEditor(
            this.registry,
            "Automator Registry",
            "WinAutomator Registry",
            () => SaveRegistryAndRefresh(selectedId));
    }

    private void SelectedAutomator_Click(object sender, RoutedEventArgs e)
    {
        Automator? automator = this.SelectedAutomator;
        if (automator is null)
        {
            this.txtStatus.Text = "Select an Automator to edit.";
            return;
        }

        OpenAutomatorEditor(automator);
    }

    private void SelectedAutomatorEms_Click(object sender, RoutedEventArgs e)
    {
        Automator? automator = this.SelectedAutomator;
        if (automator is null)
        {
            this.txtStatus.Text = "Select an Automator to edit its EMs.";
            return;
        }

        WinReflectionScriptEditor editor = new(automator.Host)
        {
            Owner = this,
            Title = automator.Name + " - ReflectionScript"
        };
        editor.SavedExtensionMember += (_, _) => SaveRegistryIfEnabled("EM saved in memory.");
        editor.Show();
    }

    private void AutoSaveRegistry_Click(object sender, RoutedEventArgs e)
    {
        this.registry.AutoSaveEnabled = this.menuAutoSaveRegistry.IsChecked;
        if (this.registry.AutoSaveEnabled)
        {
            try
            {
                this.registry.Save();
                this.txtStatus.Text = "Auto-save enabled. Current registry changes were saved.";
            }
            catch (Exception ex)
            {
                this.menuAutoSaveRegistry.IsChecked = false;
                this.registry.AutoSaveEnabled = false;
                this.txtStatus.Text = "Could not enable auto-save: " + ex.Message;
            }
        }
        else
        {
            this.txtStatus.Text = "Auto-save disabled. Registry changes will remain in memory until explicitly saved.";
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        OpenTreeEditor(
            AppSettings.Current,
            "Settings",
            "WinAutomator Settings",
            SaveSettingsAndRefreshHotkeys);
    }

    private void OpenContractWorkspace_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string workspace = ContractWorkspaceService.EnsureWorkspace(
                AppSettings.Current.ContractWorkspacePath);
            _ = Process.Start(new ProcessStartInfo(workspace) { UseShellExecute = true });
            this.txtStatus.Text = "Contract workspace opened: " + workspace;
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not open the contract workspace: " + ex.Message;
        }
    }

    private void NewContract_Click(object sender, RoutedEventArgs e)
    {
        ContractBuilderWindow builder = new(AppSettings.Current.ContractWorkspacePath)
        {
            Owner = this
        };
        builder.Show();
        this.txtStatus.Text = "Contract Builder opened.";
    }

    private void BuildContractLibrary_Click(object sender, RoutedEventArgs e)
    {
        Mouse.OverrideCursor = Cursors.Wait;
        this.txtStatus.Text = "Building the shared contract library...";
        try
        {
            ContractWorkspaceBuildResult result = ContractWorkspaceService.BuildAndLoad(
                AppSettings.Current.ContractWorkspacePath);
            this.txtStatus.Text = result.Message;
            if (!result.Success && !string.IsNullOrWhiteSpace(result.BuildOutput))
            {
                _ = MessageBox.Show(
                    this,
                    result.BuildOutput,
                    "Contract Library Build Output",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not build the contract library: " + ex.Message;
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void LoadContractLibrary_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ContractWorkspaceLoadResult result = ContractWorkspaceService.LoadLastSuccessful(
                AppSettings.Current.ContractWorkspacePath);
            this.txtStatus.Text = result.Message;
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not load the contract library: " + ex.Message;
        }
    }

    private void WindowWorkspaces_Click(object sender, RoutedEventArgs e)
    {
        if (this.workspaceManagerWindow is { IsLoaded: true })
        {
            if (this.workspaceManagerWindow.WindowState == WindowState.Minimized)
            {
                this.workspaceManagerWindow.WindowState = WindowState.Normal;
            }
            this.workspaceManagerWindow.Activate();
            return;
        }

        this.workspaceManagerWindow = new WindowWorkspaceManagerWindow(this.windowWorkspaces)
        {
            Owner = this
        };
        this.workspaceManagerWindow.Closed += (_, _) => this.workspaceManagerWindow = null;
        this.workspaceManagerWindow.Show();
        this.txtStatus.Text = "Window Workspace Manager opened.";
    }

    private void WinInfoTracker_Click(object sender, RoutedEventArgs e)
    {
        if (this.winInfoTracker is { IsLoaded: true })
        {
            if (this.winInfoTracker.WindowState == WindowState.Minimized)
            {
                this.winInfoTracker.WindowState = WindowState.Normal;
            }

            this.winInfoTracker.Activate();
            return;
        }

        this.winInfoTracker = new WinInfoTrackerWindow
        {
            Owner = this
        };
        this.winInfoTracker.Closed += (_, _) => this.winInfoTracker = null;
        this.winInfoTracker.Show();
        this.txtStatus.Text = "WinInfoTracker opened. Press Space while tracking to freeze its snapshot.";
    }

    private void DomAnalyzer_Click(object sender, RoutedEventArgs e)
    {
        if (this.domAnalyzer is { IsLoaded: true })
        {
            if (this.domAnalyzer.WindowState == WindowState.Minimized)
            {
                this.domAnalyzer.WindowState = WindowState.Normal;
            }

            this.domAnalyzer.Activate();
            return;
        }

        this.domAnalyzer = new DomAnalyzerWindow { Owner = this };
        this.domAnalyzer.Closed += (_, _) => this.domAnalyzer = null;
        this.domAnalyzer.Show();
        this.txtStatus.Text = "DOM Analyzer opened for connected Edge and Chrome sessions.";
    }

    private void InstallInvoiceDemo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            InvoiceDemoInstallResult result = InvoiceDemoAutomatorInstaller.EnsureInstalled(
                this.registry,
                replaceExistingMethods: true);
            this.registry.SaveIfAutoSaveEnabled();
            RefreshAutomators();
            SelectAutomator(result.Automator);
            this.txtStatus.Text = "Invoice Desk demo ready: "
                + result.AddedMethods + " method(s) added, "
                + result.ReplacedMethods + " restored.";
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not install Invoice Desk demo: " + ex.Message;
        }
    }

    private void OpenRecorder_Click(object sender, RoutedEventArgs e)
    {
        Automator? automator = this.SelectedAutomator;
        if (automator is null)
        {
            this.txtStatus.Text = "Select an Automator before recording.";
            return;
        }

        RecordedAutomation recording = new()
        {
            AutomatorId = automator.Id,
            AutomatorName = automator.Name
        };
        WinAutomatorEditorWindow editor = new(recording, this.registry, null, automator)
        {
            Owner = this
        };
        editor.Show();
        this.txtStatus.Text = "Recording for " + automator.Name + ".";
    }

    private void ShowRunningMode()
    {
        this.chkEditMode.IsChecked = false;
        if (!this.IsVisible)
        {
            Show();
        }

        if (this.WindowState == WindowState.Minimized)
        {
            this.WindowState = WindowState.Normal;
        }

        BringExecutorToForeground();
    }

    private void ShowContextAutomators()
    {
        RecordedStepContext context = new WindowsManualStepCaptureProvider().CaptureStepContext();
        IReadOnlyList<Automator> matches = this.registry.FindCompatible(context.TopWindow);
        ShowRunningMode();
        if (matches.Count == 0)
        {
            this.txtStatus.Text = "No compatible Automator for the window under the cursor.";
            return;
        }

        WinHostsMethodRunner runner = new(
            matches.Select(automator => automator.Host),
            excludedMethodNames: RunnerExcludedMethodNames)
        {
            Owner = this,
            Title = matches.Count == 1 ? matches[0].Name : "Compatible Automators"
        };
        runner.ContinueWithResult = matches.Any(automator => automator.ContinueWithResults);
        runner.ShowExecutionOverlay = matches.Any(automator => automator.ShowExecutionOverlay);
        runner.Show();
        runner.Activate();
    }

    private void BringExecutorToForeground()
    {
        _ = Activate();
        long hwnd = new WindowInteropHelper(this).Handle.ToInt64();
        if (hwnd != 0)
        {
            _ = WinWindow.SetForegroundAndWait(hwnd, timeoutMilliseconds: 500, settleMilliseconds: 0);
        }
    }

    private void SelectAutomator(Automator automator)
    {
        this.listAutomators.SelectedItem = this.listAutomators.Items
            .Cast<AutomatorListItem>()
            .FirstOrDefault(item => item.Automator.Id == automator.Id);
    }

    private void OpenAutomatorEditor(Automator automator)
    {
        Guid id = automator.Id;
        OpenTreeEditor(
            automator,
            automator.Name,
            automator.Name + " - Automator",
            () => SaveRegistryAndRefresh(id));
    }

    private void OpenTreeEditor(object value, string rootName, string title, Action onClosed)
    {
        WinTreeDisplayer window = new()
        {
            Owner = this,
            Title = title
        };
        window.AddNamedRoots(new ObjectRootSpec(value, rootName));
        window.Closed += (_, _) => onClosed();
        window.Show();
    }

    private void SaveRegistryAndRefresh(Guid? selectedId)
    {
        try
        {
            bool saved = this.registry.SaveIfAutoSaveEnabled();
            RefreshAutomators();
            Automator? selected = selectedId is Guid id
                ? this.registry.Automators.FirstOrDefault(item => item.Id == id)
                : null;
            if (selected is not null)
            {
                SelectAutomator(selected);
            }

            this.txtStatus.Text = saved
                ? "Registry saved."
                : "Registry updated in memory. Auto-save is disabled.";
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not save registry: " + ex.Message;
        }
    }

    private void SaveRegistryIfEnabled(string unsavedStatus)
    {
        try
        {
            this.txtStatus.Text = this.registry.SaveIfAutoSaveEnabled()
                ? "Registry saved."
                : unsavedStatus + " Auto-save is disabled.";
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not save registry: " + ex.Message;
        }
    }

    private void SaveSettingsAndRefreshHotkeys()
    {
        AppSettings.Current.Save();
        if (this.globalHotkeys is not null
            && !this.globalHotkeys.Register(
                AppSettings.Current.ShowAutomatorsHotkey,
                AppSettings.Current.ContextAutomatorsHotkey,
                out string error))
        {
            this.txtStatus.Text = error;
            return;
        }

        this.txtStatus.Text = "Settings saved.";
    }

    private void UpdateEditMenu()
    {
        if (this.menuSelectedAutomator is null || this.menuSelectedAutomatorEms is null)
        {
            return;
        }

        Automator? automator = this.SelectedAutomator;
        this.menuSelectedAutomator.Header = automator is null ? "Automator" : "Automator: " + automator.Name;
        this.menuSelectedAutomatorEms.Header = automator is null ? "Automator EMs" : "EMs: " + automator.Name;
        this.menuSelectedAutomator.IsEnabled = automator is not null;
        this.menuSelectedAutomatorEms.IsEnabled = automator is not null;
    }

    private static string FormatContextSummary(Automator automator)
    {
        IReadOnlyList<WindowContextDefinition> contexts = automator.Contexts;
        return contexts.Count == 0
            ? "No window contexts"
            : string.Join("; ", contexts.Select(context => context.ToString()));
    }

    private static string GetShortcut(int index)
    {
        if (index < 9)
        {
            return (index + 1).ToString();
        }

        if (index == 9)
        {
            return "0";
        }

        int letterIndex = index - 10;
        return letterIndex is >= 0 and < 26
            ? ((char)('A' + letterIndex)).ToString()
            : "";
    }

    private static int GetShortcutIndex(Key key)
    {
        if (key is >= Key.D1 and <= Key.D9)
        {
            return key - Key.D1;
        }

        if (key is >= Key.NumPad1 and <= Key.NumPad9)
        {
            return key - Key.NumPad1;
        }

        if (key is Key.D0 or Key.NumPad0)
        {
            return 9;
        }

        return key is >= Key.A and <= Key.Z
            ? 10 + key - Key.A
            : -1;
    }

    private sealed record AutomatorListItem(
        Automator Automator,
        string Shortcut,
        string ContextText);
}
