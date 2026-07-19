namespace WinAutomator.Api;

using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net;
using System.Text.Json;
using WinAutomator.Recording;

public sealed class ChromiumBrowser : IDisposable
{
    private static readonly HttpClient Http = new();
    private readonly ChromiumCdpConnection connection;
    private readonly Dictionary<string, ChromiumTab> tabs = new(StringComparer.Ordinal);
    private readonly Process? ownedProcess;
    private bool disposed;
    private string? activeTargetId;
    private string? downloadDirectory;

    private ChromiumBrowser(
        ChromiumCdpConnection connection,
        ChromiumBrowserKind kind,
        string host,
        int port,
        Process? ownedProcess,
        string? profilePath,
        string? executablePath)
    {
        this.connection = connection;
        this.Kind = kind;
        this.Host = host;
        this.Port = port;
        this.ownedProcess = ownedProcess;
        this.ProfilePath = profilePath;
        this.ExecutablePath = executablePath;
    }

    public ChromiumBrowserKind Kind { get; }

    public string Host { get; }

    public int Port { get; }

    public int ProcessId => this.ownedProcess?.HasExited == false ? this.ownedProcess.Id : 0;

    public string? ProfilePath { get; }

    public string? ExecutablePath { get; }

    public bool IsConnected => !this.disposed && this.connection.IsConnected;

    internal ChromiumCdpConnection Connection => this.connection;

    internal static ChromiumBrowser Connect(
        string host,
        int port,
        int timeoutMilliseconds,
        ChromiumBrowserKind? expectedKind = null,
        Process? ownedProcess = null,
        string? profilePath = null,
        string? executablePath = null)
    {
        Uri versionUri = new("http://" + host + ":" + port + "/json/version");
        using CancellationTokenSource timeout = new(Math.Max(1, timeoutMilliseconds));
        string json = Http.GetStringAsync(versionUri, timeout.Token).GetAwaiter().GetResult();
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        string browserName = root.TryGetProperty("Browser", out JsonElement browserElement)
            ? browserElement.GetString() ?? ""
            : "";
        ChromiumBrowserKind kind = expectedKind
            ?? (browserName.Contains("Edg", StringComparison.OrdinalIgnoreCase)
                ? ChromiumBrowserKind.Edge
                : ChromiumBrowserKind.Chrome);
        string webSocketUrl = root.GetProperty("webSocketDebuggerUrl").GetString()
            ?? throw new InvalidOperationException("The DevTools endpoint did not provide a browser WebSocket URL.");
        ChromiumCdpConnection connection = ChromiumCdpConnection
            .ConnectAsync(new Uri(webSocketUrl), timeoutMilliseconds)
            .GetAwaiter().GetResult();
        return new ChromiumBrowser(connection, kind, host, port, ownedProcess, profilePath, executablePath);
    }

