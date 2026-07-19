using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptDependencyValidator
{
    public static ReflectionScriptDependencyValidator Default { get; } = new();

    public ReflectionScriptResult ValidateMember(DynHost host, DynMember member)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(member);

        Dictionary<string, DynMember> graph = GetCurrentHostExtensionMembers(host);
        graph[member.Name] = member;

        ReflectionScriptResult skinResult = ValidateSkinDependencies(host, graph.Values);
        if (!skinResult.Success)
        {
            return skinResult;
        }

        return ValidateGraph(graph, member.Name);
    }

    public ReflectionScriptResult ValidateMembers(
        DynHost host,
        IEnumerable<KeyValuePair<string, DynMember>> members,
        string startMemberName = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(members);

        Dictionary<string, DynMember> graph = GetCurrentHostExtensionMembers(host);
        foreach (KeyValuePair<string, DynMember> item in members)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || item.Value is null)
            {
                continue;
            }

            graph[item.Key] = item.Value;
        }

        ReflectionScriptResult skinResult = ValidateSkinDependencies(host, graph.Values);
        if (!skinResult.Success)
        {
            return skinResult;
        }

        return ValidateGraph(graph, startMemberName);
    }

    public ReflectionScriptResult ValidateHost(DynHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        Dictionary<string, DynMember> graph = GetCurrentHostExtensionMembers(host);
        ReflectionScriptResult skinResult = ValidateSkinDependencies(host, graph.Values);
        return skinResult.Success
            ? ValidateGraph(graph, startMemberName: null)
            : skinResult;
    }

    private static ReflectionScriptResult ValidateSkinDependencies(DynHost host, IEnumerable<DynMember> members)
    {
        foreach (DynMember member in members ?? [])
        {
            foreach (string skinTypeName in GetSkinDependencyNames(member))
            {
                if (!host.HasSelectedSkin(skinTypeName))
                {
                    return ReflectionScriptResult.ExtensionMemberDependencyError(
                        ReflectionScriptResult.CodeExtensionMemberDependencyMissing,
                        member.Name,
                        "Missing selected skin dependency for " + member.Name + ": " + skinTypeName);
                }
            }
        }

        return ReflectionScriptResult.FromValue(null);
    }

    private static ReflectionScriptResult ValidateGraph(
        Dictionary<string, DynMember> graph,
        string startMemberName)
    {
        IEnumerable<string> roots;
        if (string.IsNullOrWhiteSpace(startMemberName))
        {
            roots = graph.Keys;
        }
        else
        {
            string resolvedRoot = ResolveRootMemberName(graph, startMemberName, out ReflectionScriptResult rootResult);
            if (!rootResult.Success)
            {
                return rootResult;
            }

            roots = [resolvedRoot];
        }

        foreach (string root in roots)
        {
            ReflectionScriptResult result = ValidateDependenciesExist(graph, root);
            if (!result.Success)
            {
                return result;
            }
        }

        HashSet<string> visited = new(StringComparer.Ordinal);
        HashSet<string> visiting = new(StringComparer.Ordinal);
        Stack<string> path = new();

        foreach (string root in roots)
        {
            ReflectionScriptResult result = Visit(root, graph, visited, visiting, path);
            if (!result.Success)
            {
                return result;
            }
        }

        return ReflectionScriptResult.FromValue(null);
    }

    private static ReflectionScriptResult ValidateDependenciesExist(
        Dictionary<string, DynMember> graph,
        string memberName)
    {
        if (!graph.TryGetValue(memberName, out DynMember member))
        {
            return ReflectionScriptResult.ExtensionMemberNotFound(memberName);
        }

        foreach (string dependencyName in GetDependencyNames(member))
        {
            if (!IsSameHostDependencyName(dependencyName))
            {
                return ReflectionScriptResult.ExtensionMemberDependencyError(
                    ReflectionScriptResult.CodeExtensionMemberDependencyUnsupported,
                    memberName,
                    "Unsupported dependency path on " + memberName + ": " + dependencyName + ". Only same-host extension member names are supported.");
            }

            if (dependencyName == memberName)
            {
                return ReflectionScriptResult.ExtensionMemberDependencyError(
                    ReflectionScriptResult.CodeExtensionMemberDependencySelf,
                    memberName,
                    "Extension member depends on itself: " + memberName);
            }

            ReflectionScriptResult resolveResult = ResolveDependencyName(graph, memberName, dependencyName, out string resolvedDependencyName);
            if (!resolveResult.Success)
            {
                return resolveResult;
            }

            if (string.Equals(resolvedDependencyName, memberName, StringComparison.Ordinal))
            {
                return ReflectionScriptResult.ExtensionMemberDependencyError(
                    ReflectionScriptResult.CodeExtensionMemberDependencySelf,
                    memberName,
                    "Extension member depends on itself: " + memberName);
            }
        }

        return ReflectionScriptResult.FromValue(null);
    }

    private static ReflectionScriptResult Visit(
        string memberName,
        Dictionary<string, DynMember> graph,
        HashSet<string> visited,
        HashSet<string> visiting,
        Stack<string> path)
    {
        if (visited.Contains(memberName))
        {
            return ReflectionScriptResult.FromValue(null);
        }

        if (visiting.Contains(memberName))
        {
            string cycle = string.Join(" -> ", path.Reverse().Append(memberName));
            return ReflectionScriptResult.ExtensionMemberDependencyError(
                ReflectionScriptResult.CodeExtensionMemberDependencyCycle,
                memberName,
                "Extension member dependency cycle: " + cycle);
        }

        if (!graph.TryGetValue(memberName, out DynMember member))
        {
            return ReflectionScriptResult.ExtensionMemberNotFound(memberName);
        }

        visiting.Add(memberName);
        path.Push(memberName);

        foreach (string dependencyName in GetDependencyNames(member))
        {
            ReflectionScriptResult resolveResult = ResolveDependencyName(graph, memberName, dependencyName, out string resolvedDependencyName);
            if (!resolveResult.Success)
            {
                return resolveResult;
            }

            ReflectionScriptResult exists = ValidateDependenciesExist(graph, resolvedDependencyName);
            if (!exists.Success)
            {
                return exists;
            }

            ReflectionScriptResult result = Visit(resolvedDependencyName, graph, visited, visiting, path);
            if (!result.Success)
            {
                return result;
            }
        }

        path.Pop();
        visiting.Remove(memberName);
        visited.Add(memberName);
        return ReflectionScriptResult.FromValue(null);
    }

    private static Dictionary<string, DynMember> GetCurrentHostExtensionMembers(DynHost host)
    {
        return host.ExtensionMembers
            .Where(item => IsSameHostDependencyName(item.Key))
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
    }

    private static IEnumerable<string> GetDependencyNames(DynMember member)
    {
        return member.Attributes?
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Select(attribute => attribute.MemberName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            ?? [];
    }

    private static IEnumerable<string> GetSkinDependencyNames(DynMember member)
    {
        return member.Attributes?
            .OfType<ReflectionScriptSkinDependencyDynAttribute>()
            .Select(attribute => attribute.SkinTypeName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            ?? [];
    }

    private static string ResolveRootMemberName(
        Dictionary<string, DynMember> graph,
        string rootMemberName,
        out ReflectionScriptResult result)
    {
        result = ResolveDependencyName(graph, rootMemberName, rootMemberName, out string resolvedName);
        return result.Success ? resolvedName : rootMemberName;
    }

    private static ReflectionScriptResult ResolveDependencyName(
        Dictionary<string, DynMember> graph,
        string memberName,
        string dependencyName,
        out string resolvedName)
    {
        resolvedName = "";
        ReflectionScriptExtensionMemberIdentity dependencyIdentity =
            ReflectionScriptExtensionMemberIdentity.Parse(dependencyName);
        if (ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            graph.Keys,
            dependencyName,
            out resolvedName,
            out string[] matches))
        {
            return ReflectionScriptResult.FromValue(null);
        }

        if (matches.Length > 1)
        {
            return ReflectionScriptResult.ExtensionMemberDependencyError(
                ReflectionScriptResult.CodeExtensionMemberDependencyAmbiguous,
                memberName,
                "Ambiguous extension member dependency for "
                    + memberName
                    + ": "
                    + dependencyName
                    + " matches "
                    + string.Join(", ", matches)
                    + ".");
        }

        string missingKind = dependencyIdentity.HasMinorPart
            ? "minor/fork"
            : "root";
        return ReflectionScriptResult.ExtensionMemberDependencyError(
            ReflectionScriptResult.CodeExtensionMemberDependencyMissing,
            memberName,
            "Missing extension member dependency for "
                + memberName
                + ": "
                + dependencyName
                + " ("
                + missingKind
                + ")");
    }

    private static bool IsSameHostDependencyName(string dependencyName)
    {
        return !string.IsNullOrWhiteSpace(dependencyName)
            && !dependencyName.Contains('.')
            && !dependencyName.Contains('[')
            && !dependencyName.Contains(']');
    }
}
