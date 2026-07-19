namespace WinAutomator.Api;

using System.Diagnostics;
using System.IO;
using System.Text.Json;
using WinAutomator.Recording;

public sealed partial class ChromiumTab : IDisposable
{
    private ChromiumTabDescriptor descriptor;
    private ChromiumCdpConnection? connection;
    private bool disposed;

    internal ChromiumTab(ChromiumBrowser browser, ChromiumTabDescriptor descriptor)
    {
        this.Browser = browser;
        this.descriptor = descriptor;
    }

    public ChromiumBrowser Browser { get; }

    public string TargetId => this.descriptor.TargetId;

    public string Title => this.descriptor.Title;

    public string Url => this.descriptor.Url;

    public bool IsConnected => !this.disposed && this.Browser.IsConnected;

    public bool IsLoading => !string.Equals(EvaluateString("document.readyState"), "complete", StringComparison.OrdinalIgnoreCase);

    public void RefreshInfo() => _ = this.Browser.GetTabs();

    public void Activate(bool activateWindow = true, int foregroundIntervalMilliseconds = -1)
    {
        this.Browser.ActivateTab(this);
        if (activateWindow)
        {
            WinTarget target = GetWinTarget(timeoutMilliseconds: 3000);
            target.Activate();
            int interval = foregroundIntervalMilliseconds < 0
                ? AppSettings.Current.WindowForegroundIntervalMilliseconds
                : foregroundIntervalMilliseconds;
            if (interval > 0)
            {
                AutoWin.AW.Sleep(interval);
            }
        }
    }

    public bool IsActive() => ReferenceEquals(this.Browser.GetActiveTab(), this);

    public WinTarget GetWinTarget(string? name = null, int timeoutMilliseconds = 3000)
    {
        this.Browser.ActivateTab(this);
        int interval = Math.Min(Math.Max(0, timeoutMilliseconds), AppSettings.Current.WindowForegroundIntervalMilliseconds);
        if (interval > 0)
        {
            AutoWin.AW.Sleep(interval);
        }

        string processName = this.Browser.Kind == ChromiumBrowserKind.Edge ? "msedge" : "chrome";
        RecordedWindowSnapshot? window = new WindowsManualStepCaptureProvider()
            .CaptureForegroundStepContext().TopWindow;
        AutomationRect? expectedBounds = GetBrowserWindowBounds();
        if (expectedBounds is AutomationRect bounds
            && RuntimeWindowResolver.TryFindByProcessAndBounds(processName, bounds, 12, out RecordedWindowSnapshot byBounds))
        {
            window = byBounds;
        }
        else if (!string.Equals(window?.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
        {
            if (!RuntimeWindowResolver.TryFindByProcess(processName, fullPath: false, out RecordedWindowSnapshot byProcess))
            {
                throw new InvalidOperationException("Could not locate the native " + this.Browser.Kind + " window for tab '" + this.Title + "'.");
            }
            window = byProcess;
        }

        WindowSelector selector = new()
        {
            ProcessName = processName,
            ProcessNameMatchMode = TextMatchMode.Exact,
            TopWindowClassName = window!.ClassName,
            TopWindowClassNameMatchMode = string.IsNullOrWhiteSpace(window.ClassName) ? TextMatchMode.Ignore : TextMatchMode.Exact,
            TopWindowTitleMatchMode = TextMatchMode.Ignore,
            ChildWindowClassNameMatchMode = TextMatchMode.Ignore,
            ChildWindowTitleMatchMode = TextMatchMode.Ignore
        };
        return new WinTarget(
            string.IsNullOrWhiteSpace(name) ? this.Browser.Kind + "Window" : name.Trim(),
            selector,
            window.HandleValue,
            timeoutMilliseconds);
    }

    public WinTarget ActivateAndGetWinTarget(string? name = null, int timeoutMilliseconds = 3000)
    {
        WinTarget target = GetWinTarget(name, timeoutMilliseconds);
        target.Activate();
        int interval = AppSettings.Current.WindowForegroundIntervalMilliseconds;
        if (interval > 0)
        {
            AutoWin.AW.Sleep(interval);
        }
        return target;
    }

    public ChromiumNavigationResult Navigate(string url, bool wait = true, int timeoutMilliseconds = 30000)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        JsonElement result = Send("Page.navigate", new { url }, timeoutMilliseconds);
        string? error = result.TryGetProperty("errorText", out JsonElement errorText) ? errorText.GetString() : null;
        bool succeeded = string.IsNullOrWhiteSpace(error)
            && (!wait || WaitForLoad(timeoutMilliseconds).Succeeded);
        RefreshInfo();
        return new ChromiumNavigationResult
        {
            Succeeded = succeeded,
            Url = this.Url,
            ErrorText = error,
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds
        };
    }

    public ChromiumNavigationResult Reload(bool ignoreCache = false, bool wait = true, int timeoutMilliseconds = 30000)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        _ = Send("Page.reload", new { ignoreCache }, timeoutMilliseconds);
        bool succeeded = !wait || WaitForLoad(timeoutMilliseconds).Succeeded;
        RefreshInfo();
        return new ChromiumNavigationResult
        {
            Succeeded = succeeded,
            Url = this.Url,
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds
        };
    }

