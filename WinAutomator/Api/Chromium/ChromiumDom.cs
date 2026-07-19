namespace WinAutomator.Api;

using System.Text.Json;
using WinAutomator.Recording;

[Serializable]
public sealed class ChromiumDomSnapshot
{
    public ChromiumBrowserKind BrowserKind { get; set; }

    public string TargetId { get; set; } = "";

    public string DocumentTitle { get; set; } = "";

    public string DocumentUrl { get; set; } = "";

    public DateTimeOffset CapturedAt { get; set; }

    public int ActionableElementCount { get; set; }

    public int FilteredElementCount { get; set; }

    public string Filter { get; set; } = "";

    public int FrameCount { get; set; }

    public int ShadowHostCount { get; set; }

    public int InaccessibleFrameCount { get; set; }

    public bool LimitReached { get; set; }

    public List<ChromiumDomElementInfo> Elements { get; set; } = [];
}

[Serializable]
public sealed class ChromiumDomElementInfo
{
    public int Index { get; set; }

    public string TagName { get; set; } = "";

    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string ClassName { get; set; } = "";

    public string Type { get; set; } = "";

    public string Role { get; set; } = "";

    public string AccessibleName { get; set; } = "";

    public string Text { get; set; } = "";

    public string Value { get; set; } = "";

    public string Href { get; set; } = "";

    public string Selector { get; set; } = "";

    public ChromiumSelectorKind SelectorKind { get; set; }

    public string SelectorRole { get; set; } = "";

    public string SelectorName { get; set; } = "";

    public TextMatchMode SelectorTextMatch { get; set; } = TextMatchMode.Exact;

    public string SelectorSource { get; set; } = "";

    public int SelectorMatchCount { get; set; }

    public string XPath { get; set; } = "";

    public string Ancestry { get; set; } = "";

    public string Attributes { get; set; } = "";

    public string HtmlPreview { get; set; } = "";

    public bool IsVisible { get; set; }

    public bool IsEnabled { get; set; }

    public bool IsFocusable { get; set; }

    public bool IsContentEditable { get; set; }

    public bool IsDraggable { get; set; }

    public bool? IsChecked { get; set; }

    public bool? IsSelected { get; set; }

    public ChromiumDomRect Bounds { get; set; } = new();

    public List<ChromiumDomScopeStep> ScopeSteps { get; set; } = [];

    public ChromiumFrameLocator? Frame { get; set; }

    public List<ChromiumDomSelectorCandidate> SelectorCandidates { get; set; } = [];

    public string DisplayText
    {
        get
        {
            string description = FirstNotEmpty(this.AccessibleName, this.Text, this.Name, this.Id, this.Type);
            return string.IsNullOrWhiteSpace(description)
                ? $"{this.Index}. <{this.TagName}>"
                : $"{this.Index}. <{this.TagName}> {description}";
        }
    }

    public string IdentityText => $"Tag: {this.TagName}    Role: {Display(this.Role)}    Type: {Display(this.Type)}\nId: {Display(this.Id)}    Name: {Display(this.Name)}\nClass: {Display(this.ClassName)}";

    public string StateText => $"Visible: {this.IsVisible}    Enabled: {this.IsEnabled}    Focusable: {this.IsFocusable}\nContent editable: {this.IsContentEditable}    Draggable: {this.IsDraggable}    Checked: {Display(this.IsChecked)}    Selected: {Display(this.IsSelected)}";

    public string BoundsText => $"Viewport: {this.Bounds.X:0.##}, {this.Bounds.Y:0.##}, {this.Bounds.Width:0.##} x {this.Bounds.Height:0.##}\nPage: {this.Bounds.PageX:0.##}, {this.Bounds.PageY:0.##}";

    public string SelectorSummary => $"{this.Selector}\nSource: {this.SelectorSource}; matches: {this.SelectorMatchCount}";

    public string ScopeSummary
    {
        get
        {
            List<string> parts = [];
            if (this.Frame is not null)
            {
                parts.Add(this.Frame.ToString());
            }
            parts.AddRange(this.ScopeSteps.Select(step => step.ToString()));
            return parts.Count == 0 ? "Top document" : string.Join(" > ", parts);
        }
    }

