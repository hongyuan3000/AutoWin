using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptAccessPolicySummary
{
    public string Build(DynHost host, ReflectionScriptContext context)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(context);

        ReflectionScriptAccessPolicy policy = context.AccessPolicy;
        StringBuilder text = new();
        text.AppendLine("Policy");
        text.AppendLine("Host: " + FormatTypeName(host.DataType));
        text.AppendLine("Mode: " + (ReflectionScriptAccessPolicy.IsForeignHost(host) ? "foreign" : "local"));
        text.AppendLine("Strict Dyn: " + FormatBool(policy.RequireExplicitDynAllowRulesForForeignHosts));
        text.AppendLine("Strict CLR: " + FormatBool(policy.RequireExplicitClrAllowRulesForForeignHosts));
        text.AppendLine("Approved assembly required: " + FormatBool(policy.RequireApprovedAssemblyForForeignClrAccess));
        text.AppendLine("Safe ReflectionScript EM required: " + FormatBool(policy.RequireSafeReflectionScriptForForeignExtensionMembers));
        text.AppendLine("Foreign helpers: " + policy.ForeignHelperAccess);
        text.AppendLine("Approved assemblies: " + (policy.ApprovedAssemblyNames.Count == 0 ? "(none)" : string.Join(", ", policy.ApprovedAssemblyNames.OrderBy(name => name, StringComparer.OrdinalIgnoreCase))));
        text.AppendLine();

        AppendAppLaunchRules(text, policy);
        text.AppendLine();
        AppendDynDataMembers(text, host, policy);
        text.AppendLine();
        AppendExtensionMembers(text, host, policy);
        text.AppendLine();
        AppendAttachedMembers(text, host, policy);
        text.AppendLine();
        AppendClrTypes(text, host, policy);

        return text.ToString().TrimEnd();
    }

    private static void AppendAppLaunchRules(StringBuilder text, ReflectionScriptAccessPolicy policy)
    {
        text.AppendLine("App launch allow rules");
        if (policy.AppLaunchRules.Count == 0)
        {
            text.AppendLine("  (none)");
            return;
        }

        foreach (ReflectionScriptAppLaunchRule rule in policy.AppLaunchRules
            .OrderBy(rule => rule.AppPath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(rule => rule.ArgumentMode)
            .ThenBy(rule => rule.ArgumentPrefix, StringComparer.Ordinal))
        {
            text.Append("  [allowed launch] ");
            text.Append(rule.AppPath);
            text.Append(" | args: ");
            text.AppendLine(rule.ArgumentText);
        }
    }

    private static void AppendDynDataMembers(StringBuilder text, DynHost host, ReflectionScriptAccessPolicy policy)
    {
        text.AppendLine("this data members");
        if (host.MyDataClass is null)
        {
            text.AppendLine("  (none)");
            return;
        }

        foreach (DynProperty property in host.MyDataClass.Properties.OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase))
        {
            AppendDynMemberLine(text, host, policy, property, isExtensionMember: false);
        }

        foreach (DynMethod method in host.MyDataClass.Methods.OrderBy(method => method.Name, StringComparer.OrdinalIgnoreCase))
        {
            AppendDynMemberLine(text, host, policy, method, isExtensionMember: false);
        }
    }

    private static void AppendExtensionMembers(StringBuilder text, DynHost host, ReflectionScriptAccessPolicy policy)
    {
        text.AppendLine("host extension members");
        IReadOnlyList<KeyValuePair<string, DynMember>> members = host.ExtensionMembers
            .Where(pair => IsCurrentHostMemberName(pair.Key))
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (members.Count == 0)
        {
            text.AppendLine("  (none)");
            return;
        }

        foreach (KeyValuePair<string, DynMember> pair in members)
        {
            AppendDynMemberLine(text, host, policy, pair.Value, isExtensionMember: true, displayName: pair.Key);
        }
    }

    private static void AppendAttachedMembers(StringBuilder text, DynHost host, ReflectionScriptAccessPolicy policy)
    {
        text.AppendLine("host attached/projection members");
        bool any = false;
        foreach (DynProperty property in host.AttachedProperties.OrderBy(property => property.Name, StringComparer.OrdinalIgnoreCase))
        {
            any = true;
            AppendDynMemberLine(text, host, policy, property, isExtensionMember: true);
        }

        foreach (DynMethod method in host.AttachedMethods.OrderBy(method => method.Name, StringComparer.OrdinalIgnoreCase))
        {
            any = true;
            AppendDynMemberLine(text, host, policy, method, isExtensionMember: true);
        }

        if (!any)
        {
            text.AppendLine("  (none)");
        }
    }

    private static void AppendClrTypes(StringBuilder text, DynHost host, ReflectionScriptAccessPolicy policy)
    {
        text.AppendLine("CLR classes");
        List<(string Name, Type Type)> types = ReflectionScriptTypeCatalog.Aliases
            .Select(alias => ("{" + alias.Alias + "}", alias.Type))
            .Concat(ReflectionScriptTypeCatalog.GenericAliases.Select(alias => ("{" + alias.Alias + "<>}", alias.GenericTypeDefinition)))
            .Append(("{this CLR}", host.DataType ?? typeof(object)))
            .DistinctBy(item => item.Item2)
            .OrderBy(item => item.Item1, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach ((string name, Type type) in types)
        {
            ReflectionScriptTypeAccessResult access = policy.GetClrTypeAccess(host, type);
            text.Append("  ");
            text.Append(access.IsAllowed ? "[allowed class]" : "[denied class]");
            text.Append(' ');
            text.Append(name);
            text.Append(" : ");
            text.Append(FormatTypeName(type));
            text.Append(" - ");
            text.Append(FormatTypeReason(access));
            if (access.AllowedMemberCount > 0)
            {
                text.Append(" (members: ");
                text.Append(access.AllowedMemberCount);
                text.Append(", capabilities: ");
                text.Append(FormatCapabilities(access.AllowedCapabilities));
                text.Append(')');
            }

            text.AppendLine();
        }
    }

    private static void AppendDynMemberLine(
        StringBuilder text,
        DynHost host,
        ReflectionScriptAccessPolicy policy,
        DynMember member,
        bool isExtensionMember,
        string displayName = null)
    {
        ReflectionScriptAccessCapability possible = GetPossibleDynCapabilities(member, isExtensionMember);
        ReflectionScriptAccessCapability allowed = GetAllowedDynCapabilities(host, policy, member, isExtensionMember);
        text.Append("  ");
        text.Append(allowed == ReflectionScriptAccessCapability.None ? "[denied " : "[allowed ");
        text.Append(allowed == ReflectionScriptAccessCapability.None ? FormatCapabilities(possible) : FormatCapabilities(allowed));
        text.Append("] ");
        text.Append(displayName ?? member.Name);
        text.Append(FormatDynMemberSignature(member));
        text.Append(" : ");
        text.Append(FormatTypeName(member.ReturnType));
        text.Append(" - ");
        text.Append(GetDynMemberReason(host, policy, member, isExtensionMember, allowed));
        text.AppendLine();
    }

    private static ReflectionScriptAccessCapability GetPossibleDynCapabilities(DynMember member, bool isExtensionMember)
    {
        ReflectionScriptAccessCapability capabilities = member switch
        {
            DynMethod => ReflectionScriptAccessCapability.Execute,
            DynProperty property when property.canRead && property.canWrite => ReflectionScriptAccessCapability.Read | ReflectionScriptAccessCapability.Write,
            DynProperty property when property.canWrite => ReflectionScriptAccessCapability.Write,
            _ => ReflectionScriptAccessCapability.Read
        };
        return isExtensionMember ? capabilities | ReflectionScriptAccessCapability.PeerShare : capabilities;
    }

    private static ReflectionScriptAccessCapability GetAllowedDynCapabilities(
        DynHost host,
        ReflectionScriptAccessPolicy policy,
        DynMember member,
        bool isExtensionMember)
    {
        ReflectionScriptAccessCapability possible = GetPossibleDynCapabilities(member, isExtensionMember);
        ReflectionScriptAccessCapability allowed = ReflectionScriptAccessCapability.None;
        foreach (ReflectionScriptAccessCapability capability in EnumerateCapabilities(possible))
        {
            if (policy.CanAccess(host, member, capability, isExtensionMember))
            {
                allowed |= capability;
            }
        }

        return allowed;
    }

    private static string GetDynMemberReason(
        DynHost host,
        ReflectionScriptAccessPolicy policy,
        DynMember member,
        bool isExtensionMember,
        ReflectionScriptAccessCapability allowed)
    {
        if (!ReflectionScriptAccessPolicy.IsForeignHost(host))
        {
            return "local host";
        }

        if (HasAttribute<PeerInaccessibleDynAttribute>(member))
        {
            return "peer inaccessible attribute";
        }

        if (HasAttribute<PeerAccessibleDynAttribute>(member))
        {
            return "peer accessible attribute";
        }

        if (TryGetExplicitDynRule(host, policy, member, isExtensionMember, out ReflectionScriptAccessCapability ruleCapabilities))
        {
            return allowed == ReflectionScriptAccessCapability.None
                ? "explicit rule excludes " + FormatCapabilities(GetPossibleDynCapabilities(member, isExtensionMember)) + " (rule: " + FormatCapabilities(ruleCapabilities) + ")"
                : "explicit rule";
        }

        if (policy.RequireExplicitDynAllowRulesForForeignHosts)
        {
            return "strict Dyn policy";
        }

        return isExtensionMember ? "extension members default denied" : "data class public default";
    }

    private static bool TryGetExplicitDynRule(
        DynHost host,
        ReflectionScriptAccessPolicy policy,
        DynMember member,
        bool isExtensionMember,
        out ReflectionScriptAccessCapability capabilities)
    {
        IReadOnlyDictionary<string, ReflectionScriptAccessCapability> rules = isExtensionMember
            ? policy.DynExtensionAllowRules
            : policy.DynAllowRules;
        foreach (Type candidateType in GetDynRuleCandidateTypes(host, member))
        {
            string key = isExtensionMember
                ? ReflectionScriptAccessPolicy.GetDynExtensionMemberId(candidateType, member.Name)
                : ReflectionScriptAccessPolicy.GetDynMemberId(candidateType, member.Name);
            if (rules.TryGetValue(key, out capabilities))
            {
                return true;
            }
        }

        capabilities = ReflectionScriptAccessCapability.None;
        return false;
    }

    private static IEnumerable<Type> GetDynRuleCandidateTypes(DynHost host, DynMember member)
    {
        return new[]
            {
                host?.DataType,
                host?.DefType,
                member.MyClass?.UnderlyingType
            }
            .Where(type => type is not null)
            .Distinct();
    }

    private static bool HasAttribute<T>(DynMember member)
        where T : DynAttribute
    {
        return member.Attributes?.Any(attribute => attribute is T) == true;
    }

    private static IEnumerable<ReflectionScriptAccessCapability> EnumerateCapabilities(ReflectionScriptAccessCapability capabilities)
    {
        ReflectionScriptAccessCapability[] candidates =
        [
            ReflectionScriptAccessCapability.Read,
            ReflectionScriptAccessCapability.Write,
            ReflectionScriptAccessCapability.Execute,
            ReflectionScriptAccessCapability.Construct,
            ReflectionScriptAccessCapability.StaticRead,
            ReflectionScriptAccessCapability.StaticWrite,
            ReflectionScriptAccessCapability.StaticExecute,
            ReflectionScriptAccessCapability.PeerShare
        ];
        return candidates.Where(capability => capabilities.HasFlag(capability));
    }

    private static string FormatCapabilities(ReflectionScriptAccessCapability capabilities)
    {
        if (capabilities == ReflectionScriptAccessCapability.None)
        {
            return "-";
        }

        List<string> values = new();
        if (capabilities.HasFlag(ReflectionScriptAccessCapability.Read))
        {
            values.Add("R");
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.Write))
        {
            values.Add("W");
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.Execute))
        {
            values.Add("E");
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.Construct))
        {
            values.Add("C");
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.StaticRead))
        {
            values.Add("SR");
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.StaticWrite))
        {
            values.Add("SW");
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.StaticExecute))
        {
            values.Add("SE");
        }

        if (capabilities.HasFlag(ReflectionScriptAccessCapability.PeerShare))
        {
            values.Add("S");
        }

        return string.Join("", values);
    }

    private static string FormatDynMemberSignature(DynMember member)
    {
        if (member is not DynMethod method)
        {
            return "";
        }

        return "(" + string.Join(", ", (method.Params ?? []).Select(parameter =>
            parameter.Item1 + " : " + FormatTypeName(parameter.Item2))) + ")";
    }

    private static string FormatTypeReason(ReflectionScriptTypeAccessResult access)
    {
        return access.Reason switch
        {
            ReflectionScriptTypeAccessReason.AllowedLocalHost => "local host",
            ReflectionScriptTypeAccessReason.AllowedByPeerAccessibleAttribute => "peer accessible attribute",
            ReflectionScriptTypeAccessReason.AllowedByExplicitTypeRule => "explicit type rule",
            ReflectionScriptTypeAccessReason.AllowedByAccessibleMembers => "accessible members",
            ReflectionScriptTypeAccessReason.DeniedNullType => "null type",
            ReflectionScriptTypeAccessReason.DeniedAssemblyNotApproved => "assembly not approved",
            ReflectionScriptTypeAccessReason.DeniedByPeerInaccessibleAttribute => "peer inaccessible attribute",
            ReflectionScriptTypeAccessReason.DeniedNoAccessibleMembers => "no accessible members",
            _ => access.Reason.ToString()
        };
    }

    private static string FormatTypeName(Type type)
    {
        return type?.Name ?? "object";
    }

    private static string FormatBool(bool value)
    {
        return value ? "yes" : "no";
    }

    private static bool IsCurrentHostMemberName(string name)
    {
        return !string.IsNullOrWhiteSpace(name)
            && !name.Contains('.')
            && !name.Contains('[')
            && !name.Contains(']');
    }
}