    public void StopLoading() => _ = Send("Page.stopLoading");

    public ChromiumNavigationResult Back(bool wait = true, int timeoutMilliseconds = 30000)
        => NavigateHistory(-1, wait, timeoutMilliseconds);

    public ChromiumNavigationResult Forward(bool wait = true, int timeoutMilliseconds = 30000)
        => NavigateHistory(1, wait, timeoutMilliseconds);

    public ChromiumWaitResult WaitForLoad(int timeoutMilliseconds = 30000)
        => WaitUntil(
            () => string.Equals(EvaluateString("document.readyState"), "complete", StringComparison.OrdinalIgnoreCase),
            "Page load completed.",
            "Timed out waiting for page load.",
            timeoutMilliseconds);

    public ChromiumWaitResult WaitForUrl(
        string value,
        TextMatchMode match = TextMatchMode.Partial,
        int timeoutMilliseconds = 30000)
        => WaitUntil(
            () =>
            {
                RefreshInfo();
                return WindowSelectorMatcher.TextMatches(this.Url, value ?? "", match);
            },
            "URL matched.",
            "Timed out waiting for URL.",
            timeoutMilliseconds);

    public ChromiumWaitResult WaitForTitle(
        string value,
        TextMatchMode match = TextMatchMode.Partial,
        int timeoutMilliseconds = 30000)
        => WaitUntil(
            () =>
            {
                RefreshInfo();
                return WindowSelectorMatcher.TextMatches(this.Title, value ?? "", match);
            },
            "Title matched.",
            "Timed out waiting for title.",
            timeoutMilliseconds);

    public ChromiumElement Element(string cssSelector) => new(this, cssSelector, ChromiumSelectorKind.Css, TextMatchMode.Exact);

    public ChromiumElement ElementAt(string cssSelector, int matchIndex)
        => new(this, cssSelector, ChromiumSelectorKind.Css, TextMatchMode.Exact, matchIndex);

    public List<ChromiumElement> Elements(string cssSelector)
        => Enumerable.Range(0, CountElements(cssSelector))
            .Select(index => ElementAt(cssSelector, index))
            .ToList();

    public ChromiumElement XPath(string xpath) => new(this, xpath, ChromiumSelectorKind.XPath, TextMatchMode.Exact);

    public ChromiumElement Text(string text, TextMatchMode match = TextMatchMode.Exact)
        => new(this, text, ChromiumSelectorKind.Text, match);

    public bool Exists(string cssSelector) => Element(cssSelector).Exists();

    public ChromiumWaitResult WaitForElement(string cssSelector, int timeoutMilliseconds = 30000)
        => Element(cssSelector).WaitForAppear(timeoutMilliseconds);