    public IReadOnlyList<ChromiumTab> GetTabs()
    {
        ThrowIfDisposed();
        string json = Http.GetStringAsync(new Uri("http://" + this.Host + ":" + this.Port + "/json/list"))
            .GetAwaiter().GetResult();
        using JsonDocument document = JsonDocument.Parse(json);
        HashSet<string> present = [];
        List<ChromiumTab> result = [];
        foreach (JsonElement item in document.RootElement.EnumerateArray())
        {
            if (!string.Equals(item.GetProperty("type").GetString(), "page", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ChromiumTabDescriptor descriptor = new(
                item.GetProperty("id").GetString() ?? "",
                item.TryGetProperty("title", out JsonElement title) ? NormalizeTabTitle(title.GetString()) : "",
                item.TryGetProperty("url", out JsonElement url) ? url.GetString() ?? "" : "",
                item.TryGetProperty("webSocketDebuggerUrl", out JsonElement socket) ? socket.GetString() ?? "" : "");
            if (string.IsNullOrWhiteSpace(descriptor.TargetId) || string.IsNullOrWhiteSpace(descriptor.WebSocketUrl))
            {
                continue;
            }

            present.Add(descriptor.TargetId);
            if (!this.tabs.TryGetValue(descriptor.TargetId, out ChromiumTab? tab))
            {
                tab = new ChromiumTab(this, descriptor);
                this.tabs[descriptor.TargetId] = tab;
            }
            else
            {
                tab.UpdateDescriptor(descriptor);
            }
            result.Add(tab);
        }

        foreach (string removed in this.tabs.Keys.Where(id => !present.Contains(id)).ToList())
        {
            this.tabs[removed].Dispose();
            this.tabs.Remove(removed);
        }
        return result;
    }

    public ChromiumTab NewTab(string url = "about:blank", bool activate = true, int timeoutMilliseconds = 10000)
    {
        JsonElement result = Send("Target.createTarget", new { url = string.IsNullOrWhiteSpace(url) ? "about:blank" : url.Trim() }, timeoutMilliseconds);
        string targetId = result.GetProperty("targetId").GetString() ?? "";
        ChromiumTab tab = WaitForTab(targetId, timeoutMilliseconds);
        if (activate)
        {
            ActivateTab(tab);
        }
        return tab;
    }

    public ChromiumNewTabWaiter ExpectNewTab()
        => new(this, GetTabs().Select(tab => tab.TargetId));

    public ChromiumTab? WaitForNewTab(int timeoutMilliseconds = 30000)
    {
        HashSet<string> known = this.tabs.Keys.ToHashSet(StringComparer.Ordinal);
        return WaitForNewTabAfter(known, timeoutMilliseconds);
    }

    public ChromiumTab? FindTab(
        string? title = null,
        TextMatchMode titleMatch = TextMatchMode.Partial,
        string? url = null,
        TextMatchMode urlMatch = TextMatchMode.Partial,
        int timeoutMilliseconds = 0)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeoutMilliseconds));
        do
        {
            ChromiumTab? match = GetTabs().FirstOrDefault(tab =>
                (string.IsNullOrWhiteSpace(title)
                    || WindowSelectorMatcher.TextMatches(tab.Title, title, titleMatch))
                && (string.IsNullOrWhiteSpace(url)
                    || WindowSelectorMatcher.TextMatches(tab.Url, url, urlMatch)));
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
        while (DateTime.UtcNow < deadline);
        return null;
    }

    internal static string NormalizeTabTitle(string? title)
        => WebUtility.HtmlDecode(title ?? "");

    public ChromiumTab? FindTabByUrl(
        string url,
        TextMatchMode match = TextMatchMode.Partial,
        int timeoutMilliseconds = 0)
        => FindTab(
            url: url,
            urlMatch: match,
            timeoutMilliseconds: timeoutMilliseconds);

    public ChromiumTab? FindTabByTitle(
        string title,
        TextMatchMode match = TextMatchMode.Partial,
        int timeoutMilliseconds = 0)
        => FindTab(
            title: title,
            titleMatch: match,
            timeoutMilliseconds: timeoutMilliseconds);

    public ChromiumTab? GetActiveTab()
    {
        return GetActiveTabs().FirstOrDefault();
    }

    public IReadOnlyList<ChromiumTab> GetActiveTabs()
    {
        IReadOnlyList<ChromiumTab> current = GetTabs();
        List<ChromiumTab> visible = [];
        foreach (ChromiumTab tab in current)
        {
            try
            {
                if (string.Equals(tab.EvaluateString("document.visibilityState"), "visible", StringComparison.OrdinalIgnoreCase))
                {
                    visible.Add(tab);
                }
            }
            catch (Exception)
            {
            }
        }

        if (visible.Count > 0)
        {
            ChromiumTab? trackedVisible = visible.FirstOrDefault(tab => tab.TargetId == this.activeTargetId);
            if (trackedVisible is not null)
            {
                visible.Remove(trackedVisible);
                visible.Insert(0, trackedVisible);
            }
            else
            {
                this.activeTargetId = visible[0].TargetId;
            }
            return visible;
        }

        ChromiumTab? fallback = current.FirstOrDefault(tab => tab.TargetId == this.activeTargetId)
            ?? current.FirstOrDefault();
        return fallback is null ? [] : [fallback];
    }

    public void ActivateTab(ChromiumTab tab)
    {
        ValidateTab(tab);
        _ = Send("Target.activateTarget", new { targetId = tab.TargetId });
        this.activeTargetId = tab.TargetId;
    }

    public bool CloseTab(ChromiumTab tab)
    {
        ValidateTab(tab);
        JsonElement result = Send("Target.closeTarget", new { targetId = tab.TargetId });
        bool success = !result.TryGetProperty("success", out JsonElement successElement) || successElement.GetBoolean();
        if (success && this.tabs.Remove(tab.TargetId))
        {
            tab.Dispose();
        }
        return success;
    }

    public void SetDownloadDirectory(string directory)
    {
        string fullPath = Path.GetFullPath(directory);
        Directory.CreateDirectory(fullPath);
        _ = Send("Browser.setDownloadBehavior", new
        {
            behavior = "allow",
            downloadPath = fullPath,
            eventsEnabled = true
        });
        this.downloadDirectory = fullPath;
    }

