namespace WinAutomator.Api;

using System.Text.Json;
using WinAutomator.Recording;

public sealed class ChromiumElement
{
    private readonly IReadOnlyList<ChromiumElement> alternatives;

    internal ChromiumElement(
        ChromiumTab tab,
        string selector,
        ChromiumSelectorKind kind,
        TextMatchMode textMatch,
        int matchIndex = 0,
        IReadOnlyList<ChromiumDomScopeStep>? scopeSteps = null,
        string? accessibleRole = null,
        ChromiumFrame? frameContext = null,
        IReadOnlyList<ChromiumElement>? alternatives = null)
    {
        this.Tab = tab;
        this.Selector = selector ?? throw new ArgumentNullException(nameof(selector));
        this.Kind = kind;
        this.TextMatch = textMatch;
        this.MatchIndex = matchIndex >= 0
            ? matchIndex
            : throw new ArgumentOutOfRangeException(nameof(matchIndex));
        this.ScopeSteps = (scopeSteps ?? []).ToArray();
        this.AccessibleRole = accessibleRole ?? "";
        this.FrameContext = frameContext;
        this.alternatives = (alternatives ?? []).ToArray();
        if (kind == ChromiumSelectorKind.Accessibility && string.IsNullOrWhiteSpace(this.AccessibleRole))
        {
            throw new ArgumentException("An accessibility selector requires a role.", nameof(accessibleRole));
        }
    }

    public ChromiumTab Tab { get; }

    public string Selector { get; }

    public ChromiumSelectorKind Kind { get; }

    public TextMatchMode TextMatch { get; }

    public int MatchIndex { get; }

    public IReadOnlyList<ChromiumDomScopeStep> ScopeSteps { get; }

    public string AccessibleRole { get; }

    public ChromiumFrame? FrameContext { get; }

    public ChromiumElementInput Input => new(this);

    public int FallbackCount => this.alternatives.Count;

    public ChromiumElement Or(ChromiumElement alternative)
    {
        ArgumentNullException.ThrowIfNull(alternative);
        if (!ReferenceEquals(this.Tab, alternative.Tab))
        {
            throw new ArgumentException("Fallback elements must belong to the same browser tab.", nameof(alternative));
        }
        string primaryFrame = this.FrameContext?.Locator.ToString() ?? "";
        string alternativeFrame = alternative.FrameContext?.Locator.ToString() ?? "";
        if (!string.Equals(primaryFrame, alternativeFrame, StringComparison.Ordinal))
        {
            throw new ArgumentException("Fallback elements must belong to the same frame context.", nameof(alternative));
        }

        List<ChromiumElement> combined = [.. this.alternatives, alternative, .. alternative.alternatives];
        return new ChromiumElement(
            this.Tab,
            this.Selector,
            this.Kind,
            this.TextMatch,
            this.MatchIndex,
            this.ScopeSteps,
            this.AccessibleRole,
            this.FrameContext,
            combined);
    }

    public bool Exists() => EvaluateBoolean("return true;");

    public ChromiumWaitResult WaitForAppear(int timeoutMilliseconds = 30000)
        => this.Tab.WaitUntil(
            Exists,
            "Element appeared.",
            "Timed out waiting for element.",
            timeoutMilliseconds,
            this);

    public ChromiumWaitResult WaitForDisappear(int timeoutMilliseconds = 30000)
        => this.Tab.WaitUntil(
            () => !Exists(),
            "Element disappeared.",
            "Timed out waiting for element to disappear.",
            timeoutMilliseconds,
            this);

    public bool IsVisible()
        => EvaluateBoolean("const r=e.getBoundingClientRect();const s=getComputedStyle(e);return r.width>0&&r.height>0&&s.visibility!=='hidden'&&s.display!=='none'&&Number(s.opacity)!==0;");

    public bool IsEnabled()
        => EvaluateBoolean("return !e.disabled&&String(e.getAttribute('aria-disabled')||'').toLowerCase()!=='true';");

    public ChromiumWaitResult WaitForVisible(int timeoutMilliseconds = 30000)
        => this.Tab.WaitUntil(
            IsVisible,
            "Element became visible.",
            "Timed out waiting for a visible element.",
            timeoutMilliseconds,
            this);

