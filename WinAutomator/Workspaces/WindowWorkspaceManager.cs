namespace WinAutomator;

using System.IO;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;
using AutoWin.DynType;
using WinAutomator.Recording;

[Serializable]
[DisplayTypeDyn]
public sealed class WindowWorkspaceManager
{
    [NonSerialized]
    private IWindowWorkspaceRuntime runtime;

    [NonSerialized]
    private Action<WindowWorkspaceManager> persist;

    public WindowWorkspaceManager()
        : this(new WindowsWindowWorkspaceRuntime(), WindowWorkspaceStore.Save)
    {
    }

    internal WindowWorkspaceManager(
        IWindowWorkspaceRuntime runtime,
        Action<WindowWorkspaceManager>? persist = null)
    {
        this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        this.persist = persist ?? (_ => { });
    }

    [DisplayMemberDyn(DisplayOrder = 0)]
    public List<WindowWorkspace> Workspaces { get; set; } = [];

    [JsonIgnore]
    [DisplayMemberDyn(DisplayOrder = 1)]
    public string StorageFile => WindowWorkspaceStore.WorkspacesFilePath;

    [InlineActionDyn(DisplayName = "Capture Workspace", ToolTip = "Create a named workspace from all current working top-level windows. Leave name empty for the next index.")]
    public WindowWorkspace CaptureWorkspace(string name = "")
    {
        WindowWorkspace workspace = AddWorkspaceCore(name);
        _ = AddCurrentWindows(workspace, replace: true);
        return workspace;
    }

    [InlineActionDyn(DisplayName = "Add Empty Workspace", ToolTip = "Create an empty workspace. Leave name empty for the next index.")]
    public WindowWorkspace AddWorkspace(string name = "")
    {
        WindowWorkspace workspace = AddWorkspaceCore(name);
        Save();
        return workspace;
    }

    [InlineActionDyn(DisplayName = "Remove Workspace", ToolTip = "Select and remove one saved window workspace.")]
    public bool RemoveWorkspace(
        [ParamSourceDyn(
            SourcePath = nameof(SelectWorkspaceForRemoval),
            ActionName = "Select Workspace",
            Hint = "Choose from the saved window workspaces.")]
        WindowWorkspace workspace)
    {
        if (workspace is null || !this.Workspaces.Contains(workspace))
        {
            return false;
        }
        string reply = AutoWin.AW.PromptChoice(
            "Remove workspace '" + workspace.Name + "' and its " + workspace.Windows.Count + " window setting(s)?",
            "Remove",
            "Cancel");
        if (!string.Equals(reply, "Remove", StringComparison.Ordinal))
        {
            return false;
        }
        bool removed = this.Workspaces.Remove(workspace);
        if (removed)
        {
            Save();
        }
        return removed;
    }

    [InlineActionDyn(DisplayName = "Save Workspaces", ToolTip = "Persist workspace names, selectors, positions, and sizes.")]
    public void Save()
    {
        NormalizeAndAttach();
        this.persist(this);
    }

    [InlineActionDyn(DisplayName = "Reload Workspaces", ToolTip = "Discard in-memory workspace edits and reload the saved collection.")]
    public bool ReloadFromDisk()
    {
        string reply = AutoWin.AW.PromptChoice(
            "Discard unsaved workspace edits and reload the saved collection?",
            "Reload",
            "Cancel");
        if (!string.Equals(reply, "Reload", StringComparison.Ordinal))
        {
            return false;
        }
        ReplaceWith(WindowWorkspaceStore.Load());
        return true;
    }

    public void ReplaceWith(WindowWorkspaceManager source)
    {
        ArgumentNullException.ThrowIfNull(source);
        this.Workspaces = source.Workspaces ?? [];
        NormalizeAndAttach();
    }

