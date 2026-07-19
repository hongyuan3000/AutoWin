using AutoWin.DynType;
using AutoWin.ReflectionScript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AutoWin.Display;

/// <summary>
/// Interaction logic for WinHostsMethodRunner.xaml
/// </summary>
public partial class WinHostsMethodRunner : Window
{
    private const int MaxRecentSequenceCount = 5;
    private const int MaxRunLogCount = 30;
    private const int MaxRecentResultCount = 12;

    private static readonly Dictionary<string, List<HostMethodShortcutSequenceSnapshot>> RecentSequenceMemory = new(StringComparer.Ordinal);

    private readonly Dictionary<TabItem, HostTabState> hostTabs = new();
    private readonly List<HostMethodShortcut> queuedActions = new();
    private readonly List<HostMethodShortcutSequence> recentSequences = new();
    private readonly List<string> runLog = new();
    private readonly List<RunResult> selectedResults = new();
    private readonly Type excludedBaseType;
    private readonly HashSet<string> excludedMethodNames;
    private string runnerKey = "";
    private bool queueMode;
    private bool queueNextAction;
    private bool queueRunInProgress;
    private bool cancelQueueRunRequested;
    private IntPtr queueInterruptHook;
    private LowLevelKeyboardProc queueInterruptHookProc;
    private bool resultHistorySubscribed;
    private bool lastRunContinued;

    public WinHostsMethodRunner(
        IEnumerable<DynHost> hosts,
        Type excludedBaseType = null,
        IEnumerable<string> excludedMethodNames = null)
    {
        InitializeComponent();
        this.excludedBaseType = excludedBaseType ?? typeof(object);
        this.excludedMethodNames = (excludedMethodNames ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.Ordinal);
        AddHostTabs(hosts ?? []);
        this.runnerKey = CreateRunnerKey();
        RestoreRecentSequences();
        RefreshRecentResults();
        this.Loaded += WinHostsMethodRunner_Loaded;
    }

    internal bool CloseAfterRun
    {
        get => this.chkCloseAfterRun.IsChecked.GetValueOrDefault();
        set => this.chkCloseAfterRun.IsChecked = value;
    }

    internal IHostMethodShortcutArgumentPrompt ArgumentPrompt { get; set; } = new DefaultHostMethodShortcutArgumentPrompt();

    internal Action<Exception> ExceptionPresenter { get; set; } = exception => AW.ShowObject(exception);

    internal bool HideWindowDuringRun { get; set; } = true;

    public bool ContinueWithResult { get; set; }

    public bool ShowExecutionOverlay { get; set; }

    internal int QueuedActionCount => this.queuedActions.Count;

    internal IReadOnlyList<string> QueuedActionLabels => this.queuedActions
        .Select((action, index) => GetQueuedActionButtonText(action, index))
        .ToList();

    internal int RecentSequenceCount => this.recentSequences.Count;

    internal IReadOnlyList<string> RecentSequenceLabels => this.recentSequences
        .Select((sequence, index) => GetRecentSequenceButtonText(sequence, index))
        .ToList();

    internal IReadOnlyList<string> RunLog => this.runLog.ToList();

    internal static void ClearRecentSequenceMemory()
    {
        RecentSequenceMemory.Clear();
    }

    internal int SelectedHostIndex => this.tabHosts.SelectedIndex;

    internal string CurrentPrefix => GetCurrentState()?.Prefix ?? "";

    internal bool QueueRunInProgress => this.queueRunInProgress;

    internal string StatusText => this.blockStatus.Text;

    internal int SelectedResultCount => this.selectedResults.Count;

    internal bool QueueMode
    {
        get => this.queueMode;
        set
        {
            this.queueMode = value;
            if (value)
            {
                this.queueNextAction = false;
            }

            UpdateReadyStatus();
        }
    }

    internal bool QueueNextAction
    {
        get => this.queueNextAction;
        set
        {
            this.queueNextAction = value;
            UpdateReadyStatus();
        }
    }

    private void AddHostTabs(IEnumerable<DynHost> hosts)
    {
        foreach (DynHost host in hosts.Where(host => host is not null))
        {
            host.RebuildAttachedExtensionMembers();
            AddHostTab(host);
        }

        if (this.tabHosts.Items.Count == 0)
        {
            this.blockStatus.Text = "No hosts.";
        }
        else if (this.tabHosts.SelectedIndex < 0)
        {
            this.tabHosts.SelectedIndex = 0;
        }
    }

    private void AddHostTab(DynHost host)
    {
        List<HostMethodShortcut> shortcuts = HostMethodShortcutService.BuildShortcuts(
            host,
            this.excludedBaseType,
            this.excludedMethodNames);
        WrapPanel panel = new() { Margin = new Thickness(4) };
        ScrollViewer scrollViewer = new()
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        TabItem tab = new()
        {
            Header = GetHostTitle(host),
            Content = scrollViewer,
            ToolTip = GetHostToolTip(host)
        };
        HostTabState state = new(host, shortcuts, panel);
        this.hostTabs.Add(tab, state);
        this.tabHosts.Items.Add(tab);
        RenderButtons(state);
    }

    private static string GetHostTitle(DynHost host)
    {
        string name = host.DefDp?.Name;
        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        return host.Data?.GetType().Name
            ?? host.DataType?.Name
            ?? host.DefType?.Name
            ?? "Host";
    }

    private static string GetHostToolTip(DynHost host)
    {
        Type type = host.Data?.GetType() ?? host.DataType ?? host.DefType;
        return type?.FullName ?? "Host";
    }

    private void RenderButtons(HostTabState state)
    {
        state.Panel.Children.Clear();
        List<HostMethodShortcut> available = GetActiveShortcuts(state);
        List<HostMethodShortcut> items = string.IsNullOrEmpty(state.Prefix)
            ? available
            : available.Where(item => item.Shortcut.StartsWith(state.Prefix, StringComparison.Ordinal)).ToList();

        if (items.Count == 0)
        {
            state.Panel.Children.Add(new TextBlock()
            {
                Text = available.Count == 0
                    ? (this.selectedResults.Count == 0 ? "No supported methods." : "No compatible EM methods.")
                    : "No matching shortcut.",
                Margin = new Thickness(8),
                Foreground = TryFindResource(DisplayThemeResourceApplier.ValueSummaryForegroundBrushKey) as Brush
            });
            return;
        }

        foreach (HostMethodShortcut item in items)
        {
            Button button = new()
            {
                Content = CreateButtonText(item.ButtonText),
                ToolTip = item.ToolTip,
                Tag = item,
                MinWidth = 150,
                MaxWidth = 260,
                Margin = new Thickness(3),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
            };
            button.Click += MethodButton_Click;
            state.Panel.Children.Add(button);
        }
    }

