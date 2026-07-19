namespace WinAutomator.Api;

using System.Diagnostics;
using System.Text.Json;
using WinAutomator.Recording;

[Serializable]
public sealed class ChromiumFrameLocator
{
    public string Name { get; set; } = "";

    public TextMatchMode NameMatch { get; set; } = TextMatchMode.Ignore;

    public string Url { get; set; } = "";

    public TextMatchMode UrlMatch { get; set; } = TextMatchMode.Ignore;

    public int MatchIndex { get; set; }

    public override string ToString()
    {
        string selector = this.NameMatch != TextMatchMode.Ignore
            ? $"name {this.NameMatch}: {this.Name}"
            : $"URL {this.UrlMatch}: {this.Url}";
        return selector + (this.MatchIndex == 0 ? "" : $" [{this.MatchIndex}]");
    }
}

public sealed class ChromiumFrame
{
    private readonly string? preferredFrameId;

    internal ChromiumFrame(
        ChromiumTab tab,
        ChromiumFrameLocator locator,
        string? preferredFrameId = null,
        bool isCrossOrigin = false)
    {
        this.Tab = tab ?? throw new ArgumentNullException(nameof(tab));
        this.Locator = locator ?? throw new ArgumentNullException(nameof(locator));
        this.preferredFrameId = preferredFrameId;
        this.IsCrossOrigin = isCrossOrigin;
    }

    public ChromiumTab Tab { get; }

    public ChromiumFrameLocator Locator { get; }

    public bool IsCrossOrigin { get; }

    public ChromiumTabInput Input => new(this.Tab, this);

    public ChromiumDomScope Scope => new(this.Tab, frame: this);

    public ChromiumDomScope Shadow(string hostCssSelector, int matchIndex = 0)
        => this.Scope.Shadow(hostCssSelector, matchIndex);

    public ChromiumDomScope Frame(string cssSelector, int matchIndex = 0)
        => this.Scope.Frame(cssSelector, matchIndex);

    public ChromiumElement Element(string cssSelector) => this.Scope.Element(cssSelector);

    public ChromiumElement ElementAt(string cssSelector, int matchIndex) => this.Scope.ElementAt(cssSelector, matchIndex);

    public ChromiumElement XPath(string xpath) => this.Scope.XPath(xpath);

    public ChromiumElement Text(string text, TextMatchMode match = TextMatchMode.Exact) => this.Scope.Text(text, match);

    public ChromiumElement Accessible(
        string role,
        string name,
        TextMatchMode nameMatch = TextMatchMode.Exact)
        => this.Scope.Accessible(role, name, nameMatch);

    public ChromiumElement AccessibleAt(
        string role,
        string name,
        int matchIndex,
        TextMatchMode nameMatch = TextMatchMode.Exact)
        => this.Scope.AccessibleAt(role, name, matchIndex, nameMatch);

    public string Name => Resolve(3000).Name;

    public string Url => Resolve(3000).Url;

