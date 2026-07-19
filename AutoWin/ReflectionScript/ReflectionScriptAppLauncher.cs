using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[PeerAccessibleDyn]
public sealed class ReflectionScriptAppLauncher
{
    private const string AuditAttachmentKey = "AutoWin.ReflectionScript.AppLaunchAudit";
    private const string MaxAuditEntriesAttachmentKey = "AutoWin.ReflectionScript.AppLaunchAudit.MaxEntries";
    private const int DefaultMaxAuditEntries = 100;

    private readonly DynHost host;
    private readonly ReflectionScriptAccessPolicy accessPolicy;

    internal static Func<ProcessStartInfo, Process> ProcessStarter { get; set; } = Process.Start;

    public ReflectionScriptAppLauncher(DynHost host, ReflectionScriptAccessPolicy accessPolicy)
    {
        this.host = host ?? new DynHost(new object(), typeof(object));
        this.accessPolicy = accessPolicy ?? new ReflectionScriptAccessPolicy();
    }

    [PeerAccessibleDyn]
    public int AuditCount
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.AppExplain, nameof(AuditCount));
            return GetAuditEntries().Count;
        }
    }

    [PeerAccessibleDyn]
    public int MaxAuditEntries
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.AppExplain, nameof(MaxAuditEntries));
            return GetMaxAuditEntries();
        }

        set
        {
            Require(ReflectionScriptForeignHelperAccess.AppExplain, nameof(MaxAuditEntries));
            int max = Math.Max(0, value);
            this.host.Attachments[MaxAuditEntriesAttachmentKey] = max;
            TrimAuditEntries(GetAuditEntries(), max);
        }
    }

    [PeerAccessibleDyn]
    public bool CanStart(string appPath)
    {
        return Explain(appPath).Allowed;
    }

    [PeerAccessibleDyn]
    public bool CanStart(string appPath, string arguments)
    {
        return Explain(appPath, arguments).Allowed;
    }

    [PeerAccessibleDyn]
    public ReflectionScriptAppLaunchDecision Explain(string appPath)
    {
        return Explain(appPath, "");
    }

    [PeerAccessibleDyn]
    public ReflectionScriptAppLaunchDecision Explain(string appPath, string arguments)
    {
        Require(ReflectionScriptForeignHelperAccess.AppExplain, nameof(Explain));
        ReflectionScriptAppLaunchDecision decision = this.accessPolicy.GetAppLaunchDecision(this.host, appPath, arguments);
        if (decision.Allowed
            && !this.accessPolicy.CanUseForeignHelper(this.host, ReflectionScriptForeignHelperAccess.AppStart))
        {
            decision.Allowed = false;
            decision.ArgumentsAllowed = false;
            decision.Reason = "Foreign host app launch denied: app start helper access is not allowed.";
            decision.ErrorKind = ReflectionScriptResult.KindAppLaunch;
            decision.ErrorCode = ReflectionScriptResult.CodeAppLaunchDenied;
        }

        AddAuditEntry(ReflectionScriptAppLaunchAuditEntry.FromDecision(this.host, "Explain", decision));
        return decision;
    }

    [PeerAccessibleDyn]
    public ReflectionScriptAppLaunchResult Start(string appPath)
    {
        return Start(appPath, "");
    }

    [PeerAccessibleDyn]
    public ReflectionScriptAppLaunchResult Start(string appPath, string arguments)
    {
        ReflectionScriptAppLaunchDecision decision = this.accessPolicy.GetAppLaunchDecision(this.host, appPath, arguments);
        if (decision.Allowed
            && !this.accessPolicy.CanUseForeignHelper(this.host, ReflectionScriptForeignHelperAccess.AppStart))
        {
            decision.Allowed = false;
            decision.ArgumentsAllowed = false;
            decision.Reason = "Foreign host app launch denied: app start helper access is not allowed.";
        }

        ReflectionScriptAppLaunchResult result = ReflectionScriptAppLaunchResult.FromDecision(decision);
        if (!decision.Allowed)
        {
            result.Started = false;
            result.ErrorMessage = decision.Reason;
            AddAuditEntry(ReflectionScriptAppLaunchAuditEntry.FromResult(this.host, "Start", result));
            return result;
        }

        try
        {
            ProcessStartInfo startInfo = new(decision.AppPath)
            {
                UseShellExecute = true
            };
            if (!string.IsNullOrWhiteSpace(arguments))
            {
                startInfo.Arguments = arguments;
            }

            Process process = ProcessStarter(startInfo);
            result.Started = true;
            if (process is not null)
            {
                try
                {
                    result.ProcessId = process.Id;
                }
                catch
                {
                    result.ProcessId = 0;
                }
            }

            AddAuditEntry(ReflectionScriptAppLaunchAuditEntry.FromResult(this.host, "Start", result));
            return result;
        }
        catch (Exception ex)
        {
            result.Started = false;
            result.ErrorMessage = ex.Message;
            result.ErrorKind = ReflectionScriptResult.KindAppLaunch;
            result.ErrorCode = ReflectionScriptResult.CodeAppLaunchStartError;
            AddAuditEntry(ReflectionScriptAppLaunchAuditEntry.FromResult(this.host, "Start", result));
            return result;
        }
    }

    [PeerAccessibleDyn]
    public ReflectionScriptAppLaunchAuditEntry[] GetAudit()
    {
        Require(ReflectionScriptForeignHelperAccess.AppExplain, nameof(GetAudit));
        return GetAuditEntries().ToArray();
    }

    internal static ReflectionScriptAppLaunchAuditEntry[] GetAuditSnapshot(DynHost host)
    {
        if (host?.Attachments.TryGetValue(AuditAttachmentKey, out object value) == true
            && value is List<ReflectionScriptAppLaunchAuditEntry> entries)
        {
            return entries.ToArray();
        }

        return [];
    }

    [PeerAccessibleDyn]
    public ReflectionScriptAppLaunchAuditEntry GetLatestAudit()
    {
        Require(ReflectionScriptForeignHelperAccess.AppExplain, nameof(GetLatestAudit));
        List<ReflectionScriptAppLaunchAuditEntry> entries = GetAuditEntries();
        return entries.Count == 0 ? null : entries[^1];
    }

    [PeerAccessibleDyn]
    public int ClearAudit()
    {
        Require(ReflectionScriptForeignHelperAccess.AppExplain, nameof(ClearAudit));
        int count = GetAuditEntries().Count;
        this.host.Attachments[AuditAttachmentKey] = new List<ReflectionScriptAppLaunchAuditEntry>();
        return count;
    }

    private List<ReflectionScriptAppLaunchAuditEntry> GetAuditEntries()
    {
        if (this.host.Attachments.TryGetValue(AuditAttachmentKey, out object value)
            && value is List<ReflectionScriptAppLaunchAuditEntry> entries)
        {
            return entries;
        }

        entries = [];
        this.host.Attachments[AuditAttachmentKey] = entries;
        return entries;
    }

    private void AddAuditEntry(ReflectionScriptAppLaunchAuditEntry entry)
    {
        List<ReflectionScriptAppLaunchAuditEntry> entries = GetAuditEntries();
        entries.Add(entry);
        TrimAuditEntries(entries, GetMaxAuditEntries());
    }

    private int GetMaxAuditEntries()
    {
        if (this.host.Attachments.TryGetValue(MaxAuditEntriesAttachmentKey, out object value)
            && value is int max)
        {
            return Math.Max(0, max);
        }

        return DefaultMaxAuditEntries;
    }

    private static void TrimAuditEntries(List<ReflectionScriptAppLaunchAuditEntry> entries, int max)
    {
        if (entries.Count <= max)
        {
            return;
        }

        entries.RemoveRange(0, entries.Count - max);
    }

    private void Require(ReflectionScriptForeignHelperAccess capability, string memberName)
    {
        if (!this.accessPolicy.CanUseForeignHelper(this.host, capability))
        {
            throw new InvalidOperationException("Access denied: host.app." + memberName);
        }
    }
}