    public ChromiumWaitResult WaitForElementGone(string cssSelector, int timeoutMilliseconds = 30000)
        => Element(cssSelector).WaitForDisappear(timeoutMilliseconds);

    public ChromiumWaitResult WaitForElementCount(
        string cssSelector,
        int expectedCount,
        int timeoutMilliseconds = 30000)
        => Element(cssSelector).WaitForCount(expectedCount, timeoutMilliseconds);

    public ChromiumWaitResult WaitForText(
        string text,
        TextMatchMode match = TextMatchMode.Partial,
        int timeoutMilliseconds = 30000)
        => Text(text, match).WaitForAppear(timeoutMilliseconds);

    public ChromiumDomScope Scope => new(this);

    public ChromiumDomScope Frame(string cssSelector, int matchIndex = 0)
        => this.Scope.Frame(cssSelector, matchIndex);

    public ChromiumDomScope Shadow(string hostCssSelector, int matchIndex = 0)
        => this.Scope.Shadow(hostCssSelector, matchIndex);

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

    public ChromiumTabInput Input => new(this);

    public void Click(string cssSelector, int timeoutMilliseconds = 10000) => Element(cssSelector).Click(timeoutMilliseconds);

    public void ClickText(
        string text,
        TextMatchMode match = TextMatchMode.Exact,
        int timeoutMilliseconds = 10000)
        => Text(text, match).Click(timeoutMilliseconds);

    public void SetValue(string cssSelector, string value, int timeoutMilliseconds = 10000)
        => Element(cssSelector).SetValue(value, timeoutMilliseconds);

    public void TypeText(string cssSelector, string text, int timeoutMilliseconds = 10000)
        => Element(cssSelector).TypeText(text, timeoutMilliseconds);

    public string GetText(string cssSelector) => Element(cssSelector).GetText();

    public string GetValue(string cssSelector) => Element(cssSelector).GetValue();

    public string GetHtml(string cssSelector) => Element(cssSelector).GetHtml();

    public string? GetAttribute(string cssSelector, string attribute) => Element(cssSelector).GetAttribute(attribute);

    public void SelectOption(string cssSelector, string value) => Element(cssSelector).SelectOption(value);

    public void Check(string cssSelector, bool isChecked = true) => Element(cssSelector).Check(isChecked);

    public void Focus(string cssSelector) => Element(cssSelector).Focus();

    public void ScrollIntoView(string cssSelector) => Element(cssSelector).ScrollIntoView();

    public void SetFileInput(string cssSelector, string filePath)
        => SetFileInputs(cssSelector, [filePath]);

    public void SetFileInputs(string cssSelector, IEnumerable<string> filePaths)
    {
        string[] files = (filePaths ?? []).Select(Path.GetFullPath).ToArray();
        if (files.Length == 0 || files.Any(file => !File.Exists(file)))
        {
            throw new FileNotFoundException("Every upload file must exist.");
        }

        JsonElement document = Send("DOM.getDocument", new { depth = 1 });
        int rootNodeId = document.GetProperty("root").GetProperty("nodeId").GetInt32();
        JsonElement query = Send("DOM.querySelector", new { nodeId = rootNodeId, selector = cssSelector });
        int nodeId = query.GetProperty("nodeId").GetInt32();
        if (nodeId == 0)
        {
            throw new InvalidOperationException("File input was not found: " + cssSelector + ".");
        }
        _ = Send("DOM.setFileInputFiles", new { files, nodeId });
    }

    public void CaptureScreenshot(string filePath, bool fullPage = false)
    {
        object parameters;
        if (fullPage)
        {
            JsonElement metrics = Send("Page.getLayoutMetrics");
            JsonElement size = metrics.GetProperty("contentSize");
            parameters = new
            {
                format = "png",
                captureBeyondViewport = true,
                clip = new
                {
                    x = 0,
                    y = 0,
                    width = size.GetProperty("width").GetDouble(),
                    height = size.GetProperty("height").GetDouble(),
                    scale = 1
                }
            };
        }
        else
        {
            parameters = new { format = "png" };
        }
        JsonElement result = Send("Page.captureScreenshot", parameters);
        WriteBase64File(filePath, result.GetProperty("data").GetString());
    }

