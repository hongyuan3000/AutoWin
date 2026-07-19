using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptAiPromptRequest
{
    public DynHost Host { get; init; }

    public ReflectionScriptContext Context { get; init; }

    public string CurrentExtensionMemberKey { get; init; }

    public string ScriptSource { get; init; } = "";

    public string TestAssignments { get; init; } = "";

    public string UserRequirement { get; init; } = "";

    public bool IncludeManualExcerpt { get; init; } = true;
}

public sealed class ReflectionScriptAiPromptService
{
    private readonly ReflectionScriptAccessPolicySummary accessPolicySummary = new();
    private readonly ReflectionScriptManualExcerptService manualExcerptService;

    public ReflectionScriptAiPromptService(ReflectionScriptManualExcerptService manualExcerptService = null)
    {
        this.manualExcerptService = manualExcerptService ?? new ReflectionScriptManualExcerptService();
    }

    public string BuildPrompt(ReflectionScriptAiPromptRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        StringBuilder text = new();
        text.AppendLine("# User Requirement");
        text.AppendLine(string.IsNullOrWhiteSpace(request.UserRequirement)
            ? "Write your request above this generated context. Ask for ReflectionScript extension members when possible."
            : request.UserRequirement.Trim());
        text.AppendLine();
        text.Append(BuildGeneratedContext(request));
        return text.ToString().TrimEnd();
    }

    public string BuildGeneratedContext(ReflectionScriptAiPromptRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        DynHost host = request.Host ?? new DynHost(new object(), typeof(object));
        ReflectionScriptContext context = request.Context ?? new ReflectionScriptContext(host);

        StringBuilder text = new();
        text.AppendLine("# Generated AutoWin ReflectionScript Context");
        text.AppendLine("This prompt is copy-only. Do not assume generated code has been saved or executed.");
        text.AppendLine();
        AppendManualExcerpt(text, request.IncludeManualExcerpt);
        AppendHostContext(text, host);
        AppendGoalStatement(text, host.RootHost ?? host, context);
        AppendCurrentEditorState(text, host, context, request.CurrentExtensionMemberKey, request.ScriptSource, request.TestAssignments);
        AppendHostHelperSurface(text);
        AppendExtensionMemberIdentityGuidance(text);
        AppendAccessiblePolicySurface(text, host, context);
        AppendAppLaunchAuditContext(text, host);
        AppendExtensionMemberContext(text, host, context);
        AppendEmReceptorContext(text, host, context);
        return text.ToString().TrimEnd();
    }

    private void AppendManualExcerpt(StringBuilder text, bool includeManualExcerpt)
    {
        if (includeManualExcerpt)
        {
            text.AppendLine(this.manualExcerptService.BuildExcerpt());
        }
        else
        {
            text.AppendLine("## ReflectionScript Manual Excerpt");
            text.AppendLine("Manual excerpt omitted by user. This is useful when continuing an AI conversation that already has the ReflectionScript rules.");
        }

        text.AppendLine();
    }

    private static void AppendHostContext(StringBuilder text, DynHost host)
    {
        text.AppendLine("## Host Context");
        text.AppendLine("- Current host id: " + host.HostId);
        text.AppendLine("- Current data type: " + FormatTypeName(host.DataType));
        text.AppendLine("- Current data value: " + FormatValue(host.Data));
        text.AppendLine("- Root host id: " + host.RootHost?.HostId);
        text.AppendLine("- Root data type: " + FormatTypeName(host.RootHost?.DataType));
        text.AppendLine("- Host mode: " + (ReflectionScriptAccessPolicy.IsForeignHost(host) ? "foreign" : "local"));
        text.AppendLine("- Host chain, current to root:");
        foreach (DynHost item in EnumerateHostChain(host))
        {
            text.AppendLine("  - " + FormatHostChainItem(item));
        }

        text.AppendLine();
    }