    public ChromiumWaitResult WaitForEnabled(int timeoutMilliseconds = 30000)
        => this.Tab.WaitUntil(
            () => Exists() && IsEnabled(),
            "Element became enabled.",
            "Timed out waiting for an enabled element.",
            timeoutMilliseconds,
            this);

    public ChromiumWaitResult WaitForValue(
        string value,
        TextMatchMode match = TextMatchMode.Exact,
        int timeoutMilliseconds = 30000)
        => this.Tab.WaitUntil(
            () => Exists() && WindowSelectorMatcher.TextMatches(GetValue(), value ?? "", match),
            "Element value matched.",
            "Timed out waiting for the element value.",
            timeoutMilliseconds,
            this);

    public ChromiumWaitResult WaitForCount(int expectedCount, int timeoutMilliseconds = 30000)
        => this.Tab.WaitUntil(
            () => CountMatches() == Math.Max(0, expectedCount),
            "Element count matched " + Math.Max(0, expectedCount) + ".",
            "Timed out waiting for element count " + Math.Max(0, expectedCount) + ".",
            timeoutMilliseconds,
            this);

    public void Click(int timeoutMilliseconds = 10000)
    {
        Require(timeoutMilliseconds);
        _ = Evaluate("e.scrollIntoView({block:'center',inline:'center'}); e.click(); return true;");
    }

    public void DoubleClick(int timeoutMilliseconds = 10000)
    {
        Require(timeoutMilliseconds);
        _ = Evaluate("e.scrollIntoView({block:'center',inline:'center'}); e.dispatchEvent(new MouseEvent('dblclick',{bubbles:true,cancelable:true,view:window})); return true;");
    }

    public void SetValue(string value, int timeoutMilliseconds = 10000)
    {
        Require(timeoutMilliseconds);
        string encoded = JsonSerializer.Serialize(value ?? "");
        _ = Evaluate("const v=" + encoded + "; const p=Object.getPrototypeOf(e); const d=Object.getOwnPropertyDescriptor(p,'value'); if(d&&d.set){d.set.call(e,v);}else{e.value=v;} e.dispatchEvent(new Event('input',{bubbles:true})); e.dispatchEvent(new Event('change',{bubbles:true})); return true;");
    }

    public void TypeText(string text, int timeoutMilliseconds = 10000)
    {
        Require(timeoutMilliseconds);
        string encoded = JsonSerializer.Serialize(text ?? "");
        _ = Evaluate("const v=(e.value||'')+" + encoded + "; const p=Object.getPrototypeOf(e); const d=Object.getOwnPropertyDescriptor(p,'value'); if(d&&d.set){d.set.call(e,v);}else{e.value=v;} e.dispatchEvent(new Event('input',{bubbles:true})); e.dispatchEvent(new Event('change',{bubbles:true})); return true;");
    }

    public string GetText() => EvaluateString("return (e.innerText ?? e.textContent ?? '').trim();");

    public string GetValue() => EvaluateString("return e.value ?? '';");

    public string GetHtml() => EvaluateString("return e.outerHTML ?? '';");

    public string? GetAttribute(string attribute)
    {
        string encoded = JsonSerializer.Serialize(attribute ?? "");
        JsonElement value = Evaluate("return e.getAttribute(" + encoded + ");");
        return value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : value.GetString();
    }

    public void SelectOption(string value)
    {
        string encoded = JsonSerializer.Serialize(value ?? "");
        _ = Evaluate("e.value=" + encoded + "; e.dispatchEvent(new Event('input',{bubbles:true})); e.dispatchEvent(new Event('change',{bubbles:true})); return true;");
    }

    public void Check(bool isChecked = true)
    {
        _ = Evaluate("e.checked=" + (isChecked ? "true" : "false") + "; e.dispatchEvent(new Event('input',{bubbles:true})); e.dispatchEvent(new Event('change',{bubbles:true})); return true;");
    }

    public void Focus() => _ = Evaluate("e.focus(); return true;");

    public void ScrollIntoView() => _ = Evaluate("e.scrollIntoView({block:'center',inline:'center'}); return true;");

    public int CountMatches()
    {
        JsonElement value = EvaluateScript(BuildCountScript());
        return value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;
    }

    public bool Highlight()
        => EvaluateBoolean("const previous=window.__winAutomatorDomHighlight;if(previous?.element){previous.element.style.outline=previous.outline;previous.element.style.outlineOffset=previous.outlineOffset;}window.__winAutomatorDomHighlight={element:e,outline:e.style.outline,outlineOffset:e.style.outlineOffset};e.scrollIntoView({block:'center',inline:'center'});e.style.outline='3px solid #d00000';e.style.outlineOffset='2px';return true;");

