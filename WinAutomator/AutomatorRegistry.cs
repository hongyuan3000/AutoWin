namespace WinAutomator;

using AutoWin.DynType;
using AutoWin.ReflectionScript;
using WinAutomator.Recording;
using WinAutomator.Scripting;

[DisplayTypeDyn]
public sealed class AutomatorRegistry
{
    public const string ContextVariablesAttachmentKey =
        ReflectionScriptExecutionRequestFactory.ContextVariablesAttachmentKey;
    public const string ContextGlobalFunctionsAttachmentKey =
        ReflectionScriptExecutionRequestFactory.ContextGlobalFunctionsAttachmentKey;

    private readonly List<Automator> automators = [];

    [DisplayMemberDyn(DisplayOrder = 0)]
    public IReadOnlyList<Automator> Automators => this.automators.AsReadOnly();

    [DisplayMemberDyn(NotDisplayed = true)]
    public bool AutoSaveEnabled { get; set; } = true;

    [InlineActionDyn(DisplayName = "Add Automator", ToolTip = "Create and attach a uniquely named Automator.")]
    public Automator Add(string name)
    {
        string normalizedName = Automator.NormalizeName(name);
        if (Find(normalizedName) is not null)
        {
            throw new InvalidOperationException("An Automator named '" + normalizedName + "' already exists.");
        }

        Automator automator = new(normalizedName);
        this.automators.Add(automator);
        Attach(automator);
        return automator;
    }

    public void Add(Automator automator)
    {
        ArgumentNullException.ThrowIfNull(automator);
        automator.Name = Automator.NormalizeName(automator.Name);
        if (Find(automator.Name) is not null)
        {
            throw new InvalidOperationException("An Automator named '" + automator.Name + "' already exists.");
        }

        this.automators.Add(automator);
        Attach(automator);
    }

    public bool Remove(Guid id)
    {
        Automator? automator = this.automators.FirstOrDefault(item => item.Id == id);
        if (automator is null || !this.automators.Remove(automator))
        {
            return false;
        }

        automator.Host.Attachments.Remove(ContextVariablesAttachmentKey);
        automator.Host.Attachments.Remove(ContextGlobalFunctionsAttachmentKey);
        return true;
    }

    [InlineActionDyn(DisplayName = "Remove Automator", ToolTip = "Select and remove an existing Automator after confirmation.")]
    public bool RemoveAutomator(
        [ParamSourceDyn(
            SourcePath = nameof(SelectAutomatorForRemoval),
            ActionName = "Select Automator",
            Hint = "Choose from the Automators currently in this registry.")]
        Automator automator)
    {
        if (automator is null || !this.automators.Contains(automator))
        {
            return false;
        }

        int methodCount = automator.Host.ExtensionMethods.Count();
        string reply = AutoWin.AW.PromptChoice(
            "Remove '" + automator.Name + "'? It contains " + methodCount + " extension method(s).",
            "Remove",
            "Cancel");
        return string.Equals(reply, "Remove", StringComparison.Ordinal)
            && Remove(automator.Id);
    }

    [InlineActionDyn(DisplayName = "Save Registry", ToolTip = "Persist the registry and all Automator hosts.")]
    public void Save()
    {
        NormalizeAutomatorNames();
        AutomatorRegistryStore.Save(this);
    }

    [InlineActionDyn(DisplayName = "Reload Registry", ToolTip = "Discard in-memory changes and reload the last saved registry.")]
    public bool ReloadFromDisk()
    {
        string reply = AutoWin.AW.PromptChoice(
            "Discard all unsaved registry changes and reload the saved registry?",
            "Reload",
            "Cancel");
        if (!string.Equals(reply, "Reload", StringComparison.Ordinal))
        {
            return false;
        }

        ReplaceWith(AutomatorRegistryStore.Load());
        return true;
    }

    public void ReplaceWith(AutomatorRegistry source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (ReferenceEquals(this, source))
        {
            return;
        }

        foreach (Automator oldAutomator in this.automators)
        {
            oldAutomator.Host.Attachments.Remove(ContextVariablesAttachmentKey);
            oldAutomator.Host.Attachments.Remove(ContextGlobalFunctionsAttachmentKey);
        }

        List<Automator> replacements = source.automators.ToList();
        this.automators.Clear();
        source.automators.Clear();
        foreach (Automator automator in replacements)
        {
            this.automators.Add(automator);
            Attach(automator);
        }
    }

    public bool SaveIfAutoSaveEnabled()
    {
        if (!this.AutoSaveEnabled)
        {
            return false;
        }

        Save();
        return true;
    }

    public Automator? Find(string? name)
    {
        return this.automators.FirstOrDefault(item =>
            string.Equals(item.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public DynHost? GetHost(string name)
    {
        return Find(name)?.Host;
    }

    public IReadOnlyList<Automator> FindCompatible(RecordedWindowSnapshot? window)
    {
        List<(Automator Automator, WindowContextDefinition Context)> matches = this.automators
            .Select(automator => (Automator: automator, Context: automator.GetBestMatchingContext(window)))
            .Where(item => item.Context is not null)
            .Select(item => (item.Automator, item.Context!))
            .ToList();
        if (matches.Count <= 1)
        {
            return matches.Select(item => item.Automator).ToList();
        }

        return matches
            .OrderByDescending(item => item.Context.Priority)
            .ThenByDescending(item => item.Context.Specificity)
            .ThenBy(item => item.Automator.Name, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.Automator)
            .ToList();
    }

    public void AttachAll()
    {
        foreach (Automator automator in this.automators)
        {
            Attach(automator);
        }
    }

    internal void NormalizeAutomatorNames()
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (Automator automator in this.automators)
        {
            string baseName = Automator.NormalizeName(automator.Name);
            string uniqueName = baseName;
            int suffix = 2;
            while (!names.Add(uniqueName))
            {
                uniqueName = baseName + " " + suffix++;
            }

            automator.Name = uniqueName;
        }
    }

    private void Attach(Automator automator)
    {
        Dictionary<string, object> variables = new(StringComparer.Ordinal)
        {
            ["automators"] = this
        };
        automator.Host.Attachments[ContextVariablesAttachmentKey] = variables;
        automator.Host.Attachments[ContextGlobalFunctionsAttachmentKey] =
            WinAutomatorScriptRuntime.CreateGlobalFunctions(this);
    }

    private Automator? SelectAutomatorForRemoval()
    {
        return AutoWin.AW.SelectOne<Automator>(
            "Select an Automator to remove",
            this.automators);
    }
}
