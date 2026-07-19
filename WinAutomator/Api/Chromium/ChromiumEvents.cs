namespace WinAutomator.Api;

using System.Diagnostics;
using System.Text.Json;
using WinAutomator.Recording;

public enum ChromiumDialogType
{
    Alert,
    Confirm,
    Prompt,
    BeforeUnload,
    Other
}

public sealed class ChromiumJavaScriptDialog
{
    private readonly ChromiumTab tab;
    private readonly string? sessionId;
    private bool handled;

    internal ChromiumJavaScriptDialog(
        ChromiumTab tab,
        long sequence,
        string message,
        string type,
        string defaultPrompt,
        string? sessionId)
    {
        this.tab = tab;
        this.Sequence = sequence;
        this.Message = message;
        this.Type = ParseType(type);
        this.DefaultPrompt = defaultPrompt;
        this.sessionId = sessionId;
    }

    public long Sequence { get; }

    public string Message { get; }

    public ChromiumDialogType Type { get; }

    public string DefaultPrompt { get; }

    public bool IsHandled => this.handled;

    public void Accept(string? promptText = null)
    {
        Handle(accept: true, promptText);
    }

    public void Dismiss()
    {
        Handle(accept: false, null);
    }

    public override string ToString() => this.Type + ": " + this.Message;

    private void Handle(bool accept, string? promptText)
    {
        if (this.handled)
        {
            throw new InvalidOperationException("The JavaScript dialog has already been handled.");
        }
        object parameters = new { accept, promptText };
        _ = string.IsNullOrWhiteSpace(this.sessionId)
            ? this.tab.Send("Page.handleJavaScriptDialog", parameters)
            : this.tab.SendToSession(this.sessionId, "Page.handleJavaScriptDialog", parameters);
        this.handled = true;
    }

    private static ChromiumDialogType ParseType(string type)
        => type.ToLowerInvariant() switch
        {
            "alert" => ChromiumDialogType.Alert,
            "confirm" => ChromiumDialogType.Confirm,
            "prompt" => ChromiumDialogType.Prompt,
            "beforeunload" => ChromiumDialogType.BeforeUnload,
            _ => ChromiumDialogType.Other
        };
}

public sealed class ChromiumDialogWaiter
{
    private readonly ChromiumTab tab;
    private readonly long afterSequence;

    internal ChromiumDialogWaiter(ChromiumTab tab, long afterSequence)
    {
        this.tab = tab;
        this.afterSequence = afterSequence;
    }

    public ChromiumJavaScriptDialog? Wait(int timeoutMilliseconds = 30000)
        => this.tab.WaitForDialogAfter(this.afterSequence, timeoutMilliseconds);
}

public sealed class ChromiumNewTabWaiter
{
    private readonly ChromiumBrowser browser;
    private readonly HashSet<string> existingTargetIds;

    internal ChromiumNewTabWaiter(ChromiumBrowser browser, IEnumerable<string> existingTargetIds)
    {
        this.browser = browser;
        this.existingTargetIds = existingTargetIds.ToHashSet(StringComparer.Ordinal);
    }

    public ChromiumTab? Wait(int timeoutMilliseconds = 30000)
        => this.browser.WaitForNewTabAfter(this.existingTargetIds, timeoutMilliseconds);
}

public sealed partial class ChromiumTab
{
    private readonly object eventSync = new();
    private readonly List<ChromiumJavaScriptDialog> dialogs = [];
    private readonly HashSet<string> inFlightRequests = new(StringComparer.Ordinal);
    private readonly List<ChromiumPendingDialogHandler> pendingDialogHandlers = [];
    private long dialogSequence;
    private bool pageEventsEnabled;
    private bool networkEventsEnabled;
    private DateTime lastNetworkActivityUtc = DateTime.UtcNow;

    public ChromiumDialogWaiter ExpectDialog()
    {
        EnsurePageEvents();
        lock (this.eventSync)
        {
            return new ChromiumDialogWaiter(this, this.dialogSequence);
        }
    }

    public ChromiumDialogWaiter HandleNextDialog(
        bool accept = true,
        string? promptText = null)
    {
        EnsurePageEvents();
        lock (this.eventSync)
        {
            long sequence = this.dialogSequence;
            this.pendingDialogHandlers.Add(new ChromiumPendingDialogHandler(sequence, accept, promptText));
            return new ChromiumDialogWaiter(this, sequence);
        }
    }

    public ChromiumJavaScriptDialog? WaitForDialog(int timeoutMilliseconds = 30000)
    {
        EnsurePageEvents();
        long sequence;
        lock (this.eventSync)
        {
            ChromiumJavaScriptDialog? open = this.dialogs.LastOrDefault(dialog => !dialog.IsHandled);
            if (open is not null)
            {
                return open;
            }
            sequence = this.dialogSequence;
        }
        return WaitForDialogAfter(sequence, timeoutMilliseconds);
    }

    public bool AcceptDialog(string? promptText = null, int timeoutMilliseconds = 30000)
    {
        ChromiumJavaScriptDialog? dialog = WaitForDialog(timeoutMilliseconds);
        if (dialog is null)
        {
            return false;
        }
        dialog.Accept(promptText);
        return true;
    }