    public void PrintToPdf(string filePath)
    {
        JsonElement result = Send("Page.printToPDF", new { printBackground = true });
        WriteBase64File(filePath, result.GetProperty("data").GetString());
    }

    public JsonElement Evaluate(string javaScript)
    {
        JsonElement result = Send("Runtime.evaluate", new
        {
            expression = javaScript ?? "",
            returnByValue = true,
            awaitPromise = true
        });
        return ReadRuntimeResult(result);
    }

    internal JsonElement EvaluateInFrame(
        string frameId,
        string javaScript,
        int timeoutMilliseconds = 30000)
        => EvaluateInFrameSession(null, frameId, javaScript, timeoutMilliseconds);

    internal JsonElement EvaluateInFrameSession(
        string? sessionId,
        string frameId,
        string javaScript,
        int timeoutMilliseconds = 30000)
    {
        object worldParameters = new
        {
            frameId,
            worldName = "WinAutomator",
            grantUniveralAccess = false
        };
        JsonElement world = string.IsNullOrWhiteSpace(sessionId)
            ? Send("Page.createIsolatedWorld", worldParameters, timeoutMilliseconds)
            : SendToSession(sessionId, "Page.createIsolatedWorld", worldParameters, timeoutMilliseconds);
        int contextId = world.GetProperty("executionContextId").GetInt32();
        object evaluateParameters = new
        {
            expression = javaScript ?? "",
            contextId,
            returnByValue = true,
            awaitPromise = true
        };
        JsonElement result = string.IsNullOrWhiteSpace(sessionId)
            ? Send("Runtime.evaluate", evaluateParameters, timeoutMilliseconds)
            : SendToSession(sessionId, "Runtime.evaluate", evaluateParameters, timeoutMilliseconds);
        return ReadRuntimeResult(result);
    }

    internal static JsonElement ReadRuntimeResult(JsonElement result)
    {
        if (result.TryGetProperty("exceptionDetails", out JsonElement exception))
        {
            string message = exception.TryGetProperty("text", out JsonElement text)
                ? text.GetString() ?? "JavaScript evaluation failed."
                : "JavaScript evaluation failed.";
            throw new InvalidOperationException(message);
        }

        JsonElement remoteObject = result.GetProperty("result");
        return remoteObject.TryGetProperty("value", out JsonElement value) ? value.Clone() : default;
    }