public enum ReflectionScriptAppLaunchArgumentMode
{
    AnyArguments,
    NoArguments,
    StartsWith
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptAppLaunchRule
{
    [PeerAccessibleDyn]
    public string AppPath { get; set; } = "";

    [PeerAccessibleDyn]
    public ReflectionScriptAppLaunchArgumentMode ArgumentMode { get; set; } = ReflectionScriptAppLaunchArgumentMode.AnyArguments;

    [PeerAccessibleDyn]
    public string ArgumentPrefix { get; set; } = "";

    [PeerAccessibleDyn]
    public string ArgumentText => this.ArgumentMode == ReflectionScriptAppLaunchArgumentMode.StartsWith
        ? this.ArgumentMode + ": " + this.ArgumentPrefix
        : this.ArgumentMode.ToString();

    public ReflectionScriptAppLaunchArgumentDecision EvaluateArguments(string arguments)
    {
        arguments ??= "";
        return this.ArgumentMode switch
        {
            ReflectionScriptAppLaunchArgumentMode.AnyArguments => ReflectionScriptAppLaunchArgumentDecision.Allow("Any arguments allowed."),
            ReflectionScriptAppLaunchArgumentMode.NoArguments when string.IsNullOrWhiteSpace(arguments) => ReflectionScriptAppLaunchArgumentDecision.Allow("No arguments supplied."),
            ReflectionScriptAppLaunchArgumentMode.NoArguments => ReflectionScriptAppLaunchArgumentDecision.Deny("Foreign host app launch denied: arguments are not allowed for this app rule."),
            ReflectionScriptAppLaunchArgumentMode.StartsWith when arguments.StartsWith(this.ArgumentPrefix ?? "", StringComparison.Ordinal) => ReflectionScriptAppLaunchArgumentDecision.Allow("Arguments matched required prefix."),
            ReflectionScriptAppLaunchArgumentMode.StartsWith => ReflectionScriptAppLaunchArgumentDecision.Deny("Foreign host app launch denied: arguments do not match required prefix."),
            _ => ReflectionScriptAppLaunchArgumentDecision.Deny("Foreign host app launch denied: unsupported argument rule.")
        };
    }
}

public sealed class ReflectionScriptAppLaunchArgumentDecision
{
    public bool Allowed { get; init; }