    private static void AppendGoalStatement(StringBuilder text, DynHost rootHost, ReflectionScriptContext context)
    {
        IReadOnlyList<KeyValuePair<string, DynMember>> goalMembers = rootHost.ExtensionMembers
            .Where(pair => DynHost.IsCurrentHostExtensionKey(pair.Key))
            .Where(pair => ReflectionScriptGoalStatementService.IsGoalStatementName(DynHost.GetExtensionMemberLocalName(pair.Key)))
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (goalMembers.Count == 0)
        {
            return;
        }

        text.AppendLine("## Goal Statement");
        text.AppendLine("GoalStatement EMs describe the intended direction for this DynHost graph. Use them when proposing or editing EMs.");
        foreach (KeyValuePair<string, DynMember> pair in goalMembers)
        {
            bool canDescribe = CanDescribeExtensionMember(rootHost, context.AccessPolicy, pair.Value);
            text.AppendLine("- " + FormatDynMember(pair.Key, pair.Value) + (canDescribe ? "" : " [details omitted by policy]"));
            if (!canDescribe)
            {
                continue;
            }

            AppendMemberMetadata(text, pair.Value, "  ");
            AppendDependencies(text, pair.Value, "  ");
            AppendGoalStatementContent(text, rootHost, context.AccessPolicy, pair.Value);
        }

        text.AppendLine();
    }

    private static void AppendGoalStatementContent(
        StringBuilder text,
        DynHost rootHost,
        ReflectionScriptAccessPolicy policy,
        DynMember member)
    {
        if (!CanExposeExtensionMemberSource(rootHost, policy, member))
        {
            text.AppendLine("  content/source omitted by foreign-host policy.");
            return;
        }

        if (member is AttachedValueDynProperty valueProperty)
        {
            text.AppendLine("  value:");
            AppendCodeBlock(text, FormatValue(valueProperty.GetValue(rootHost)));
            return;
        }

        string source = GetReflectionScriptSource(member);
        if (!string.IsNullOrWhiteSpace(source))
        {
            text.AppendLine("  source:");
            AppendCodeBlock(text, source);
        }
    }

    private static void AppendCurrentEditorState(
        StringBuilder text,
        DynHost host,
        ReflectionScriptContext context,
        string currentExtensionMemberKey,
        string scriptSource,
        string testAssignments)
    {
        text.AppendLine("## Current Editor State");
        text.AppendLine("- Current EM key: " + (string.IsNullOrWhiteSpace(currentExtensionMemberKey) ? "(unsaved editor script)" : currentExtensionMemberKey));

        DynMember currentMember = null;
        if (!string.IsNullOrWhiteSpace(currentExtensionMemberKey))
        {
            host.ExtensionMembers.TryGetValue(currentExtensionMemberKey, out currentMember);
        }

        if (currentMember is not null)
        {
            text.AppendLine("- Current EM signature: " + FormatDynMember(currentExtensionMemberKey, currentMember));
            AppendMemberMetadata(text, currentMember, "  ");
        }

        text.AppendLine("- Test values:");
        AppendCodeBlock(text, string.IsNullOrWhiteSpace(testAssignments) ? "(none)" : testAssignments);
        text.AppendLine("- Current script source:");
        if (CanExposeCurrentSource(host, context.AccessPolicy, currentMember))
        {
            AppendCodeBlock(text, scriptSource ?? "");
        }
        else
        {
            text.AppendLine("  Source omitted by foreign-host policy. Use metadata and accessible member surface only.");
        }

        text.AppendLine();
    }

    private static void AppendHostHelperSurface(StringBuilder text)
    {
        text.AppendLine("## Host Helper Surface");
        text.AppendLine("- `host.em`: inspect/import/create ReflectionScript EMs when policy allows the required helper access.");
        text.AppendLine("- `host.emReceptor`: receive, inspect, trial-run, accept, reject, pass, or clear EM offers when policy allows it.");
        text.AppendLine("- `host.app`: explain/start external applications through app launch policy.");
        text.AppendLine("- `results` and `host.results`: read/write the shared RunResult clipboard when policy allows it.");
        text.AppendLine("- `policy` and `host.policy`: inspect policy status or call approved presets such as `ApplyForeignEmExchangeStrict()`; do not invent broader policy mutation APIs.");
        text.AppendLine("- The same helpers can be reached from `root`, for example `root.em`, `root.emReceptor`, and `root.policy`, with access checked against the target host and current policy.");
        text.AppendLine();
    }