    public WindowWorkspace? FindWorkspace(string name)
        => this.Workspaces.FirstOrDefault(workspace =>
            string.Equals(workspace.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    internal WindowWorkspaceOperationResult AddCurrentWindows(WindowWorkspace workspace, bool replace)
    {
        RequireOwned(workspace);
        IReadOnlyList<WorkingWindowSnapshot> captured = this.runtime.CaptureWorkingWindows();
        if (replace)
        {
            workspace.Windows.Clear();
        }

        HashSet<long> existingHandles = replace
            ? []
            : ResolveAll(workspace, enabledOnly: false).Values.Select(window => window.Hwnd).ToHashSet();
        int added = 0;
        foreach (WorkingWindowSnapshot window in captured)
        {
            if (existingHandles.Contains(window.Hwnd))
            {
                continue;
            }
            WorkspaceWindowSetting setting = CreateSetting(window, workspace.Windows);
            setting.Attach(workspace);
            workspace.Windows.Add(setting);
            existingHandles.Add(window.Hwnd);
            added++;
        }
        workspace.UpdatedAt = DateTimeOffset.Now;
        Save();
        return new WindowWorkspaceOperationResult
        {
            Operation = replace ? "Recapture" : "Add",
            Succeeded = true,
            MatchedCount = captured.Count,
            ChangedCount = added,
            Message = replace
                ? "Captured " + added + " working window(s) in '" + workspace.Name + "'."
                : "Added " + added + " new working window(s) to '" + workspace.Name + "'."
        };
    }

    internal WindowWorkspaceOperationResult UpdateAll(WindowWorkspace workspace)
    {
        RequireOwned(workspace);
        Dictionary<WorkspaceWindowSetting, WorkingWindowSnapshot> resolved = ResolveAll(workspace);
        WindowWorkspaceOperationResult result = new() { Operation = "Update all" };
        foreach (WorkspaceWindowSetting setting in workspace.Windows)
        {
            if (!setting.Enabled)
            {
                result.Items.Add(Skipped(setting, "Disabled."));
                continue;
            }
            if (!resolved.TryGetValue(setting, out WorkingWindowSnapshot? window))
            {
                result.Items.Add(Failed(setting, "Could not resolve a matching working window."));
                setting.LastStatus = "Update failed: window not found.";
                continue;
            }
            setting.UpdateBounds(window);
            setting.LastStatus = "Updated from HWND 0x" + window.Hwnd.ToString("X") + ".";
            result.Items.Add(Succeeded(setting, window.Hwnd, "Position and size updated."));
        }
        workspace.UpdatedAt = DateTimeOffset.Now;
        Complete(result);
        Save();
        return result;
    }

    internal WindowWorkspaceOperationResult RestoreAll(WindowWorkspace workspace)
    {
        RequireOwned(workspace);
        Dictionary<WorkspaceWindowSetting, WorkingWindowSnapshot> resolved = ResolveAll(workspace);
        WindowWorkspaceOperationResult result = new() { Operation = "Restore all" };
        long foreground = this.runtime.ForegroundWindowHandle;
        foreach (WorkspaceWindowSetting setting in workspace.Windows)
        {
            if (!setting.Enabled)
            {
                result.Items.Add(Skipped(setting, "Disabled."));
                continue;
            }
            if (!resolved.TryGetValue(setting, out WorkingWindowSnapshot? window))
            {
                result.Items.Add(Failed(setting, "Could not resolve a matching working window."));
                setting.LastStatus = "Restore failed: window not found.";
                continue;
            }
            bool changed = this.runtime.RestoreBounds(window.Hwnd, setting.Bounds);
            if (changed)
            {
                changed = this.runtime.ApplyState(window.Hwnd, EffectiveState(setting, window));
            }
            setting.LastStatus = changed
                ? "Restored HWND 0x" + window.Hwnd.ToString("X") + "."
                : "Restore failed for HWND 0x" + window.Hwnd.ToString("X") + ".";
            result.Items.Add(changed
                ? Succeeded(setting, window.Hwnd, "Position and size restored.")
                : Failed(setting, "Windows rejected the requested position or size.", window.Hwnd));
        }
        this.runtime.TryRestoreForeground(foreground);
        Complete(result);
        return result;
    }

    internal WindowWorkspaceWindowResult UpdateWindow(
        WindowWorkspace workspace,
        WorkspaceWindowSetting setting)
    {
        RequireOwned(workspace);
        WorkingWindowSnapshot? window = ResolveOne(setting);
        if (window is null)
        {
            setting.LastStatus = "Update failed: window not found.";
            return Failed(setting, "Could not resolve a matching working window.");
        }
        setting.UpdateBounds(window);
        workspace.UpdatedAt = DateTimeOffset.Now;
        setting.LastStatus = "Updated from HWND 0x" + window.Hwnd.ToString("X") + ".";
        Save();
        return Succeeded(setting, window.Hwnd, "Position and size updated.");
    }

    internal WindowWorkspaceWindowResult RestoreWindow(
        WindowWorkspace workspace,
        WorkspaceWindowSetting setting)
    {
        RequireOwned(workspace);
        WorkingWindowSnapshot? window = ResolveOne(setting);
        if (window is null)
        {
            setting.LastStatus = "Restore failed: window not found.";
            return Failed(setting, "Could not resolve a matching working window.");
        }
        long foreground = this.runtime.ForegroundWindowHandle;
        bool restored = this.runtime.RestoreBounds(window.Hwnd, setting.Bounds);
        if (restored)
        {
            restored = this.runtime.ApplyState(window.Hwnd, EffectiveState(setting, window));
        }
        this.runtime.TryRestoreForeground(foreground);
        setting.LastStatus = restored
            ? "Restored HWND 0x" + window.Hwnd.ToString("X") + "."
            : "Restore failed for HWND 0x" + window.Hwnd.ToString("X") + ".";
        return restored
            ? Succeeded(setting, window.Hwnd, "Position and size restored.")
            : Failed(setting, "Windows rejected the requested position or size.", window.Hwnd);
    }

    internal WindowWorkspaceWindowResult RefreshWindow(
        WindowWorkspace workspace,
        WorkspaceWindowSetting setting,
        WorkingWindowSnapshot? captured = null)
    {
        RequireOwned(workspace);
        WorkingWindowSnapshot? window = captured ?? ResolveOne(setting);
        if (window is null)
        {
            setting.LastStatus = "Refresh failed: window not found.";
            return Failed(setting, "Could not resolve a matching working window.");
        }
        setting.UpdateSelectorAndBounds(window);
        workspace.UpdatedAt = DateTimeOffset.Now;
        setting.LastStatus = "Refreshed all values from HWND 0x" + window.Hwnd.ToString("X") + ".";
        Save();
        return Succeeded(setting, window.Hwnd, "All window values refreshed.");
    }

    internal WindowWorkspaceWindowResult RefreshField(
        WindowWorkspace workspace,
        WorkspaceWindowSetting setting,
        string propertyName,
        WorkingWindowSnapshot? captured = null)
    {
        RequireOwned(workspace);
        WorkingWindowSnapshot? window = captured ?? ResolveOne(setting);
        if (window is null)
        {
            setting.LastStatus = "Refresh failed: window not found.";
            return Failed(setting, "Could not resolve a matching working window.");
        }

        bool supported = true;
        switch (propertyName)
        {
            case nameof(WorkspaceWindowSetting.ProcessName):
                setting.ProcessName = window.ProcessName;
                break;
            case nameof(WorkspaceWindowSetting.ProcessPath):
                setting.ProcessPath = window.ProcessPath;
                break;
            case nameof(WorkspaceWindowSetting.WindowText):
                setting.WindowText = CreateStableWindowText(window);
                break;
            case nameof(WorkspaceWindowSetting.ClassName):
                setting.ClassName = RecorderCaptureRules.IsProbablyUnstableClassName(window.ClassName)
                    ? null
                    : window.ClassName;
                break;
            case nameof(WorkspaceWindowSetting.X):
                setting.X = window.NormalBounds.X;
                break;
            case nameof(WorkspaceWindowSetting.Y):
                setting.Y = window.NormalBounds.Y;
                break;
            case nameof(WorkspaceWindowSetting.Width):
                setting.Width = Math.Max(1, window.NormalBounds.Width);
                break;
            case nameof(WorkspaceWindowSetting.Height):
                setting.Height = Math.Max(1, window.NormalBounds.Height);
                break;
            default:
                supported = false;
                break;
        }
        if (!supported)
        {
            return Failed(setting, "This column cannot be refreshed from a live window.", window.Hwnd);
        }

        setting.RuntimeHwnd = window.Hwnd;
        setting.UpdatedAt = DateTimeOffset.Now;
        workspace.UpdatedAt = setting.UpdatedAt;
        setting.LastStatus = propertyName + " refreshed from HWND 0x" + window.Hwnd.ToString("X") + ".";
        Save();
        return Succeeded(setting, window.Hwnd, propertyName + " refreshed.");
    }

    internal WindowWorkspaceWindowResult HighlightWindow(
        WindowWorkspace workspace,
        WorkspaceWindowSetting setting)
    {
        RequireOwned(workspace);
        WorkingWindowSnapshot? window = ResolveOne(setting);
        if (window is null)
        {
            setting.LastStatus = "Locate failed: window not found.";
            return Failed(setting, "Could not resolve a matching working window.");
        }
        bool highlighted = this.runtime.HighlightWindow(window.Hwnd);
        setting.LastStatus = highlighted
            ? "Located HWND 0x" + window.Hwnd.ToString("X") + "."
            : "Locate failed for HWND 0x" + window.Hwnd.ToString("X") + ".";
        return highlighted
            ? Succeeded(setting, window.Hwnd, "Window highlighted.")
            : Failed(setting, "Windows could not highlight the resolved window.", window.Hwnd);
    }

    internal WorkingWindowSnapshot? CaptureWindowUnderCursor()
        => this.runtime.CaptureWindowUnderCursor();

    internal WorkingWindowSnapshot? ResolveWindow(WorkspaceWindowSetting setting)
        => ResolveOne(setting);

    internal WorkspaceWindowSetting AddCapturedWindow(
        WindowWorkspace workspace,
        WorkingWindowSnapshot captured)
    {
        RequireOwned(workspace);
        WorkspaceWindowSetting setting = CreateSetting(captured, workspace.Windows);
        setting.Attach(workspace);
        workspace.Windows.Add(setting);
        workspace.UpdatedAt = DateTimeOffset.Now;
        Save();
        return setting;
    }

    internal WorkspaceWindowSetting? FindWindowByRuntimeHwnd(
        WindowWorkspace workspace,
        long hwnd)
    {
        RequireOwned(workspace);
        return workspace.Windows.FirstOrDefault(setting => setting.RuntimeHwnd == hwnd)
            ?? ResolveAll(workspace, enabledOnly: false)
                .FirstOrDefault(pair => pair.Value.Hwnd == hwnd)
                .Key;
    }

    internal void AttachRuntime(
        IWindowWorkspaceRuntime runtime,
        Action<WindowWorkspaceManager>? persist = null)
    {
        this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        if (persist is not null)
        {
            this.persist = persist;
        }
        NormalizeAndAttach();
    }

    internal void NormalizeAndAttach()
    {
        this.Workspaces ??= [];
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < this.Workspaces.Count; index++)
        {
            WindowWorkspace workspace = this.Workspaces[index];
            string baseName = string.IsNullOrWhiteSpace(workspace.Name)
                ? "Workspace " + (index + 1)
                : workspace.Name.Trim();
            string uniqueName = baseName;
            int suffix = 2;
            while (!names.Add(uniqueName))
            {
                uniqueName = baseName + " " + suffix++;
            }
            workspace.Name = uniqueName;
            workspace.Attach(this);
        }
    }

    private WindowWorkspace AddWorkspaceCore(string name)
    {
        NormalizeAndAttach();
        WindowWorkspace workspace = new()
        {
            Name = CreateUniqueWorkspaceName(name),
            UpdatedAt = DateTimeOffset.Now
        };
        workspace.Attach(this);
        this.Workspaces.Add(workspace);
        return workspace;
    }

    private string CreateUniqueWorkspaceName(string requested)
    {
        HashSet<string> names = this.Workspaces.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string baseName;
        if (string.IsNullOrWhiteSpace(requested))
        {
            int index = 1;
            do
            {
                baseName = "Workspace " + index++;
            }
            while (names.Contains(baseName));
            return baseName;
        }
        baseName = requested.Trim();
        string candidate = baseName;
        int suffix = 2;
        while (names.Contains(candidate))
        {
            candidate = baseName + " " + suffix++;
        }
        return candidate;
    }

    private Dictionary<WorkspaceWindowSetting, WorkingWindowSnapshot> ResolveAll(
        WindowWorkspace workspace,
        bool enabledOnly = true)
    {
        IReadOnlyList<WorkingWindowSnapshot> candidates = this.runtime.CaptureWorkingWindows();
        HashSet<long> used = [];
        Dictionary<WorkspaceWindowSetting, WorkingWindowSnapshot> result = [];
        IEnumerable<WorkspaceWindowSetting> settings = enabledOnly
            ? workspace.Windows.Where(item => item.Enabled)
            : workspace.Windows;
        foreach (WorkspaceWindowSetting setting in settings)
        {
            WorkingWindowSnapshot? resolved = ResolveOne(setting, candidates, used);
            if (resolved is null)
            {
                continue;
            }
            used.Add(resolved.Hwnd);
            setting.RuntimeHwnd = resolved.Hwnd;
            result[setting] = resolved;
        }
        return result;
    }

    private WorkingWindowSnapshot? ResolveOne(WorkspaceWindowSetting setting)
        => ResolveOne(setting, this.runtime.CaptureWorkingWindows(), new HashSet<long>());

    private WorkingWindowSnapshot? ResolveOne(
        WorkspaceWindowSetting setting,
        IReadOnlyList<WorkingWindowSnapshot> candidates,
        IReadOnlySet<long> used)
    {
        if (setting.RuntimeHwnd != 0 && !used.Contains(setting.RuntimeHwnd))
        {
            WorkingWindowSnapshot? current = this.runtime.CaptureWindow(setting.RuntimeHwnd);
            if (current is not null && setting.MatchesRuntimeIdentity(current))
            {
                return current;
            }
        }

        return candidates
            .Where(candidate => !used.Contains(candidate.Hwnd) && setting.Matches(candidate))
            .OrderByDescending(setting.MatchScore)
            .FirstOrDefault();
    }

    private static WorkspaceWindowSetting CreateSetting(
        WorkingWindowSnapshot captured,
        IReadOnlyCollection<WorkspaceWindowSetting> existing)
    {
        string? className = RecorderCaptureRules.IsProbablyUnstableClassName(captured.ClassName)
            ? null
            : captured.ClassName;
        string stableTitle = CreateStableWindowText(captured);
        string baseName = string.IsNullOrWhiteSpace(stableTitle)
            ? string.IsNullOrWhiteSpace(captured.ProcessName) ? "Window" : captured.ProcessName
            : stableTitle;
        string name = baseName;
        int suffix = 2;
        HashSet<string> names = existing.Select(item => item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        while (names.Contains(name))
        {
            name = baseName + " " + suffix++;
        }
        return new WorkspaceWindowSetting
        {
            Name = name,
            ProcessName = captured.ProcessName,
            ProcessPath = captured.ProcessPath,
            WindowText = stableTitle,
            WindowTextMatchMode = string.IsNullOrWhiteSpace(stableTitle) ? TextMatchMode.Ignore : TextMatchMode.Partial,
            ClassName = className,
            ClassNameMatchMode = string.IsNullOrWhiteSpace(className) ? TextMatchMode.Ignore : TextMatchMode.Exact,
            RuntimeHwnd = captured.Hwnd,
            X = captured.NormalBounds.X,
            Y = captured.NormalBounds.Y,
            Width = Math.Max(1, captured.NormalBounds.Width),
            Height = Math.Max(1, captured.NormalBounds.Height),
            WindowState = captured.IsMaximized
                ? WorkspaceWindowState.Maximized
                : captured.IsMinimized
                    ? WorkspaceWindowState.Minimized
                    : WorkspaceWindowState.Normal,
            UpdatedAt = DateTimeOffset.Now,
            LastStatus = "Captured from HWND 0x" + captured.Hwnd.ToString("X") + "."
        };
    }

    internal static string CreateStableWindowText(WorkingWindowSnapshot window)
    {
        string title = window.Title?.Trim() ?? "";
        string processName = Path.GetFileNameWithoutExtension(window.ProcessName ?? "");
        if (!string.IsNullOrWhiteSpace(processName))
        {
            int processIndex = title.IndexOf(processName, StringComparison.OrdinalIgnoreCase);
            if (processIndex >= 0)
            {
                return title.Substring(processIndex, processName.Length);
            }
        }
        Match suffix = Regex.Match(title, @"\s+-\s+([^\r\n]{2,80})$");
        return suffix.Success ? suffix.Groups[1].Value.Trim() : title;
    }

    private static void Complete(WindowWorkspaceOperationResult result)
    {
        result.MatchedCount = result.Items.Count(item => item.Hwnd != 0);
        result.ChangedCount = result.Items.Count(item => item.Succeeded && !item.Skipped);
        result.SkippedCount = result.Items.Count(item => item.Skipped);
        result.Succeeded = result.FailedCount == 0;
        result.Message = result.Operation + ": " + result.ChangedCount + " changed, "
            + result.SkippedCount + " skipped, " + result.FailedCount + " failed.";
    }

    private static WorkspaceWindowState EffectiveState(
        WorkspaceWindowSetting setting,
        WorkingWindowSnapshot current)
        => setting.WindowState != WorkspaceWindowState.KeepCurrent
            ? setting.WindowState
            : current.IsMaximized
                ? WorkspaceWindowState.Maximized
                : current.IsMinimized
                    ? WorkspaceWindowState.Minimized
                    : WorkspaceWindowState.Normal;

    private static WindowWorkspaceWindowResult Succeeded(
        WorkspaceWindowSetting setting,
        long hwnd,
        string message)
        => new()
        {
            WindowName = setting.Name,
            Succeeded = true,
            Hwnd = hwnd,
            Message = message
        };

    private static WindowWorkspaceWindowResult Skipped(WorkspaceWindowSetting setting, string message)
        => new()
        {
            WindowName = setting.Name,
            Succeeded = true,
            Skipped = true,
            Message = message
        };

    private static WindowWorkspaceWindowResult Failed(
        WorkspaceWindowSetting setting,
        string message,
        long hwnd = 0)
        => new()
        {
            WindowName = setting.Name,
            Hwnd = hwnd,
            Message = message
        };

    private void RequireOwned(WindowWorkspace workspace)
    {
        if (workspace is null || !this.Workspaces.Contains(workspace))
        {
            throw new InvalidOperationException("The workspace is not attached to this manager.");
        }
    }

    private WindowWorkspace? SelectWorkspaceForRemoval()
        => AutoWin.AW.SelectOne<WindowWorkspace>(
            "Select a workspace to remove",
            this.Workspaces);
}
