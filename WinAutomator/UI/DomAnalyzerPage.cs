namespace WinAutomator.UI;

using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Data;
using WinAutomator.Api;

internal sealed class DomAnalyzerPage : INotifyPropertyChanged
{
    private ChromiumDomElementInfo? selectedElement;
    private ChromiumDomSelectorCandidate? selectedSelectorCandidate;
    private readonly bool useExactBrowserEndpoint;
    private string activeSelector = "";
    private string searchText = "";
    private string matchNumberText = "1";
    private int selectorMatchCount;
    private ChromiumSelectorKind activeSelectorKind;
    private string activeSelectorRole = "";
    private string activeSelectorName = "";
    private TextMatchMode activeSelectorTextMatch = TextMatchMode.Exact;
    private IReadOnlyList<DomAnalyzerOperationChoice> operations = [];
    private DomAnalyzerOperationChoice selectedOperation = null!;
    private string operationValue = "";
    private bool applyingCandidate;

    public DomAnalyzerPage(
        ChromiumBrowser browser,
        ChromiumTab tab,
        ChromiumDomSnapshot snapshot,
        bool useExactBrowserEndpoint)
    {
        this.Browser = browser;
        this.Tab = tab;
        this.Snapshot = snapshot;
        this.useExactBrowserEndpoint = useExactBrowserEndpoint;
        this.ElementsView = CollectionViewSource.GetDefaultView(snapshot.Elements);
        this.ElementsView.Filter = FilterElement;
        RefreshOperations(null);
        this.SelectedElement = snapshot.Elements.FirstOrDefault();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ChromiumBrowser Browser { get; }

    public ChromiumTab Tab { get; }

    public ChromiumDomSnapshot Snapshot { get; }

    public ICollectionView ElementsView { get; }

    public string Header
    {
        get
        {
            string profile = string.IsNullOrWhiteSpace(this.Browser.ProfilePath)
                ? this.Browser.Port.ToString()
                : Path.GetFileName(this.Browser.ProfilePath.TrimEnd(Path.DirectorySeparatorChar));
            string title = string.IsNullOrWhiteSpace(this.Snapshot.DocumentTitle) ? "(untitled)" : this.Snapshot.DocumentTitle;
            return $"{this.Browser.Kind} [{profile}]  {Shorten(title, 42)}";
        }
    }

    public string DocumentSummary
        => string.IsNullOrWhiteSpace(this.Snapshot.Filter)
            ? $"{this.Snapshot.Elements.Count} of {this.Snapshot.ActionableElementCount} actionable elements"
                + (this.Snapshot.LimitReached ? " (limit reached)" : "")
                + $"    Frames: {this.Snapshot.FrameCount}    Shadow hosts: {this.Snapshot.ShadowHostCount}"
            : $"{this.Snapshot.Elements.Count} returned from {this.Snapshot.FilteredElementCount} filtered matches; {this.Snapshot.ActionableElementCount} actionable total"
            + (this.Snapshot.LimitReached ? " (limit reached)" : "")
            + $"    Frames: {this.Snapshot.FrameCount}    Shadow hosts: {this.Snapshot.ShadowHostCount}";

    public string ScopeNote => this.Snapshot.FrameCount == 0 && this.Snapshot.ShadowHostCount == 0
        ? "Main document analyzed."
        : $"Main document, {this.Snapshot.FrameCount - this.Snapshot.InaccessibleFrameCount} accessible frame(s), and {this.Snapshot.ShadowHostCount} open shadow root(s) analyzed."
            + (this.Snapshot.InaccessibleFrameCount == 0
                ? ""
                : $" {this.Snapshot.InaccessibleFrameCount} cross-origin or inaccessible frame(s) could not be traversed.");

    public ChromiumDomElementInfo? SelectedElement
    {
        get => this.selectedElement;
        set
        {
            if (ReferenceEquals(this.selectedElement, value))
            {
                return;
            }

            this.selectedElement = value;
            OnPropertyChanged();
            this.SelectedSelectorCandidate = value?.SelectorCandidates
                .FirstOrDefault(candidate => candidate.Kind == value.SelectorKind && candidate.Selector == value.Selector)
                ?? value?.SelectorCandidates.FirstOrDefault();
            if (this.SelectedSelectorCandidate is null && value is not null)
            {
                ApplyLocator(
                    value.Selector,
                    value.SelectorKind,
                    value.SelectorRole,
                    value.SelectorName,
                    value.SelectorTextMatch,
                    value.SelectorMatchCount);
            }
            RefreshOperations(value);
            OnPropertyChanged(nameof(this.ElementScript));
            OnPropertyChanged(nameof(this.OperationScript));
        }
    }

    public ChromiumDomSelectorCandidate? SelectedSelectorCandidate
    {
        get => this.selectedSelectorCandidate;
        set
        {
            if (ReferenceEquals(this.selectedSelectorCandidate, value))
            {
                return;
            }

            this.selectedSelectorCandidate = value;
            OnPropertyChanged();
            if (value is not null)
            {
                ApplyLocator(value.Selector, value.Kind, value.Role, value.Name, value.TextMatch, value.MatchCount);
            }
        }
    }

    public string ActiveSelector
    {
        get => this.activeSelector;
        set
        {
            string normalized = value ?? "";
            if (this.activeSelector == normalized)
            {
                return;
            }

            this.activeSelector = normalized;
            if (!this.applyingCandidate)
            {
                this.activeSelectorKind = ChromiumSelectorKind.Css;
                this.activeSelectorRole = "";
                this.activeSelectorName = "";
                this.activeSelectorTextMatch = TextMatchMode.Exact;
                OnPropertyChanged(nameof(this.IsActiveSelectorEditable));
                OnPropertyChanged(nameof(this.IsActiveSelectorReadOnly));
            }
            this.selectorMatchCount = 0;
            this.matchNumberText = "1";
            OnPropertyChanged();
            OnPropertyChanged(nameof(this.SelectorMatchCount));
            OnPropertyChanged(nameof(this.MatchNumberText));
            OnPropertyChanged(nameof(this.ElementScript));
            OnPropertyChanged(nameof(this.OperationScript));
        }
    }

    public bool IsActiveSelectorEditable => this.activeSelectorKind == ChromiumSelectorKind.Css;

    public bool IsActiveSelectorReadOnly => !this.IsActiveSelectorEditable;

    public string MatchNumberText
    {
        get => this.matchNumberText;
        set
        {
            string normalized = value ?? "1";
            if (this.matchNumberText == normalized)
            {
                return;
            }

            this.matchNumberText = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(this.ElementScript));
            OnPropertyChanged(nameof(this.OperationScript));
        }
    }