    public ChromiumDownloadResult WaitForDownload(
        string? fileName = null,
        TextMatchMode match = TextMatchMode.Partial,
        int timeoutMilliseconds = 60000)
    {
        if (string.IsNullOrWhiteSpace(this.downloadDirectory))
        {
            throw new InvalidOperationException("SetDownloadDirectory must be called before WaitForDownload.");
        }

        Stopwatch stopwatch = Stopwatch.StartNew();
        DateTime started = DateTime.UtcNow.AddSeconds(-1);
        do
        {
            FileInfo? file = new DirectoryInfo(this.downloadDirectory)
                .EnumerateFiles()
                .Where(candidate => !candidate.Name.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase))
                .Where(candidate => candidate.LastWriteTimeUtc >= started)
                .Where(candidate => WindowSelectorMatcher.TextMatches(candidate.Name, fileName ?? "", match))
                .OrderByDescending(candidate => candidate.LastWriteTimeUtc)
                .FirstOrDefault();
            if (file is not null)
            {
                return new ChromiumDownloadResult
                {
                    Succeeded = true,
                    FilePath = file.FullName,
                    ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
                    Message = "Downloaded " + file.Name + "."
                };
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(100);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);

        return new ChromiumDownloadResult
        {
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
            Message = "Timed out waiting for a download."
        };
    }

    public FileTarget WaitForDownloadFile(
        string? fileName = null,
        TextMatchMode match = TextMatchMode.Partial,
        int timeoutMilliseconds = 60000,
        int stableMilliseconds = 500,
        int stableTimeoutMilliseconds = 10000)
    {
        ChromiumDownloadResult download = WaitForDownload(fileName, match, timeoutMilliseconds);
        FileTarget file = download.File
            ?? throw new TimeoutException(download.Message);
        FileWaitResult stable = file.WaitForStable(stableMilliseconds, stableTimeoutMilliseconds);
        if (!stable.Succeeded)
        {
            throw new IOException(stable.Message);
        }
        return file;
    }

    public void Disconnect() => Dispose();

    public void Close()
    {
        ThrowIfDisposed();
        if (this.ownedProcess is null)
        {
            throw new InvalidOperationException("This browser was attached, not started by WinAutomator. Use Disconnect instead.");
        }
        try
        {
            _ = Send("Browser.close", timeoutMilliseconds: 3000);
        }
        catch
        {
        }
        try
        {
            if (!this.ownedProcess.WaitForExit(3000))
            {
                this.ownedProcess.Kill(entireProcessTree: true);
                _ = this.ownedProcess.WaitForExit(3000);
            }
        }
        catch (InvalidOperationException)
        {
        }
        Dispose();
    }

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }
        this.disposed = true;
        foreach (ChromiumTab tab in this.tabs.Values)
        {
            tab.Dispose();
        }
        this.tabs.Clear();
        this.connection.Dispose();
        this.ownedProcess?.Dispose();
    }

    internal JsonElement Send(string method, object? parameters = null, int timeoutMilliseconds = 30000)
        => this.connection.SendAsync(method, parameters, timeoutMilliseconds).GetAwaiter().GetResult();

    internal ChromiumTab? WaitForNewTabAfter(
        IReadOnlySet<string> existingTargetIds,
        int timeoutMilliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        do
        {
            ChromiumTab? tab = GetTabs().FirstOrDefault(candidate => !existingTargetIds.Contains(candidate.TargetId));
            if (tab is not null)
            {
                return tab;
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(50);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);
        return null;
    }

    private ChromiumTab WaitForTab(string targetId, int timeoutMilliseconds)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(1, timeoutMilliseconds));
        do
        {
            ChromiumTab? tab = GetTabs().FirstOrDefault(candidate => candidate.TargetId == targetId);
            if (tab is not null)
            {
                return tab;
            }
            AutoWin.AW.Sleep(50);
        }
        while (DateTime.UtcNow < deadline);
        throw new TimeoutException("Timed out waiting for Chromium tab " + targetId + ".");
    }

    private void ValidateTab(ChromiumTab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (!ReferenceEquals(tab.Browser, this))
        {
            throw new ArgumentException("The tab belongs to another browser session.", nameof(tab));
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(this.disposed, this);
}

internal sealed record ChromiumTabDescriptor(string TargetId, string Title, string Url, string WebSocketUrl);