    private static void AppendExtensionMemberIdentityGuidance(StringBuilder text)
    {
        text.AppendLine("## Extension Member Identity Rules");
        text.AppendLine("- EM names may use `Name` for the main fork or `Name__fork` for an explicit fork.");
        text.AppendLine("- `Name` is the functional root and the default human/script surface.");
        text.AppendLine("- Non-main forks should be accessed explicitly through `host.em` when testing alternatives.");
        text.AppendLine("- Dependencies should usually name the stable root or explicit fork stem; they do not bind to script fingerprints.");
        text.AppendLine("- Code identity is stored in fingerprint metadata, not in the EM name. Avoid malformed empty-fork names such as `Name__`.");
        text.AppendLine();
    }

    private void AppendAccessiblePolicySurface(StringBuilder text, DynHost host, ReflectionScriptContext context)
    {
        text.AppendLine("## Access Policy Surface");
        text.AppendLine("Allowed entries are usable by the script. Denied entries are shown so AI can avoid proposing prohibited access.");
        text.AppendLine("Capability markers: R=read, W=write, E=execute, C=construct, SR/SW/SE=static read/write/execute, S=peer-share.");
        AppendCodeBlock(text, this.accessPolicySummary.Build(host, context));
        text.AppendLine();
    }

    private static void AppendExtensionMemberContext(StringBuilder text, DynHost host, ReflectionScriptContext context)
    {
        text.AppendLine("## Extension Member Context");
        text.AppendLine("Only source for locally visible or peer-shareable EMs should be included. In foreign mode, private/inaccessible EM source is omitted.");
        foreach (DynHost item in EnumerateHostChain(host))
        {
            IReadOnlyList<KeyValuePair<string, DynMember>> members = item.ExtensionMembers
                .Where(pair => DynHost.IsCurrentHostExtensionKey(pair.Key))
                .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();
            text.AppendLine("- Host " + item.HostId + " (" + FormatTypeName(item.DataType) + ")");
            if (members.Count == 0)
            {
                text.AppendLine("  - (no current-host ReflectionScript EMs)");
                continue;
            }

            foreach (KeyValuePair<string, DynMember> pair in members)
            {
                bool canDescribe = CanDescribeExtensionMember(item, context.AccessPolicy, pair.Value);
                text.AppendLine("  - " + FormatDynMember(pair.Key, pair.Value) + (canDescribe ? "" : " [details omitted by policy]"));
                if (canDescribe)
                {
                    AppendMemberMetadata(text, pair.Value, "    ");
                    AppendDependencies(text, pair.Value, "    ");
                }
            }
        }

        text.AppendLine();
    }