    public int MatchIndex => int.TryParse(this.MatchNumberText, out int number) && number > 0 ? number - 1 : 0;

    public int SelectorMatchCount => this.selectorMatchCount;

    public string SearchText
    {
        get => this.searchText;
        set
        {
            string normalized = value ?? "";
            if (this.searchText == normalized)
            {
                return;
            }

            this.searchText = normalized;
            OnPropertyChanged();
            this.ElementsView.Refresh();
        }
    }

    public string ElementScript => BuildScript(null);

    public string OperationScript => BuildScript(BuildOperationStatement());

    public IReadOnlyList<DomAnalyzerOperationChoice> Operations => this.operations;

    public DomAnalyzerOperationChoice SelectedOperation
    {
        get => this.selectedOperation;
        set
        {
            if (value is null || !value.IsEnabled || ReferenceEquals(this.selectedOperation, value))
            {
                return;
            }

            this.selectedOperation = value;
            this.operationValue = value.DefaultValue;
            OnPropertyChanged();
            OnPropertyChanged(nameof(this.OperationValue));
            OnPropertyChanged(nameof(this.OperationValueLabel));
            OnPropertyChanged(nameof(this.IsOperationValueEnabled));
            OnPropertyChanged(nameof(this.OperationDescription));
            OnPropertyChanged(nameof(this.OperationScript));
        }
    }

