namespace WinAutomator;

using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using AutoWin.DynType;
using WinAutomator.UI;

[Serializable]
[DisplayTypeDyn]
public sealed class Automator
{
    [NonSerialized]
    private DynHost? host;

    private List<WindowContextDefinition>? contextDefinitions = [];

    public Automator()
        : this("Automator")
    {
    }

    public Automator(string name)
    {
        this.Id = Guid.NewGuid();
        this.Name = NormalizeName(name);
    }

    public Guid Id { get; private set; }

    [DisplayMemberDyn(DisplayOrder = 0)]
    public string Name { get; set; }

    [DisplayMemberDyn(NotDisplayed = true)]
    public WindowContextDefinition? Context { get; set; }

    [DisplayMemberDyn(DisplayOrder = 1, DisplayName = "Window Contexts")]
    public IReadOnlyList<WindowContextDefinition> Contexts => GetContextDefinitions().AsReadOnly();

    [DisplayMemberDyn(DisplayOrder = 2, DisplayName = "Continue With Typed Results")]
    public bool ContinueWithResults { get; set; }

    [DisplayMemberDyn(DisplayOrder = 3, DisplayName = "Show Execution Overlay")]
    public bool ShowExecutionOverlay { get; set; }

    [DisplayMemberDyn(NotDisplayed = true)]
    public DynHost Host => this.host ??= new DynHost(this, typeof(Automator));

    [InlineActionDyn(DisplayName = "Add Context", ToolTip = "Add another window context that can activate this Automator.")]
    public WindowContextDefinition AddContext(string name = "Window")
    {
        WindowContextDefinition context = new()
        {
            Name = NormalizeContextName(name)
        };
        GetContextDefinitions().Add(context);
        return context;
    }

    [InlineActionDyn(
        DisplayName = "Capture Window Context",
        ToolTip = "Count down five seconds, then add the top-level window under the mouse pointer as a context.")]
    public WindowContextDefinition CaptureWindowContext()
    {
        WindowContextDefinition context = WindowContextCaptureService.Capture(
            GetContextDefinitions(),
            countdownSeconds: 5);
        GetContextDefinitions().Add(context);
        return context;
    }

    [InlineActionDyn(DisplayName = "Remove Context", ToolTip = "Remove one of this Automator's window contexts.")]
    public bool RemoveContext(
        [ParamSourceDyn(
            SourcePath = nameof(SelectContextForRemoval),
            ActionName = "Select Context",
            Hint = "Choose from the contexts currently registered on this Automator.")]
        WindowContextDefinition context)
    {
        if (context is null || !GetContextDefinitions().Contains(context))
        {
            return false;
        }

        string reply = AutoWin.AW.PromptChoice(
            "Remove context '" + context.Name + "' from '" + this.Name + "'?",
            "Remove",
            "Cancel");
        return string.Equals(reply, "Remove", StringComparison.Ordinal)
            && GetContextDefinitions().Remove(context);
    }

    public WindowContextDefinition? GetBestMatchingContext(Recording.RecordedWindowSnapshot? window)
    {
        return GetContextDefinitions()
            .Where(context => context.Matches(window))
            .OrderByDescending(context => context.Priority)
            .ThenByDescending(context => context.Specificity)
            .ThenBy(context => context.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    internal void AttachHost(DynHost loadedHost)
    {
        this.host = loadedHost ?? throw new ArgumentNullException(nameof(loadedHost));
        if (this.Id == Guid.Empty)
        {
            this.Id = Guid.NewGuid();
        }

        this.Name = NormalizeName(this.Name);
        MigrateLegacyContext();
    }

    internal static string NormalizeName(string? name)
    {
        return string.IsNullOrWhiteSpace(name) ? "Automator" : name.Trim();
    }

    public override string ToString() => this.Name;

    [OnDeserialized]
    private void OnDeserialized(StreamingContext context)
    {
        this.Name = NormalizeName(this.Name);
        MigrateLegacyContext();
    }

    private WindowContextDefinition? SelectContextForRemoval()
    {
        return AutoWin.AW.SelectOne<WindowContextDefinition>(
            "Select a window context to remove",
            GetContextDefinitions());
    }

    private List<WindowContextDefinition> GetContextDefinitions()
    {
        this.contextDefinitions ??= [];
        MigrateLegacyContext();
        return this.contextDefinitions;
    }

    private void MigrateLegacyContext()
    {
        this.contextDefinitions ??= [];
        if (this.Context is not null && !this.contextDefinitions.Contains(this.Context))
        {
            this.Context.Name = NormalizeContextName(this.Context.Name);
            this.Context.Enabled = true;
            this.contextDefinitions.Add(this.Context);
        }

        this.Context = null;
    }

    private static string NormalizeContextName(string? name)
    {
        return string.IsNullOrWhiteSpace(name) ? "Window" : name.Trim();
    }
}