    public string Reason { get; init; } = "";

    public static ReflectionScriptAppLaunchArgumentDecision Allow(string reason)
    {
        return new ReflectionScriptAppLaunchArgumentDecision
        {
            Allowed = true,
            Reason = reason ?? ""
        };
    }

    public static ReflectionScriptAppLaunchArgumentDecision Deny(string reason)
    {
        return new ReflectionScriptAppLaunchArgumentDecision
        {
            Allowed = false,
            Reason = reason ?? ""
        };
    }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptAppLaunchAuditEntry
{
    [PeerAccessibleDyn]
    public DateTime TimeUtc { get; set; } = DateTime.UtcNow;

    [PeerAccessibleDyn]
    public string Action { get; set; } = "";

    [PeerAccessibleDyn]
    public Guid HostId { get; set; }

    [PeerAccessibleDyn]
    public string HostTypeName { get; set; } = "";

    [PeerAccessibleDyn]
    public bool IsForeignHost { get; set; }

    [PeerAccessibleDyn]
    public string AppPath { get; set; } = "";

    [PeerAccessibleDyn]
    public string AppName { get; set; } = "";

    [PeerAccessibleDyn]
    public string Arguments { get; set; } = "";

    [PeerAccessibleDyn]
    public bool Allowed { get; set; }

    [PeerAccessibleDyn]
    public bool ArgumentsAllowed { get; set; }

    [PeerAccessibleDyn]
    public bool Started { get; set; }

    [PeerAccessibleDyn]
    public string Status { get; set; } = "";

    [PeerAccessibleDyn]
    public string MatchedRule { get; set; } = "";

    [PeerAccessibleDyn]
    public string MatchedArgumentRule { get; set; } = "";

    [PeerAccessibleDyn]
    public string Reason { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorKind { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorCode { get; set; } = "";

    [PeerAccessibleDyn]
    public int ProcessId { get; set; }

    public static ReflectionScriptAppLaunchAuditEntry FromDecision(
        DynHost host,
        string action,
        ReflectionScriptAppLaunchDecision decision)
    {
        decision ??= new ReflectionScriptAppLaunchDecision
        {
            Allowed = false,
            Reason = "App launch decision is missing."
        };

        return new ReflectionScriptAppLaunchAuditEntry
        {
            Action = action ?? "",
            HostId = host?.HostId ?? Guid.Empty,
            HostTypeName = host?.DataType?.FullName ?? "",
            IsForeignHost = decision.IsForeignHost,
            AppPath = decision.AppPath,
            AppName = decision.AppName,
            Arguments = decision.Arguments,
            Allowed = decision.Allowed,
            ArgumentsAllowed = decision.ArgumentsAllowed,
            Started = false,
            Status = decision.Status,
            MatchedRule = decision.MatchedRule,
            MatchedArgumentRule = decision.MatchedArgumentRule,
            Reason = decision.Reason,
            ErrorKind = decision.ErrorKind,
            ErrorCode = decision.ErrorCode
        };
    }

    public static ReflectionScriptAppLaunchAuditEntry FromResult(
        DynHost host,
        string action,
        ReflectionScriptAppLaunchResult result)
    {
        result ??= new ReflectionScriptAppLaunchResult
        {
            Allowed = false,
            ErrorMessage = "App launch result is missing."
        };

        return new ReflectionScriptAppLaunchAuditEntry
        {
            Action = action ?? "",
            HostId = host?.HostId ?? Guid.Empty,
            HostTypeName = host?.DataType?.FullName ?? "",
            IsForeignHost = result.IsForeignHost,
            AppPath = result.AppPath,
            AppName = result.AppName,
            Arguments = result.Arguments,
            Allowed = result.Allowed,
            ArgumentsAllowed = result.ArgumentsAllowed,
            Started = result.Started,
            Status = result.Status,
            MatchedRule = result.MatchedRule,
            MatchedArgumentRule = result.MatchedArgumentRule,
            Reason = result.Reason,
            ErrorMessage = result.ErrorMessage,
            ErrorKind = result.ErrorKind,
            ErrorCode = result.ErrorCode,
            ProcessId = result.ProcessId
        };
    }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptAppLaunchDecision
{
    [PeerAccessibleDyn]
    public bool Allowed { get; set; }

    [PeerAccessibleDyn]
    public bool IsForeignHost { get; set; }

    [PeerAccessibleDyn]
    public bool ArgumentsAllowed { get; set; }

    [PeerAccessibleDyn]
    public string Status => this.Allowed ? "allowed" : "denied";

    [PeerAccessibleDyn]
    public string AppPath { get; set; } = "";

    [PeerAccessibleDyn]
    public string AppName { get; set; } = "";

    [PeerAccessibleDyn]
    public string Arguments { get; set; } = "";

    [PeerAccessibleDyn]
    public string MatchedRule { get; set; } = "";

    [PeerAccessibleDyn]
    public string MatchedArgumentRule { get; set; } = "";

    [PeerAccessibleDyn]
    public string ArgumentMode { get; set; } = "";

    [PeerAccessibleDyn]
    public string ArgumentPrefix { get; set; } = "";

    [PeerAccessibleDyn]
    public string Reason { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorKind { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorCode { get; set; } = "";
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptAppLaunchResult
{
    [PeerAccessibleDyn]
    public bool Allowed { get; set; }

    [PeerAccessibleDyn]
    public bool Started { get; set; }

    [PeerAccessibleDyn]
    public bool IsForeignHost { get; set; }

    [PeerAccessibleDyn]
    public bool ArgumentsAllowed { get; set; }

    [PeerAccessibleDyn]
    public string Status => this.Started
        ? "started"
        : this.Allowed
            ? "failed"
            : "denied";

    [PeerAccessibleDyn]
    public string AppPath { get; set; } = "";

    [PeerAccessibleDyn]
    public string AppName { get; set; } = "";

    [PeerAccessibleDyn]
    public string Arguments { get; set; } = "";

    [PeerAccessibleDyn]
    public string MatchedRule { get; set; } = "";

    [PeerAccessibleDyn]
    public string MatchedArgumentRule { get; set; } = "";

    [PeerAccessibleDyn]
    public string ArgumentMode { get; set; } = "";

    [PeerAccessibleDyn]
    public string ArgumentPrefix { get; set; } = "";

    [PeerAccessibleDyn]
    public string Reason { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorKind { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorCode { get; set; } = "";

    [PeerAccessibleDyn]
    public int ProcessId { get; set; }

    public static ReflectionScriptAppLaunchResult FromDecision(ReflectionScriptAppLaunchDecision decision)
    {
        decision ??= new ReflectionScriptAppLaunchDecision
        {
            Allowed = false,
            Reason = "App launch decision is missing."
        };

        return new ReflectionScriptAppLaunchResult
        {
            Allowed = decision.Allowed,
            IsForeignHost = decision.IsForeignHost,
            ArgumentsAllowed = decision.ArgumentsAllowed,
            AppPath = decision.AppPath,
            AppName = decision.AppName,
            Arguments = decision.Arguments,
            MatchedRule = decision.MatchedRule,
            MatchedArgumentRule = decision.MatchedArgumentRule,
            ArgumentMode = decision.ArgumentMode,
            ArgumentPrefix = decision.ArgumentPrefix,
            Reason = decision.Reason,
            ErrorKind = decision.ErrorKind,
            ErrorCode = decision.ErrorCode
        };
    }
}