    private static void AppendEmReceptorContext(StringBuilder text, DynHost host, ReflectionScriptContext context)
    {
        ReflectionScriptExtensionMemberReceptor receptor = new(host, context.AccessPolicy);
        ReflectionScriptExtensionMemberOffer[] offers = receptor.Offers
            .OrderByDescending(offer => offer.ReceivedAt)
            .ToArray();

        text.AppendLine("## EM Receptor");
        text.AppendLine("The EM receptor is the host's pending inbox for peer-shared ReflectionScript EM clones. Accepting an offer imports its importable EMs into the current host.");
        text.AppendLine("- Offer count: " + offers.Length);
        text.AppendLine("- Pending count: " + offers.Count(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending));
        if (offers.Length == 0)
        {
            text.AppendLine("- (no receptor offers)");
            text.AppendLine();
            return;
        }

        foreach (ReflectionScriptExtensionMemberOffer offer in offers)
        {
            text.AppendLine("- Offer " + offer.OfferId
                + " | status: " + offer.Status
                + " | members: " + offer.MemberCount
                + " | received: " + offer.ReceivedAt.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture)
                + " | source: " + FormatReceptorSource(offer)
                + " | note: " + EmptyAsNone(offer.Note));

            foreach (ReflectionScriptExtensionMemberOfferMember item in offer.Members ?? [])
            {
                DynMember member = item.Member;
                if (member is null)
                {
                    text.AppendLine("  - " + EmptyAsNone(item.Key) + " : invalid/null member");
                    continue;
                }

                text.AppendLine("  - " + FormatDynMember(item.Key, member));
                AppendMemberMetadata(text, member, "    ");
                AppendDependencies(text, member, "    ");
            }

            string report = receptor.GetReport(offer.OfferId);
            if (!string.IsNullOrWhiteSpace(report))
            {
                text.AppendLine("  preview report:");
                AppendCodeBlock(text, report);
            }

            string safetyReport = receptor.GetSafetyReport(offer.OfferId);
            if (!string.IsNullOrWhiteSpace(safetyReport))
            {
                text.AppendLine("  safety report:");
                AppendCodeBlock(text, safetyReport);
            }
        }

