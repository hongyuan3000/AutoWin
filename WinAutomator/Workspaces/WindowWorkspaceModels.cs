namespace WinAutomator;

using System.IO;
using System.Text.Json.Serialization;
using AutoWin.DynType;
using WinAutomator.Recording;

public enum WorkspaceWindowState
{
    KeepCurrent,
    Normal,
    Maximized,
    Minimized
}

[Serializable]
[DisplayTypeDyn]
public sealed class WindowWorkspaceOperationResult
{
    public string Operation { get; set; } = "";

    public bool Succeeded { get; set; }

    public int MatchedCount { get; set; }

    public int ChangedCount { get; set; }

    public int SkippedCount { get; set; }

    public int FailedCount => this.Items.Count(item => !item.Succeeded && !item.Skipped);

    public string Message { get; set; } = "";

    public List<WindowWorkspaceWindowResult> Items { get; set; } = [];

    public override string ToString() => this.Message;
}

[Serializable]
[DisplayTypeDyn]
public sealed class WindowWorkspaceWindowResult
{
    public string WindowName { get; set; } = "";

    public bool Succeeded { get; set; }

    public bool Skipped { get; set; }

    public long Hwnd { get; set; }

    public string Message { get; set; } = "";

    public override string ToString() => this.WindowName + ": " + this.Message;
}

[Serializable]
[DisplayTypeDyn]
public sealed class WorkspaceWindowSetting
{
    [NonSerialized]
    private WindowWorkspace? workspace;

    [JsonIgnore]
    [DisplayMemberDyn(NotDisplayed = true)]
    public long RuntimeHwnd { get; internal set; }

    [DisplayMemberDyn(DisplayOrder = 0)]
    public string Name { get; set; } = "Window";

    [DisplayMemberDyn(DisplayOrder = 1)]
    public bool Enabled { get; set; } = true;

    [DisplayMemberDyn(DisplayOrder = 2)]
    public string? ProcessName { get; set; }

    [DisplayMemberDyn(DisplayOrder = 3)]
    public string? ProcessPath { get; set; }

    [DisplayMemberDyn(DisplayOrder = 4, Tooltip = "When enabled, the executable path must match exactly after the saved HWND is no longer available.")]
    public bool MatchProcessPath { get; set; }

    [DisplayMemberDyn(DisplayOrder = 5)]
    public string? WindowText { get; set; }

    [DisplayMemberDyn(DisplayOrder = 6)]
    public TextMatchMode WindowTextMatchMode { get; set; } = TextMatchMode.Partial;

    [DisplayMemberDyn(DisplayOrder = 7)]
    public string? ClassName { get; set; }

    [DisplayMemberDyn(DisplayOrder = 8)]
    public TextMatchMode ClassNameMatchMode { get; set; } = TextMatchMode.Exact;

    [DisplayMemberDyn(DisplayOrder = 9)]
    public int X { get; set; }

    [DisplayMemberDyn(DisplayOrder = 10)]
    public int Y { get; set; }

    [DisplayMemberDyn(DisplayOrder = 11)]
    public int Width { get; set; }

    [DisplayMemberDyn(DisplayOrder = 12)]
    public int Height { get; set; }

    [DisplayMemberDyn(DisplayOrder = 13)]
    public WorkspaceWindowState WindowState { get; set; }

    [DisplayMemberDyn(DisplayOrder = 14)]
    public DateTimeOffset UpdatedAt { get; set; }

    [JsonIgnore]
    [DisplayMemberDyn(DisplayOrder = 15)]
    public string LastStatus { get; internal set; } = "Not resolved in this session.";

    [JsonIgnore]
    [DisplayMemberDyn(NotDisplayed = true)]
    public AutomationRect Bounds => new(this.X, this.Y, this.Width, this.Height);

    [InlineActionDyn(DisplayName = "Restore Position/Size", ToolTip = "Resolve this window and restore its recorded rectangle.")]
    public WindowWorkspaceWindowResult RestorePositionAndSize()
        => RequireWorkspace().RestoreWindow(this);

    [InlineActionDyn(DisplayName = "Update Position/Size", ToolTip = "Replace this entry's rectangle with the window's current normal rectangle.")]
    public WindowWorkspaceWindowResult UpdatePositionAndSize()
        => RequireWorkspace().UpdateWindow(this);

