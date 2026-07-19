using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptSafetyAnalyzer
{
    public static ReflectionScriptSafetyAnalyzer Default { get; } = new();

    public ReflectionScriptSafetyResult CheckMember(
        DynHost host,
        DynMember member,
        ReflectionScriptAccessPolicy accessPolicy = null)
    {
        return CheckMembers(
            host,
            member is null
                ? [new KeyValuePair<string, DynMember>("", null)]
                : [new KeyValuePair<string, DynMember>(member.Name, member)],
            accessPolicy);
    }

    public ReflectionScriptSafetyResult CheckMembers(
        DynHost host,
        IEnumerable<KeyValuePair<string, DynMember>> members,
        ReflectionScriptAccessPolicy accessPolicy = null)
    {
        host ??= new DynHost(new object(), typeof(object));
        accessPolicy ??= ReflectionScriptAccessPolicy.TryGetHostAccessPolicy(host, out ReflectionScriptAccessPolicy attachedPolicy)
            ? attachedPolicy
            : new ReflectionScriptAccessPolicy();

        Dictionary<string, DynMember> graph = CreateSameHostGraph(host);
        KeyValuePair<string, DynMember>[] incoming = (members ?? []).ToArray();
        foreach (KeyValuePair<string, DynMember> item in incoming)
        {
            string key = string.IsNullOrWhiteSpace(item.Key) ? item.Value?.Name ?? "" : item.Key;
            if (!string.IsNullOrWhiteSpace(key))
            {
                graph[key] = item.Value;
            }
        }

        List<ReflectionScriptSafetyItem> items = [];
        HashSet<string> visited = new(StringComparer.Ordinal);
        HashSet<string> visiting = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, DynMember> item in incoming)
        {
            string key = string.IsNullOrWhiteSpace(item.Key) ? item.Value?.Name ?? "" : item.Key;
            CheckDependencyClosure(host, graph, key, accessPolicy, visited, visiting, items);
        }

        foreach (string key in visited.ToArray())
        {
            if (graph.TryGetValue(key, out DynMember closureMember)
                && closureMember is ReflectionScriptDynProperty or ReflectionScriptDynMethod)
            {
                AnalyzeSource(host, graph, key, closureMember, accessPolicy, items);
            }
        }

        return ReflectionScriptSafetyResult.Create(items);
    }

    private static void CheckDependencyClosure(
        DynHost host,
        Dictionary<string, DynMember> graph,
        string key,
        ReflectionScriptAccessPolicy accessPolicy,
        HashSet<string> visited,
        HashSet<string> visiting,
        List<ReflectionScriptSafetyItem> items)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            Add(items, ReflectionScriptSafetyStatus.Denied, "", "Dependency", "", "", "Incoming EM key is missing.", ReflectionScriptResult.CodeExtensionMemberImportInvalid);
            return;
        }

        if (!TryResolveDependencyKey(graph, key, out string resolvedKey, out string[] matches))
        {
            if (matches.Length > 1)
            {
                Add(items, ReflectionScriptSafetyStatus.Denied, key, "Dependency", key, "", "Ambiguous ReflectionScript EM dependency: " + key + " matches " + string.Join(", ", matches) + ".", ReflectionScriptResult.CodeExtensionMemberDependencyAmbiguous);
            }
            else
            {
                Add(items, ReflectionScriptSafetyStatus.Denied, key, "Dependency", key, "", "Missing ReflectionScript EM dependency: " + key + ".", ReflectionScriptResult.CodeExtensionMemberDependencyMissing);
            }

            return;
        }

        if (visited.Contains(resolvedKey))
        {
            return;
        }

        if (!visiting.Add(resolvedKey))
        {
            Add(items, ReflectionScriptSafetyStatus.Denied, resolvedKey, "Dependency", resolvedKey, "", "Dependency cycle detected at " + resolvedKey + ".", ReflectionScriptResult.CodeExtensionMemberDependencyCycle);
            return;
        }

        if (!graph.TryGetValue(resolvedKey, out DynMember member) || member is null)
        {
            Add(items, ReflectionScriptSafetyStatus.Denied, resolvedKey, "Dependency", resolvedKey, "", "Missing ReflectionScript EM dependency: " + resolvedKey + ".", ReflectionScriptResult.CodeExtensionMemberDependencyMissing);
            visiting.Remove(resolvedKey);
            return;
        }

        if (member is not ReflectionScriptDynProperty and not ReflectionScriptDynMethod)
        {
            Add(items, ReflectionScriptSafetyStatus.Denied, resolvedKey, "Dependency", resolvedKey, "", "Dependency is not ReflectionScript-backed: " + resolvedKey + ".", ReflectionScriptResult.CodeExtensionMemberImportNonScript);
            visiting.Remove(resolvedKey);
            return;
        }

        ReflectionScriptAccessCapability capability = member is DynMethod
            ? ReflectionScriptAccessCapability.Execute
            : ReflectionScriptAccessCapability.Read;
        if (!accessPolicy.CanAccess(host, member, capability, isExtensionMember: true))
        {
            Add(items, ReflectionScriptSafetyStatus.Denied, resolvedKey, "DynMember", resolvedKey, capability.ToString(), "Access policy denies dependency EM: " + resolvedKey + ".", ReflectionScriptResult.CodePolicyDenied);
            visiting.Remove(resolvedKey);
            return;
        }

        string availabilityMessage = string.Equals(key, resolvedKey, StringComparison.Ordinal)
            ? "ReflectionScript dependency is available: " + resolvedKey + "."
            : "ReflectionScript dependency " + key + " is satisfied by " + resolvedKey + ".";
        Add(items, ReflectionScriptSafetyStatus.Allowed, resolvedKey, "Dependency", resolvedKey, "", availabilityMessage);
        foreach (string dependency in GetDependencies(member))
        {
            CheckDependencyClosure(host, graph, dependency, accessPolicy, visited, visiting, items);
        }

        visiting.Remove(resolvedKey);
        visited.Add(resolvedKey);
    }

    private static bool TryResolveDependencyKey(
        Dictionary<string, DynMember> graph,
        string key,
        out string resolvedKey,
        out string[] matches)
    {
        return ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            graph?.Keys ?? Enumerable.Empty<string>(),
            key,
            out resolvedKey,
            out matches);
    }

    private static void AnalyzeSource(
        DynHost host,
        Dictionary<string, DynMember> graph,
        string sourceMemberName,
        DynMember member,
        ReflectionScriptAccessPolicy accessPolicy,
        List<ReflectionScriptSafetyItem> items)
    {
        string source = GetSource(member);
        ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(source);
        if (!analysis.Success)
        {
            Add(items, ReflectionScriptSafetyStatus.Denied, sourceMemberName, "Parse", sourceMemberName, "", analysis.ErrorMessage, analysis.ErrorCode);
            return;
        }

        string scanSource = analysis.SourceWithoutLineComments ?? source;
        foreach (ReflectionScriptTypeUsage usage in FindTypeUsages(scanSource))
        {
            AnalyzeTypeUsage(host, sourceMemberName, usage, accessPolicy, items);
        }

        foreach (ReflectionScriptMemberAccessUsage usage in FindMemberAccesses(scanSource))
        {
            AnalyzeMemberAccess(host, graph, sourceMemberName, usage, accessPolicy, items);
        }

        foreach (ReflectionScriptBareCallUsage usage in FindBareCalls(scanSource))
        {
            AnalyzeBareCall(sourceMemberName, usage, analysis.LocalFunctions, items);
        }
    }

    private static void AnalyzeTypeUsage(
        DynHost host,
        string sourceMemberName,
        ReflectionScriptTypeUsage usage,
        ReflectionScriptAccessPolicy accessPolicy,
        List<ReflectionScriptSafetyItem> items)
    {
        if (IsLikelyDynamicTypeLiteral(usage.TypeName))
        {
            Add(items, ReflectionScriptSafetyStatus.Unknown, sourceMemberName, "Type", usage.TypeName, usage.Capability.ToString(), "Dynamic type literal cannot be proven safe: {" + usage.TypeName + "}.", sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
            return;
        }

        if (!ReflectionScriptTypeCatalog.TryResolveTypeName(usage.TypeName, out Type type))
        {
            Add(items, ReflectionScriptSafetyStatus.Unknown, sourceMemberName, "Type", usage.TypeName, "", "Type literal cannot be resolved statically: {" + usage.TypeName + "}.", sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
            return;
        }

        ReflectionScriptTypeAccessResult typeAccess = accessPolicy.GetClrTypeAccess(host, type);
        if (!typeAccess.IsAllowed)
        {
            Add(items, ReflectionScriptSafetyStatus.Denied, sourceMemberName, "Type", type.FullName, usage.Capability.ToString(), "Access policy denies CLR type: " + type.FullName + " (" + typeAccess.Reason + ").", ReflectionScriptResult.CodePolicyDenied, sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
            return;
        }

        if (usage.IsConstructor)
        {
            ConstructorInfo[] constructors = type.GetConstructors();
            bool canConstruct = type.IsValueType
                || constructors.Length == 0
                || constructors.Any(constructor => accessPolicy.CanAccessClrMember(host, constructor, ReflectionScriptAccessCapability.Construct));
            Add(
                items,
                canConstruct ? ReflectionScriptSafetyStatus.Allowed : ReflectionScriptSafetyStatus.Denied,
                sourceMemberName,
                "ClrConstructor",
                type.FullName,
                ReflectionScriptAccessCapability.Construct.ToString(),
                canConstruct ? "Constructor access allowed: " + type.FullName + "." : "Access policy denies constructor: " + type.FullName + ".",
                canConstruct ? "" : ReflectionScriptResult.CodePolicyDenied,
                sourceIndex: usage.StartIndex,
                source: usage.Source,
                usageText: usage.UsageText);
            return;
        }

        if (!string.IsNullOrWhiteSpace(usage.MemberName))
        {
            AnalyzeStaticMemberUsage(host, sourceMemberName, type, usage, accessPolicy, items);
            return;
        }

        Add(items, ReflectionScriptSafetyStatus.Allowed, sourceMemberName, "Type", type.FullName, usage.Capability.ToString(), "CLR type access allowed: " + type.FullName + ".", sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
    }

    private static void AnalyzeStaticMemberUsage(
        DynHost host,
        string sourceMemberName,
        Type type,
        ReflectionScriptTypeUsage usage,
        ReflectionScriptAccessPolicy accessPolicy,
        List<ReflectionScriptSafetyItem> items)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
        MemberInfo[] members = type.GetMember(usage.MemberName, flags)
            .Where(member => member.MemberType is MemberTypes.Method or MemberTypes.Property or MemberTypes.Field)
            .Where(member => member is not MethodInfo method || !method.IsSpecialName)
            .ToArray();
        if (members.Length == 0)
        {
            Add(items, ReflectionScriptSafetyStatus.Unknown, sourceMemberName, "ClrMember", type.FullName + "." + usage.MemberName, usage.Capability.ToString(), "Static member could not be resolved: " + type.FullName + "." + usage.MemberName + ".", sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
            return;
        }

        bool allowed = members.Any(member => accessPolicy.CanAccessClrMember(host, member, usage.Capability));
        Add(
            items,
            allowed ? ReflectionScriptSafetyStatus.Allowed : ReflectionScriptSafetyStatus.Denied,
            sourceMemberName,
            "ClrMember",
            type.FullName + "." + usage.MemberName,
            usage.Capability.ToString(),
            allowed ? "Static member access allowed: " + type.FullName + "." + usage.MemberName + "." : "Access policy denies static member: " + type.FullName + "." + usage.MemberName + ".",
            allowed ? "" : ReflectionScriptResult.CodePolicyDenied,
            sourceIndex: usage.StartIndex,
            source: usage.Source,
            usageText: usage.UsageText);
    }

    private static void AnalyzeMemberAccess(
        DynHost host,
        Dictionary<string, DynMember> graph,
        string sourceMemberName,
        ReflectionScriptMemberAccessUsage usage,
        ReflectionScriptAccessPolicy accessPolicy,
        List<ReflectionScriptSafetyItem> items)
    {
        if (usage.Root == "this")
        {
            AnalyzeDataMemberAccess(host, sourceMemberName, usage.MemberName, usage.Capability, accessPolicy, items, usage.StartIndex, usage.Source, usage.UsageText);
            return;
        }

        if (usage.Root != "host" && usage.Root != "root")
        {
            return;
        }

        if (TryAnalyzeHostHelperAccess(host, sourceMemberName, usage, accessPolicy, items))
        {
            return;
        }

        if (TryFindGraphMember(graph, usage.MemberName, out DynMember extensionMember))
        {
            ReflectionScriptAccessCapability capability = extensionMember is DynMethod
                ? ReflectionScriptAccessCapability.Execute
                : usage.Capability;
            bool allowed = extensionMember is ReflectionScriptDynProperty or ReflectionScriptDynMethod
                && accessPolicy.CanAccess(host, extensionMember, capability, isExtensionMember: true);
            Add(
                items,
                allowed ? ReflectionScriptSafetyStatus.Allowed : ReflectionScriptSafetyStatus.Denied,
                sourceMemberName,
                "DynExtensionMember",
                usage.MemberName,
                capability.ToString(),
                allowed ? "Host EM access allowed: " + usage.MemberName + "." : "Host EM access denied or non-script: " + usage.MemberName + ".",
                allowed ? "" : ReflectionScriptResult.CodePolicyDenied,
                sourceIndex: usage.StartIndex,
                source: usage.Source,
                usageText: usage.UsageText);
            return;
        }

        AnalyzeDataMemberAccess(host, sourceMemberName, usage.MemberName, usage.Capability, accessPolicy, items, usage.StartIndex, usage.Source, usage.UsageText);
    }

    private static bool TryAnalyzeHostHelperAccess(
        DynHost host,
        string sourceMemberName,
        ReflectionScriptMemberAccessUsage usage,
        ReflectionScriptAccessPolicy accessPolicy,
        List<ReflectionScriptSafetyItem> items)
    {
        DynHost targetHost = string.Equals(usage.Root, "root", StringComparison.Ordinal)
            ? host.RootHost ?? host
            : host;
        ReflectionScriptForeignHelperAccess helperAccess = usage.MemberName switch
        {
            "em" => GetEmHelperAccess(usage.NextMemberName),
            "emReceptor" => GetReceptorHelperAccess(usage.NextMemberName),
            "app" => GetAppHelperAccess(usage.NextMemberName),
            "results" => GetResultsHelperAccess(usage.NextMemberName),
            "policy" => GetPolicyHelperAccess(usage.NextMemberName),
            _ => ReflectionScriptForeignHelperAccess.None
        };

        if (helperAccess == ReflectionScriptForeignHelperAccess.None)
        {
            return false;
        }

        bool allowed = accessPolicy.CanUseForeignHelper(targetHost, helperAccess);
        string target = "host." + usage.MemberName + (string.IsNullOrWhiteSpace(usage.NextMemberName) ? "" : "." + usage.NextMemberName);
        if (string.Equals(usage.Root, "root", StringComparison.Ordinal))
        {
            target = "root." + usage.MemberName + (string.IsNullOrWhiteSpace(usage.NextMemberName) ? "" : "." + usage.NextMemberName);
        }

        Add(
            items,
            allowed ? ReflectionScriptSafetyStatus.Allowed : ReflectionScriptSafetyStatus.Denied,
            sourceMemberName,
            "HostHelper",
            target,
            helperAccess.ToString(),
            allowed ? "Host helper access allowed: " + target + "." : "Access policy denies host helper: " + target + ".",
            allowed ? "" : ReflectionScriptResult.CodePolicyDenied,
            sourceIndex: usage.StartIndex,
            source: usage.Source,
            usageText: usage.UsageText);
        return true;
    }

    private static ReflectionScriptForeignHelperAccess GetEmHelperAccess(string memberName)
    {
        return memberName switch
        {
            null or "" or "Names" or "All" or "Count" or "Has" or "GetMeta" or "GetClone" or "PreviewClone" or "PreviewClones"
                or "PreviewWithDependencies" or "ListImportableFrom" or "GetPreviewReport" or "GetSafetyReport" or "ListMeta" or "GetAllMeta" or "GetValue"
                or "IsReflectionScript" or "IsStoredProperty" or "IsStoredValueSerializable" or "WasStoredValueSkippedOnSerialization"
                or "CheckSafety" or "CheckCloneSafety" or "CheckClonesSafety" or "CheckWithDependencies"
                => ReflectionScriptForeignHelperAccess.EmInspect,
            "SetValue" => ReflectionScriptForeignHelperAccess.EmWrite,
            "AddProperty" or "AddMethod" => ReflectionScriptForeignHelperAccess.EmCreate,
            "ImportClone" or "ImportClones" or "ImportWithDependencies" => ReflectionScriptForeignHelperAccess.EmImport,
            _ => ReflectionScriptForeignHelperAccess.EmInspect
        };
    }

    private static ReflectionScriptForeignHelperAccess GetReceptorHelperAccess(string memberName)
    {
        return memberName switch
        {
            null or "" or "Count" or "PendingCount" or "Offers" or "Pending" or "GetLatest" or "GetLatestPending"
                or "FindByMember" or "FindPendingByMember" or "FindImportableByMember" or "FindTrialableByMember"
                or "GetImportableOffers" or "GetTrialableOffers" or "Get" or "Preview" or "GetReport" or "GetSafetyReport" or "GetCompatibilitySummary"
                or "RefreshAllPreviews" or "CheckSafety" => ReflectionScriptForeignHelperAccess.ReceptorInspect,
            "ReceiveClone" or "ReceiveClones" or "ReceiveFrom" => ReflectionScriptForeignHelperAccess.ReceptorReceive,
            "TryRun" or "TryRunArgs" or "TryRunWithCompatibilityOverride" or "TryRunArgsWithCompatibilityOverride" => ReflectionScriptForeignHelperAccess.ReceptorTrial,
            "Accept" or "AcceptWithCompatibilityOverride" or "TryAcceptAfterTrial" or "TryAcceptAfterTrialWithCompatibilityOverride" => ReflectionScriptForeignHelperAccess.ReceptorAccept,
            "Reject" or "PassTo" or "Remove" or "Clear" => ReflectionScriptForeignHelperAccess.ReceptorManage,
            _ => ReflectionScriptForeignHelperAccess.ReceptorInspect
        };
    }

    private static ReflectionScriptForeignHelperAccess GetAppHelperAccess(string memberName)
    {
        return memberName is "Start"
            ? ReflectionScriptForeignHelperAccess.AppStart
            : ReflectionScriptForeignHelperAccess.AppExplain;
    }

    private static ReflectionScriptForeignHelperAccess GetResultsHelperAccess(string memberName)
    {
        return memberName is "Add" or "Clear" or "MaxResults"
            ? ReflectionScriptForeignHelperAccess.ResultsWrite
            : ReflectionScriptForeignHelperAccess.ResultsRead;
    }

    private static ReflectionScriptForeignHelperAccess GetPolicyHelperAccess(string memberName)
    {
        return memberName is "ApplyForeignEmExchangeStrict"
            ? ReflectionScriptForeignHelperAccess.PolicyApply
            : ReflectionScriptForeignHelperAccess.PolicyInspect;
    }

    private static void AnalyzeDataMemberAccess(
        DynHost host,
        string sourceMemberName,
        string memberName,
        ReflectionScriptAccessCapability capability,
        ReflectionScriptAccessPolicy accessPolicy,
        List<ReflectionScriptSafetyItem> items,
        int sourceIndex = -1,
        string source = "",
        string usageText = "")
    {
        if (!TryFindDynMember(host, memberName, out DynMember dynMember))
        {
            Add(items, ReflectionScriptSafetyStatus.Unknown, sourceMemberName, "DynMember", memberName, capability.ToString(), "Data member could not be resolved statically: " + memberName + ".", sourceIndex: sourceIndex, source: source, usageText: usageText);
            return;
        }

        bool allowed = accessPolicy.CanAccess(host, dynMember, capability);
        Add(
            items,
            allowed ? ReflectionScriptSafetyStatus.Allowed : ReflectionScriptSafetyStatus.Denied,
            sourceMemberName,
            "DynMember",
            memberName,
            capability.ToString(),
            allowed ? "Data member access allowed: " + memberName + "." : "Access policy denies data member: " + memberName + ".",
            allowed ? "" : ReflectionScriptResult.CodePolicyDenied,
            sourceIndex: sourceIndex,
            source: source,
            usageText: usageText);
    }

    private static void AnalyzeBareCall(
        string sourceMemberName,
        ReflectionScriptBareCallUsage usage,
        IReadOnlyList<ReflectionScriptLocalFunction> localFunctions,
        List<ReflectionScriptSafetyItem> items)
    {
        if (IsBuiltin(usage.Name))
        {
            Add(items, ReflectionScriptSafetyStatus.Allowed, sourceMemberName, "BuiltIn", usage.Name, "Execute", "Built-in function allowed: " + usage.Name + ".", sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
            return;
        }

        if ((localFunctions ?? []).Any(function => string.Equals(function.Name, usage.Name, StringComparison.Ordinal)))
        {
            Add(items, ReflectionScriptSafetyStatus.Allowed, sourceMemberName, "LocalFunction", usage.Name, "Execute", "Local function call allowed: " + usage.Name + ".", sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
            return;
        }

        Add(items, ReflectionScriptSafetyStatus.Unknown, sourceMemberName, "Call", usage.Name, "Execute", "Bare function call could not be resolved statically: " + usage.Name + "().", sourceIndex: usage.StartIndex, source: usage.Source, usageText: usage.UsageText);
    }

    private static Dictionary<string, DynMember> CreateSameHostGraph(DynHost host)
    {
        return (host?.ExtensionMembers ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item.Key) && !item.Key.Contains('.') && !item.Key.Contains('[') && !item.Key.Contains(']'))
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
    }

    private static bool TryFindGraphMember(
        Dictionary<string, DynMember> graph,
        string name,
        out DynMember member)
    {
        member = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        if (graph.TryGetValue(name, out member))
        {
            return true;
        }

        if (ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            graph.Keys,
            name,
            out string resolvedName,
            out _)
            && graph.TryGetValue(resolvedName, out member))
        {
            return true;
        }

        KeyValuePair<string, DynMember> found = graph.FirstOrDefault(item =>
            string.Equals(DynHost.GetExtensionMemberLocalName(item.Key), name, StringComparison.Ordinal));
        member = found.Value;
        return member is not null;
    }

    private static bool TryFindDynMember(DynHost host, string memberName, out DynMember member)
    {
        member = null;
        if (host is null || string.IsNullOrWhiteSpace(memberName))
        {
            return false;
        }

        member = host.MyDataClass.Properties.FirstOrDefault(property => string.Equals(property.Name, memberName, StringComparison.Ordinal))
            ?? (DynMember)host.MyDataClass.Methods.FirstOrDefault(method => string.Equals(method.Name, memberName, StringComparison.Ordinal));
        return member is not null;
    }

    private static IEnumerable<string> GetDependencies(DynMember member)
    {
        return member?.Attributes?
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Select(attribute => attribute.MemberName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.Ordinal)
            ?? [];
    }

    private static string GetSource(DynMember member)
    {
        return member switch
        {
            ReflectionScriptDynProperty property => property.Source,
            ReflectionScriptDynMethod method => method.Source,
            _ => ""
        };
    }

    private static IEnumerable<ReflectionScriptTypeUsage> FindTypeUsages(string source)
    {
        foreach ((int Open, int Close, string Text) literal in FindTypeLiterals(source))
        {
            int position = SkipWhitespace(source, literal.Close + 1);
            string memberName = "";
            ReflectionScriptAccessCapability capability = ReflectionScriptAccessCapability.StaticRead;
            int usageEnd = literal.Close + 1;
            if (position < source.Length && source[position] == '.')
            {
                int nameStart = SkipWhitespace(source, position + 1);
                if (TryReadIdentifier(source, nameStart, out memberName, out int nameEnd))
                {
                    usageEnd = nameEnd;
                    int afterName = SkipWhitespace(source, nameEnd);
                    capability = afterName < source.Length && source[afterName] == '('
                        ? ReflectionScriptAccessCapability.StaticExecute
                        : IsAssignment(source, afterName)
                            ? ReflectionScriptAccessCapability.StaticWrite
                            : ReflectionScriptAccessCapability.StaticRead;
                }
            }

            bool isConstructor = IsNewBefore(source, literal.Open);
            int usageStart = isConstructor ? GetNewStartBefore(source, literal.Open) : literal.Open;
            yield return new ReflectionScriptTypeUsage(
                literal.Text,
                isConstructor,
                memberName,
                isConstructor ? ReflectionScriptAccessCapability.Construct : capability,
                usageStart,
                source,
                GetUsageText(source, usageStart, usageEnd));
        }
    }

    private static bool IsLikelyDynamicTypeLiteral(string typeName)
    {
        typeName = typeName?.Trim() ?? "";
        if (typeName.Length == 0 || typeName.Contains('.') || typeName.Contains('<') || typeName.Contains('['))
        {
            return false;
        }

        return char.IsLower(typeName[0]);
    }

    private static IEnumerable<(int Open, int Close, string Text)> FindTypeLiterals(string source)
    {
        bool inString = false;
        for (int i = 0; i < (source?.Length ?? 0); i++)
        {
            char c = source[i];
            if (c == '"')
            {
                if (inString && i + 1 < source.Length && source[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString || c != '{')
            {
                continue;
            }

            int close = FindSimpleCloseBrace(source, i);
            if (close <= i)
            {
                continue;
            }

            string text = source[(i + 1)..close].Trim();
            if (LooksLikeTypeName(text))
            {
                yield return (i, close, text);
                i = close;
            }
        }
    }

    private static IEnumerable<ReflectionScriptMemberAccessUsage> FindMemberAccesses(string source)
    {
        bool inString = false;
        for (int i = 0; i < (source?.Length ?? 0); i++)
        {
            char c = source[i];
            if (c == '"')
            {
                if (inString && i + 1 < source.Length && source[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString || !IsIdentifierStart(c))
            {
                continue;
            }

            int rootStart = i;
            if (!TryReadIdentifier(source, rootStart, out string root, out int rootEnd)
                || root is not ("this" or "host" or "root"))
            {
                continue;
            }

            int dot = SkipWhitespace(source, rootEnd);
            if (dot >= source.Length || source[dot] != '.')
            {
                i = rootEnd;
                continue;
            }

            int memberStart = SkipWhitespace(source, dot + 1);
            if (!TryReadIdentifier(source, memberStart, out string memberName, out int memberEnd))
            {
                i = memberStart;
                continue;
            }

            int afterMember = SkipWhitespace(source, memberEnd);
            ReflectionScriptAccessCapability capability = afterMember < source.Length && source[afterMember] == '('
                ? ReflectionScriptAccessCapability.Execute
                : IsAssignment(source, afterMember)
                    ? ReflectionScriptAccessCapability.Write
                    : ReflectionScriptAccessCapability.Read;

            string nextMemberName = "";
            int secondDot = SkipWhitespace(source, memberEnd);
            if (secondDot < source.Length && source[secondDot] == '.')
            {
                int nextStart = SkipWhitespace(source, secondDot + 1);
                TryReadIdentifier(source, nextStart, out nextMemberName, out int nextEnd);
                if (nextEnd > memberEnd)
                {
                    memberEnd = nextEnd;
                }
            }

            yield return new ReflectionScriptMemberAccessUsage(
                root,
                memberName,
                nextMemberName,
                capability,
                rootStart,
                source,
                GetUsageText(source, rootStart, memberEnd));
            i = memberEnd;
        }
    }

    private static IEnumerable<ReflectionScriptBareCallUsage> FindBareCalls(string source)
    {
        bool inString = false;
        for (int i = 0; i < (source?.Length ?? 0); i++)
        {
            char c = source[i];
            if (c == '"')
            {
                if (inString && i + 1 < source.Length && source[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString || !IsIdentifierStart(c))
            {
                continue;
            }

            int start = i;
            if (!TryReadIdentifier(source, start, out string name, out int end))
            {
                continue;
            }

            int next = SkipWhitespace(source, end);
            if (next >= source.Length || source[next] != '(' || !HasBareCallPrefix(source, start))
            {
                i = end;
                continue;
            }

            if (!IsControlKeyword(name))
            {
                yield return new ReflectionScriptBareCallUsage(name, start, source, GetUsageText(source, start, next + 1));
            }

            i = next;
        }
    }

    private static void Add(
        List<ReflectionScriptSafetyItem> items,
        ReflectionScriptSafetyStatus status,
        string sourceMemberName,
        string kind,
        string target,
        string capability,
        string message,
        string errorCode = "",
        int sourceIndex = -1,
        string source = "",
        string usageText = "")
    {
        ReflectionScriptSourcePosition position = sourceIndex >= 0
            ? ReflectionScriptSourceLocation.FromIndex(source, sourceIndex)
            : default;
        items.Add(new ReflectionScriptSafetyItem
        {
            Status = status,
            SourceMemberName = sourceMemberName ?? "",
            Kind = kind ?? "",
            Target = target ?? "",
            Capability = capability ?? "",
            Message = message ?? "",
            ErrorCode = errorCode ?? "",
            SourceLocation = sourceIndex >= 0 ? position.ToString() : "",
            Line = sourceIndex >= 0 ? position.Line : 0,
            Column = sourceIndex >= 0 ? position.Column : 0,
            Usage = usageText ?? ""
        });
    }

    private static int FindSimpleCloseBrace(string source, int openIndex)
    {
        bool inString = false;
        for (int i = openIndex + 1; i < source.Length; i++)
        {
            char c = source[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '\r' || c == '\n' || c == ';' || c == '=')
            {
                return -1;
            }

            if (c == '}')
            {
                return i;
            }
        }

        return -1;
    }

    private static bool LooksLikeTypeName(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || !char.IsLetter(text.Trim()[0]))
        {
            return false;
        }

        return text.All(c => char.IsLetterOrDigit(c)
            || c is '_' or '.' or '<' or '>' or ',' or '[' or ']' or ' ' or '`');
    }

    private static bool IsNewBefore(string source, int openIndex)
    {
        return GetNewStartBefore(source, openIndex) >= 0;
    }

    private static int GetNewStartBefore(string source, int openIndex)
    {
        int position = openIndex - 1;
        while (position >= 0 && char.IsWhiteSpace(source[position]))
        {
            position--;
        }

        int end = position + 1;
        while (position >= 0 && IsIdentifierPart(source[position]))
        {
            position--;
        }

        return source[(position + 1)..end] == "new"
            ? position + 1
            : -1;
    }

    private static string GetUsageText(string source, int start, int end)
    {
        if (string.IsNullOrEmpty(source) || start < 0 || start >= source.Length || end <= start)
        {
            return "";
        }

        end = Math.Clamp(end, start, source.Length);
        return source[start..end].Trim();
    }

    private static bool IsAssignment(string source, int position)
    {
        return position < source.Length
            && source[position] == '='
            && (position + 1 >= source.Length || source[position + 1] != '=');
    }

    private static bool TryReadIdentifier(string source, int start, out string identifier, out int end)
    {
        identifier = "";
        end = start;
        if (start < 0 || start >= source.Length || !IsIdentifierStart(source[start]))
        {
            return false;
        }

        end = start + 1;
        while (end < source.Length && IsIdentifierPart(source[end]))
        {
            end++;
        }

        identifier = source[start..end];
        return true;
    }

    private static int SkipWhitespace(string source, int position)
    {
        while (position < (source?.Length ?? 0) && char.IsWhiteSpace(source[position]))
        {
            position++;
        }

        return position;
    }

    private static bool HasBareCallPrefix(string source, int identifierStart)
    {
        int before = identifierStart - 1;
        if (before < 0)
        {
            return true;
        }

        char c = source[before];
        return char.IsWhiteSpace(c) || (c != '.' && c != '}' && c != ']' && !IsIdentifierPart(c));
    }

    private static bool IsBuiltin(string name)
    {
        return name is "print" or "sleep" or "cast" or "emOptions";
    }

    private static bool IsControlKeyword(string name)
    {
        return name is "if" or "foreach" or "for" or "while" or "try" or "catch" or "finally" or "function" or "return" or "throw" or "new" or "method" or "property";
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private sealed record ReflectionScriptTypeUsage(
        string TypeName,
        bool IsConstructor,
        string MemberName,
        ReflectionScriptAccessCapability Capability,
        int StartIndex,
        string Source,
        string UsageText);

    private sealed record ReflectionScriptMemberAccessUsage(
        string Root,
        string MemberName,
        string NextMemberName,
        ReflectionScriptAccessCapability Capability,
        int StartIndex,
        string Source,
        string UsageText);

    private sealed record ReflectionScriptBareCallUsage(
        string Name,
        int StartIndex,
        string Source,
        string UsageText);
}

public enum ReflectionScriptSafetyStatus
{
    Allowed,
    Denied,
    Unknown
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptSafetyResult
{
    [PeerAccessibleDyn]
    public ReflectionScriptSafetyItem[] Items { get; set; } = [];

    [PeerAccessibleDyn]
    public bool Allowed => this.DeniedCount == 0 && this.UnknownCount == 0;

    [PeerAccessibleDyn]
    public string Status => this.DeniedCount > 0
        ? "Denied"
        : this.UnknownCount > 0
            ? "Unknown"
            : "Allowed";

    [PeerAccessibleDyn]
    public int AllowedCount => this.Items?.Count(item => item.Status == ReflectionScriptSafetyStatus.Allowed) ?? 0;

    [PeerAccessibleDyn]
    public int DeniedCount => this.Items?.Count(item => item.Status == ReflectionScriptSafetyStatus.Denied) ?? 0;

    [PeerAccessibleDyn]
    public int UnknownCount => this.Items?.Count(item => item.Status == ReflectionScriptSafetyStatus.Unknown) ?? 0;

    [PeerAccessibleDyn]
    public string Summary { get; set; } = "";

    [PeerAccessibleDyn]
    public int ProblemCount => this.ProblemItems.Length;

    [PeerAccessibleDyn]
    public ReflectionScriptSafetyItem[] ProblemItems => (this.Items ?? [])
        .Where(item => item.Status is ReflectionScriptSafetyStatus.Denied or ReflectionScriptSafetyStatus.Unknown)
        .ToArray();

    [PeerAccessibleDyn]
    public ReflectionScriptSafetyItem FirstProblem => this.ProblemItems.FirstOrDefault();

    [PeerAccessibleDyn]
    public string Report => CreateReport(this.Items);

    public static ReflectionScriptSafetyResult Create(IEnumerable<ReflectionScriptSafetyItem> items)
    {
        ReflectionScriptSafetyItem[] itemArray = (items ?? []).ToArray();
        ReflectionScriptSafetyResult result = new()
        {
            Items = itemArray
        };
        result.Summary = result.Status
            + ": allowed="
            + result.AllowedCount
            + ", denied="
            + result.DeniedCount
            + ", unknown="
            + result.UnknownCount
            + FormatFirstProblem(itemArray);
        return result;
    }

    private static string FormatFirstProblem(ReflectionScriptSafetyItem[] items)
    {
        ReflectionScriptSafetyItem problem = (items ?? []).FirstOrDefault(item =>
            item.Status is ReflectionScriptSafetyStatus.Denied or ReflectionScriptSafetyStatus.Unknown);
        if (problem is null)
        {
            return "";
        }

        string location = string.IsNullOrWhiteSpace(problem.SourceLocation)
            ? ""
            : " at " + problem.SourceLocation;
        string usage = string.IsNullOrWhiteSpace(problem.Usage)
            ? ""
            : " usage='" + problem.Usage + "'";
        return " | first "
            + problem.Status.ToString().ToLowerInvariant()
            + ": "
            + problem.SourceMemberName
            + location
            + usage
            + " -> "
            + problem.Message;
    }

    private static string CreateReport(IEnumerable<ReflectionScriptSafetyItem> items)
    {
        ReflectionScriptSafetyItem[] itemArray = (items ?? []).ToArray();
        StringBuilder report = new();
        report.AppendLine("ReflectionScript safety result");
        report.AppendLine("Allowed: " + itemArray.Count(item => item.Status == ReflectionScriptSafetyStatus.Allowed));
        report.AppendLine("Denied: " + itemArray.Count(item => item.Status == ReflectionScriptSafetyStatus.Denied));
        report.AppendLine("Unknown: " + itemArray.Count(item => item.Status == ReflectionScriptSafetyStatus.Unknown));
        foreach (ReflectionScriptSafetyItem item in itemArray
            .OrderBy(item => item.Status == ReflectionScriptSafetyStatus.Denied ? 0 : item.Status == ReflectionScriptSafetyStatus.Unknown ? 1 : 2)
            .ThenBy(item => item.SourceMemberName, StringComparer.Ordinal)
            .ThenBy(item => item.Line)
            .ThenBy(item => item.Column)
            .ThenBy(item => item.Target, StringComparer.Ordinal))
        {
            report.AppendLine(item.ReportLine);
        }

        return report.ToString().TrimEnd();
    }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptSafetyItem
{
    [PeerAccessibleDyn]
    public ReflectionScriptSafetyStatus Status { get; set; }

    [PeerAccessibleDyn]
    public string SourceMemberName { get; set; } = "";

    [PeerAccessibleDyn]
    public string Kind { get; set; } = "";

    [PeerAccessibleDyn]
    public string Target { get; set; } = "";

    [PeerAccessibleDyn]
    public string Capability { get; set; } = "";

    [PeerAccessibleDyn]
    public string Message { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorCode { get; set; } = "";

    [PeerAccessibleDyn]
    public string SourceLocation { get; set; } = "";

    [PeerAccessibleDyn]
    public int Line { get; set; }

    [PeerAccessibleDyn]
    public int Column { get; set; }

    [PeerAccessibleDyn]
    public string Usage { get; set; } = "";

    [PeerAccessibleDyn]
    public string DisplayTarget => string.IsNullOrWhiteSpace(this.Target)
        ? "(none)"
        : this.Target;

    [PeerAccessibleDyn]
    public string DisplayLocation => string.IsNullOrWhiteSpace(this.SourceLocation)
        ? "(no location)"
        : this.SourceLocation;

    [PeerAccessibleDyn]
    public string DisplayUsage => string.IsNullOrWhiteSpace(this.Usage)
        ? "(no usage)"
        : this.Usage;

    [PeerAccessibleDyn]
    public string ReportLine
    {
        get
        {
            string capability = string.IsNullOrWhiteSpace(this.Capability)
                ? ""
                : " capability=" + this.Capability;
            string code = string.IsNullOrWhiteSpace(this.ErrorCode)
                ? ""
                : " code=" + this.ErrorCode;
            return "- ["
                + this.Status
                + "] "
                + (this.SourceMemberName ?? "")
                + " "
                + (this.Kind ?? "")
                + " target="
                + this.DisplayTarget
                + capability
                + " at "
                + this.DisplayLocation
                + " usage="
                + this.DisplayUsage
                + code
                + " - "
                + (this.Message ?? "");
        }
    }
}