    public override string ToString() => this.Kind + ": "
        + (this.Kind == ChromiumSelectorKind.Accessibility ? this.AccessibleRole + " / " : "")
        + this.Selector
        + (this.MatchIndex == 0 ? "" : " [" + this.MatchIndex + "]");

    internal ChromiumInputPoint GetInputPoint(int timeoutMilliseconds)
    {
        Require(timeoutMilliseconds);
        JsonElement value = Evaluate("""
            for (let current=e; current;) {
              current.scrollIntoView({block:'center',inline:'center'});
              const view=current.ownerDocument?.defaultView;
              if (!view || view===window || !view.frameElement) break;
              current=view.frameElement;
            }
            const rect=e.getBoundingClientRect();
            let x=rect.left;
            let y=rect.top;
            let view=e.ownerDocument?.defaultView;
            while (view && view!==window && view.frameElement) {
              const frame=view.frameElement;
              const frameRect=frame.getBoundingClientRect();
              x+=frameRect.left+frame.clientLeft;
              y+=frameRect.top+frame.clientTop;
              view=frame.ownerDocument?.defaultView;
            }
            return {x:x+rect.width/2,y:y+rect.height/2,width:rect.width,height:rect.height};
            """);
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("Could not determine the element's browser input coordinates.");
        }

