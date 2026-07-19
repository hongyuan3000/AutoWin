namespace WinAutomator.UI;

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class WindowWorkspaceManagerWindow : Window
{
    private static readonly HashSet<string> RefreshableFields =
    [
        nameof(WorkspaceWindowSetting.ProcessName),
        nameof(WorkspaceWindowSetting.ProcessPath),
        nameof(WorkspaceWindowSetting.WindowText),
        nameof(WorkspaceWindowSetting.ClassName),
        nameof(WorkspaceWindowSetting.X),
        nameof(WorkspaceWindowSetting.Y),
        nameof(WorkspaceWindowSetting.Width),
        nameof(WorkspaceWindowSetting.Height)
    ];

    private readonly WindowWorkspaceManager manager;
    private bool saveQueued;

    public WindowWorkspaceManagerWindow(WindowWorkspaceManager manager)
    {
        InitializeComponent();
        this.manager = manager ?? throw new ArgumentNullException(nameof(manager));
        this.windowTextMatchColumn.ItemsSource = Enum.GetValues<TextMatchMode>();
        this.classMatchColumn.ItemsSource = Enum.GetValues<TextMatchMode>();
        this.windowStateColumn.ItemsSource = Enum.GetValues<WorkspaceWindowState>();
        RefreshWorkspaceList();
        if (this.manager.Workspaces.Count > 0)
        {
            this.workspaceGrid.SelectedIndex = 0;
        }
    }

    private WindowWorkspace? CurrentWorkspace => this.workspaceGrid.SelectedItem as WindowWorkspace;

    protected override void OnClosed(EventArgs e)
    {
        TrySave("Window workspaces saved.");
        base.OnClosed(e);
    }

    private void CaptureWorkspace_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        WindowWorkspace workspace = this.manager.CaptureWorkspace();
        RefreshWorkspaceList(workspace);
        SetStatus("Captured " + workspace.Windows.Count + " window(s) in " + workspace.Name + ".");
    }

    private void AddWorkspace_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        WindowWorkspace workspace = this.manager.AddWorkspace();
        RefreshWorkspaceList(workspace);
        SetStatus(workspace.Name + " created.");
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        TrySave("Window workspaces saved.");
        RefreshViews();
    }

    private void Reload_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        if (!this.manager.ReloadFromDisk())
        {
            return;
        }
        RefreshWorkspaceList();
        this.workspaceGrid.SelectedIndex = this.manager.Workspaces.Count > 0 ? 0 : -1;
        SetStatus("Window workspaces reloaded.");
    }

    private void WorkspaceGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshCurrentWorkspace();
    }

    private void ApplyWorkspaceRow_Click(object sender, RoutedEventArgs e)
    {
        if (GetWorkspace(sender) is not { } workspace)
        {
            return;
        }
        this.workspaceGrid.SelectedItem = workspace;
        CommitEdits();
        WindowWorkspaceOperationResult result = workspace.RestoreAllWindows();
        RefreshViews();
        SetStatus(result.Message);
    }

    private void RecaptureWorkspaceRow_Click(object sender, RoutedEventArgs e)
    {
        if (GetWorkspace(sender) is not { } workspace)
        {
            return;
        }
        this.workspaceGrid.SelectedItem = workspace;
        CommitEdits();
        WindowWorkspaceOperationResult result = workspace.RecaptureCurrentWindows();
        RefreshViews();
        SetStatus(result.Message);
    }

    private void DeleteWorkspaceRow_Click(object sender, RoutedEventArgs e)
    {
        if (GetWorkspace(sender) is not { } workspace)
        {
            return;
        }
        MessageBoxResult answer = MessageBox.Show(
            this,
            "Delete workspace '" + workspace.Name + "' and its " + workspace.Windows.Count + " window row(s)?",
            "Delete Workspace",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }
        int index = this.manager.Workspaces.IndexOf(workspace);
        this.manager.Workspaces.Remove(workspace);
        this.manager.Save();
        RefreshWorkspaceList();
        if (this.manager.Workspaces.Count > 0)
        {
            this.workspaceGrid.SelectedIndex = Math.Min(index, this.manager.Workspaces.Count - 1);
        }
        SetStatus("Workspace deleted.");
    }

    private void CaptureWindow_Click(object sender, RoutedEventArgs e)
    {
        CommitEdits();
        WindowWorkspace workspace = EnsureCurrentWorkspace();
        WorkingWindowSnapshot? captured = CaptureUnderCursor();
        if (captured is null)
        {
            SetStatus("No usable top-level window was found under the pointer.");
            return;
        }

        WorkspaceWindowSetting? existing = this.manager.FindWindowByRuntimeHwnd(workspace, captured.Hwnd);
        if (existing is not null)
        {
            string choice = AutoWin.AW.PromptChoice(
                "This window is already represented by '" + existing.Name + "'.",
                "Update Existing",
                "Add Another",
                "Cancel");
            if (string.Equals(choice, "Cancel", StringComparison.Ordinal))
            {
                SetStatus("Window capture canceled.");
                return;
            }
            if (string.Equals(choice, "Update Existing", StringComparison.Ordinal))
            {
                WindowWorkspaceWindowResult refreshed = this.manager.RefreshWindow(workspace, existing, captured);
                RefreshViews();
                SetStatus(refreshed.ToString());
                return;
            }
        }

        WorkspaceWindowSetting added = this.manager.AddCapturedWindow(workspace, captured);
        RefreshViews();
        this.windowGrid.SelectedItem = added;
        this.windowGrid.ScrollIntoView(added);
        SetStatus("Captured " + added.Name + ".");
    }

    private void AddCurrentWindows_Click(object sender, RoutedEventArgs e)
    {
        if (this.CurrentWorkspace is not { } workspace)
        {
            SetStatus("Select or create a workspace first.");
            return;
        }
        CommitEdits();
        WindowWorkspaceOperationResult result = workspace.AddCurrentWindows();
        RefreshViews();
        SetStatus(result.Message);
    }

    private void ApplyAll_Click(object sender, RoutedEventArgs e)
    {
        if (this.CurrentWorkspace is not { } workspace)
        {
            SetStatus("Select a workspace first.");
            return;
        }
        CommitEdits();
        WindowWorkspaceOperationResult result = workspace.RestoreAllWindows();
        RefreshViews();
        SetStatus(result.Message);
    }

    private void UpdateAll_Click(object sender, RoutedEventArgs e)
    {
        if (this.CurrentWorkspace is not { } workspace)
        {
            SetStatus("Select a workspace first.");
            return;
        }
        CommitEdits();
        WindowWorkspaceOperationResult result = workspace.UpdateAllPositionsAndSizes();
        RefreshViews();
        SetStatus(result.Message);
    }

    private void RefreshWindowRow_Click(object sender, RoutedEventArgs e)
    {
        if (this.CurrentWorkspace is not { } workspace || GetWindowSetting(sender) is not { } setting)
        {
            return;
        }
        CommitEdits();
        WindowWorkspaceWindowResult result = this.manager.RefreshWindow(workspace, setting);
        RefreshViews();
        SetStatus(result.ToString());
    }

    private void ApplyWindowRow_Click(object sender, RoutedEventArgs e)
    {
        if (GetWindowSetting(sender) is not { } setting)
        {
            return;
        }
        CommitEdits();
        WindowWorkspaceWindowResult result = setting.RestorePositionAndSize();
        RefreshViews();
        SetStatus(result.ToString());
    }

    private void LocateWindowRow_Click(object sender, RoutedEventArgs e)
    {
        if (this.CurrentWorkspace is not { } workspace || GetWindowSetting(sender) is not { } setting)
        {
            return;
        }
        CommitEdits();
        WindowWorkspaceWindowResult result = this.manager.HighlightWindow(workspace, setting);
        RefreshViews();
        SetStatus(result.ToString());
    }

    private void DeleteWindowRow_Click(object sender, RoutedEventArgs e)
    {
        if (this.CurrentWorkspace is not { } workspace || GetWindowSetting(sender) is not { } setting)
        {
            return;
        }
        if (MessageBox.Show(
                this,
                "Delete '" + setting.Name + "' from '" + workspace.Name + "'?",
                "Delete Window Row",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }
        workspace.Windows.Remove(setting);
        workspace.UpdatedAt = DateTimeOffset.Now;
        this.manager.Save();
        RefreshViews();
        SetStatus("Window row deleted.");
    }

    private void WindowGrid_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle
            || FindVisualParent<DataGridCell>(e.OriginalSource as DependencyObject) is not { } cell
            || cell.DataContext is not WorkspaceWindowSetting setting
            || this.CurrentWorkspace is not { } workspace)
        {
            return;
        }
        string propertyName = cell.Column.SortMemberPath ?? "";
        if (!RefreshableFields.Contains(propertyName))
        {
            return;
        }

        e.Handled = true;
        CommitEdits();
        WorkingWindowSnapshot? captured = this.manager.ResolveWindow(setting);
        if (captured is null)
        {
            captured = CaptureUnderCursor();
        }
        WindowWorkspaceWindowResult result = this.manager.RefreshField(
            workspace,
            setting,
            propertyName,
            captured);
        RefreshViews();
        SetStatus(result.ToString());
    }

    private void Grid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        QueueSave();
    }

    private void QueueSave()
    {
        if (this.saveQueued)
        {
            return;
        }
        this.saveQueued = true;
        _ = this.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            this.saveQueued = false;
            TrySave("Changes saved.");
        });
    }

    private WorkingWindowSnapshot? CaptureUnderCursor()
    {
        Hide();
        AutoWin.AW.DoEvents();
        try
        {
            return WindowWorkspaceCaptureService.CaptureUnderCursor(this.manager, 5);
        }
        finally
        {
            Show();
            Activate();
        }
    }

    private WindowWorkspace EnsureCurrentWorkspace()
    {
        if (this.CurrentWorkspace is { } workspace)
        {
            return workspace;
        }
        workspace = this.manager.AddWorkspace();
        RefreshWorkspaceList(workspace);
        return workspace;
    }

    private void CommitEdits()
    {
        _ = this.workspaceGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        _ = this.workspaceGrid.CommitEdit(DataGridEditingUnit.Row, true);
        _ = this.windowGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        _ = this.windowGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }

    private void TrySave(string status)
    {
        try
        {
            this.manager.Save();
            SetStatus(status);
        }
        catch (Exception ex)
        {
            SetStatus("Could not save workspaces: " + ex.Message);
        }
    }

    private void RefreshWorkspaceList(WindowWorkspace? selected = null)
    {
        Guid? selectedId = selected?.Id ?? this.CurrentWorkspace?.Id;
        this.workspaceGrid.ItemsSource = null;
        this.workspaceGrid.ItemsSource = this.manager.Workspaces;
        this.workspaceGrid.SelectedItem = selectedId is Guid id
            ? this.manager.Workspaces.FirstOrDefault(workspace => workspace.Id == id)
            : null;
        RefreshCurrentWorkspace();
    }

    private void RefreshCurrentWorkspace()
    {
        WindowWorkspace? workspace = this.CurrentWorkspace;
        this.txtCurrentWorkspace.Text = workspace is null
            ? "Select a workspace"
            : workspace.Name + " - " + workspace.Windows.Count + " window(s)";
        this.windowGrid.ItemsSource = null;
        this.windowGrid.ItemsSource = workspace?.Windows;
    }

    private void RefreshViews()
    {
        if (IsInEditTransaction(this.workspaceGrid) || IsInEditTransaction(this.windowGrid))
        {
            return;
        }
        this.workspaceGrid.Items.Refresh();
        this.windowGrid.Items.Refresh();
        if (this.CurrentWorkspace is { } workspace)
        {
            this.txtCurrentWorkspace.Text = workspace.Name + " - " + workspace.Windows.Count + " window(s)";
        }
    }

    private static bool IsInEditTransaction(DataGrid grid)
    {
        System.ComponentModel.IEditableCollectionView view = grid.Items;
        return view.IsAddingNew || view.IsEditingItem;
    }

    private void SetStatus(string message)
    {
        this.txtStatus.Text = message;
    }

    private static WindowWorkspace? GetWorkspace(object sender)
        => (sender as FrameworkElement)?.DataContext as WindowWorkspace;

    private static WorkspaceWindowSetting? GetWindowSetting(object sender)
        => (sender as FrameworkElement)?.DataContext as WorkspaceWindowSetting;

    private static T? FindVisualParent<T>(DependencyObject? child)
        where T : DependencyObject
    {
        for (DependencyObject? current = child; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is T match)
            {
                return match;
            }
        }
        return null;
    }
}
