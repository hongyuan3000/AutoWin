namespace WinAutomator.Api;

[Serializable]
public sealed class ChromiumDomScopeStep
{
    public ChromiumDomScopeKind Kind { get; set; }

    public string Selector { get; set; } = "";

    public int MatchIndex { get; set; }

    public override string ToString()
        => $"{this.Kind}: {this.Selector}" + (this.MatchIndex == 0 ? "" : $" [{this.MatchIndex}]");
}

public sealed class ChromiumDomScope
{
    private readonly ChromiumDomScopeStep[] steps;

    internal ChromiumDomScope(
        ChromiumTab tab,
        IEnumerable<ChromiumDomScopeStep>? steps = null,
        ChromiumFrame? frame = null)
    {
        this.Tab = tab ?? throw new ArgumentNullException(nameof(tab));
        this.steps = (steps ?? []).Select(CloneStep).ToArray();
        this.FrameContext = frame;
    }

    public ChromiumTab Tab { get; }

    public ChromiumFrame? FrameContext { get; }

    public IReadOnlyList<ChromiumDomScopeStep> Steps => this.steps;

    public ChromiumDomScope Frame(string cssSelector, int matchIndex = 0)
        => Append(ChromiumDomScopeKind.Frame, cssSelector, matchIndex);

    public ChromiumDomScope Shadow(string hostCssSelector, int matchIndex = 0)
        => Append(ChromiumDomScopeKind.ShadowRoot, hostCssSelector, matchIndex);

    public ChromiumElement Element(string cssSelector)
        => new(this.Tab, cssSelector, ChromiumSelectorKind.Css, TextMatchMode.Exact, scopeSteps: this.steps, frameContext: this.FrameContext);

    public ChromiumElement ElementAt(string cssSelector, int matchIndex)
        => new(this.Tab, cssSelector, ChromiumSelectorKind.Css, TextMatchMode.Exact, matchIndex, this.steps, frameContext: this.FrameContext);

    public ChromiumElement XPath(string xpath)
        => new(this.Tab, xpath, ChromiumSelectorKind.XPath, TextMatchMode.Exact, scopeSteps: this.steps, frameContext: this.FrameContext);

    public ChromiumElement Text(string text, TextMatchMode match = TextMatchMode.Exact)
        => new(this.Tab, text, ChromiumSelectorKind.Text, match, scopeSteps: this.steps, frameContext: this.FrameContext);

    public ChromiumElement Accessible(
        string role,
        string name,
        TextMatchMode nameMatch = TextMatchMode.Exact)
        => new(this.Tab, name, ChromiumSelectorKind.Accessibility, nameMatch, scopeSteps: this.steps, accessibleRole: role, frameContext: this.FrameContext);

    public ChromiumElement AccessibleAt(
        string role,
        string name,
        int matchIndex,
        TextMatchMode nameMatch = TextMatchMode.Exact)
        => new(this.Tab, name, ChromiumSelectorKind.Accessibility, nameMatch, matchIndex, this.steps, role, this.FrameContext);

    public override string ToString()
        => this.steps.Length == 0 ? "Top document" : string.Join(" > ", this.steps.Select(step => step.ToString()));

    private ChromiumDomScope Append(ChromiumDomScopeKind kind, string selector, int matchIndex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selector);
        if (matchIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(matchIndex));
        }

        return new ChromiumDomScope(this.Tab, this.steps.Append(new ChromiumDomScopeStep
        {
            Kind = kind,
            Selector = selector,
            MatchIndex = matchIndex
        }), this.FrameContext);
    }

    private static ChromiumDomScopeStep CloneStep(ChromiumDomScopeStep step)
        => new()
        {
            Kind = step.Kind,
            Selector = step.Selector,
            MatchIndex = step.MatchIndex
        };
}