    public bool DismissDialog(int timeoutMilliseconds = 30000)
    {
        ChromiumJavaScriptDialog? dialog = WaitForDialog(timeoutMilliseconds);
        if (dialog is null)
        {
            return false;
        }
        dialog.Dismiss();
        return true;
    }

    public ChromiumWaitResult WaitForNetworkIdle(
        int idleMilliseconds = 500,
        int timeoutMilliseconds = 30000)
    {
        int idle = Math.Max(0, idleMilliseconds);
        EnsureNetworkEvents();
        Stopwatch stopwatch = Stopwatch.StartNew();
        do
        {
            bool settled;
            lock (this.eventSync)
            {
                settled = this.inFlightRequests.Count == 0
                    && (DateTime.UtcNow - this.lastNetworkActivityUtc).TotalMilliseconds >= idle;
            }
            if (settled)
            {
                return new ChromiumWaitResult
                {
                    Succeeded = true,
                    ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
                    Message = "Network was idle for " + idle + " ms."
                };
            }
            if (timeoutMilliseconds <= 0)
            {
                break;
            }
            AutoWin.AW.Sleep(50);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds);

        return new ChromiumWaitResult
        {
            ElapsedMilliseconds = (int)stopwatch.ElapsedMilliseconds,
            Message = "Timed out waiting for network idle."
        };
    }

    internal ChromiumJavaScriptDialog? WaitForDialogAfter(long sequence, int timeoutMilliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        do
        {
            lock (this.eventSync)
            {
                ChromiumJavaScriptDialog? dialog = this.dialogs.FirstOrDefault(candidate => candidate.Sequence > sequence);
                if (dialog is not null)
                {
                    return dialog;
                }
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

    private void EnsurePageEvents()
    {
        if (this.pageEventsEnabled)
        {
            return;
        }
        _ = Send("Page.enable");
        this.pageEventsEnabled = true;
    }

    private void EnsureNetworkEvents()
    {
        if (this.networkEventsEnabled)
        {
            return;
        }
        _ = Send("Network.enable");
        lock (this.eventSync)
        {
            this.lastNetworkActivityUtc = DateTime.UtcNow;
        }
        this.networkEventsEnabled = true;
    }

    private void OnCdpEvent(string method, JsonElement parameters, string? sessionId)
    {
        if (method == "Page.javascriptDialogOpening")
        {
            ChromiumJavaScriptDialog dialog;
            ChromiumPendingDialogHandler? handler;
            lock (this.eventSync)
            {
                this.dialogSequence++;
                dialog = new ChromiumJavaScriptDialog(
                    this,
                    this.dialogSequence,
                    parameters.TryGetProperty("message", out JsonElement message) ? message.GetString() ?? "" : "",
                    parameters.TryGetProperty("type", out JsonElement type) ? type.GetString() ?? "" : "",
                    parameters.TryGetProperty("defaultPrompt", out JsonElement prompt) ? prompt.GetString() ?? "" : "",
                    sessionId);
                this.dialogs.Add(dialog);
                handler = this.pendingDialogHandlers.FirstOrDefault(candidate => candidate.AfterSequence < dialog.Sequence);
                if (handler is not null)
                {
                    this.pendingDialogHandlers.Remove(handler);
                }
                if (this.dialogs.Count > 20)
                {
                    this.dialogs.RemoveRange(0, this.dialogs.Count - 20);
                }
            }
            if (handler is not null)
            {
                _ = Task.Run(() =>
                {
                    try
                    {
                        if (handler.Accept)
                        {
                            dialog.Accept(handler.PromptText);
                        }
                        else
                        {
                            dialog.Dismiss();
                        }
                    }
                    catch (Exception)
                    {
                    }
                });
            }
            return;
        }

        if (method == "Network.requestWillBeSent")
        {
            string requestId = parameters.TryGetProperty("requestId", out JsonElement id) ? id.GetString() ?? "" : "";
            string type = parameters.TryGetProperty("type", out JsonElement resourceType) ? resourceType.GetString() ?? "" : "";
            if (!string.IsNullOrWhiteSpace(requestId)
                && !type.Equals("WebSocket", StringComparison.OrdinalIgnoreCase)
                && !type.Equals("EventSource", StringComparison.OrdinalIgnoreCase))
            {
                lock (this.eventSync)
                {
                    this.inFlightRequests.Add((sessionId ?? "") + ":" + requestId);
                    this.lastNetworkActivityUtc = DateTime.UtcNow;
                }
            }
            return;
        }

        if (method is "Network.loadingFinished" or "Network.loadingFailed")
        {
            string requestId = parameters.TryGetProperty("requestId", out JsonElement id) ? id.GetString() ?? "" : "";
            lock (this.eventSync)
            {
                this.inFlightRequests.Remove((sessionId ?? "") + ":" + requestId);
                this.lastNetworkActivityUtc = DateTime.UtcNow;
            }
        }

        HandleFrameTargetEvent(method, parameters, sessionId);
    }

    partial void HandleFrameTargetEvent(string method, JsonElement parameters, string? parentSessionId);
}

internal sealed record ChromiumPendingDialogHandler(long AfterSequence, bool Accept, string? PromptText);