    private void MethodButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: HostMethodShortcut item })
        {
            RunOrQueueShortcut(item);
        }
    }

    private void WinHostsMethodRunner_Loaded(object sender, RoutedEventArgs e)
    {
        if (this.resultHistorySubscribed)
        {
            return;
        }
        ResultHistoryService.Current.Changed += ResultHistory_Changed;
        this.resultHistorySubscribed = true;
        RefreshRecentResults();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (this.resultHistorySubscribed)
        {
            ResultHistoryService.Current.Changed -= ResultHistory_Changed;
            this.resultHistorySubscribed = false;
        }
        base.OnClosed(e);
    }

    private void ResultHistory_Changed(object sender, EventArgs e)
    {
        if (this.Dispatcher.CheckAccess())
        {
            RefreshRecentResults();
        }
        else
        {
            this.Dispatcher.BeginInvoke((Action)RefreshRecentResults);
        }
    }

    private void RefreshRecentResults()
    {
        this.panelRecentResults.Children.Clear();
        List<RunResult> recent = ResultHistoryService.Current.GetSnapshot()
            .Where(result => result?.Result is not null)
            .OrderByDescending(result => result.CreatedAt)
            .Take(MaxRecentResultCount)
            .ToList();
        if (recent.Count == 0)
        {
            this.panelRecentResults.Visibility = Visibility.Collapsed;
            return;
        }

        this.panelRecentResults.Visibility = Visibility.Visible;
        this.panelRecentResults.Children.Add(CreateStripLabel("Results"));
        foreach (RunResult result in recent)
        {
            Button button = new()
            {
                Content = CreateButtonText(FormatResultButtonText(result)),
                ToolTip = FormatResultToolTip(result),
                Tag = result,
                Margin = new Thickness(2),
                MinWidth = 100,
                MaxWidth = 230,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
            };
            button.Click += RecentResultButton_Click;
            this.panelRecentResults.Children.Add(button);
        }
    }

    private void RecentResultButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RunResult result })
        {
            SelectResult(result);
        }
    }

    internal void SelectResult(RunResult result)
    {
        if (result?.Result is null || this.QueueRunInProgress)
        {
            return;
        }
        this.selectedResults.Add(result);
        RefreshSelectedResults();
        RefreshResultFiltering();
        this.blockStatus.Text = "Result arguments selected. Compatible EM methods run immediately; queue preserved.";
    }

    internal void ClearSelectedResults()
    {
        if (this.selectedResults.Count == 0)
        {
            return;
        }
        this.selectedResults.Clear();
        RefreshSelectedResults();
        RefreshResultFiltering();
        UpdateReadyStatus();
    }

    private void RefreshSelectedResults()
    {
        this.panelSelectedResults.Children.Clear();
        if (this.selectedResults.Count == 0)
        {
            this.panelSelectedResults.Visibility = Visibility.Collapsed;
            return;
        }

        this.panelSelectedResults.Visibility = Visibility.Visible;
        this.panelSelectedResults.Children.Add(CreateStripLabel("Selected"));
        for (int index = 0; index < this.selectedResults.Count; index++)
        {
            RunResult result = this.selectedResults[index];
            Button button = new()
            {
                Content = CreateButtonText((index + 1) + " " + FormatResultButtonText(result) + "  x"),
                ToolTip = "Remove this selected result argument.",
                Tag = index,
                Margin = new Thickness(2),
                MinWidth = 100,
                MaxWidth = 230,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
            };
            button.Click += SelectedResultButton_Click;
            this.panelSelectedResults.Children.Add(button);
        }

        Button clear = new()
        {
            Content = "Clear",
            ToolTip = "Clear selected result arguments.",
            Margin = new Thickness(6, 2, 2, 2),
            MinWidth = 48,
            Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
        };
        clear.Click += (_, _) => ClearSelectedResults();
        this.panelSelectedResults.Children.Add(clear);
    }

    private void SelectedResultButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int index } && index >= 0 && index < this.selectedResults.Count)
        {
            this.selectedResults.RemoveAt(index);
            RefreshSelectedResults();
            RefreshResultFiltering();
            UpdateReadyStatus();
        }
    }

    private void RefreshResultFiltering()
    {
        foreach (HostTabState state in this.hostTabs.Values)
        {
            state.Prefix = "";
            state.ResultShortcuts = HostMethodResultBindingService.BuildCompatibleExtensionShortcuts(
                state.Host,
                this.selectedResults,
                this.excludedBaseType,
                this.excludedMethodNames);
            RenderButtons(state);
        }
    }

    private static string FormatResultButtonText(RunResult result)
        => result.Name + " : " + result.ResultType.Name;

    private static string FormatResultToolTip(RunResult result)
    {
        string preview = result.Result?.ToString() ?? "null";
        if (preview.Length > 240)
        {
            preview = preview[..237] + "...";
        }
        return result.ResultType.FullName
            + (string.IsNullOrWhiteSpace(result.Note) ? "" : Environment.NewLine + result.Note)
            + Environment.NewLine + preview;
    }

    private List<HostMethodShortcut> GetActiveShortcuts(HostTabState state)
        => this.selectedResults.Count == 0 ? state.Shortcuts : state.ResultShortcuts;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (IsQueueInterruptKey(e.Key))
        {
            if (this.QueueRunInProgress)
            {
                RequestQueueRunCancel();
            }
            else
            {
                Close();
            }

            e.Handled = true;
            return;
        }

        if (this.QueueRunInProgress)
        {
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Tab)
        {
            int direction = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1;
            CycleTab(direction);
            e.Handled = true;
            return;
        }

        int? digit = GetDigit(e.Key);
        if (digit is not null)
        {
            e.Handled = true;
            HandleDigit(digit.Value);
            return;
        }

        if (e.Key is Key.Decimal)
        {
            HandleDecimal();
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Space)
        {
            HandleSpace();
            e.Handled = true;
        }
        else if (e.Key is Key.Enter or Key.Return)
        {
            RunQueuedActions();
            e.Handled = true;
        }
        else if (e.Key is Key.Back)
        {
            HandleBackspace();
            e.Handled = true;
        }
    }

    internal void RequestQueueRunCancel()
    {
        if (!this.QueueRunInProgress)
        {
            return;
        }

        this.cancelQueueRunRequested = true;
        this.blockStatus.Text = "Interrupt requested. The current method can finish; remaining queued actions will be skipped.";
    }

    internal void HandleDigit(int digit)
    {
        HostTabState state = GetCurrentState();
        List<HostMethodShortcut> available = state is null ? [] : GetActiveShortcuts(state);
        if (state is null || available.Count == 0)
        {
            return;
        }

        if (HostMethodShortcutService.GetShortcutDigitCount(available.Count) == 1)
        {
            RunOrQueueShortcut(available.FirstOrDefault(item => item.Shortcut == digit.ToString()));
            return;
        }

        state.Prefix += digit.ToString();
        List<HostMethodShortcut> matches = available
            .Where(item => item.Shortcut.StartsWith(state.Prefix, StringComparison.Ordinal))
            .ToList();
        if (matches.Count == 0)
        {
            state.Prefix = digit.ToString();
            matches = available
                .Where(item => item.Shortcut.StartsWith(state.Prefix, StringComparison.Ordinal))
                .ToList();
        }

        int digitCount = HostMethodShortcutService.GetShortcutDigitCount(available.Count);
        if (state.Prefix.Length >= digitCount)
        {
            HostMethodShortcut exact = available.FirstOrDefault(item => item.Shortcut == state.Prefix);
            ClearPrefix(state);
            RunOrQueueShortcut(exact);
            return;
        }

        UpdateFilterStatus(state);
    }

    internal void CycleTab(int direction)
    {
        int count = this.tabHosts.Items.Count;
        if (count == 0)
        {
            return;
        }

        int current = this.tabHosts.SelectedIndex < 0 ? 0 : this.tabHosts.SelectedIndex;
        int next = ((current + direction) % count + count) % count;
        this.tabHosts.SelectedIndex = next;
        UpdateReadyStatus();
    }

    private void UpdateFilterStatus(HostTabState state)
    {
        RenderButtons(state);
        this.blockStatus.Text = string.IsNullOrEmpty(state.Prefix)
            ? GetReadyStatusText()
            : $"Shortcut prefix: {state.Prefix}";
    }

    private void ClearPrefix(HostTabState state)
    {
        if (state is null)
        {
            return;
        }

        state.Prefix = "";
        UpdateFilterStatus(state);
    }

    internal void HandleSpace()
    {
        HostTabState state = GetCurrentState();
        if (state is not null && state.Prefix.Length > 0)
        {
            ClearPrefix(state);
            return;
        }

        this.QueueMode = !this.QueueMode;
    }

    internal void HandleDecimal()
    {
        this.QueueNextAction = true;
    }

    internal bool RunQueuedActions()
    {
        if (this.queuedActions.Count == 0)
        {
            this.blockStatus.Text = "No queued actions.";
            return false;
        }

        List<HostMethodShortcut> actions = new(this.queuedActions);
        this.queuedActions.Clear();
        this.queueNextAction = false;
        this.QueueMode = false;
        bool success = RunActionSequence(actions, rememberSequence: true);
        if (success && this.CloseAfterRun && !this.lastRunContinued)
        {
            Close();
        }

        return success;
    }

    internal void HandleBackspace()
    {
        HostTabState state = GetCurrentState();
        if (state is not null && state.Prefix.Length > 0)
        {
            state.Prefix = state.Prefix[..^1];
            UpdateFilterStatus(state);
            return;
        }

        if (this.queuedActions.Count > 0)
        {
            this.queuedActions.RemoveAt(this.queuedActions.Count - 1);
            UpdateReadyStatus();
            return;
        }

        if (this.QueueNextAction)
        {
            this.QueueNextAction = false;
        }
    }

    internal bool RunOrQueueShortcut(HostMethodShortcut item)
    {
        if (this.selectedResults.Count > 0)
        {
            return ExecuteResultCompatibleShortcut(item);
        }
        return ExecuteShortcut(item, this.QueueMode || this.QueueNextAction);
    }

    internal bool RunRecentSequence(int index)
    {
        if (index < 0 || index >= this.recentSequences.Count)
        {
            this.blockStatus.Text = "No recent sequence for that shortcut.";
            return false;
        }

        bool success = RunActionSequence([.. this.recentSequences[index].Actions], rememberSequence: true);
        if (success && this.CloseAfterRun && !this.lastRunContinued)
        {
            Close();
        }

        return success;
    }

    internal bool ExecuteShortcut(HostMethodShortcut item, bool queueOnly)
    {
        if (this.QueueRunInProgress)
        {
            this.blockStatus.Text = "Queue is running. Press Break or Esc to interrupt.";
            return false;
        }

        if (item is null)
        {
            this.blockStatus.Text = "No method for that shortcut.";
            return false;
        }

        if (queueOnly)
        {
            this.queuedActions.Add(item);
            if (this.queueNextAction && !this.queueMode)
            {
                this.queueNextAction = false;
            }

            UpdateReadyStatus();
            return true;
        }

        List<HostMethodShortcut> actions = new(this.queuedActions) { item };
        this.queuedActions.Clear();
        this.queueNextAction = false;
        this.QueueMode = false;
        bool success = RunActionSequence(actions, rememberSequence: true);
        if (success && this.CloseAfterRun && !this.lastRunContinued)
        {
            Close();
        }

        return success;
    }

    internal bool ExecuteResultCompatibleShortcut(HostMethodShortcut item)
    {
        if (this.QueueRunInProgress)
        {
            this.blockStatus.Text = "An action is running. Press Break or Esc to interrupt.";
            return false;
        }
        if (item is null
            || this.selectedResults.Count == 0
            || !HostMethodResultBindingService.TryCreatePlan(
                item.Host,
                item.Method,
                this.selectedResults,
                out HostMethodResultBindingPlan plan))
        {
            this.blockStatus.Text = "The method is not compatible with all selected results.";
            return false;
        }
        if (!HostMethodResultBindingService.TryBuildArguments(
            item,
            plan,
            this.ArgumentPrompt,
            out object[] arguments,
            out string argumentError))
        {
            this.blockStatus.Text = argumentError;
            return false;
        }

        bool preserveQueueMode = this.QueueMode;
        this.queueNextAction = false;
        bool completedSuccessfully = false;
        bool continuedWithResult = false;
        bool windowWasHidden = HideRunnerWindowForRun();
        this.queueRunInProgress = true;
        this.cancelQueueRunRequested = false;
        InstallQueueInterruptHook();
        using IDisposable capsLockSuspensionScope = ActionInterruptionService.BeginCapsLockSuspensionScope();
        try
        {
            ShowExecutingOverlay(item);
            object result = InvocationService.Invoke(
                item.Host,
                item.Method,
                arguments,
                new MethodRunnerOptions { ShowResult = false },
                publishResult: true);
            AddRunLog(item, result);
            continuedWithResult = TryContinueWithResult(item, result);
            if (!continuedWithResult)
            {
                this.blockStatus.Text = "Ran immediately with selected result"
                    + (this.selectedResults.Count == 1 ? "" : "s")
                    + ". Queue preserved: " + this.queuedActions.Count + " action(s).";
            }
            completedSuccessfully = true;
            return true;
        }
        catch (OperationCanceledException ex)
        {
            this.blockStatus.Text = ex.Message;
            AddRunLog("Canceled: " + ex.Message);
            return false;
        }
        catch (Exception ex) when (UnwrapInvocationException(ex) is ActionTerminationException)
        {
            PublishQuietInterruptionResult(
                item,
                (ActionTerminationException)UnwrapInvocationException(ex));
            this.blockStatus.Text = "Immediate action stopped by the method.";
            AddRunLog("Stopped: " + item.DisplayNameWithSource + " requested termination.");
            return false;
        }
        catch (Exception ex)
        {
            Exception displayException = UnwrapInvocationException(ex);
            this.ExceptionPresenter?.Invoke(displayException);
            this.blockStatus.Text = "Immediate action failed: " + displayException.Message;
            AddRunLog("Failed: " + item.DisplayNameWithSource + " - " + displayException.Message);
            return false;
        }
        finally
        {
            ClearExecutingOverlay();
            UninstallQueueInterruptHook();
            this.queueRunInProgress = false;
            this.cancelQueueRunRequested = false;
            RestoreRunnerWindowAfterRun(
                windowWasHidden,
                completedSuccessfully,
                forceRestore: preserveQueueMode || continuedWithResult);
            if (completedSuccessfully && this.CloseAfterRun && !preserveQueueMode && !continuedWithResult)
            {
                Close();
            }
        }
    }

    private bool RunActionSequence(List<HostMethodShortcut> actions, bool rememberSequence)
    {
        this.lastRunContinued = false;
        List<string> statuses = new();
        HostMethodShortcut currentAction = null;
        object finalResult = null;
        bool completedSuccessfully = false;
        bool windowWasHidden = HideRunnerWindowForRun();
        this.queueRunInProgress = true;
        this.cancelQueueRunRequested = false;
        InstallQueueInterruptHook();
        using IDisposable capsLockSuspensionScope = ActionInterruptionService.BeginCapsLockSuspensionScope();
        try
        {
            foreach (HostMethodShortcut action in actions)
            {
                currentAction = action;
                ProcessPendingInputDuringQueueRun();
                if (this.cancelQueueRunRequested)
                {
                    SetInterruptedStatus(statuses, actions.Count);
                    AddRunLog("Interrupted: remaining queue skipped.");
                    return false;
                }

                object result;
                ShowExecutingOverlay(action);
                try
                {
                    result = InvocationService.Invoke(
                        action.Host,
                        action.Method,
                        GetArguments(action),
                        new MethodRunnerOptions() { ShowResult = false },
                        publishResult: true);
                }
                finally
                {
                    ClearExecutingOverlay();
                }
                finalResult = result;
                statuses.Add(FormatRunStatus(action, result));
                AddRunLog(action, result);
                ProcessPendingInputDuringQueueRun();
                if (this.cancelQueueRunRequested)
                {
                    SetInterruptedStatus(statuses, actions.Count);
                    AddRunLog("Interrupted: remaining queue skipped.");
                    return false;
                }
            }

            this.blockStatus.Text = string.Join(Environment.NewLine, statuses);
            if (rememberSequence)
            {
                RememberRecentSequence(actions);
            }

            this.lastRunContinued = TryContinueWithResult(currentAction, finalResult);

            completedSuccessfully = true;
            return true;
        }
        catch (OperationCanceledException ex)
        {
            this.blockStatus.Text = ex.Message;
            AddRunLog("Canceled: " + ex.Message);
            return false;
        }
        catch (Exception ex) when (UnwrapInvocationException(ex) is ActionTerminationException)
        {
            PublishQuietInterruptionResult(
                currentAction,
                (ActionTerminationException)UnwrapInvocationException(ex));
            SetActionTerminatedStatus(statuses, actions.Count);
            AddRunLog("Stopped: " + (currentAction?.DisplayNameWithSource ?? "action") + " requested termination.");
            return false;
        }
        catch (Exception ex)
        {
            Exception displayException = UnwrapInvocationException(ex);
            this.ExceptionPresenter?.Invoke(displayException);
            SetActionFailedStatus(displayException, statuses, actions.Count);
            AddRunLog("Failed: " + (currentAction?.DisplayNameWithSource ?? "action") + " - " + displayException.Message);
            return false;
        }
        finally
        {
            ClearExecutingOverlay();
            UninstallQueueInterruptHook();
            this.queueRunInProgress = false;
            this.cancelQueueRunRequested = false;
            RestoreRunnerWindowAfterRun(
                windowWasHidden,
                completedSuccessfully,
                forceRestore: this.lastRunContinued);
        }
    }

    private bool TryContinueWithResult(HostMethodShortcut action, object result)
    {
        if (!this.ContinueWithResult || action is null || result is null)
        {
            return false;
        }

        RunResult continuationResult = ResultHistoryService.Current.GetSnapshot()
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefault(item => ReferenceEquals(item.Result, result) && ReferenceEquals(item.Member, action.Method))
            ?? new RunResult(action.Method, result, action.DisplayName, "Workflow continuation");
        this.selectedResults.Clear();
        this.selectedResults.Add(continuationResult);
        RefreshSelectedResults();
        RefreshResultFiltering();

        TabItem nextTab = this.hostTabs
            .Where(item => item.Value.ResultShortcuts.Count > 0)
            .Select(item => item.Key)
            .FirstOrDefault();
        if (nextTab is null)
        {
            this.selectedResults.Clear();
            RefreshSelectedResults();
            RefreshResultFiltering();
            return false;
        }

        this.tabHosts.SelectedItem = nextTab;
        int choiceCount = this.hostTabs[nextTab].ResultShortcuts.Count;
        this.blockStatus.Text = choiceCount == 1
            ? "Next workflow operation is ready. Press 1 to continue."
            : choiceCount + " compatible workflow choices are ready.";
        return true;
    }

    private void ShowExecutingOverlay(HostMethodShortcut action)
    {
        if (this.ShowExecutionOverlay)
        {
            AutomationOverlayService.ShowExecuting(action?.DisplayNameWithSource);
        }
    }

    private void ClearExecutingOverlay()
    {
        if (this.ShowExecutionOverlay)
        {
            AutomationOverlayService.ClearExecuting();
        }
    }

    private bool HideRunnerWindowForRun()
    {
        if (!this.HideWindowDuringRun || !this.IsVisible)
        {
            return false;
        }

        Hide();
        return true;
    }

    private void RestoreRunnerWindowAfterRun(
        bool windowWasHidden,
        bool completedSuccessfully,
        bool forceRestore = false)
    {
        if (!windowWasHidden || !forceRestore && completedSuccessfully && this.CloseAfterRun)
        {
            return;
        }

        Show();
        Activate();
    }

    private void ProcessPendingInputDuringQueueRun()
    {
        AW.DoEvents();
    }

    private void AddRunLog(HostMethodShortcut action, object result)
    {
        AddRunLog($"{action.DisplayNameWithSource}: {FormatLogResult(result)}");
    }

    private void AddRunLog(string message)
    {
        this.runLog.Insert(0, $"{DateTime.Now:HH:mm:ss} {message}");
        if (this.runLog.Count > MaxRunLogCount)
        {
            this.runLog.RemoveRange(MaxRunLogCount, this.runLog.Count - MaxRunLogCount);
        }

        this.expRunLog.Visibility = Visibility.Visible;
        this.listRunLog.ItemsSource = null;
        this.listRunLog.ItemsSource = this.runLog;
    }

    private static void PublishQuietInterruptionResult(
        HostMethodShortcut action,
        ActionTerminationException termination)
    {
        ActionInterruptionRecord interruption = termination?.Interruption;
        if (interruption is null)
        {
            return;
        }

        string actionName = action?.DisplayName ?? interruption.ExtensionMember;
        string resultName = string.IsNullOrWhiteSpace(actionName)
            ? "Interrupted"
            : "Interrupted: " + actionName;
        ResultHistoryService.Current.Add(new RunResult(
            action?.Method,
            interruption,
            resultName,
            interruption.Reason));
    }

    private static string FormatLogResult(object result)
    {
        string text = result is null ? "completed" : result.ToString();
        return text.Length > 120 ? text[..117] + "..." : text;
    }

    private void RememberRecentSequence(IReadOnlyList<HostMethodShortcut> actions)
    {
        if (actions.Count < 2)
        {
            return;
        }

        string key = HostMethodShortcutSequence.CreateKey(actions);
        this.recentSequences.RemoveAll(sequence => sequence.Key == key);
        this.recentSequences.Insert(0, new HostMethodShortcutSequence(actions));
        if (this.recentSequences.Count > MaxRecentSequenceCount)
        {
            this.recentSequences.RemoveRange(MaxRecentSequenceCount, this.recentSequences.Count - MaxRecentSequenceCount);
        }

        RenderRecentSequences();
        SaveRecentSequences();
    }

    private void RenderRecentSequences()
    {
        this.panelRecentSequences.Children.Clear();
        if (this.recentSequences.Count == 0)
        {
            this.panelRecentSequences.Visibility = Visibility.Collapsed;
            return;
        }

        this.panelRecentSequences.Visibility = Visibility.Visible;
        this.panelRecentSequences.Children.Add(CreateStripLabel("Recent"));

        for (int i = 0; i < this.recentSequences.Count; i++)
        {
            HostMethodShortcutSequence sequence = this.recentSequences[i];
            Button button = new()
            {
                Content = CreateButtonText(GetRecentSequenceButtonText(sequence, i)),
                ToolTip = sequence.ToolTip,
                Tag = i,
                Margin = new Thickness(2),
                MinWidth = 90,
                MaxWidth = 220,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
            };
            button.Click += RecentSequenceButton_Click;
            this.panelRecentSequences.Children.Add(button);

            Button skillButton = new()
            {
                Content = "EM",
                ToolTip = "Create a ReflectionScript EM draft from this recent sequence.",
                Tag = i,
                Margin = new Thickness(0, 2, 6, 2),
                MinWidth = 34,
                Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
            };
            skillButton.Click += RecentSequenceSkillButton_Click;
            this.panelRecentSequences.Children.Add(skillButton);
        }
    }

    private void RecentSequenceButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int index })
        {
            RunRecentSequence(index);
        }
    }

    private void RecentSequenceSkillButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int index })
        {
            OpenRecentSequenceAsEmDraft(index);
        }
    }

    private static string GetRecentSequenceButtonText(HostMethodShortcutSequence sequence, int index)
    {
        return $"R{index + 1}  {sequence.Summary}";
    }

    private void RefreshQueuedActionsDisplay()
    {
        this.panelQueuedActions.Children.Clear();
        if (this.queuedActions.Count == 0)
        {
            this.panelQueuedActions.Visibility = Visibility.Collapsed;
            return;
        }

        this.panelQueuedActions.Visibility = Visibility.Visible;
        this.panelQueuedActions.Children.Add(CreateStripLabel("Queued"));

        for (int i = 0; i < this.queuedActions.Count; i++)
        {
            HostMethodShortcut action = this.queuedActions[i];
            Button button = new()
            {
                Content = CreateButtonText(GetQueuedActionButtonText(action, i)),
                ToolTip = "Click to remove this queued action." + Environment.NewLine + action.ToolTip,
                Tag = i,
                Margin = new Thickness(2),
                MinWidth = 90,
                MaxWidth = 220,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
            };
            button.Click += QueuedActionButton_Click;
            this.panelQueuedActions.Children.Add(button);
        }

        Button clearButton = new()
        {
            Content = "Clear",
            ToolTip = "Clear queued actions.",
            Margin = new Thickness(6, 2, 2, 2),
            MinWidth = 48,
            Style = TryFindResource("HeaderFrameInlineActionButtonStyle") as Style
        };
        clearButton.Click += ClearQueuedActionsButton_Click;
        this.panelQueuedActions.Children.Add(clearButton);
    }

    private void QueuedActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (this.QueueRunInProgress)
        {
            return;
        }

        if (sender is Button { Tag: int index } && index >= 0 && index < this.queuedActions.Count)
        {
            this.queuedActions.RemoveAt(index);
            UpdateReadyStatus();
        }
    }

    private void ClearQueuedActionsButton_Click(object sender, RoutedEventArgs e)
    {
        if (this.QueueRunInProgress)
        {
            return;
        }

        this.queuedActions.Clear();
        this.queueNextAction = false;
        UpdateReadyStatus();
    }

    private static string GetQueuedActionButtonText(HostMethodShortcut action, int index)
    {
        return $"Q{index + 1}  {action.DisplayNameWithSource}{action.ParameterSuffix}";
    }

    private TextBlock CreateStripLabel(string text)
    {
        return new TextBlock()
        {
            Text = text,
            Style = TryFindResource("AutoWinShortcutStripLabelStyle") as Style
        };
    }

    private static TextBlock CreateButtonText(string text)
    {
        return new TextBlock()
        {
            Text = text,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
    }

    internal bool TryCreateWorkflowSkillDraft(
        int index,
        out ReflectionScriptEditableMember draft,
        out string errorMessage)
    {
        draft = null;
        errorMessage = null;
        if (index < 0 || index >= this.recentSequences.Count)
        {
            errorMessage = "No recent sequence for that shortcut.";
            return false;
        }

        HostMethodShortcutSequence sequence = this.recentSequences[index];
        DynHost host = sequence.Actions[0].Host;
        if (sequence.Actions.Any(action => !ReferenceEquals(action.Host, host)))
        {
            errorMessage = "Only same-host sequences can be promoted to a single EM.";
            return false;
        }

        if (!TryCreateWorkflowSkillSource(sequence.Actions, out string source, out (string, Type)[] parameters, out DynAttribute[] attributes, out errorMessage))
        {
            return false;
        }

        string name = CreateAvailableWorkflowSkillName(host);
        Type returnType = NormalizeWorkflowReturnType(sequence.Actions[^1].Method.ReturnType);
        ReflectionScriptExtensionMemberEditorService service = new();
        draft = service.CreateMethod(
            name,
            host.DataType,
            returnType,
            parameters,
            source,
            attributes);
        return true;
    }

    private void OpenRecentSequenceAsEmDraft(int index)
    {
        if (!TryCreateWorkflowSkillDraft(index, out ReflectionScriptEditableMember draft, out string errorMessage))
        {
            AW.PromptChoice(errorMessage);
            return;
        }

        DynHost host = this.recentSequences[index].Actions[0].Host;
        WinReflectionScriptEditor editor = new(host)
        {
            Owner = this
        };
        editor.OpenMemberDraft(
            draft,
            DynHost.CurrentHostExtensionPath,
            "Workflow skill draft opened from recent sequence. Review dependencies and Save As when ready.");
        editor.Show();
    }

    private static bool TryCreateWorkflowSkillSource(
        IReadOnlyList<HostMethodShortcut> actions,
        out string source,
        out (string, Type)[] parameters,
        out DynAttribute[] attributes,
        out string errorMessage)
    {
        source = "";
        parameters = [];
        attributes = [];
        errorMessage = null;
        List<(string, Type)> parameterList = new();
        HashSet<string> usedParameterNames = new(StringComparer.Ordinal);
        HashSet<string> dependencies = new(StringComparer.Ordinal);
        HashSet<string> skinDependencies = new(StringComparer.Ordinal);
        StringBuilder text = new();
        text.AppendLine("// Generated from a recent AutoWin shortcut sequence.");
        AppendWorkflowSequenceComments(text, actions);
        text.AppendLine("// Review dependencies and parameter names before saving.");
        for (int actionIndex = 0; actionIndex < actions.Count; actionIndex++)
        {
            HostMethodShortcut action = actions[actionIndex];
            if (!IsReflectionScriptIdentifier(action.Method.Name))
            {
                errorMessage = "Cannot generate ReflectionScript call for method name: " + action.Method.Name;
                return false;
            }

            string reflectionScriptDependencyName = GetReflectionScriptShortcutDependencyName(action);
            string skinDependencyName = GetSkinShortcutDependencyName(action);
            string target = reflectionScriptDependencyName is not null || skinDependencyName is not null ? "host" : "this";
            string[] argNames = new string[action.ParameterCount];
            for (int parameterIndex = 0; parameterIndex < action.ParameterCount; parameterIndex++)
            {
                (string ParamName, Type ParamType) parameter = action.Method.Params[parameterIndex];
                string name = CreateUniqueWorkflowParameterName(
                    usedParameterNames,
                    actionIndex,
                    parameter.ParamName);
                parameterList.Add((name, parameter.ParamType));
                argNames[parameterIndex] = name;
            }

            if (reflectionScriptDependencyName is not null)
            {
                dependencies.Add(reflectionScriptDependencyName);
            }
            if (skinDependencyName is not null)
            {
                skinDependencies.Add(skinDependencyName);
            }

            text.Append("step").Append(actionIndex + 1).Append(" = ")
                .Append(target).Append('.').Append(action.Method.Name)
                .Append('(').Append(string.Join(", ", argNames)).AppendLine(")");
        }

        text.AppendLine("return step" + actions.Count);
        source = text.ToString().TrimEnd();
        parameters = parameterList.ToArray();
        attributes = BuildWorkflowSkillAttributes(source, dependencies, skinDependencies, FormatWorkflowSequenceNote(actions));
        return true;
    }

    private static void AppendWorkflowSequenceComments(StringBuilder text, IReadOnlyList<HostMethodShortcut> actions)
    {
        for (int i = 0; i < actions.Count; i++)
        {
            HostMethodShortcut action = actions[i];
            text.Append("// ")
                .Append(i + 1)
                .Append(". ")
                .Append(action.SourceLabel)
                .Append(": ")
                .Append(action.DisplayNameWithSource)
                .Append(" - ")
                .AppendLine(action.Signature);
        }
    }

    private static string FormatWorkflowSequenceNote(IReadOnlyList<HostMethodShortcut> actions)
    {
        return "Generated draft. Review before saving. Sequence: "
            + string.Join(" > ", actions.Select(action => action.DisplayNameWithSource));
    }

    private static string GetReflectionScriptShortcutDependencyName(HostMethodShortcut action)
    {
        DynMethod method = action?.Method;
        if (method is null)
        {
            return null;
        }

        if (method is ReflectionScriptDynMethod
            || method.Attributes?.Any(attribute => attribute is ReflectionScriptSourceDynAttribute) == true)
        {
            return method.Name;
        }

        KeyValuePair<string, DynMember> match = action.Host?.ExtensionMembers
            .FirstOrDefault(item =>
                string.Equals(DynHost.GetExtensionMemberLocalName(item.Key), method.Name, StringComparison.Ordinal)
                && (item.Value is ReflectionScriptDynMethod
                    || item.Value?.Attributes?.Any(attribute => attribute is ReflectionScriptSourceDynAttribute) == true))
            ?? default;
        return match.Value is null ? null : DynHost.GetExtensionMemberLocalName(match.Key);
    }

    private static string GetSkinShortcutDependencyName(HostMethodShortcut action)
    {
        return action?.Method?.Attributes?
            .OfType<ProjectedSkinMemberDynAttribute>()
            .Select(attribute => attribute.SkinTypeName)
            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }

    private static DynAttribute[] BuildWorkflowSkillAttributes(
        string source,
        IEnumerable<string> dependencies,
        IEnumerable<string> skinDependencies,
        string notes)
    {
        List<DynAttribute> attributes = new()
        {
            new ReflectionScriptSourceDynAttribute(source),
            ReflectionScriptFingerprint.Create(source),
            new ReflectionScriptDocumentationDynAttribute(
                "Runs a workflow promoted from a recent AutoWin shortcut sequence.",
                "host.WorkflowSkill()")
            {
                Notes = notes
            }
        };
        foreach (string dependency in dependencies.Where(dependency => !string.IsNullOrWhiteSpace(dependency)).Distinct(StringComparer.Ordinal))
        {
            attributes.Add(new ReflectionScriptDependencyDynAttribute(dependency));
        }
        foreach (string skinDependency in skinDependencies.Where(dependency => !string.IsNullOrWhiteSpace(dependency)).Distinct(StringComparer.Ordinal))
        {
            attributes.Add(new ReflectionScriptSkinDependencyDynAttribute(skinDependency));
        }

        return attributes.ToArray();
    }

    private static string CreateUniqueWorkflowParameterName(HashSet<string> usedNames, int actionIndex, string originalName)
    {
        string baseName = SanitizeReflectionScriptIdentifier(originalName);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "arg";
        }

        string candidate = "step" + (actionIndex + 1) + "_" + baseName;
        int suffix = 2;
        while (!usedNames.Add(candidate))
        {
            candidate = "step" + (actionIndex + 1) + "_" + baseName + suffix;
            suffix++;
        }

        return candidate;
    }

    private static string SanitizeReflectionScriptIdentifier(string text)
    {
        text = string.IsNullOrWhiteSpace(text) ? "arg" : text.Trim();
        StringBuilder builder = new();
        foreach (char c in text)
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        string result = builder.ToString().Trim('_');
        if (result.Length == 0 || char.IsDigit(result[0]))
        {
            result = "arg_" + result;
        }

        return result;
    }

    private static bool IsReflectionScriptIdentifier(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || !(char.IsLetter(text[0]) || text[0] == '_'))
        {
            return false;
        }

        return text.All(c => char.IsLetterOrDigit(c) || c == '_');
    }

    private static Type NormalizeWorkflowReturnType(Type returnType)
    {
        return returnType is null || returnType == typeof(void)
            ? typeof(object)
            : returnType;
    }

    private static string CreateAvailableWorkflowSkillName(DynHost host)
    {
        const string root = "WorkflowSkill";
        if (host?.ExtensionMembers.ContainsKey(root) != true)
        {
            return root;
        }

        for (int i = 2; i < 1000; i++)
        {
            string candidate = root + i;
            if (host?.ExtensionMembers.ContainsKey(candidate) != true)
            {
                return candidate;
            }
        }

        return root + DateTime.Now.ToString("yyyyMMddHHmmss");
    }

    private void RestoreRecentSequences()
    {
        this.recentSequences.Clear();
        if (!RecentSequenceMemory.TryGetValue(this.runnerKey, out List<HostMethodShortcutSequenceSnapshot> snapshots))
        {
            RenderRecentSequences();
            return;
        }

        foreach (HostMethodShortcutSequenceSnapshot snapshot in snapshots)
        {
            if (TryResolveRecentSequence(snapshot, out HostMethodShortcutSequence sequence))
            {
                this.recentSequences.Add(sequence);
            }
        }

        RenderRecentSequences();
    }

    private void SaveRecentSequences()
    {
        RecentSequenceMemory[this.runnerKey] = this.recentSequences
            .Select(CreateSnapshot)
            .ToList();
    }

    private bool TryResolveRecentSequence(HostMethodShortcutSequenceSnapshot snapshot, out HostMethodShortcutSequence sequence)
    {
        List<HostMethodShortcut> actions = new();
        foreach (HostMethodShortcutRef actionRef in snapshot.Actions)
        {
            if (!TryResolveShortcut(actionRef, out HostMethodShortcut shortcut))
            {
                sequence = null;
                return false;
            }

            actions.Add(shortcut);
        }

        sequence = new HostMethodShortcutSequence(actions);
        return true;
    }

    private bool TryResolveShortcut(HostMethodShortcutRef actionRef, out HostMethodShortcut shortcut)
    {
        shortcut = null;
        List<HostTabState> states = GetHostStatesInTabOrder();
        if (actionRef.HostIndex < 0 || actionRef.HostIndex >= states.Count)
        {
            return false;
        }

        shortcut = states[actionRef.HostIndex].Shortcuts.FirstOrDefault(item => item.Signature == actionRef.MethodSignature);
        return shortcut is not null;
    }

    private HostMethodShortcutSequenceSnapshot CreateSnapshot(HostMethodShortcutSequence sequence)
    {
        List<HostTabState> states = GetHostStatesInTabOrder();
        List<HostMethodShortcutRef> actionRefs = new();
        foreach (HostMethodShortcut action in sequence.Actions)
        {
            int hostIndex = states.FindIndex(state => ReferenceEquals(state.Host, action.Host));
            if (hostIndex >= 0)
            {
                actionRefs.Add(new HostMethodShortcutRef(hostIndex, action.Signature));
            }
        }

        return new HostMethodShortcutSequenceSnapshot(actionRefs);
    }

    private string CreateRunnerKey()
    {
        string hostKey = string.Join("||", GetHostStatesInTabOrder().Select(state => GetHostIdentity(state.Host)));
        if (this.excludedMethodNames.Count == 0)
        {
            return hostKey;
        }

        return hostKey + "||excluded:"
            + string.Join("|", this.excludedMethodNames.OrderBy(name => name, StringComparer.Ordinal));
    }

    private List<HostTabState> GetHostStatesInTabOrder()
    {
        List<HostTabState> states = new();
        foreach (object item in this.tabHosts.Items)
        {
            if (item is TabItem tab && this.hostTabs.TryGetValue(tab, out HostTabState state))
            {
                states.Add(state);
            }
        }

        return states;
    }

    private static string GetHostIdentity(DynHost host)
    {
        Type hostType = host?.Data?.GetType()
            ?? host?.DataType
            ?? host?.DefType
            ?? typeof(object);
        return hostType.FullName;
    }

    private void SetInterruptedStatus(List<string> statuses, int actionCount)
    {
        int skippedCount = actionCount - statuses.Count;
        string message = skippedCount == 1
            ? "Queue interrupted. 1 action skipped."
            : $"Queue interrupted. {skippedCount} actions skipped.";
        this.blockStatus.Text = statuses.Count == 0
            ? message
            : string.Join(Environment.NewLine, statuses.Append(message));
    }

    private void SetActionTerminatedStatus(List<string> statuses, int actionCount)
    {
        int skippedCount = Math.Max(0, actionCount - statuses.Count - 1);
        string message = skippedCount == 1
            ? "Queue stopped. 1 remaining action skipped."
            : $"Queue stopped. {skippedCount} remaining actions skipped.";
        this.blockStatus.Text = statuses.Count == 0
            ? message
            : string.Join(Environment.NewLine, statuses.Append(message));
    }

    private void SetActionFailedStatus(Exception exception, List<string> statuses, int actionCount)
    {
        int skippedCount = Math.Max(0, actionCount - statuses.Count - 1);
        string skippedText = skippedCount == 1
            ? "1 remaining action skipped."
            : $"{skippedCount} remaining actions skipped.";
        string message = $"Run failed: {exception.Message} {skippedText}";
        this.blockStatus.Text = statuses.Count == 0
            ? message
            : string.Join(Environment.NewLine, statuses.Append(message));
    }

    private static Exception UnwrapInvocationException(Exception exception)
    {
        return exception is TargetInvocationException { InnerException: not null }
            ? exception.InnerException
            : exception;
    }

    private object[] GetArguments(HostMethodShortcut action)
    {
        if (action.ParameterCount == 0)
        {
            return Array.Empty<object>();
        }

        object[] args = new object[action.ParameterCount];
        for (int i = 0; i < args.Length; i++)
        {
            if (!this.ArgumentPrompt.TryGetArgument(action, i, out args[i]))
            {
                throw new OperationCanceledException("Run canceled while collecting arguments.");
            }
        }

        return args;
    }

    private static string FormatRunStatus(HostMethodShortcut item, object result)
    {
        string resultText = result is null ? "completed" : result.ToString();
        if (resultText.Length > 160)
        {
            resultText = resultText[..157] + "...";
        }

        return $"{item.Shortcut} {item.DisplayNameWithSource}: {resultText}";
    }

    private void UpdateReadyStatus()
    {
        RefreshQueuedActionsDisplay();
        this.blockStatus.Text = GetReadyStatusText();
    }

    private string GetReadyStatusText()
    {
        if (this.selectedResults.Count > 0)
        {
            return this.selectedResults.Count + " result argument(s) selected. Compatible EM methods run immediately. Queue preserved: "
                + this.queuedActions.Count + " action(s).";
        }

        if (this.QueueMode)
        {
            return $"Queue mode: {this.queuedActions.Count} action(s) queued. Enter runs queue. Space exits queue mode.";
        }

        if (this.QueueNextAction)
        {
            return "Next shortcut will be queued. Press a shortcut, or Backspace to cancel.";
        }

        return this.queuedActions.Count == 0
            ? "Ready. Numpad dot queues next action. Space enters queue mode."
            : $"{this.queuedActions.Count} action(s) queued. Numpad dot queues next action. Next shortcut runs queue plus current. Enter runs queue.";
    }

    private HostTabState GetCurrentState()
    {
        return this.tabHosts.SelectedItem is TabItem tab && this.hostTabs.TryGetValue(tab, out HostTabState state)
            ? state
            : null;
    }

    private static int? GetDigit(Key key)
    {
        if (key is >= Key.D0 and <= Key.D9)
        {
            return key - Key.D0;
        }

        if (key is >= Key.NumPad0 and <= Key.NumPad9)
        {
            return key - Key.NumPad0;
        }

        return null;
    }

    private static bool IsQueueInterruptKey(Key key)
    {
        return key is Key.Escape or Key.Cancel or Key.Pause;
    }

    private void InstallQueueInterruptHook()
    {
        if (this.queueInterruptHook != IntPtr.Zero)
        {
            return;
        }

        this.queueInterruptHookProc = QueueInterruptHookCallback;
        this.queueInterruptHook = SetWindowsHookEx(WH_KEYBOARD_LL, this.queueInterruptHookProc, GetModuleHandle(null), 0);
    }

    private void UninstallQueueInterruptHook()
    {
        if (this.queueInterruptHook == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(this.queueInterruptHook);
        this.queueInterruptHook = IntPtr.Zero;
        this.queueInterruptHookProc = null;
    }

    private IntPtr QueueInterruptHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && IsKeyboardDownMessage(wParam))
        {
            int virtualKey = Marshal.ReadInt32(lParam);
            if (IsQueueInterruptVirtualKey(virtualKey))
            {
                this.Dispatcher.BeginInvoke((Action)RequestQueueRunCancel);
            }
        }

        return CallNextHookEx(this.queueInterruptHook, nCode, wParam, lParam);
    }

    private static bool IsKeyboardDownMessage(IntPtr message)
    {
        int messageValue = message.ToInt32();
        return messageValue is WM_KEYDOWN or WM_SYSKEYDOWN;
    }

    internal static bool IsQueueInterruptVirtualKey(int virtualKey)
    {
        return virtualKey is VK_ESCAPE or VK_CANCEL or VK_PAUSE;
    }

    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int VK_CANCEL = 0x03;
    private const int VK_PAUSE = 0x13;
    private const int VK_ESCAPE = 0x1B;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    internal List<HostMethodShortcut> GetShortcutsForSelectedTab()
    {
        return GetCurrentState()?.Shortcuts.ToList() ?? [];
    }

    internal List<HostMethodShortcut> GetDisplayedShortcutsForSelectedTab()
    {
        HostTabState state = GetCurrentState();
        return state is null ? [] : GetActiveShortcuts(state).ToList();
    }

    private sealed class HostTabState
    {
        public HostTabState(DynHost host, List<HostMethodShortcut> shortcuts, WrapPanel panel)
        {
            this.Host = host;
            this.Shortcuts = shortcuts;
            this.Panel = panel;
        }

        public DynHost Host { get; }
        public List<HostMethodShortcut> Shortcuts { get; }
        public List<HostMethodShortcut> ResultShortcuts { get; set; } = [];
        public WrapPanel Panel { get; }
        public string Prefix { get; set; } = "";
    }

    private sealed class HostMethodShortcutSequence
    {
        public HostMethodShortcutSequence(IReadOnlyList<HostMethodShortcut> actions)
        {
            this.Actions = actions.ToList();
            this.Key = CreateKey(this.Actions);
            this.Summary = string.Join(" > ", this.Actions.Select(action => action.DisplayNameWithSource));
            if (this.Summary.Length > 80)
            {
                this.Summary = this.Summary[..77] + "...";
            }

            this.ToolTip = string.Join(Environment.NewLine, this.Actions.Select(action => action.Signature));
        }

        public List<HostMethodShortcut> Actions { get; }
        public string Key { get; }
        public string Summary { get; }
        public string ToolTip { get; }

        public static string CreateKey(IReadOnlyList<HostMethodShortcut> actions)
        {
            return string.Join("||", actions.Select(action =>
            {
                Type hostType = action.Host?.Data?.GetType()
                    ?? action.Host?.DataType
                    ?? action.Host?.DefType
                    ?? typeof(object);
                return hostType.FullName + "|" + action.Signature;
            }));
        }
    }

    private sealed record HostMethodShortcutSequenceSnapshot(List<HostMethodShortcutRef> Actions);

    private sealed record HostMethodShortcutRef(int HostIndex, string MethodSignature);
}