    internal void Attach(WindowWorkspace owner)
    {
        this.workspace = owner;
        this.Name = string.IsNullOrWhiteSpace(this.Name) ? "Window" : this.Name.Trim();
        this.Width = Math.Max(1, this.Width);
        this.Height = Math.Max(1, this.Height);
    }

    internal bool Matches(WorkingWindowSnapshot candidate)
    {
        if (!string.IsNullOrWhiteSpace(this.ProcessName)
            && !string.Equals(this.ProcessName, candidate.ProcessName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        if (this.MatchProcessPath
            && !string.IsNullOrWhiteSpace(this.ProcessPath)
            && !string.Equals(NormalizePath(this.ProcessPath), NormalizePath(candidate.ProcessPath), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        if (this.ClassNameMatchMode != TextMatchMode.Ignore
            && !WindowSelectorMatcher.TextMatches(
                candidate.ClassName ?? "",
                this.ClassName ?? "",
                this.ClassNameMatchMode))
        {
            return false;
        }
        return this.WindowTextMatchMode == TextMatchMode.Ignore
            || WindowSelectorMatcher.TextMatches(
                candidate.Title ?? "",
                this.WindowText ?? "",
                this.WindowTextMatchMode);
    }

    internal bool MatchesRuntimeIdentity(WorkingWindowSnapshot candidate)
    {
        if (!string.IsNullOrWhiteSpace(this.ProcessName)
            && !string.Equals(this.ProcessName, candidate.ProcessName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        if (this.MatchProcessPath
            && !string.IsNullOrWhiteSpace(this.ProcessPath)
            && !string.Equals(NormalizePath(this.ProcessPath), NormalizePath(candidate.ProcessPath), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return this.ClassNameMatchMode == TextMatchMode.Ignore
            || string.IsNullOrWhiteSpace(this.ClassName)
            || string.Equals(this.ClassName, candidate.ClassName, StringComparison.OrdinalIgnoreCase);
    }

    internal long MatchScore(WorkingWindowSnapshot candidate)
    {
        long score = string.Equals(this.WindowText, candidate.Title, StringComparison.OrdinalIgnoreCase) ? 1_000_000 : 0;
        score += string.Equals(this.ClassName, candidate.ClassName, StringComparison.OrdinalIgnoreCase) ? 100_000 : 0;
        long distance = Math.Abs((long)this.X - candidate.NormalBounds.X)
            + Math.Abs((long)this.Y - candidate.NormalBounds.Y)
            + Math.Abs((long)this.Width - candidate.NormalBounds.Width)
            + Math.Abs((long)this.Height - candidate.NormalBounds.Height);
        return score - Math.Min(distance, 99_999);
    }

    internal void UpdateBounds(WorkingWindowSnapshot captured)
    {
        this.RuntimeHwnd = captured.Hwnd;
        this.X = captured.NormalBounds.X;
        this.Y = captured.NormalBounds.Y;
        this.Width = Math.Max(1, captured.NormalBounds.Width);
        this.Height = Math.Max(1, captured.NormalBounds.Height);
        this.UpdatedAt = DateTimeOffset.Now;
    }

    internal void UpdateSelectorAndBounds(WorkingWindowSnapshot captured)
    {
        this.ProcessName = captured.ProcessName;
        this.ProcessPath = captured.ProcessPath;
        this.WindowText = WindowWorkspaceManager.CreateStableWindowText(captured);
        this.WindowTextMatchMode = string.IsNullOrWhiteSpace(this.WindowText)
            ? TextMatchMode.Ignore
            : TextMatchMode.Partial;
        this.ClassName = RecorderCaptureRules.IsProbablyUnstableClassName(captured.ClassName)
            ? null
            : captured.ClassName;
        this.ClassNameMatchMode = string.IsNullOrWhiteSpace(this.ClassName)
            ? TextMatchMode.Ignore
            : TextMatchMode.Exact;
        this.WindowState = captured.IsMaximized
            ? WorkspaceWindowState.Maximized
            : captured.IsMinimized
                ? WorkspaceWindowState.Minimized
                : WorkspaceWindowState.Normal;
        UpdateBounds(captured);
    }

    public override string ToString()
        => (this.Enabled ? "" : "[disabled] ") + this.Name
            + $": {this.X}, {this.Y}, {this.Width} x {this.Height}";

    private WindowWorkspace RequireWorkspace()
        => this.workspace ?? throw new InvalidOperationException("The window setting is not attached to a workspace manager.");

    private static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }
        try
        {
            return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
        }
        catch (Exception)
        {
            return path.Trim();
        }
    }
}

[Serializable]
[DisplayTypeDyn]
public sealed class WindowWorkspace
{
    [NonSerialized]
    private WindowWorkspaceManager? manager;

    [DisplayMemberDyn(NotDisplayed = true)]
    public Guid Id { get; set; } = Guid.NewGuid();

    [DisplayMemberDyn(DisplayOrder = 0)]
    public string Name { get; set; } = "Workspace";

    [DisplayMemberDyn(DisplayOrder = 1)]
    public List<WorkspaceWindowSetting> Windows { get; set; } = [];

    [DisplayMemberDyn(DisplayOrder = 2)]
    public DateTimeOffset UpdatedAt { get; set; }

    [InlineActionDyn(DisplayName = "Restore All Windows", ToolTip = "Resolve and restore every enabled window to its recorded position and size.")]
    public WindowWorkspaceOperationResult RestoreAllWindows()
        => RequireManager().RestoreAll(this);

    [InlineActionDyn(DisplayName = "Update All Positions/Sizes", ToolTip = "Read the current normal rectangle from every enabled recorded window.")]
    public WindowWorkspaceOperationResult UpdateAllPositionsAndSizes()
        => RequireManager().UpdateAll(this);

    [InlineActionDyn(DisplayName = "Add Current Windows", ToolTip = "Add currently working top-level windows that are not already represented in this workspace.")]
    public WindowWorkspaceOperationResult AddCurrentWindows()
        => RequireManager().AddCurrentWindows(this, replace: false);

    [InlineActionDyn(DisplayName = "Recapture Current Windows", ToolTip = "Replace this workspace's window list with the currently working top-level windows.")]
    public WindowWorkspaceOperationResult RecaptureCurrentWindows()
    {
        if (this.Windows.Count > 0)
        {
            string reply = AutoWin.AW.PromptChoice(
                "Replace all " + this.Windows.Count + " recorded window(s) in '" + this.Name + "'?",
                "Replace",
                "Cancel");
            if (!string.Equals(reply, "Replace", StringComparison.Ordinal))
            {
                return new WindowWorkspaceOperationResult
                {
                    Operation = "Recapture",
                    Succeeded = false,
                    Message = "Recapture canceled."
                };
            }
        }
        return RequireManager().AddCurrentWindows(this, replace: true);
    }

    [InlineActionDyn(DisplayName = "Remove Window", ToolTip = "Select and remove one recorded window from this workspace.")]
    public bool RemoveWindow(
        [ParamSourceDyn(
            SourcePath = nameof(SelectWindowForRemoval),
            ActionName = "Select Window",
            Hint = "Choose from this workspace's recorded windows.")]
        WorkspaceWindowSetting window)
    {
        if (window is null || !this.Windows.Contains(window))
        {
            return false;
        }
        string reply = AutoWin.AW.PromptChoice(
            "Remove '" + window.Name + "' from '" + this.Name + "'?",
            "Remove",
            "Cancel");
        if (!string.Equals(reply, "Remove", StringComparison.Ordinal))
        {
            return false;
        }
        bool removed = this.Windows.Remove(window);
        if (removed)
        {
            this.UpdatedAt = DateTimeOffset.Now;
            RequireManager().Save();
        }
        return removed;
    }

    internal void Attach(WindowWorkspaceManager owner)
    {
        this.manager = owner;
        if (this.Id == Guid.Empty)
        {
            this.Id = Guid.NewGuid();
        }
        this.Name = string.IsNullOrWhiteSpace(this.Name) ? "Workspace" : this.Name.Trim();
        this.Windows ??= [];
        foreach (WorkspaceWindowSetting window in this.Windows)
        {
            window.Attach(this);
        }
    }

    internal WindowWorkspaceWindowResult RestoreWindow(WorkspaceWindowSetting window)
        => RequireManager().RestoreWindow(this, window);

    internal WindowWorkspaceWindowResult UpdateWindow(WorkspaceWindowSetting window)
        => RequireManager().UpdateWindow(this, window);

    public override string ToString() => this.Name + " (" + this.Windows.Count + " windows)";

    private WindowWorkspaceManager RequireManager()
        => this.manager ?? throw new InvalidOperationException("The workspace is not attached to a workspace manager.");

    private WorkspaceWindowSetting? SelectWindowForRemoval()
        => AutoWin.AW.SelectOne<WorkspaceWindowSetting>(
            "Select a recorded window to remove",
            this.Windows);
}
