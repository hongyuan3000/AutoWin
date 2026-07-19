using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptGoalStatementInfo
{
    public string Key { get; init; }

    public string Name { get; init; }

    public string Text { get; init; } = "";

    public bool IsEditableAttachedValue { get; init; }
}

public sealed class ReflectionScriptGoalStatementService
{
    public const string DefaultGoalStatementName = "GoalStatement";

    public IReadOnlyList<ReflectionScriptGoalStatementInfo> ListGoalStatements(DynHost host)
    {
        DynHost rootHost = GetRootHost(host);
        return rootHost.ExtensionMembers
            .Where(pair => DynHost.IsCurrentHostExtensionKey(pair.Key))
            .Where(pair => IsGoalStatementName(DynHost.GetExtensionMemberLocalName(pair.Key)))
            .OrderBy(pair => GetGoalSortKey(pair.Key), StringComparer.OrdinalIgnoreCase)
            .Select(pair => CreateInfo(rootHost, pair.Key, pair.Value))
            .ToList();
    }

    public ReflectionScriptGoalStatementInfo GetDefaultGoalStatement(DynHost host)
    {
        return ListGoalStatements(host)
            .FirstOrDefault(info => info.IsEditableAttachedValue)
            ?? CreateNewInfo();
    }

    public ReflectionScriptGoalStatementInfo SaveGoalStatement(DynHost host, string text, string existingKey = null)
    {
        DynHost rootHost = GetRootHost(host);
        string memberName = ResolveGoalMemberName(rootHost, existingKey);
        AttachedValueDynProperty property = new(memberName, text ?? "", typeof(string))
        {
            Attributes =
            [
                new ReflectionScriptDocumentationDynAttribute(
                    "Current goal for this DynHost graph.",
                    "AI prompt generation should consider this goal when proposing or editing EMs.")
                {
                    Notes = "Goal statements should usually remain private unless the user explicitly allows peer-share."
                }
            ]
        };

        rootHost.AddExtensionMember(DynHost.CurrentHostExtensionPath, property);
        string key = DynHost.BuildExtensionMemberKey(DynHost.CurrentHostExtensionPath, memberName);
        return CreateInfo(rootHost, key, rootHost.ExtensionMembers[key]);
    }

    public static bool IsGoalStatementName(string name)
    {
        return string.Equals(name, DefaultGoalStatementName, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(name)
                && name.StartsWith(DefaultGoalStatementName + "_", StringComparison.OrdinalIgnoreCase));
    }

    private static DynHost GetRootHost(DynHost host)
    {
        return host?.RootHost ?? new DynHost(new object(), typeof(object));
    }

    private static ReflectionScriptGoalStatementInfo CreateInfo(DynHost rootHost, string key, DynMember member)
    {
        string text = member switch
        {
            AttachedValueDynProperty property => property.GetValue(rootHost)?.ToString() ?? "",
            ReflectionScriptDynProperty property => property.Source ?? "",
            ReflectionScriptDynMethod method => method.Source ?? "",
            _ => member.Attributes?.OfType<ReflectionScriptSourceDynAttribute>().FirstOrDefault()?.Source ?? ""
        };

        return new ReflectionScriptGoalStatementInfo
        {
            Key = key,
            Name = DynHost.GetExtensionMemberLocalName(key),
            Text = text,
            IsEditableAttachedValue = member is AttachedValueDynProperty
        };
    }

    private static ReflectionScriptGoalStatementInfo CreateNewInfo()
    {
        return new ReflectionScriptGoalStatementInfo
        {
            Key = DefaultGoalStatementName,
            Name = DefaultGoalStatementName,
            Text = "",
            IsEditableAttachedValue = true
        };
    }

    private static string ResolveGoalMemberName(DynHost rootHost, string existingKey)
    {
        if (!string.IsNullOrWhiteSpace(existingKey)
            && rootHost.ExtensionMembers.TryGetValue(existingKey, out DynMember existing)
            && existing is AttachedValueDynProperty)
        {
            return DynHost.GetExtensionMemberLocalName(existingKey);
        }

        if (!rootHost.ExtensionMembers.TryGetValue(DefaultGoalStatementName, out DynMember defaultMember)
            || defaultMember is AttachedValueDynProperty)
        {
            return DefaultGoalStatementName;
        }

        string uniqueName = DefaultGoalStatementName + "_" + Guid.NewGuid().ToString("N");
        return uniqueName;
    }

    private static string GetGoalSortKey(string key)
    {
        string name = DynHost.GetExtensionMemberLocalName(key);
        return string.Equals(name, DefaultGoalStatementName, StringComparison.OrdinalIgnoreCase)
            ? "\0"
            : name;
    }
}