    private static string FirstNotEmpty(params string[] values) => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static string Display(string value) => string.IsNullOrWhiteSpace(value) ? "(none)" : value;

    private static string Display(bool? value) => value.HasValue ? value.Value.ToString() : "n/a";
}

[Serializable]
public sealed class ChromiumDomSelectorCandidate
{
    public string Selector { get; set; } = "";

    public ChromiumSelectorKind Kind { get; set; }

    public string Role { get; set; } = "";

    public string Name { get; set; } = "";

    public TextMatchMode TextMatch { get; set; } = TextMatchMode.Exact;

    public string Source { get; set; } = "";

    public int MatchCount { get; set; }

    public override string ToString() => $"{this.Source}: {this.Selector} ({this.MatchCount} match{(this.MatchCount == 1 ? "" : "es")})";
}

[Serializable]
public sealed class ChromiumDomRect
{
    public double X { get; set; }

    public double Y { get; set; }

    public double PageX { get; set; }

    public double PageY { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }
}

public sealed partial class ChromiumTab
{
    internal static readonly JsonSerializerOptions DomJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ChromiumDomSnapshot AnalyzeActionableElements(
        int maximumElements = 1000,
        bool visibleOnly = true,
        string? filter = null,
        bool includeCrossOriginFrames = false)
    {
        int limit = Math.Clamp(maximumElements, 1, 5000);
        string json = EvaluateJson(BuildDomAnalysisScript(limit, visibleOnly, filter));
        ChromiumDomSnapshot snapshot = JsonSerializer.Deserialize<ChromiumDomSnapshot>(json, DomJsonOptions)
            ?? throw new InvalidOperationException("Chromium returned an empty DOM analysis result.");
        snapshot.BrowserKind = this.Browser.Kind;
        snapshot.TargetId = this.TargetId;
        snapshot.CapturedAt = DateTimeOffset.Now;
        IReadOnlyList<ChromiumFrame> frames = GetFrames();
        ChromiumFrame[] crossOriginRoots = frames.Where(frame => frame.IsCrossOrigin).ToArray();
        snapshot.FrameCount = frames.Count;
        snapshot.InaccessibleFrameCount = crossOriginRoots.Length;
        if (includeCrossOriginFrames)
        {
            int analyzedRoots = 0;
            foreach (ChromiumFrame frame in crossOriginRoots)
            {
                int remaining = limit - snapshot.Elements.Count;
                if (remaining <= 0)
                {
                    snapshot.LimitReached = true;
                    break;
                }

                try
                {
                    ChromiumDomSnapshot child = frame.AnalyzeActionableElements(remaining, visibleOnly, filter);
                    analyzedRoots++;
                    snapshot.ActionableElementCount += child.ActionableElementCount;
                    snapshot.FilteredElementCount += child.FilteredElementCount;
                    snapshot.ShadowHostCount += child.ShadowHostCount;
                    snapshot.LimitReached |= child.LimitReached;
                    foreach (ChromiumDomElementInfo element in child.Elements)
                    {
                        element.Frame = CloneFrameLocator(frame.Locator);
                        element.Index = snapshot.Elements.Count + 1;
                        snapshot.Elements.Add(element);
                    }
                }
                catch (Exception)
                {
                }
            }
            snapshot.InaccessibleFrameCount = Math.Max(0, crossOriginRoots.Length - analyzedRoots);
        }
        return snapshot;
    }

    private static ChromiumFrameLocator CloneFrameLocator(ChromiumFrameLocator locator)
        => new()
        {
            Name = locator.Name,
            NameMatch = locator.NameMatch,
            Url = locator.Url,
            UrlMatch = locator.UrlMatch,
            MatchIndex = locator.MatchIndex
        };

    public int CountElements(string cssSelector)
    {
        JsonElement result = Evaluate("document.querySelectorAll(" + JsonSerializer.Serialize(cssSelector ?? "") + ").length");
        return result.ValueKind == JsonValueKind.Number ? result.GetInt32() : 0;
    }

    public bool HighlightElement(string cssSelector, int matchIndex = 0)
    {
        if (matchIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(matchIndex));
        }