        text.AppendLine();
    }

    private static void AppendAppLaunchAuditContext(StringBuilder text, DynHost host)
    {
        ReflectionScriptAppLaunchAuditEntry[] entries = ReflectionScriptAppLauncher.GetAuditSnapshot(host)
            .OrderByDescending(entry => entry.TimeUtc)
            .Take(5)
            .ToArray();

        text.AppendLine("## Recent App Launch Audit");
        text.AppendLine("Use this to avoid proposing repeated denied app launches or unsafe argument patterns.");
        if (entries.Length == 0)
        {
            text.AppendLine("- (no app launch audit entries)");
            text.AppendLine();
            return;
        }

        text.AppendLine("- Entries shown: " + entries.Length);
        foreach (ReflectionScriptAppLaunchAuditEntry entry in entries)
        {
            text.AppendLine("- " + entry.TimeUtc.ToString("u")
                + " | " + EmptyAsNone(entry.Action)
                + " | " + EmptyAsNone(entry.Status)
                + " | app: " + EmptyAsNone(entry.AppPath)
                + " | args: " + EmptyAsNone(entry.Arguments)
                + " | rule: " + EmptyAsNone(entry.MatchedRule)
                + " | arg rule: " + EmptyAsNone(entry.MatchedArgumentRule)
                + " | reason: " + EmptyAsNone(entry.Reason)
                + " | error: " + EmptyAsNone(entry.ErrorMessage));
        }

        text.AppendLine();
    }

    private static bool CanDescribeExtensionMember(DynHost host, ReflectionScriptAccessPolicy policy, DynMember member)
    {
        if (!ReflectionScriptAccessPolicy.IsForeignHost(host))
        {
            return true;
        }

        ReflectionScriptAccessCapability capability = member is DynMethod
            ? ReflectionScriptAccessCapability.Execute
            : ReflectionScriptAccessCapability.Read;
        return policy.CanAccess(host, member, capability, isExtensionMember: true)
            || policy.CanAccess(host, member, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true);
    }

    private static bool CanExposeCurrentSource(DynHost host, ReflectionScriptAccessPolicy policy, DynMember currentMember)
    {
        if (currentMember is null)
        {
            return true;
        }

        if (!ReflectionScriptAccessPolicy.IsForeignHost(host))
        {
            return true;
        }

        return policy.CanAccess(host, currentMember, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true);
    }

    private static bool CanExposeExtensionMemberSource(DynHost host, ReflectionScriptAccessPolicy policy, DynMember member)
    {
        if (!ReflectionScriptAccessPolicy.IsForeignHost(host))
        {
            return true;
        }

        return policy.CanAccess(host, member, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true);
    }

    private static void AppendMemberMetadata(StringBuilder text, DynMember member, string indent)
    {
        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(member.Name ?? "");
        text.AppendLine(indent + "identity root: " + EmptyAsNone(identity.RootName));
        text.AppendLine(indent + "identity fork: " + (identity.IsMainFork ? "(main)" : EmptyAsNone(identity.Minor)));
        text.AppendLine(indent + "script fingerprint: " + EmptyAsNone(ReflectionScriptFingerprint.FormatShort(member)));

        ReflectionScriptDocumentationDynAttribute docs = member.Attributes?
            .OfType<ReflectionScriptDocumentationDynAttribute>()
            .FirstOrDefault();
        ReflectionScriptSourceDynAttribute source = member.Attributes?
            .OfType<ReflectionScriptSourceDynAttribute>()
            .FirstOrDefault();

        if (docs is not null)
        {
            text.AppendLine(indent + "summary: " + EmptyAsNone(docs.Summary));
            text.AppendLine(indent + "usage: " + EmptyAsNone(docs.Usage));
            text.AppendLine(indent + "notes: " + EmptyAsNone(docs.Notes));
        }

        if (source is not null && !string.IsNullOrWhiteSpace(source.SourceVersion))
        {
            text.AppendLine(indent + "source version: " + source.SourceVersion);
        }
    }

    private static void AppendDependencies(StringBuilder text, DynMember member, string indent)
    {
        string[] dependencies = member.Attributes?
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Select(attribute => attribute.MemberName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray()
            ?? [];
        text.AppendLine(indent + "dependencies: " + (dependencies.Length == 0 ? "(none)" : string.Join(", ", dependencies)));
    }

    private static string GetReflectionScriptSource(DynMember member)
    {
        return member switch
        {
            ReflectionScriptDynProperty property => property.Source,
            ReflectionScriptDynMethod method => method.Source,
            _ => member.Attributes?.OfType<ReflectionScriptSourceDynAttribute>().FirstOrDefault()?.Source
        } ?? "";
    }

    private static IEnumerable<DynHost> EnumerateHostChain(DynHost host)
    {
        for (DynHost current = host; current is not null; current = current.ParentHost)
        {
            yield return current;
        }
    }

    private static string FormatHostChainItem(DynHost host)
    {
        string memberName = host.DefDp?.Name;
        string prefix = string.IsNullOrWhiteSpace(memberName) ? "root/current" : memberName;
        return prefix + " | id: " + host.HostId + " | type: " + FormatTypeName(host.DataType) + " | value: " + FormatValue(host.Data);
    }

    private static string FormatDynMember(string key, DynMember member)
    {
        return key + FormatParameterList(member) + " : " + FormatTypeName(member.ReturnType);
    }

    private static string FormatParameterList(DynMember member)
    {
        if (member is not DynMethod method)
        {
            return "";
        }

        return "(" + ReflectionScriptDynMemberFormatter.FormatParameterText(member, FormatTypeName) + ")";
    }

    private static void AppendCodeBlock(StringBuilder text, string value)
    {
        text.AppendLine("```text");
        text.AppendLine(value ?? "");
        text.AppendLine("```");
    }

    private static string FormatTypeName(Type type)
    {
        if (type is null)
        {
            return "null";
        }

        if (!type.IsGenericType)
        {
            return type.FullName ?? type.Name;
        }

        string name = type.GetGenericTypeDefinition().FullName ?? type.Name;
        int tickIndex = name.IndexOf('`');
        if (tickIndex >= 0)
        {
            name = name[..tickIndex];
        }

        return name + "<" + string.Join(", ", type.GetGenericArguments().Select(FormatTypeName)) + ">";
    }

    private static string FormatValue(object value)
    {
        return value is null ? "null" : value.ToString();
    }

    private static string FormatReceptorSource(ReflectionScriptExtensionMemberOffer offer)
    {
        if (!string.IsNullOrWhiteSpace(offer.SourceHostTypeName))
        {
            return offer.SourceHostTypeName;
        }

        return EmptyAsNone(offer.SourceHostId);
    }

    private static string EmptyAsNone(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "(none)" : value.Trim();
    }
}