    public string OperationValue
    {
        get => this.operationValue;
        set
        {
            string normalized = value ?? "";
            if (this.operationValue == normalized)
            {
                return;
            }
            this.operationValue = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(this.OperationScript));
        }
    }

    public string OperationValueLabel => this.SelectedOperation.ValueLabel;

    public bool IsOperationValueEnabled => this.SelectedOperation.UsesValue;

    public string OperationDescription => this.SelectedOperation.Description;

    public string BuildClickScript() => BuildScript("element.Click(10000)");

    public string BuildReadTextScript() => BuildScript("text = element.GetText()");

    public string BuildWaitScript() => BuildScript("element.WaitForAppear(30000)");

    public string BuildSelectedOperationScript() => this.OperationScript;

    public void SetSelectorMatchCount(int count)
    {
        this.selectorMatchCount = Math.Max(0, count);
        if (this.selectorMatchCount > 0 && this.MatchIndex >= this.selectorMatchCount)
        {
            this.matchNumberText = "1";
            OnPropertyChanged(nameof(this.MatchNumberText));
        }
        OnPropertyChanged(nameof(this.SelectorMatchCount));
        OnPropertyChanged(nameof(this.ElementScript));
        OnPropertyChanged(nameof(this.OperationScript));
    }

    public void MoveMatch(int offset)
    {
        int maximum = Math.Max(1, this.SelectorMatchCount);
        int next = Math.Clamp(this.MatchIndex + offset, 0, maximum - 1);
        this.MatchNumberText = (next + 1).ToString();
    }

    private string BuildScript(string? action)
    {
        string browser = this.useExactBrowserEndpoint
            ? "{WinChromium}.Connect(" + Quote(this.Browser.Host) + ", " + this.Browser.Port + ", 10000)"
            : this.Browser.Kind == ChromiumBrowserKind.Edge
                ? "{WinChromium}.CurrentEdge"
                : "{WinChromium}.CurrentChrome";
        (string title, string url, string urlMatch) = BuildTabLocator(
            this.Snapshot.DocumentTitle,
            this.Snapshot.DocumentUrl);
        string script = "browser = " + browser + Environment.NewLine
            + "tab = browser.FindTab(" + title + ", {TextMatchMode}.Partial, " + url + ", {TextMatchMode}." + urlMatch + ", 3000)" + Environment.NewLine
            + "if tab == null {" + Environment.NewLine
            + "    throw " + Quote("Could not find the analyzed browser tab.") + Environment.NewLine
            + "}" + Environment.NewLine
            + "scope = " + BuildScopeAcquisitionScript() + Environment.NewLine
            + "element = " + BuildElementAcquisitionScript("scope");
        return string.IsNullOrWhiteSpace(action) ? script : script + Environment.NewLine + action;
    }

    internal ChromiumElement GetActiveElement()
    {
        ChromiumFrame? frame = this.SelectedElement?.Frame is ChromiumFrameLocator locator
            ? new ChromiumFrame(this.Tab, locator)
            : null;
        ChromiumDomScope scope = new(this.Tab, this.SelectedElement?.ScopeSteps, frame);
        ChromiumElement primary = CreateElement(
            scope,
            this.activeSelectorKind,
            this.ActiveSelector,
            this.activeSelectorRole,
            this.activeSelectorName,
            this.activeSelectorTextMatch);
        foreach (ChromiumDomSelectorCandidate candidate in GetFallbackCandidates())
        {
            primary = primary.Or(CreateCandidateElement(scope, candidate));
        }
        return primary;
    }

    private string BuildElementAcquisitionScript(string scope)
    {
        string expression;
        if (this.activeSelectorKind == ChromiumSelectorKind.Accessibility)
        {
            string method = this.MatchIndex > 0 ? "AccessibleAt" : "Accessible";
            string index = this.MatchIndex > 0 ? ", " + this.MatchIndex : "";
            expression = scope + "." + method + "(" + Quote(this.activeSelectorRole) + ", "
                + Quote(this.activeSelectorName) + index + ", {TextMatchMode}." + this.activeSelectorTextMatch + ")";
        }
        else if (this.activeSelectorKind == ChromiumSelectorKind.XPath)
        {
            expression = scope + ".XPath(" + Quote(this.ActiveSelector) + ")";
        }
        else if (this.activeSelectorKind == ChromiumSelectorKind.Text)
        {
            expression = scope + ".Text(" + Quote(this.ActiveSelector) + ", {TextMatchMode}."
                + this.activeSelectorTextMatch + ")";
        }
        else
        {
            expression = this.MatchIndex > 0
                ? scope + ".ElementAt(" + Quote(this.ActiveSelector) + ", " + this.MatchIndex + ")"
                : scope + ".Element(" + Quote(this.ActiveSelector) + ")";
        }
        foreach (ChromiumDomSelectorCandidate candidate in GetFallbackCandidates())
        {
            expression += ".Or(" + BuildCandidateAcquisitionScript(scope, candidate) + ")";
        }
        return expression;
    }

    private IReadOnlyList<ChromiumDomSelectorCandidate> GetFallbackCandidates()
    {
        string activeKey = LocatorKey(
            this.activeSelectorKind,
            this.ActiveSelector,
            this.activeSelectorRole,
            this.activeSelectorName,
            this.activeSelectorTextMatch);
        return (this.SelectedElement?.SelectorCandidates ?? [])
            .Where(candidate => candidate.MatchCount > 0)
            .Where(candidate => LocatorKey(candidate.Kind, candidate.Selector, candidate.Role, candidate.Name, candidate.TextMatch) != activeKey)
            .GroupBy(candidate => LocatorKey(candidate.Kind, candidate.Selector, candidate.Role, candidate.Name, candidate.TextMatch))
            .Select(group => group.First())
            .OrderByDescending(candidate => candidate.MatchCount == 1)
            .Take(3)
            .ToList();
    }

    private ChromiumElement CreateCandidateElement(
        ChromiumDomScope scope,
        ChromiumDomSelectorCandidate candidate)
        => CreateElement(scope, candidate.Kind, candidate.Selector, candidate.Role, candidate.Name, candidate.TextMatch);

    private ChromiumElement CreateElement(
        ChromiumDomScope scope,
        ChromiumSelectorKind kind,
        string selector,
        string role,
        string name,
        TextMatchMode match)
        => kind switch
        {
            ChromiumSelectorKind.Accessibility when this.MatchIndex > 0
                => scope.AccessibleAt(role, name, this.MatchIndex, match),
            ChromiumSelectorKind.Accessibility => scope.Accessible(role, name, match),
            ChromiumSelectorKind.XPath => scope.XPath(selector),
            ChromiumSelectorKind.Text => scope.Text(selector, match),
            _ when this.MatchIndex > 0 => scope.ElementAt(selector, this.MatchIndex),
            _ => scope.Element(selector)
        };

    private string BuildCandidateAcquisitionScript(
        string scope,
        ChromiumDomSelectorCandidate candidate)
    {
        if (candidate.Kind == ChromiumSelectorKind.Accessibility)
        {
            string method = this.MatchIndex > 0 ? "AccessibleAt" : "Accessible";
            string index = this.MatchIndex > 0 ? ", " + this.MatchIndex : "";
            return scope + "." + method + "(" + Quote(candidate.Role) + ", " + Quote(candidate.Name)
                + index + ", {TextMatchMode}." + candidate.TextMatch + ")";
        }
        if (candidate.Kind == ChromiumSelectorKind.XPath)
        {
            return scope + ".XPath(" + Quote(candidate.Selector) + ")";
        }
        if (candidate.Kind == ChromiumSelectorKind.Text)
        {
            return scope + ".Text(" + Quote(candidate.Selector) + ", {TextMatchMode}." + candidate.TextMatch + ")";
        }
        return this.MatchIndex > 0
            ? scope + ".ElementAt(" + Quote(candidate.Selector) + ", " + this.MatchIndex + ")"
            : scope + ".Element(" + Quote(candidate.Selector) + ")";
    }

    private static string LocatorKey(
        ChromiumSelectorKind kind,
        string selector,
        string role,
        string name,
        TextMatchMode match)
        => kind + "|" + selector + "|" + role + "|" + name + "|" + match;

    private string BuildScopeAcquisitionScript()
    {
        string scope = BuildFrameAcquisitionScript(this.SelectedElement?.Frame);
        foreach (ChromiumDomScopeStep step in this.SelectedElement?.ScopeSteps ?? [])
        {
            scope += step.Kind == ChromiumDomScopeKind.Frame
                ? ".Frame(" + Quote(step.Selector) + ", " + step.MatchIndex + ")"
                : ".Shadow(" + Quote(step.Selector) + ", " + step.MatchIndex + ")";
        }
        return scope;
    }

    private static string BuildFrameAcquisitionScript(ChromiumFrameLocator? frame)
    {
        if (frame is null)
        {
            return "tab";
        }
        if (frame.NameMatch != TextMatchMode.Ignore)
        {
            return "tab.FrameByName(" + Quote(frame.Name) + ", {TextMatchMode}." + frame.NameMatch
                + ", " + frame.MatchIndex + ", 3000)";
        }
        return "tab.FrameByUrl(" + Quote(frame.Url) + ", {TextMatchMode}." + frame.UrlMatch
            + ", " + frame.MatchIndex + ", 3000)";
    }

    private string BuildOperationStatement()
    {
        string quoted = Quote(this.OperationValue);
        return this.SelectedOperation.Id switch
        {
            DomAnalyzerOperation.DomClick => "element.Click(10000)",
            DomAnalyzerOperation.DomDoubleClick => "element.DoubleClick(10000)",
            DomAnalyzerOperation.DomSetValue => "element.SetValue(" + quoted + ", 10000)",
            DomAnalyzerOperation.DomTypeText => "element.TypeText(" + quoted + ", 10000)",
            DomAnalyzerOperation.DomSelectOption => "element.SelectOption(" + quoted + ")",
            DomAnalyzerOperation.DomCheck => "element.Check(" + NormalizeBoolean(this.OperationValue) + ")",
            DomAnalyzerOperation.DomFocus => "element.Focus()",
            DomAnalyzerOperation.DomReadText => "text = element.GetText()",
            DomAnalyzerOperation.DomReadValue => "value = element.GetValue()",
            DomAnalyzerOperation.DomWaitAppear => "element.WaitForAppear(30000)",
            DomAnalyzerOperation.DomWaitVisible => "element.WaitForVisible(30000)",
            DomAnalyzerOperation.DomWaitEnabled => "element.WaitForEnabled(30000)",
            DomAnalyzerOperation.DomWaitValue => "element.WaitForValue(" + quoted + ", {TextMatchMode}.Exact, 30000)",
            DomAnalyzerOperation.DomWaitCount => "element.WaitForCount(" + NormalizeInteger(this.OperationValue, 1) + ", 30000)",
            DomAnalyzerOperation.InputClick => "element.Input.Click(10000)",
            DomAnalyzerOperation.InputDoubleClick => "element.Input.DoubleClick(10000)",
            DomAnalyzerOperation.InputRightClick => "element.Input.RightClick(10000)",
            DomAnalyzerOperation.InputHover => "element.Input.Hover(10000)",
            DomAnalyzerOperation.InputTypeText => "element.Input.TypeText(" + quoted + ", true, 10000)",
            DomAnalyzerOperation.InputPressKey => "element.Input.PressKey(" + quoted + ", true, 10000)",
            DomAnalyzerOperation.InputShortcut => "element.Input.SendShortcut(" + quoted + ", true, 10000)",
            DomAnalyzerOperation.InputScroll => "element.Input.Scroll(" + NormalizeNumericArguments(this.OperationValue, "0, 500") + ", 10000)",
            DomAnalyzerOperation.InputDrag => "destination = " + BuildScopeAcquisitionScript() + ".Element(" + quoted + ")" + Environment.NewLine
                + "element.Input.DragTo(destination, 500, 20, 10000)",
            _ => "element.Click(10000)"
        };
    }

    private void ApplyLocator(
        string selector,
        ChromiumSelectorKind kind,
        string role,
        string name,
        TextMatchMode textMatch,
        int matchCount)
    {
        this.applyingCandidate = true;
        try
        {
            this.activeSelector = selector ?? "";
            this.activeSelectorKind = kind;
            this.activeSelectorRole = role ?? "";
            this.activeSelectorName = name ?? "";
            this.activeSelectorTextMatch = textMatch;
            OnPropertyChanged(nameof(this.ActiveSelector));
            OnPropertyChanged(nameof(this.IsActiveSelectorEditable));
            OnPropertyChanged(nameof(this.IsActiveSelectorReadOnly));
            SetSelectorMatchCount(matchCount);
        }
        finally
        {
            this.applyingCandidate = false;
        }
    }

    private static string NormalizeNumericArguments(string value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static string NormalizeBoolean(string value)
        => bool.TryParse(value, out bool parsed) && !parsed ? "false" : "true";

    private static string NormalizeInteger(string value, int fallback)
        => int.TryParse(value, out int parsed) && parsed >= 0 ? parsed.ToString() : fallback.ToString();

    private void RefreshOperations(ChromiumDomElementInfo? element)
    {
        DomAnalyzerOperation previous = this.selectedOperation?.Id
            ?? DomAnalyzerOperationOption.RecommendedFor(element);
        List<DomAnalyzerOperationChoice> choices = DomAnalyzerOperationOption.All
            .Select(option => option.ForElement(element))
            .ToList();
        DomAnalyzerOperation recommended = DomAnalyzerOperationOption.RecommendedFor(element);
        DomAnalyzerOperationChoice selected = choices.FirstOrDefault(choice => choice.Id == previous && choice.IsEnabled)
            ?? choices.FirstOrDefault(choice => choice.Id == recommended && choice.IsEnabled)
            ?? choices.FirstOrDefault(choice => choice.IsEnabled)
            ?? choices[0];
        bool changed = this.selectedOperation is null || this.selectedOperation.Id != selected.Id;
        this.operations = choices;
        this.selectedOperation = selected;
        if (changed)
        {
            this.operationValue = selected.DefaultValue;
        }
        OnPropertyChanged(nameof(this.Operations));
        OnPropertyChanged(nameof(this.SelectedOperation));
        OnPropertyChanged(nameof(this.OperationValue));
        OnPropertyChanged(nameof(this.OperationValueLabel));
        OnPropertyChanged(nameof(this.IsOperationValueEnabled));
        OnPropertyChanged(nameof(this.OperationDescription));
        OnPropertyChanged(nameof(this.OperationScript));
    }

    internal static (string Title, string Url, string UrlMatch) BuildTabLocator(string? documentTitle, string? documentUrl)
    {
        if (Uri.TryCreate(documentUrl, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return ("null", Quote(uri.GetLeftPart(UriPartial.Path)), nameof(TextMatchMode.StartsWith));
        }

        if (!string.IsNullOrWhiteSpace(documentUrl))
        {
            return ("null", Quote(documentUrl), nameof(TextMatchMode.Partial));
        }

        return (string.IsNullOrWhiteSpace(documentTitle) ? "null" : Quote(documentTitle), "null", nameof(TextMatchMode.Partial));
    }

    private bool FilterElement(object value)
    {
        if (value is not ChromiumDomElementInfo element || string.IsNullOrWhiteSpace(this.SearchText))
        {
            return true;
        }

        string search = this.SearchText.Trim();
        return Contains(element.TagName, search)
            || Contains(element.Role, search)
            || Contains(element.AccessibleName, search)
            || Contains(element.Text, search)
            || Contains(element.Id, search)
            || Contains(element.Name, search)
            || Contains(element.ClassName, search)
            || Contains(element.Selector, search);
    }

    private static bool Contains(string value, string search)
        => value?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;

    private static string Quote(string value)
        => "\"" + (value ?? "")
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal) + "\"";

    private static string Shorten(string value, int maximum)
        => value.Length <= maximum ? value : value[..(maximum - 1)] + "…";

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