    public bool Exists(int timeoutMilliseconds = 0)
    {
        try
        {
            _ = Resolve(timeoutMilliseconds);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    public override string ToString() => "Frame " + this.Locator;

    public ChromiumDomSnapshot AnalyzeActionableElements(
        int maximumElements = 1000,
        bool visibleOnly = true,
        string? filter = null)
    {
        int limit = Math.Clamp(maximumElements, 1, 5000);
        string json = EvaluateJson(ChromiumTab.BuildDomAnalysisScript(limit, visibleOnly, filter));
        ChromiumDomSnapshot snapshot = JsonSerializer.Deserialize<ChromiumDomSnapshot>(json, ChromiumTab.DomJsonOptions)
            ?? throw new InvalidOperationException("Chromium returned an empty frame DOM analysis result.");
        snapshot.BrowserKind = this.Tab.Browser.Kind;
        snapshot.TargetId = this.Tab.TargetId;
        snapshot.CapturedAt = DateTimeOffset.Now;
        return snapshot;
    }

    public JsonElement Evaluate(string javaScript, int timeoutMilliseconds = 30000)
    {
        ChromiumFrameInfo frame = Resolve(timeoutMilliseconds);
        if (frame.IsDedicatedTarget)
        {
            JsonElement result = this.Tab.SendToSession(frame.SessionId, "Runtime.evaluate", new
            {
                expression = javaScript ?? "",
                returnByValue = true,
                awaitPromise = true
            }, timeoutMilliseconds);
            return ChromiumTab.ReadRuntimeResult(result);
        }
        if (!string.IsNullOrWhiteSpace(frame.SessionId))
        {
            return this.Tab.EvaluateInFrameSession(
                frame.SessionId,
                frame.FrameId,
                javaScript,
                timeoutMilliseconds);
        }
        return this.Tab.EvaluateInFrame(frame.FrameId, javaScript, timeoutMilliseconds);
    }

    public string EvaluateString(string javaScript, int timeoutMilliseconds = 30000)
    {
        JsonElement value = Evaluate(javaScript, timeoutMilliseconds);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Undefined or JsonValueKind.Null => "",
            _ => value.ToString()
        };
    }

    public string EvaluateJson(string javaScript, int timeoutMilliseconds = 30000)
    {
        JsonElement value = Evaluate(javaScript, timeoutMilliseconds);
        return value.ValueKind == JsonValueKind.Undefined ? "null" : value.GetRawText();
    }

    internal ChromiumInputPoint GetViewportOffset(int timeoutMilliseconds = 10000)
    {
        ChromiumFrameInfo frame = Resolve(timeoutMilliseconds);
        if (!string.IsNullOrWhiteSpace(frame.SessionId))
        {
            return new ChromiumInputPoint(frame.OwnerX, frame.OwnerY, 0, 0);
        }
        ChromiumInputPoint? ownerOffset = FindOwnerOffset();
        if (ownerOffset.HasValue)
        {
            return ownerOffset.Value;
        }
        JsonElement owner = this.Tab.Send("DOM.getFrameOwner", new { frameId = frame.FrameId }, timeoutMilliseconds);
        int backendNodeId = owner.GetProperty("backendNodeId").GetInt32();
        JsonElement box = this.Tab.Send("DOM.getBoxModel", new { backendNodeId }, timeoutMilliseconds)
            .GetProperty("model");
        double[] content = box.GetProperty("content").EnumerateArray().Select(value => value.GetDouble()).ToArray();
        JsonElement metrics = this.Tab.Send("Page.getLayoutMetrics", timeoutMilliseconds: timeoutMilliseconds);
        JsonElement viewport = metrics.TryGetProperty("cssVisualViewport", out JsonElement cssViewport)
            ? cssViewport
            : metrics.GetProperty("visualViewport");
        double pageX = viewport.TryGetProperty("pageX", out JsonElement pageXElement) ? pageXElement.GetDouble() : 0;
        double pageY = viewport.TryGetProperty("pageY", out JsonElement pageYElement) ? pageYElement.GetDouble() : 0;
        return new ChromiumInputPoint(
            content.Where((_, index) => index % 2 == 0).Min() - pageX,
            content.Where((_, index) => index % 2 == 1).Min() - pageY,
            0,
            0);
    }

    internal ChromiumFrameInfo Resolve(int timeoutMilliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        IReadOnlyList<ChromiumFrameInfo> observed = [];
        do
        {
            IReadOnlyList<ChromiumFrameInfo> frames = this.Tab.GetFrameInfos();
            observed = frames;
            ChromiumFrameInfo? preferred = string.IsNullOrWhiteSpace(this.preferredFrameId)
                ? null
                : frames.FirstOrDefault(frame => frame.FrameId == this.preferredFrameId && Matches(frame));
            if (preferred is not null)
            {
                return preferred;
            }

            ChromiumFrameInfo? match = frames.Where(Matches).Skip(Math.Max(0, this.Locator.MatchIndex)).FirstOrDefault();
            if (match is not null)
            {
                return match;
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(100);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);
        string available = string.Join(", ", observed
            .Where(frame => !frame.IsMainFrame)
            .Select(frame => string.IsNullOrWhiteSpace(frame.Name) ? frame.Url : frame.Name));
        throw new TimeoutException(
            "Could not resolve Chromium frame " + this.Locator + "."
            + (string.IsNullOrWhiteSpace(available) ? "" : " Available: " + available + "."));
    }

    internal bool UsesDedicatedInputTarget(int timeoutMilliseconds = 10000)
        => !string.IsNullOrWhiteSpace(Resolve(timeoutMilliseconds).SessionId);

    internal ChromiumInputPoint GetInputSessionOffset(int timeoutMilliseconds = 10000)
    {
        ChromiumFrameInfo frame = Resolve(timeoutMilliseconds);
        return new ChromiumInputPoint(frame.SessionOwnerX, frame.SessionOwnerY, 0, 0);
    }

    internal JsonElement SendInput(
        string method,
        object? parameters = null,
        int timeoutMilliseconds = 30000)
    {
        ChromiumFrameInfo frame = Resolve(timeoutMilliseconds);
        if (string.IsNullOrWhiteSpace(frame.SessionId))
        {
            return this.Tab.Send(method, parameters, timeoutMilliseconds);
        }
        return this.Tab.SendToSession(frame.SessionId, method, parameters, timeoutMilliseconds);
    }

    private ChromiumInputPoint? FindOwnerOffset()
    {
        string json = this.Tab.EvaluateJson("""
            Array.from(document.querySelectorAll('iframe,frame')).map((element,index)=>{
              const rect=element.getBoundingClientRect();
              return {
                name:element.getAttribute('name')||element.name||'',
                url:element.src||element.getAttribute('src')||(element.hasAttribute('srcdoc')?'about:srcdoc':''),
                index,
                x:rect.left+element.clientLeft,
                y:rect.top+element.clientTop
              };
            })
            """);
        List<ChromiumFrameOwnerInfo>? owners = JsonSerializer.Deserialize<List<ChromiumFrameOwnerInfo>>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        ChromiumFrameOwnerInfo? owner = owners?
            .Where(candidate =>
                (this.Locator.NameMatch == TextMatchMode.Ignore
                    || WindowSelectorMatcher.TextMatches(candidate.Name, this.Locator.Name, this.Locator.NameMatch))
                && (this.Locator.UrlMatch == TextMatchMode.Ignore
                    || WindowSelectorMatcher.TextMatches(candidate.Url, this.Locator.Url, this.Locator.UrlMatch)))
            .Skip(Math.Max(0, this.Locator.MatchIndex))
            .FirstOrDefault();
        return owner is null ? null : new ChromiumInputPoint(owner.X, owner.Y, 0, 0);
    }

    private bool Matches(ChromiumFrameInfo frame)
        => (this.Locator.NameMatch == TextMatchMode.Ignore
                || WindowSelectorMatcher.TextMatches(frame.Name, this.Locator.Name, this.Locator.NameMatch))
            && (this.Locator.UrlMatch == TextMatchMode.Ignore
                || WindowSelectorMatcher.TextMatches(frame.Url, this.Locator.Url, this.Locator.UrlMatch));
}

internal sealed record ChromiumFrameInfo(
    string FrameId,
    string ParentFrameId,
    string Name,
    string Url,
    string SecurityOrigin,
    bool IsMainFrame,
    bool IsDedicatedTarget = false,
    string SessionId = "",
    double OwnerX = 0,
    double OwnerY = 0,
    double SessionOwnerX = 0,
    double SessionOwnerY = 0);

internal sealed record ChromiumFrameOwnerInfo(string Name, string Url, int Index, double X, double Y);

public sealed partial class ChromiumTab
{
    private readonly object frameTargetSync = new();
    private readonly Dictionary<string, ChromiumAttachedFrameTarget> attachedFrameTargets = new(StringComparer.Ordinal);
    private readonly HashSet<string> frameAutoAttachedSessions = new(StringComparer.Ordinal);
    private bool frameAutoAttachEnabled;

    public IReadOnlyList<ChromiumFrame> GetFrames()
    {
        IReadOnlyList<ChromiumFrameInfo> infos = GetFrameInfos();
        Dictionary<string, ChromiumFrameInfo> byId = infos.ToDictionary(frame => frame.FrameId, StringComparer.Ordinal);
        List<ChromiumFrame> frames = [];
        foreach (ChromiumFrameInfo info in infos.Where(frame => !frame.IsMainFrame))
        {
            ChromiumFrameLocator locator = CreateFrameLocator(info, infos);
            bool crossOrigin = info.IsDedicatedTarget
                || (byId.TryGetValue(info.ParentFrameId, out ChromiumFrameInfo? parent)
                    && !string.Equals(info.SecurityOrigin, parent.SecurityOrigin, StringComparison.OrdinalIgnoreCase));
            frames.Add(new ChromiumFrame(this, locator, info.FrameId, crossOrigin));
        }
        return frames;
    }

    public ChromiumFrame? FindFrame(
        string? name = null,
        TextMatchMode nameMatch = TextMatchMode.Partial,
        string? url = null,
        TextMatchMode urlMatch = TextMatchMode.Partial,
        int matchIndex = 0,
        int timeoutMilliseconds = 0)
    {
        ChromiumFrame frame = new(this, new ChromiumFrameLocator
        {
            Name = name ?? "",
            NameMatch = string.IsNullOrWhiteSpace(name) ? TextMatchMode.Ignore : nameMatch,
            Url = url ?? "",
            UrlMatch = string.IsNullOrWhiteSpace(url) ? TextMatchMode.Ignore : urlMatch,
            MatchIndex = Math.Max(0, matchIndex)
        });
        return frame.Exists(timeoutMilliseconds) ? frame : null;
    }

    public ChromiumFrame FrameByUrl(
        string url,
        TextMatchMode match = TextMatchMode.Partial,
        int matchIndex = 0,
        int timeoutMilliseconds = 3000)
        => FindFrame(url: url, urlMatch: match, matchIndex: matchIndex, timeoutMilliseconds: timeoutMilliseconds)
            ?? throw new TimeoutException("Could not find Chromium frame URL: " + url + ".");

    public ChromiumFrame FrameByName(
        string name,
        TextMatchMode match = TextMatchMode.Exact,
        int matchIndex = 0,
        int timeoutMilliseconds = 3000)
        => FindFrame(name: name, nameMatch: match, matchIndex: matchIndex, timeoutMilliseconds: timeoutMilliseconds)
            ?? throw new TimeoutException("Could not find Chromium frame name: " + name + ".");

    internal IReadOnlyList<ChromiumFrameInfo> GetFrameInfos()
    {
        EnsureFrameAutoAttach();
        JsonElement tree = Send("Page.getFrameTree").GetProperty("frameTree");
        List<ChromiumFrameInfo> frames = [];
        AddFrameTree(tree, "", isMainFrame: true, frames);
        AddDedicatedFrameTargets(frames);
        return frames;
    }

    private void AddDedicatedFrameTargets(List<ChromiumFrameInfo> frames)
    {
        List<ChromiumAttachedFrameTarget> pending;
        lock (this.frameTargetSync)
        {
            pending = this.attachedFrameTargets.Values.ToList();
        }

        Dictionary<string, string> targetBySession = pending.ToDictionary(
            target => target.SessionId,
            target => target.TargetId,
            StringComparer.Ordinal);
        Dictionary<string, HashSet<int>> claimedByParent = new(StringComparer.Ordinal);
        int previousCount;
        do
        {
            previousCount = pending.Count;
            foreach (ChromiumAttachedFrameTarget target in pending.ToList())
            {
                if (frames.Any(frame => frame.FrameId == target.TargetId))
                {
                    pending.Remove(target);
                    continue;
                }
                string parentId = string.IsNullOrWhiteSpace(target.ParentSessionId)
                    ? frames.First(frame => frame.IsMainFrame).FrameId
                    : targetBySession.GetValueOrDefault(target.ParentSessionId, "");
                ChromiumFrameInfo? parent = frames.FirstOrDefault(frame => frame.FrameId == parentId);
                if (parent is null)
                {
                    continue;
                }

                List<ChromiumFrameOwnerInfo> owners = GetDirectFrameOwners(parent);
                HashSet<int> claimed = claimedByParent.GetValueOrDefault(parentId) ?? [];
                claimedByParent[parentId] = claimed;
                ChromiumFrameOwnerInfo? owner = owners.FirstOrDefault(candidate =>
                    !claimed.Contains(candidate.Index) && FrameUrlsMatch(candidate.Url, target.Url));
                if (owner is null && owners.Count(candidate => !claimed.Contains(candidate.Index)) == 1)
                {
                    owner = owners.First(candidate => !claimed.Contains(candidate.Index));
                }
                if (owner is null)
                {
                    continue;
                }

                claimed.Add(owner.Index);
                ChromiumFrameInfo dedicated = new(
                    target.TargetId,
                    parentId,
                    owner.Name,
                    string.IsNullOrWhiteSpace(target.Url) ? owner.Url : target.Url,
                    GetSecurityOrigin(target.Url),
                    IsMainFrame: false,
                    IsDedicatedTarget: true,
                    target.SessionId,
                    parent.OwnerX + owner.X,
                    parent.OwnerY + owner.Y,
                    parent.OwnerX + owner.X,
                    parent.OwnerY + owner.Y);
                frames.Add(dedicated);
                AddSessionChildFrames(dedicated, frames);
                pending.Remove(target);
            }
        }
        while (pending.Count > 0 && pending.Count < previousCount);
    }

    private List<ChromiumFrameOwnerInfo> GetDirectFrameOwners(ChromiumFrameInfo frame)
    {
        const string script = """
            Array.from(document.querySelectorAll('iframe,frame')).map((element,index)=>({
              name:element.getAttribute('name')||element.name||'',
              url:element.src||element.getAttribute('src')||(element.hasAttribute('srcdoc')?'about:srcdoc':''),
              index,
              x:element.getBoundingClientRect().left+element.clientLeft,
              y:element.getBoundingClientRect().top+element.clientTop
            }))
            """;
        string json;
        if (frame.IsMainFrame)
        {
            json = EvaluateJson(script);
        }
        else if (frame.IsDedicatedTarget)
        {
            JsonElement result = SendToSession(frame.SessionId, "Runtime.evaluate", new
            {
                expression = script,
                returnByValue = true,
                awaitPromise = true
            });
            JsonElement value = ReadRuntimeResult(result);
            json = value.ValueKind == JsonValueKind.Undefined ? "[]" : value.GetRawText();
        }
        else if (!string.IsNullOrWhiteSpace(frame.SessionId))
        {
            JsonElement value = EvaluateInFrameSession(frame.SessionId, frame.FrameId, script);
            json = value.ValueKind == JsonValueKind.Undefined ? "[]" : value.GetRawText();
        }
        else
        {
            JsonElement value = EvaluateInFrame(frame.FrameId, script);
            json = value.ValueKind == JsonValueKind.Undefined ? "[]" : value.GetRawText();
        }
        return JsonSerializer.Deserialize<List<ChromiumFrameOwnerInfo>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? [];
    }

    private void AddSessionChildFrames(ChromiumFrameInfo targetRoot, List<ChromiumFrameInfo> frames)
    {
        JsonElement tree;
        try
        {
            tree = SendToSession(targetRoot.SessionId, "Page.getFrameTree").GetProperty("frameTree");
        }
        catch (InvalidOperationException)
        {
            return;
        }
        if (!tree.TryGetProperty("childFrames", out JsonElement children))
        {
            return;
        }
        AddSessionChildren(children, targetRoot, frames);
    }

    private void AddSessionChildren(
        JsonElement children,
        ChromiumFrameInfo parent,
        List<ChromiumFrameInfo> frames)
    {
        List<ChromiumFrameOwnerInfo> owners = GetDirectFrameOwners(parent);
        HashSet<int> claimed = [];
        foreach (JsonElement childTree in children.EnumerateArray())
        {
            JsonElement child = childTree.GetProperty("frame");
            string frameId = child.GetProperty("id").GetString() ?? "";
            if (frames.Any(frame => frame.FrameId == frameId))
            {
                continue;
            }
            string name = child.TryGetProperty("name", out JsonElement nameValue) ? nameValue.GetString() ?? "" : "";
            string url = child.TryGetProperty("url", out JsonElement urlValue) ? urlValue.GetString() ?? "" : "";
            ChromiumFrameOwnerInfo? owner = owners.FirstOrDefault(candidate =>
                !claimed.Contains(candidate.Index)
                && ((!string.IsNullOrWhiteSpace(name) && string.Equals(candidate.Name, name, StringComparison.Ordinal))
                    || FrameUrlsMatch(candidate.Url, url)));
            if (owner is null)
            {
                continue;
            }
            claimed.Add(owner.Index);
            ChromiumFrameInfo info = new(
                frameId,
                parent.FrameId,
                string.IsNullOrWhiteSpace(name) ? owner.Name : name,
                url,
                child.TryGetProperty("securityOrigin", out JsonElement origin) ? origin.GetString() ?? "" : "",
                IsMainFrame: false,
                IsDedicatedTarget: false,
                parent.SessionId,
                parent.OwnerX + owner.X,
                parent.OwnerY + owner.Y,
                parent.SessionOwnerX,
                parent.SessionOwnerY);
            frames.Add(info);
            if (childTree.TryGetProperty("childFrames", out JsonElement grandchildren))
            {
                AddSessionChildren(grandchildren, info, frames);
            }
        }
    }

    private void EnsureFrameAutoAttach()
    {
        if (!this.frameAutoAttachEnabled)
        {
            _ = Send("Target.setAutoAttach", new
            {
                autoAttach = true,
                waitForDebuggerOnStart = false,
                flatten = true
            });
            this.frameAutoAttachEnabled = true;
            AutoWin.AW.Sleep(50);
        }

        for (int round = 0; round < 4; round++)
        {
            List<string> sessions;
            lock (this.frameTargetSync)
            {
                sessions = this.attachedFrameTargets.Values
                    .Select(target => target.SessionId)
                    .Where(session => !this.frameAutoAttachedSessions.Contains(session))
                    .ToList();
            }
            if (sessions.Count == 0)
            {
                break;
            }
            foreach (string session in sessions)
            {
                try
                {
                    _ = SendToSession(session, "Target.setAutoAttach", new
                    {
                        autoAttach = true,
                        waitForDebuggerOnStart = false,
                        flatten = true
                    });
                    _ = SendToSession(session, "Network.enable");
                    lock (this.frameTargetSync)
                    {
                        this.frameAutoAttachedSessions.Add(session);
                    }
                }
                catch (InvalidOperationException)
                {
                }
            }
            AutoWin.AW.Sleep(50);
        }
    }

    partial void HandleFrameTargetEvent(string method, JsonElement parameters, string? parentSessionId)
    {
        if (method == "Target.attachedToTarget"
            && parameters.TryGetProperty("targetInfo", out JsonElement info)
            && string.Equals(
                info.TryGetProperty("type", out JsonElement type) ? type.GetString() : "",
                "iframe",
                StringComparison.OrdinalIgnoreCase))
        {
            string sessionId = parameters.TryGetProperty("sessionId", out JsonElement session)
                ? session.GetString() ?? ""
                : "";
            string targetId = info.TryGetProperty("targetId", out JsonElement id) ? id.GetString() ?? "" : "";
            string url = info.TryGetProperty("url", out JsonElement targetUrl) ? targetUrl.GetString() ?? "" : "";
            if (!string.IsNullOrWhiteSpace(sessionId) && !string.IsNullOrWhiteSpace(targetId))
            {
                lock (this.frameTargetSync)
                {
                    this.attachedFrameTargets[targetId] = new ChromiumAttachedFrameTarget(
                        targetId,
                        sessionId,
                        parentSessionId ?? "",
                        url);
                }
            }
            return;
        }

        if (method == "Target.detachedFromTarget")
        {
            string sessionId = parameters.TryGetProperty("sessionId", out JsonElement session)
                ? session.GetString() ?? ""
                : "";
            lock (this.frameTargetSync)
            {
                foreach (string targetId in this.attachedFrameTargets
                    .Where(pair => pair.Value.SessionId == sessionId)
                    .Select(pair => pair.Key)
                    .ToList())
                {
                    this.attachedFrameTargets.Remove(targetId);
                }
            }
        }
    }

    private static bool FrameUrlsMatch(string ownerUrl, string targetUrl)
        => string.Equals(ownerUrl, targetUrl, StringComparison.OrdinalIgnoreCase)
            || (ownerUrl.Equals("about:srcdoc", StringComparison.OrdinalIgnoreCase)
                && targetUrl.Equals("about:srcdoc", StringComparison.OrdinalIgnoreCase));

    private static string GetSecurityOrigin(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return uri.GetLeftPart(UriPartial.Authority);
        }
        return "";
    }

    private static void AddFrameTree(
        JsonElement tree,
        string parentFrameId,
        bool isMainFrame,
        List<ChromiumFrameInfo> frames)
    {
        JsonElement frame = tree.GetProperty("frame");
        string frameId = frame.GetProperty("id").GetString() ?? "";
        frames.Add(new ChromiumFrameInfo(
            frameId,
            parentFrameId,
            frame.TryGetProperty("name", out JsonElement name) ? name.GetString() ?? "" : "",
            frame.TryGetProperty("url", out JsonElement url) ? url.GetString() ?? "" : "",
            frame.TryGetProperty("securityOrigin", out JsonElement origin) ? origin.GetString() ?? "" : "",
            isMainFrame));
        if (!tree.TryGetProperty("childFrames", out JsonElement children))
        {
            return;
        }
        foreach (JsonElement child in children.EnumerateArray())
        {
            AddFrameTree(child, frameId, isMainFrame: false, frames);
        }
    }

    private static ChromiumFrameLocator CreateFrameLocator(
        ChromiumFrameInfo info,
        IReadOnlyList<ChromiumFrameInfo> frames)
    {
        if (!string.IsNullOrWhiteSpace(info.Name))
        {
            int index = frames.Where(frame => !frame.IsMainFrame)
                .TakeWhile(frame => frame.FrameId != info.FrameId)
                .Count(frame => string.Equals(frame.Name, info.Name, StringComparison.OrdinalIgnoreCase));
            return new ChromiumFrameLocator
            {
                Name = info.Name,
                NameMatch = TextMatchMode.Exact,
                MatchIndex = index
            };
        }

        string stableUrl = StableFrameUrl(info.Url);
        int urlIndex = frames.Where(frame => !frame.IsMainFrame)
            .TakeWhile(frame => frame.FrameId != info.FrameId)
            .Count(frame => frame.Url.StartsWith(stableUrl, StringComparison.OrdinalIgnoreCase));
        return new ChromiumFrameLocator
        {
            Url = stableUrl,
            UrlMatch = Uri.TryCreate(stableUrl, UriKind.Absolute, out _) ? TextMatchMode.StartsWith : TextMatchMode.Partial,
            MatchIndex = urlIndex
        };
    }

    private static string StableFrameUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return uri.GetLeftPart(UriPartial.Path);
        }
        return url;
    }
}

internal sealed record ChromiumAttachedFrameTarget(
    string TargetId,
    string SessionId,
    string ParentSessionId,
    string Url);
