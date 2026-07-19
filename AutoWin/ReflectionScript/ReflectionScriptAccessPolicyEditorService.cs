using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public enum ReflectionScriptAccessPolicyPreset
{
    MakeLocal,
    MakeForeignStrict,
    ApproveDisplayedDataRead,
    ApproveDisplayedDataReadWrite,
    ApproveDataMethods,
    ApprovePeerExtensionMembers,
    ApproveCurrentHostAssembly,
    RequireSafeReflectionScriptEm,
    AllowUnverifiedExtensionMemberImport,
    MakeForeignEmExchangeStrict
}

public enum ReflectionScriptAccessPolicyDynRuleScope
{
    DataMember,
    ExtensionMember
}

public sealed class ReflectionScriptAccessPolicyEditorService
{
    private static readonly HashSet<string> RiskyAnyArgumentAppNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "bash.exe",
        "bitsadmin.exe",
        "certutil.exe",
        "cmd.exe",
        "cscript.exe",
        "mshta.exe",
        "powershell.exe",
        "pwsh.exe",
        "python.exe",
        "pythonw.exe",
        "regsvr32.exe",
        "rundll32.exe",
        "schtasks.exe",
        "wscript.exe",
        "wsl.exe"
    };

    public string Apply(DynHost host, ReflectionScriptContext context, ReflectionScriptAccessPolicyPreset preset)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);

        switch (preset)
        {
            case ReflectionScriptAccessPolicyPreset.MakeLocal:
                AttachPolicy(host, context, new ReflectionScriptAccessPolicy(), isForeign: false);
                return "Applied policy preset: local.";
            case ReflectionScriptAccessPolicyPreset.MakeForeignStrict:
                AttachPolicy(host, context, ReflectionScriptExecutionRequestFactory.CreateForeignAccessPolicy(), isForeign: true);
                return "Applied policy preset: foreign strict.";
            case ReflectionScriptAccessPolicyPreset.MakeForeignEmExchangeStrict:
                AttachPolicy(host, context, ReflectionScriptExecutionRequestFactory.CreateForeignExtensionMemberExchangeAccessPolicy(), isForeign: true);
                return "Applied policy preset: foreign EM exchange strict.";
            case ReflectionScriptAccessPolicyPreset.ApproveDisplayedDataRead:
                return "Approved displayed data read members: " + ApproveDisplayedData(host, context.AccessPolicy, includeWrite: false) + ".";
            case ReflectionScriptAccessPolicyPreset.ApproveDisplayedDataReadWrite:
                return "Approved displayed data read/write members: " + ApproveDisplayedData(host, context.AccessPolicy, includeWrite: true) + ".";
            case ReflectionScriptAccessPolicyPreset.ApproveDataMethods:
                return "Approved data methods: " + ApproveDataMethods(host, context.AccessPolicy) + ".";
            case ReflectionScriptAccessPolicyPreset.ApprovePeerExtensionMembers:
                return "Approved peer extension members: " + ApprovePeerExtensionMembers(host, context.AccessPolicy) + ".";
            case ReflectionScriptAccessPolicyPreset.ApproveCurrentHostAssembly:
                Type type = host.DataType ?? host.DefType ?? typeof(object);
                context.AccessPolicy.ApproveAssembly(type.Assembly);
                ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
                return "Approved host assembly: " + type.Assembly.GetName().Name + ".";
            case ReflectionScriptAccessPolicyPreset.RequireSafeReflectionScriptEm:
                context.AccessPolicy.RequireSafeReflectionScriptForForeignExtensionMembers = true;
                ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
                return "Enabled safe ReflectionScript EM enforcement for foreign hosts.";
            case ReflectionScriptAccessPolicyPreset.AllowUnverifiedExtensionMemberImport:
                context.AccessPolicy.RequireSafeReflectionScriptForForeignExtensionMembers = false;
                ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
                return "Disabled safe ReflectionScript EM enforcement.";
            default:
                throw new InvalidOperationException("Unsupported policy preset: " + preset);
        }
    }

    public string AllowDynRule(
        DynHost host,
        ReflectionScriptContext context,
        ReflectionScriptAccessPolicyDynRuleScope scope,
        string memberName,
        ReflectionScriptAccessCapability capabilities)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);
        memberName = NormalizeMemberName(memberName);
        if (scope != ReflectionScriptAccessPolicyDynRuleScope.ExtensionMember
            && capabilities.HasFlag(ReflectionScriptAccessCapability.PeerShare))
        {
            throw new InvalidOperationException("PeerShare can only be allowed for extension members.");
        }

        string ruleId = GetDynRuleId(host, scope, memberName);
        if (scope == ReflectionScriptAccessPolicyDynRuleScope.ExtensionMember)
        {
            context.AccessPolicy.AllowDynExtensionRule(ruleId, capabilities);
        }
        else
        {
            context.AccessPolicy.AllowDynRule(ruleId, capabilities);
        }

        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
        return "Allowed " + FormatCapabilities(capabilities) + " for " + memberName + ".";
    }

    public string RemoveDynRule(
        DynHost host,
        ReflectionScriptContext context,
        ReflectionScriptAccessPolicyDynRuleScope scope,
        string memberName)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);
        memberName = NormalizeMemberName(memberName);

        string ruleId = GetDynRuleId(host, scope, memberName);
        bool removed = scope == ReflectionScriptAccessPolicyDynRuleScope.ExtensionMember
            ? context.AccessPolicy.RemoveDynExtensionRule(ruleId)
            : context.AccessPolicy.RemoveDynRule(ruleId);

        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
        return removed ? "Removed explicit rule for " + memberName + "." : "No explicit rule found for " + memberName + ".";
    }

    public string AllowAppLaunchRule(DynHost host, ReflectionScriptContext context, string appPathOrName)
    {
        return AllowAppLaunchRule(
            host,
            context,
            appPathOrName,
            ReflectionScriptAppLaunchArgumentMode.AnyArguments,
            "");
    }

    public string AllowAppLaunchRule(
        DynHost host,
        ReflectionScriptContext context,
        string appPathOrName,
        ReflectionScriptAppLaunchArgumentMode argumentMode,
        string argumentPrefix)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);

        context.AccessPolicy.AllowAppLaunch(appPathOrName, argumentMode, argumentPrefix);
        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
        return "Allowed app launch: " + appPathOrName.Trim() + " (" + FormatArgumentRule(argumentMode, argumentPrefix) + ").";
    }

    public string RemoveAppLaunchRule(DynHost host, ReflectionScriptContext context, string appPathOrName)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);

        bool removed = context.AccessPolicy.RemoveAppLaunchRule(appPathOrName);
        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
        return removed ? "Removed app launch rule: " + appPathOrName.Trim() + "." : "No app launch rule found for " + appPathOrName.Trim() + ".";
    }

    public ReflectionScriptAppLaunchDecision TestAppLaunchRule(DynHost host, ReflectionScriptContext context, string appPathOrName)
    {
        return TestAppLaunchRule(host, context, appPathOrName, "");
    }

    public ReflectionScriptAppLaunchDecision TestAppLaunchRule(
        DynHost host,
        ReflectionScriptContext context,
        string appPathOrName,
        string arguments)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);
        return context.AccessPolicy.GetAppLaunchDecision(host, appPathOrName, arguments);
    }

    public bool IsRiskyAnyArgumentsApp(string appPathOrName)
    {
        string appName = GetAppName(appPathOrName);
        return !string.IsNullOrWhiteSpace(appName)
            && RiskyAnyArgumentAppNames.Contains(appName);
    }

    public string BuildRiskyAnyArgumentsWarning(string appPathOrName)
    {
        string appName = GetAppName(appPathOrName);
        return appName + " can execute broad commands through arguments. Allowing Any Args means a foreign script can pass any argument string to it. Prefer No Args or Args Start unless this is intentional.";
    }

    public string FormatAppLaunchDecision(ReflectionScriptAppLaunchDecision decision)
    {
        decision ??= new ReflectionScriptAppLaunchDecision
        {
            Allowed = false,
            Reason = "No app launch decision was returned."
        };

        string identity = string.IsNullOrWhiteSpace(decision.MatchedRule)
            ? "identity denied"
            : "identity matched '" + decision.MatchedRule + "'";
        string arguments = string.IsNullOrWhiteSpace(decision.MatchedRule)
            ? "arguments not checked"
            : decision.ArgumentsAllowed
                ? "arguments allowed" + (string.IsNullOrWhiteSpace(decision.MatchedArgumentRule) ? "" : " by '" + decision.MatchedArgumentRule + "'")
                : "arguments denied" + (string.IsNullOrWhiteSpace(decision.MatchedArgumentRule) ? "" : " by '" + decision.MatchedArgumentRule + "'");

        return "App launch " + decision.Status + ": " + decision.AppPath
            + " | " + identity
            + " | " + arguments
            + " | " + decision.Reason;
    }

    public string FormatAppLaunchAuditReport(ReflectionScriptAppLaunchAuditEntry[] entries)
    {
        entries ??= [];
        if (entries.Length == 0)
        {
            return "App launch audit: (empty)";
        }

        StringBuilder text = new();
        text.AppendLine("App launch audit: " + entries.Length + " entr" + (entries.Length == 1 ? "y" : "ies"));
        foreach (ReflectionScriptAppLaunchAuditEntry entry in entries)
        {
            text.AppendLine(
                entry.TimeUtc.ToLocalTime().ToString("g")
                + " | " + EmptyAsNone(entry.Action)
                + " | " + EmptyAsNone(entry.Status)
                + " | app: " + EmptyAsNone(entry.AppPath)
                + " | args: " + EmptyAsNone(entry.Arguments)
                + " | app rule: " + EmptyAsNone(entry.MatchedRule)
                + " | arg rule: " + EmptyAsNone(entry.MatchedArgumentRule)
                + " | reason: " + EmptyAsNone(entry.Reason)
                + (string.IsNullOrWhiteSpace(entry.ErrorMessage) ? "" : " | error: " + entry.ErrorMessage));
        }

        return text.ToString().TrimEnd();
    }

    private static void AttachPolicy(
        DynHost host,
        ReflectionScriptContext context,
        ReflectionScriptAccessPolicy policy,
        bool isForeign)
    {
        ReflectionScriptAccessPolicy.SetForeignHost(host, isForeign);
        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, policy);
        context.AccessPolicy = policy;
    }

    private static int ApproveDisplayedData(DynHost host, ReflectionScriptAccessPolicy policy, bool includeWrite)
    {
        Type dataType = GetHostPolicyType(host);
        int count = 0;
        foreach (DynProperty property in host.MyDataClass.Properties)
        {
            if (property.IsNotDisplayed())
            {
                continue;
            }

            ReflectionScriptAccessCapability capabilities = ReflectionScriptAccessCapability.None;
            if (property.canRead)
            {
                capabilities |= ReflectionScriptAccessCapability.Read;
            }

            if (includeWrite && property.canWrite)
            {
                capabilities |= ReflectionScriptAccessCapability.Write;
            }

            if (capabilities != ReflectionScriptAccessCapability.None)
            {
                policy.AllowDynMember(dataType, property.Name, capabilities);
                count++;
            }
        }

        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, policy);
        return count;
    }

    private static int ApproveDataMethods(DynHost host, ReflectionScriptAccessPolicy policy)
    {
        Type dataType = GetHostPolicyType(host);
        int count = 0;
        foreach (DynMethod method in host.MyDataClass.Methods)
        {
            if (method.IsNotDisplayed())
            {
                continue;
            }

            policy.AllowDynMember(dataType, method.Name, ReflectionScriptAccessCapability.Execute);
            count++;
        }

        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, policy);
        return count;
    }

    private static int ApprovePeerExtensionMembers(DynHost host, ReflectionScriptAccessPolicy policy)
    {
        Type dataType = GetHostPolicyType(host);
        int count = 0;
        foreach (DynMember member in host.ExtensionMembers.Values.Where(member =>
            member.Attributes?.Any(attribute => attribute is PeerAccessibleDynAttribute) == true))
        {
            policy.AllowDynExtensionMember(dataType, member.Name, GetDefaultDynMemberCapabilities(member));
            count++;
        }

        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, policy);
        return count;
    }

    private static Type GetHostPolicyType(DynHost host)
    {
        return host.DataType ?? host.DefType ?? typeof(object);
    }

    private static string GetDynRuleId(
        DynHost host,
        ReflectionScriptAccessPolicyDynRuleScope scope,
        string memberName)
    {
        Type dataType = GetHostPolicyType(host);
        return scope == ReflectionScriptAccessPolicyDynRuleScope.ExtensionMember
            ? ReflectionScriptAccessPolicy.GetDynExtensionMemberId(dataType, memberName)
            : ReflectionScriptAccessPolicy.GetDynMemberId(dataType, memberName);
    }

    private static string NormalizeMemberName(string memberName)
    {
        if (string.IsNullOrWhiteSpace(memberName))
        {
            throw new ArgumentException("Member name is required.", nameof(memberName));
        }

        return memberName.Trim();
    }

    private static string FormatCapabilities(ReflectionScriptAccessCapability capabilities)
    {
        if (capabilities.HasFlag(ReflectionScriptAccessCapability.Read)
            && capabilities.HasFlag(ReflectionScriptAccessCapability.Write))
        {
            return "read/write";
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.Read))
        {
            return "read";
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.Execute))
        {
            return "execute";
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.PeerShare))
        {
            return "peer share";
        }

        return capabilities.ToString();
    }

    private static string FormatArgumentRule(ReflectionScriptAppLaunchArgumentMode argumentMode, string argumentPrefix)
    {
        return argumentMode == ReflectionScriptAppLaunchArgumentMode.StartsWith
            ? argumentMode + ": " + (argumentPrefix ?? "")
            : argumentMode.ToString();
    }

    private static string GetAppName(string appPathOrName)
    {
        if (string.IsNullOrWhiteSpace(appPathOrName))
        {
            return "";
        }

        try
        {
            return Path.GetFileName(appPathOrName.Trim().Trim('"'));
        }
        catch
        {
            return appPathOrName.Trim();
        }
    }

    private static string EmptyAsNone(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "(none)" : value;
    }

    private static ReflectionScriptAccessCapability GetDefaultDynMemberCapabilities(DynMember member)
    {
        return member switch
        {
            DynMethod => ReflectionScriptAccessCapability.Execute | ReflectionScriptAccessCapability.PeerShare,
            DynProperty property when property.canRead && property.canWrite => ReflectionScriptAccessCapability.Read | ReflectionScriptAccessCapability.Write | ReflectionScriptAccessCapability.PeerShare,
            DynProperty property when property.canWrite => ReflectionScriptAccessCapability.Write | ReflectionScriptAccessCapability.PeerShare,
            _ => ReflectionScriptAccessCapability.Read | ReflectionScriptAccessCapability.PeerShare
        };
    }
}