    public string EvaluateString(string javaScript)
    {
        JsonElement value = Evaluate(javaScript);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Undefined or JsonValueKind.Null => "",
            _ => value.ToString()
        };
    }

    public string EvaluateJson(string javaScript)
    {
        JsonElement value = Evaluate(javaScript);
        return value.ValueKind == JsonValueKind.Undefined ? "null" : value.GetRawText();
    }

    public ChromiumWaitResult WaitForJavaScript(string expression, int timeoutMilliseconds = 30000)
        => WaitUntil(
            () =>
            {
                JsonElement value = Evaluate(expression);
                return value.ValueKind == JsonValueKind.True
                    || (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && number != 0)
                    || (value.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(value.GetString()));
            },
            "JavaScript condition succeeded.",
            "Timed out waiting for JavaScript condition.",
            timeoutMilliseconds);

    public bool Close() => this.Browser.CloseTab(this);

    public override string ToString() => this.Title + " - " + this.Url;

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }
        this.disposed = true;
        if (this.connection is not null)
        {
            this.connection.EventReceived -= OnCdpEvent;
            this.connection.Dispose();
        }
        this.connection = null;
    }

    internal void UpdateDescriptor(ChromiumTabDescriptor value) => this.descriptor = value;

    internal JsonElement Send(string method, object? parameters = null, int timeoutMilliseconds = 30000)
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        return EnsureConnection(timeoutMilliseconds)
            .SendAsync(method, parameters, timeoutMilliseconds)
            .GetAwaiter().GetResult();
    }

    internal JsonElement SendToSession(
        string sessionId,
        string method,
        object? parameters = null,
        int timeoutMilliseconds = 30000)
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        return EnsureConnection(timeoutMilliseconds)
            .SendAsync(method, parameters, timeoutMilliseconds, sessionId)
            .GetAwaiter().GetResult();
    }

    private ChromiumCdpConnection EnsureConnection(int timeoutMilliseconds)
    {
        if (this.connection is not null)
        {
            return this.connection;
        }

        ChromiumCdpConnection created = ChromiumCdpConnection
            .ConnectAsync(new Uri(this.descriptor.WebSocketUrl), timeoutMilliseconds)
            .GetAwaiter().GetResult();
        created.EventReceived += OnCdpEvent;
        if (Interlocked.CompareExchange(ref this.connection, created, null) is ChromiumCdpConnection existing)
        {
            created.EventReceived -= OnCdpEvent;
            created.Dispose();
            return existing;
        }
        try
        {
            _ = created.SendAsync("Network.enable", timeoutMilliseconds: timeoutMilliseconds).GetAwaiter().GetResult();
            lock (this.eventSync)
            {
                this.networkEventsEnabled = true;
                this.lastNetworkActivityUtc = DateTime.UtcNow;
            }
        }
        catch (InvalidOperationException)
        {
        }
        return created;
    }

    internal ChromiumWaitResult WaitUntil(
        Func<bool> condition,
        string successMessage,
        string timeoutMessage,
        int timeoutMilliseconds,
        ChromiumElement? element = null)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        do
        {
            if (condition())
            {
                return new ChromiumWaitResult
                {
                    Succeeded = true,
                    ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
                    Message = successMessage,
                    Element = element
                };
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(100);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);
        return new ChromiumWaitResult
        {
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
            Message = timeoutMessage,
            Element = element
        };
    }

    private ChromiumNavigationResult NavigateHistory(int offset, bool wait, int timeoutMilliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        JsonElement history = Send("Page.getNavigationHistory");
        int currentIndex = history.GetProperty("currentIndex").GetInt32();
        JsonElement.ArrayEnumerator entries = history.GetProperty("entries").EnumerateArray();
        JsonElement[] entryArray = entries.ToArray();
        int targetIndex = currentIndex + offset;
        if (targetIndex < 0 || targetIndex >= entryArray.Length)
        {
            return new ChromiumNavigationResult
            {
                Url = this.Url,
                ErrorText = "No navigation history entry is available.",
                ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds
            };
        }
        int entryId = entryArray[targetIndex].GetProperty("id").GetInt32();
        _ = Send("Page.navigateToHistoryEntry", new { entryId }, timeoutMilliseconds);
        bool succeeded = !wait || WaitForLoad(timeoutMilliseconds).Succeeded;
        RefreshInfo();
        return new ChromiumNavigationResult
        {
            Succeeded = succeeded,
            Url = this.Url,
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds
        };
    }

    private AutomationRect? GetBrowserWindowBounds()
    {
        try
        {
            JsonElement result = this.Browser.Send("Browser.getWindowForTarget", new { targetId = this.TargetId });
            JsonElement bounds = result.GetProperty("bounds");
            if (bounds.TryGetProperty("left", out JsonElement left)
                && bounds.TryGetProperty("top", out JsonElement top)
                && bounds.TryGetProperty("width", out JsonElement width)
                && bounds.TryGetProperty("height", out JsonElement height))
            {
                return new AutomationRect(left.GetInt32(), top.GetInt32(), width.GetInt32(), height.GetInt32());
            }
        }
        catch
        {
        }
        return null;
    }

    private static void WriteBase64File(string filePath, string? base64)
    {
        string fullPath = Path.GetFullPath(filePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllBytes(fullPath, Convert.FromBase64String(base64 ?? ""));
    }
}