        ChromiumInputPoint offset = this.FrameContext?.GetViewportOffset(timeoutMilliseconds) ?? default;
        return new ChromiumInputPoint(
            value.GetProperty("x").GetDouble() + offset.X,
            value.GetProperty("y").GetDouble() + offset.Y,
            value.GetProperty("width").GetDouble(),
            value.GetProperty("height").GetDouble());
    }

    private void Require(int timeoutMilliseconds)
    {
        ChromiumWaitResult wait = WaitForAppear(timeoutMilliseconds);
        if (!wait.Succeeded)
        {
            throw new InvalidOperationException(wait.Message + " Selector: " + this.Selector + ".");
        }
    }

    private bool EvaluateBoolean(string operation)
    {
        JsonElement value = Evaluate(operation);
        return value.ValueKind == JsonValueKind.True;
    }

    private string EvaluateString(string operation)
    {
        JsonElement value = Evaluate(operation);
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString();
    }

    private JsonElement Evaluate(string operation)
        => EvaluateScript(BuildScript(operation));

    private JsonElement EvaluateScript(string script)
        => this.FrameContext is null ? this.Tab.Evaluate(script) : this.FrameContext.Evaluate(script);

    private string BuildScript(string operation)
    {
        string find = string.Join("||", new[] { this }
            .Concat(this.alternatives)
            .Select(element => element.BuildFindFunction()));
        return "(() => { const e=" + find + "; if(!e) return false; " + operation + " })()";
    }

    private string BuildFindFunction()
    {
        string scope = BuildScopeScript();
        string find = BuildFindExpression();
        return "(()=>{let root=document;" + scope + "return " + find + ";})()";
    }

    private string BuildFindExpression()
        => this.Kind switch
        {
            ChromiumSelectorKind.XPath => "(root.ownerDocument||document).evaluate(" + JsonSerializer.Serialize(this.Selector) + ",root,null,XPathResult.ORDERED_NODE_SNAPSHOT_TYPE,null).snapshotItem(" + this.MatchIndex + ")",
            ChromiumSelectorKind.Text => BuildTextSearch("root"),
            ChromiumSelectorKind.Accessibility => BuildAccessibilitySearch("root"),
            _ => "root.querySelectorAll(" + JsonSerializer.Serialize(this.Selector) + ")[" + this.MatchIndex + "]"
        };

    private string BuildCountScript()
    {
        string counts = string.Join(",", new[] { this }
            .Concat(this.alternatives)
            .Select(element => element.BuildCountFunction()));
        return "(() => { const counts=[" + counts + "]; return counts.find(count=>count>0)??0; })()";
    }

    private string BuildCountFunction()
    {
        string scope = BuildScopeScript();
        string count = this.Kind switch
        {
            ChromiumSelectorKind.XPath => "(root.ownerDocument||document).evaluate(" + JsonSerializer.Serialize(this.Selector) + ",root,null,XPathResult.ORDERED_NODE_SNAPSHOT_TYPE,null).snapshotLength",
            ChromiumSelectorKind.Text => BuildTextMatches("root") + ".length",
            ChromiumSelectorKind.Accessibility => BuildAccessibilityMatches("root") + ".length",
            _ => "root.querySelectorAll(" + JsonSerializer.Serialize(this.Selector) + ").length"
        };
        return "(()=>{let root=document;" + scope + "return " + count + ";})()";
    }

    private string BuildScopeScript()
    {
        if (this.ScopeSteps.Count == 0)
        {
            return "";
        }

        return string.Join(" ", this.ScopeSteps.Select((step, index) =>
        {
            string item = "scope" + index;
            string selector = JsonSerializer.Serialize(step.Selector);
            string nextRoot = step.Kind == ChromiumDomScopeKind.Frame
                ? item + ".contentDocument"
                : item + ".shadowRoot";
            return "const " + item + "=root.querySelectorAll(" + selector + ")[" + step.MatchIndex + "];"
                + " if(!" + item + ") return false; root=" + nextRoot + "; if(!root) return false;";
        }));
    }

    private string BuildTextSearch(string root)
        => "(" + BuildTextMatches(root) + ")[" + this.MatchIndex + "]||null";

    private string BuildTextMatches(string root)
    {
        string expected = JsonSerializer.Serialize(this.Selector);
        return "(() => { const x=" + expected + "; const all=[..." + root + ".querySelectorAll('*')];"
            + " const m=e=>{const v=(e.innerText||e.textContent||'').trim();return " + BuildStringMatch("v", "x") + ";};"
            + " return all.filter(e=>m(e)&&![...e.children].some(m)); })()";
    }

    private string BuildAccessibilitySearch(string root)
        => "(" + BuildAccessibilityMatches(root) + ")[" + this.MatchIndex + "]||null";

    private string BuildAccessibilityMatches(string root)
    {
        string role = JsonSerializer.Serialize(this.AccessibleRole);
        string name = JsonSerializer.Serialize(this.Selector);
        return "(() => { const expectedRole=" + role + "; const expectedName=" + name + ";"
            + " const roleOf=e=>{const explicit=e.getAttribute('role');if(explicit)return explicit;const tag=e.tagName.toLowerCase();const type=String(e.getAttribute('type')||'').toLowerCase();if(tag==='a'&&e.hasAttribute('href'))return 'link';if(tag==='button')return 'button';if(tag==='textarea')return 'textbox';if(tag==='select')return e.multiple?'listbox':'combobox';if(tag==='option')return 'option';if(tag==='input'){if(type==='checkbox')return 'checkbox';if(type==='radio')return 'radio';if(['button','submit','reset','image'].includes(type))return 'button';return 'textbox';}return '';};"
            + " const nameOf=e=>{const aria=e.getAttribute('aria-label');if(aria)return aria.trim();const ids=e.getAttribute('aria-labelledby');if(ids){const text=ids.split(/\\s+/).map(id=>e.ownerDocument.getElementById(id)?.innerText||'').join(' ').trim();if(text)return text;}if(e.labels?.length){const text=[...e.labels].map(label=>label.innerText||label.textContent||'').join(' ').trim();if(text)return text;}return String(e.getAttribute('alt')||e.getAttribute('title')||e.getAttribute('placeholder')||e.innerText||e.textContent||'').trim();};"
            + " return [..." + root + ".querySelectorAll('*')].filter(e=>roleOf(e).toLowerCase()===expectedRole.toLowerCase()&&(()=>{const v=nameOf(e),x=expectedName;return " + BuildStringMatch("v", "x") + ";})()); })()";
    }

    private string BuildStringMatch(string value, string expected)
        => this.TextMatch switch
        {
            TextMatchMode.Partial => value + ".toLowerCase().includes(" + expected + ".toLowerCase())",
            TextMatchMode.StartsWith => value + ".toLowerCase().startsWith(" + expected + ".toLowerCase())",
            TextMatchMode.RegularExpression => "new RegExp(" + expected + ",'i').test(" + value + ")",
            TextMatchMode.Ignore => "true",
            _ => value + ".toLowerCase()===" + expected + ".toLowerCase()"
        };
}

internal readonly record struct ChromiumInputPoint(double X, double Y, double Width, double Height);