        string selector = JsonSerializer.Serialize(cssSelector ?? "");
        JsonElement result = Evaluate("""
            (() => {
              const previous = window.__winAutomatorDomHighlight;
              if (previous?.element) {
                previous.element.style.outline = previous.outline;
                previous.element.style.outlineOffset = previous.outlineOffset;
              }
              const element = document.querySelectorAll(SELECTOR)[MATCH_INDEX];
              if (!element) {
                window.__winAutomatorDomHighlight = null;
                return false;
              }
              window.__winAutomatorDomHighlight = {
                element,
                outline: element.style.outline,
                outlineOffset: element.style.outlineOffset
              };
              element.scrollIntoView({block:'center', inline:'center'});
              element.style.outline = '3px solid #d00000';
              element.style.outlineOffset = '2px';
              return true;
            })()
            """
            .Replace("SELECTOR", selector, StringComparison.Ordinal)
            .Replace("MATCH_INDEX", matchIndex.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
        return result.ValueKind == JsonValueKind.True;
    }

    public void ClearElementHighlight()
    {
        _ = Evaluate("""
            (() => {
              const previous = window.__winAutomatorDomHighlight;
              if (previous?.element) {
                previous.element.style.outline = previous.outline;
                previous.element.style.outlineOffset = previous.outlineOffset;
              }
              window.__winAutomatorDomHighlight = null;
              return true;
            })()
            """);
    }

    internal static string BuildDomAnalysisScript(int maximumElements, bool visibleOnly, string? filter)
    {
        string script = """
            (() => {
              const maximum = MAXIMUM_ELEMENTS;
              const visibleOnly = VISIBLE_ONLY;
              const filterText = FILTER_TEXT;
              const normalize = value => String(value ?? '').replace(/\s+/g, ' ').trim();
              const shorten = (value, length) => {
                const text = normalize(value);
                return text.length <= length ? text : text.slice(0, length - 1) + '…';
              };
              const cssEscape = value => CSS.escape(String(value));
              const attributeEscape = value => String(value).replace(/\\/g, '\\\\').replace(/"/g, '\\"');
              const matchCount = (selector, root=document) => {
                try { return root.querySelectorAll(selector).length; }
                catch { return 0; }
              };
              const isVisible = element => {
                const style = getComputedStyle(element);
                const rect = element.getBoundingClientRect();
                return style.display !== 'none'
                  && style.visibility !== 'hidden'
                  && style.opacity !== '0'
                  && rect.width > 0
                  && rect.height > 0;
              };
              const inferredRole = element => {
                const explicit = element.getAttribute('role');
                if (explicit) return explicit;
                const tag = element.tagName.toLowerCase();
                const type = String(element.getAttribute('type') || '').toLowerCase();
                if (tag === 'a' && element.hasAttribute('href')) return 'link';
                if (tag === 'button') return 'button';
                if (tag === 'textarea') return 'textbox';
                if (tag === 'select') return element.multiple ? 'listbox' : 'combobox';
                if (tag === 'option') return 'option';
                if (tag === 'table') return 'table';
                if (tag === 'th') return 'columnheader';
                if (tag === 'td') return 'cell';
                if (tag === 'input') {
                  if (type === 'checkbox') return 'checkbox';
                  if (type === 'radio') return 'radio';
                  if (['button','submit','reset','image'].includes(type)) return 'button';
                  return 'textbox';
                }
                return '';
              };
              const accessibleName = element => {
                const aria = element.getAttribute('aria-label');
                if (aria) return shorten(aria, 300);
                const labelledBy = element.getAttribute('aria-labelledby');
                if (labelledBy) {
                  const text = labelledBy.split(/\s+/).map(id => document.getElementById(id)?.innerText || '').join(' ');
                  if (normalize(text)) return shorten(text, 300);
                }
                if (element.labels?.length) {
                  const text = [...element.labels].map(label => label.innerText || label.textContent || '').join(' ');
                  if (normalize(text)) return shorten(text, 300);
                }
                const wrappingLabel = element.closest('label');
                if (wrappingLabel && wrappingLabel !== element) {
                  const text = wrappingLabel.innerText || wrappingLabel.textContent;
                  if (normalize(text)) return shorten(text, 300);
                }
                return shorten(
                  element.getAttribute('alt')
                    || element.getAttribute('title')
                    || element.getAttribute('placeholder')
                    || element.innerText
                    || element.textContent,
                  300);
              };
              const xpathFor = element => {
                if (element.id && document.querySelectorAll('#' + cssEscape(element.id)).length === 1) {
                  return `//*[@id=${JSON.stringify(element.id)}]`;
                }
                const parts = [];
                for (let current = element; current && current.nodeType === Node.ELEMENT_NODE; current = current.parentElement) {
                  const tag = current.tagName.toLowerCase();
                  const siblings = current.parentElement
                    ? [...current.parentElement.children].filter(child => child.tagName === current.tagName)
                    : [];
                  const index = siblings.length > 1 ? `[${siblings.indexOf(current) + 1}]` : '';
                  parts.unshift(tag + index);
                  if (tag === 'html') break;
                }
                return '/' + parts.join('/');
              };
              const ancestryFor = element => {
                const parts = [];
                for (let current = element; current && current.nodeType === Node.ELEMENT_NODE; current = current.parentElement) {
                  let part = current.tagName.toLowerCase();
                  if (current.id) part += '#' + current.id;
                  else if (current.classList.length) part += '.' + [...current.classList].slice(0, 2).join('.');
                  parts.unshift(part);
                  if (parts.length >= 8 || current === document.body) break;
                }
                return parts.join(' > ');
              };
              const pathSelector = (element, root=document) => {
                const parts = [];
                for (let current = element; current && current.nodeType === Node.ELEMENT_NODE; current = current.parentElement) {
                  const tag = current.tagName.toLowerCase();
                  if (current.id) {
                    const idSelector = '#' + cssEscape(current.id);
                    if (matchCount(idSelector, root) === 1) {
                      parts.unshift(idSelector);
                      break;
                    }
                  }
                  let part = tag;
                  const stableClasses = [...current.classList]
                    .filter(value => value.length < 60 && !/[a-f0-9]{10,}/i.test(value))
                    .slice(0, 2);
                  if (stableClasses.length) part += stableClasses.map(value => '.' + cssEscape(value)).join('');
                  const parent = current.parentElement;
                  if (parent) {
                    const sameTag = [...parent.children].filter(child => child.tagName === current.tagName);
                    if (sameTag.length > 1) part += `:nth-of-type(${sameTag.indexOf(current) + 1})`;
                  }
                  parts.unshift(part);
                  if (current === root.body || current.parentNode === root || parts.length >= 7) break;
                }
                return parts.join(' > ');
              };
              const matchesText = (value, expected, mode=1) => {
                const actual = String(value || '');
                const wanted = String(expected || '');
                if (mode === 0) return true;
                if (mode === 2) return actual.toLowerCase().includes(wanted.toLowerCase());
                if (mode === 3) return actual.toLowerCase().startsWith(wanted.toLowerCase());
                if (mode === 4) {
                  try { return new RegExp(wanted, 'i').test(actual); }
                  catch { return false; }
                }
                return actual.toLowerCase() === wanted.toLowerCase();
              };
              const accessibilityMatchCount = (role, name, root=document, nameMatch=1) =>
                [...root.querySelectorAll('*')].filter(element =>
                  inferredRole(element).toLowerCase() === String(role).toLowerCase()
                  && matchesText(accessibleName(element), name, nameMatch)).length;
              const selectorsFor = (element, root=document) => {
                const tag = element.tagName.toLowerCase();
                const candidates = [];
                const add = (selector, source, kind=0, role='', name='', textMatch=1, count=null) => {
                  if (!selector || candidates.some(item => item.Selector === selector)) return;
                  candidates.push({
                    Selector: selector,
                    Source: source,
                    MatchCount: count ?? matchCount(selector, root),
                    Kind: kind,
                    Role: role,
                    Name: name,
                    TextMatch: textMatch
                  });
                };
                const role = inferredRole(element);
                const accessible = accessibleName(element);
                if (element.id) add('#' + cssEscape(element.id), 'Unique id');
                for (const name of ['data-testid','data-test','data-qa','data-cy']) {
                  const value = element.getAttribute(name);
                  if (value) add(`${tag}[${name}="${attributeEscape(value)}"]`, name);
                }
                const name = element.getAttribute('name');
                if (name) add(`${tag}[name="${attributeEscape(name)}"]`, 'Name');
                const aria = element.getAttribute('aria-label');
                if (aria) add(`${tag}[aria-label="${attributeEscape(aria)}"]`, 'ARIA label');
                if (role && accessible) {
                  add(
                    `role=${role}, name=${JSON.stringify(accessible)}`,
                    'Accessibility',
                    3,
                    role,
                    accessible,
                    1,
                    accessibilityMatchCount(role, accessible, root, 1));
                }
                const href = element.getAttribute('href');
                if (href && href.length < 180) add(`${tag}[href="${attributeEscape(href)}"]`, 'Href');
                add(pathSelector(element, root), 'DOM path');
                return candidates;
              };

              const filterTerms = filterText.split('&').map(value => value.trim()).filter(Boolean);
              const filterFields = new Set(['any','tag','role','text','accessible','label','id','name','class','type','value','href','selector','attr','attributes','visible','enabled','focusable','editable','draggable','checked','selected']);
              const filterValue = (element, field, root) => {
                const type = String(element.getAttribute('type') || '');
                const values = {
                  tag: element.tagName.toLowerCase(),
                  role: inferredRole(element),
                  text: normalize(element.innerText || element.textContent),
                  accessible: accessibleName(element),
                  label: accessibleName(element),
                  id: element.id || '',
                  name: element.getAttribute('name') || '',
                  class: typeof element.className === 'string' ? element.className : '',
                  type,
                  value: type.toLowerCase() === 'password' ? '' : normalize(element.value ?? ''),
                  href: element.href || element.getAttribute('href') || '',
                  selector: selectorsFor(element, root).map(item => item.Selector).join(' '),
                  attr: [...element.attributes].map(attribute => `${attribute.name}=${attribute.value}`).join(' '),
                  visible: String(isVisible(element)),
                  enabled: String(!element.disabled && element.getAttribute('aria-disabled') !== 'true'),
                  focusable: String(element.tabIndex >= 0),
                  editable: String(Boolean(element.isContentEditable)),
                  draggable: String(Boolean(element.draggable)),
                  checked: 'checked' in element ? String(Boolean(element.checked)) : '',
                  selected: 'selected' in element ? String(Boolean(element.selected)) : ''
                };
                values.attributes = values.attr;
                values.any = Object.values(values).join(' ');
                return String(values[field] ?? '');
              };
              const matchesFilter = (element, root) => filterTerms.every(term => {
                const parsed = term.match(/^([a-z]+)\s*[:=]\s*(.*)$/i);
                const requestedField = parsed?.[1]?.toLowerCase();
                const field = requestedField && filterFields.has(requestedField) ? requestedField : 'any';
                const expected = field === 'any' ? term : parsed[2];
                return filterValue(element, field, root).toLowerCase().includes(String(expected).toLowerCase());
              });

              const selector = 'a[href],button,input,textarea,select,option,label,summary,details,table,th,td,[role],[contenteditable="true"],[tabindex],[onclick],audio[controls],video[controls]';
              const contexts = [];
              let frameCount = 0;
              let shadowHostCount = 0;
              let inaccessibleFrameCount = 0;
              const scopeStep = (element, root, kind) => {
                const selector = pathSelector(element, root);
                let matchIndex = 0;
                try { matchIndex = Math.max(0, [...root.querySelectorAll(selector)].indexOf(element)); }
                catch { }
                return { Kind: kind, Selector: selector, MatchIndex: matchIndex };
              };
              const collectContexts = (root, scope) => {
                contexts.push({root, scope});
                for (const host of root.querySelectorAll('*')) {
                  if (!host.shadowRoot) continue;
                  shadowHostCount++;
                  collectContexts(host.shadowRoot, [...scope, scopeStep(host, root, 1)]);
                }
                for (const frame of root.querySelectorAll('iframe,frame')) {
                  frameCount++;
                  let childDocument = null;
                  try { childDocument = frame.contentDocument; }
                  catch { }
                  if (childDocument?.documentElement) {
                    collectContexts(childDocument, [...scope, scopeStep(frame, root, 0)]);
                  } else {
                    inaccessibleFrameCount++;
                  }
                }
              };
              const topRectFor = element => {
                const rect = element.getBoundingClientRect();
                let x = rect.x;
                let y = rect.y;
                let view = element.ownerDocument?.defaultView;
                while (view && view !== window && view.frameElement) {
                  const frame = view.frameElement;
                  const frameRect = frame.getBoundingClientRect();
                  x += frameRect.x + frame.clientLeft;
                  y += frameRect.y + frame.clientTop;
                  view = frame.ownerDocument?.defaultView;
                }
                return {x, y, width: rect.width, height: rect.height};
              };
              collectContexts(document, []);
              const candidates = contexts.flatMap(context =>
                [...context.root.querySelectorAll(selector)].map(element => ({element, root:context.root, scope:context.scope})));
              const actionable = visibleOnly ? candidates.filter(item => isVisible(item.element)) : candidates;
              const filtered = filterTerms.length
                ? actionable.filter(item => matchesFilter(item.element, item.root))
                : actionable;
              const elements = filtered.slice(0, maximum).map((item, index) => {
                const element = item.element;
                const rect = topRectFor(element);
                const selectors = selectorsFor(element, item.root);
                const recommended = selectors.find(item => item.MatchCount === 1) || selectors[0] || {Selector:'',Source:'None',MatchCount:0};
                const type = String(element.getAttribute('type') || '');
                const value = type.toLowerCase() === 'password'
                  ? '(password value not captured)'
                  : shorten(element.value ?? '', 500);
                return {
                  Index: index + 1,
                  TagName: element.tagName.toLowerCase(),
                  Id: element.id || '',
                  Name: element.getAttribute('name') || '',
                  ClassName: typeof element.className === 'string' ? element.className : '',
                  Type: type,
                  Role: inferredRole(element),
                  AccessibleName: accessibleName(element),
                  Text: shorten(element.innerText || element.textContent, 500),
                  Value: value,
                  Href: element.href || '',
                  Selector: recommended.Selector,
                  SelectorKind: recommended.Kind || 0,
                  SelectorRole: recommended.Role || '',
                  SelectorName: recommended.Name || '',
                  SelectorTextMatch: recommended.TextMatch ?? 1,
                  SelectorSource: recommended.Source,
                  SelectorMatchCount: recommended.MatchCount,
                  XPath: xpathFor(element),
                  Ancestry: ancestryFor(element),
                  Attributes: shorten([...element.attributes].map(attribute => `${attribute.name}="${attribute.value}"`).join(' '), 1200),
                  HtmlPreview: shorten(element.outerHTML, 1600),
                  IsVisible: isVisible(element),
                  IsEnabled: !element.disabled && element.getAttribute('aria-disabled') !== 'true',
                  IsFocusable: element.tabIndex >= 0,
                  IsContentEditable: Boolean(element.isContentEditable),
                  IsDraggable: Boolean(element.draggable),
                  IsChecked: 'checked' in element ? Boolean(element.checked) : null,
                  IsSelected: 'selected' in element ? Boolean(element.selected) : null,
                  ScopeSteps: item.scope,
                  Bounds: {
                    X: rect.x,
                    Y: rect.y,
                    PageX: rect.x + window.scrollX,
                    PageY: rect.y + window.scrollY,
                    Width: rect.width,
                    Height: rect.height
                  },
                  SelectorCandidates: selectors
                };
              });
              return {
                DocumentTitle: document.title || '',
                DocumentUrl: location.href,
                ActionableElementCount: actionable.length,
                FilteredElementCount: filtered.length,
                Filter: filterText,
                FrameCount: frameCount,
                ShadowHostCount: shadowHostCount,
                InaccessibleFrameCount: inaccessibleFrameCount,
                LimitReached: filtered.length > maximum,
                Elements: elements
              };
            })()
            """;
        return script
            .Replace("MAXIMUM_ELEMENTS", maximumElements.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("VISIBLE_ONLY", visibleOnly ? "true" : "false", StringComparison.Ordinal)
            .Replace("FILTER_TEXT", JsonSerializer.Serialize(filter?.Trim() ?? ""), StringComparison.Ordinal);
    }
}
