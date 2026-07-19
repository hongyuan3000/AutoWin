using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[Flags]
public enum ReflectionScriptAccessCapability
{
    None = 0,
    Read = 1,
    Write = 2,
    Execute = 4,
    Construct = 8,
    StaticRead = 16,
    StaticWrite = 32,
    StaticExecute = 64,
    PeerShare = 128,
    All = Read | Write | Execute | Construct | StaticRead | StaticWrite | StaticExecute | PeerShare
}

[Flags]
public enum ReflectionScriptForeignHelperAccess
{
    None = 0,
    EmInspect = 1,
    EmWrite = 2,
    EmCreate = 4,
    EmImport = 8,
    ReceptorInspect = 16,
    ReceptorReceive = 32,
    ReceptorTrial = 64,
    ReceptorAccept = 128,
    ReceptorManage = 256,
    ResultsRead = 512,
    ResultsWrite = 1024,
    AppExplain = 2048,
    AppStart = 4096,
    PolicyInspect = 8192,
    PolicyApply = 16384,
    Standard = EmInspect | ReceptorInspect | ResultsRead | AppExplain | AppStart,
    All = EmInspect | EmWrite | EmCreate | EmImport
        | ReceptorInspect | ReceptorReceive | ReceptorTrial | ReceptorAccept | ReceptorManage
        | ResultsRead | ResultsWrite
        | AppExplain | AppStart
        | PolicyInspect | PolicyApply
}

[Serializable]
public sealed class ReflectionScriptAccessPolicy
{
    public const string ForeignHostAttachmentKey = "ReflectionScript.IsForeignHost";
    public const string HostAccessPolicyAttachmentKey = "ReflectionScript.AccessPolicy";

    private readonly Dictionary<string, ReflectionScriptAccessCapability> clrAllowRules = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ReflectionScriptAccessCapability> dynAllowRules = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ReflectionScriptAccessCapability> dynExtensionAllowRules = new(StringComparer.Ordinal);
    private readonly HashSet<string> approvedAssemblyNames = new(StringComparer.Ordinal);
    private readonly List<ReflectionScriptAppLaunchRule> appLaunchRules = [];

    public bool RequireExplicitClrAllowRulesForForeignHosts { get; init; }

    public bool RequireExplicitDynAllowRulesForForeignHosts { get; init; }

    public bool RequireApprovedAssemblyForForeignClrAccess { get; init; }

    public bool RequireSafeReflectionScriptForForeignExtensionMembers { get; set; }

    public ReflectionScriptForeignHelperAccess ForeignHelperAccess { get; set; } = ReflectionScriptForeignHelperAccess.Standard;

    public IReadOnlyDictionary<string, ReflectionScriptAccessCapability> ClrAllowRules => this.clrAllowRules;

    public IReadOnlyDictionary<string, ReflectionScriptAccessCapability> DynAllowRules => this.dynAllowRules;

    public IReadOnlyDictionary<string, ReflectionScriptAccessCapability> DynExtensionAllowRules => this.dynExtensionAllowRules;

    public IReadOnlySet<string> ApprovedAssemblyNames => this.approvedAssemblyNames;

    public IReadOnlySet<string> AppLaunchAllowRules => this.appLaunchRules
        .Select(rule => rule.AppPath)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ReflectionScriptAppLaunchRule> AppLaunchRules => this.appLaunchRules;

    public static void SetForeignHost(DynHost host, bool isForeign = true)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.Attachments[ForeignHostAttachmentKey] = isForeign;
    }

    public static bool IsForeignHost(DynHost host)
    {
        if (host is null)
        {
            return false;
        }

        return host.Attachments.TryGetValue(ForeignHostAttachmentKey, out object value)
            && value is bool isForeign
            && isForeign;
    }

    public static void SetHostAccessPolicy(DynHost host, ReflectionScriptAccessPolicy accessPolicy)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (accessPolicy is null)
        {
            host.Attachments.Remove(HostAccessPolicyAttachmentKey);
            return;
        }

        host.Attachments[HostAccessPolicyAttachmentKey] = accessPolicy;
    }

    public static bool TryGetHostAccessPolicy(DynHost host, out ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy = null;
        if (host is null)
        {
            return false;
        }

        if (host.Attachments.TryGetValue(HostAccessPolicyAttachmentKey, out object value)
            && value is ReflectionScriptAccessPolicy policy)
        {
            accessPolicy = policy;
            return true;
        }

        return false;
    }

    public bool CanAccess(DynHost host, DynMember member)
    {
        return CanAccess(host, member, ReflectionScriptAccessCapability.Read);
    }

    public bool CanAccess(
        DynHost host,
        DynMember member,
        ReflectionScriptAccessCapability capability,
        bool isExtensionMember = false)
    {
        ArgumentNullException.ThrowIfNull(member);

        if (capability == ReflectionScriptAccessCapability.PeerShare)
        {
            if (!isExtensionMember)
            {
                return false;
            }

            if (HasAttribute<PeerInaccessibleDynAttribute>(member.Attributes))
            {
                return false;
            }

            if (HasAttribute<PeerAccessibleDynAttribute>(member.Attributes))
            {
                return true;
            }

            return TryGetDynAllowedCapabilities(host, member, isExtensionMember, out ReflectionScriptAccessCapability peerShareCapabilities)
                && peerShareCapabilities.HasFlag(ReflectionScriptAccessCapability.PeerShare);
        }

        if (!IsForeignHost(host))
        {
            return true;
        }

        if (HasAttribute<PeerInaccessibleDynAttribute>(member.Attributes))
        {
            return false;
        }

        if (HasAttribute<PeerAccessibleDynAttribute>(member.Attributes))
        {
            return true;
        }

        if (TryGetDynAllowedCapabilities(host, member, isExtensionMember, out ReflectionScriptAccessCapability allowedCapabilities))
        {
            return allowedCapabilities.HasFlag(capability);
        }

        if (this.RequireExplicitDynAllowRulesForForeignHosts)
        {
            return false;
        }

        if (isExtensionMember)
        {
            return false;
        }

        Type memberClassType = member.MyClass?.UnderlyingType;
        bool memberBelongsToDataClass = host?.Data is not null
            && memberClassType is not null
            && memberClassType != typeof(object)
            && memberClassType.IsAssignableFrom(host.Data.GetType());

        return memberBelongsToDataClass;
    }

    public bool CanUseForeignHelper(DynHost host, ReflectionScriptForeignHelperAccess capability)
    {
        if (!IsForeignHost(host))
        {
            return true;
        }

        if (capability == ReflectionScriptForeignHelperAccess.None)
        {
            return true;
        }

        return (this.ForeignHelperAccess & capability) == capability;
    }

    public void ApproveAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ApproveAssemblyName(assembly.GetName().Name);
    }

    public void ApproveAssemblyName(string assemblyName)
    {
        if (!string.IsNullOrWhiteSpace(assemblyName))
        {
            this.approvedAssemblyNames.Add(assemblyName.Trim());
        }
    }

    public void AllowClrMember(MemberInfo member, ReflectionScriptAccessCapability capabilities)
    {
        ArgumentNullException.ThrowIfNull(member);
        AllowClrRule(GetClrMemberId(member), capabilities);
    }

    public void AllowClrType(Type type, ReflectionScriptAccessCapability capabilities)
    {
        ArgumentNullException.ThrowIfNull(type);
        AllowClrRule(GetClrTypeId(type), capabilities);
    }

    public void AllowDynMember(Type dataType, string memberName, ReflectionScriptAccessCapability capabilities)
    {
        AllowDynRule(GetDynMemberId(dataType, memberName), capabilities);
    }

    public void AllowDynExtensionMember(Type dataType, string memberName, ReflectionScriptAccessCapability capabilities)
    {
        AllowDynExtensionRule(GetDynExtensionMemberId(dataType, memberName), capabilities);
    }

    public void AllowClrRule(string ruleId, ReflectionScriptAccessCapability capabilities)
    {
        MergeCapability(this.clrAllowRules, NormalizeRuleId(ruleId), capabilities);
    }

    public void AllowDynRule(string ruleId, ReflectionScriptAccessCapability capabilities)
    {
        MergeCapability(this.dynAllowRules, NormalizeRuleId(ruleId), capabilities);
    }

    public void AllowDynExtensionRule(string ruleId, ReflectionScriptAccessCapability capabilities)
    {
        MergeCapability(this.dynExtensionAllowRules, NormalizeRuleId(ruleId), capabilities);
    }

    public bool RemoveClrRule(string ruleId)
    {
        return this.clrAllowRules.Remove(NormalizeRuleId(ruleId));
    }

    public bool RemoveDynRule(string ruleId)
    {
        return this.dynAllowRules.Remove(NormalizeRuleId(ruleId));
    }

    public bool RemoveDynExtensionRule(string ruleId)
    {
        return this.dynExtensionAllowRules.Remove(NormalizeRuleId(ruleId));
    }

    public void AllowAppLaunch(string appPathOrName)
    {
        AllowAppLaunch(appPathOrName, ReflectionScriptAppLaunchArgumentMode.AnyArguments, "");
    }

    public void AllowAppLaunch(
        string appPathOrName,
        ReflectionScriptAppLaunchArgumentMode argumentMode,
        string argumentPrefix = "")
    {
        string appRule = NormalizeAppLaunchRule(appPathOrName);
        string prefix = argumentPrefix?.Trim() ?? "";
        if (argumentMode == ReflectionScriptAppLaunchArgumentMode.StartsWith && string.IsNullOrWhiteSpace(prefix))
        {
            throw new ArgumentException("Argument prefix is required for StartsWith app launch rules.", nameof(argumentPrefix));
        }

        this.appLaunchRules.RemoveAll(rule =>
            string.Equals(rule.AppPath, appRule, StringComparison.OrdinalIgnoreCase)
            && rule.ArgumentMode == argumentMode
            && string.Equals(rule.ArgumentPrefix, prefix, StringComparison.Ordinal));
        this.appLaunchRules.Add(new ReflectionScriptAppLaunchRule
        {
            AppPath = appRule,
            ArgumentMode = argumentMode,
            ArgumentPrefix = prefix
        });
    }

    public bool RemoveAppLaunchRule(string appPathOrName)
    {
        string appRule = NormalizeAppLaunchRule(appPathOrName);
        return this.appLaunchRules.RemoveAll(rule =>
            string.Equals(rule.AppPath, appRule, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    public ReflectionScriptAppLaunchDecision GetAppLaunchDecision(DynHost host, string appPath)
    {
        return GetAppLaunchDecision(host, appPath, "");
    }

    public ReflectionScriptAppLaunchDecision GetAppLaunchDecision(DynHost host, string appPath, string arguments)
    {
        string normalizedPath = NormalizeAppLaunchInput(appPath);
        string appName = GetAppLaunchName(normalizedPath);
        string normalizedArguments = arguments ?? "";
        ReflectionScriptAppLaunchDecision decision = new()
        {
            AppPath = normalizedPath,
            AppName = appName,
            Arguments = normalizedArguments,
            IsForeignHost = IsForeignHost(host)
        };

        if (string.IsNullOrWhiteSpace(normalizedPath))
        {
            decision.Allowed = false;
            decision.Reason = "App path is required.";
            SetAppLaunchDeniedDiagnostic(decision);
            return decision;
        }

        if (!IsForeignHost(host))
        {
            decision.Allowed = true;
            decision.ArgumentsAllowed = true;
            decision.Reason = "Local host app launch is unrestricted.";
            return decision;
        }

        foreach (string candidate in GetAppLaunchCandidates(normalizedPath))
        {
            foreach (ReflectionScriptAppLaunchRule rule in this.appLaunchRules.Where(rule =>
                string.Equals(rule.AppPath, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                ReflectionScriptAppLaunchArgumentDecision argumentDecision = rule.EvaluateArguments(normalizedArguments);
                if (argumentDecision.Allowed)
                {
                    decision.Allowed = true;
                    decision.ArgumentsAllowed = true;
                    decision.MatchedRule = rule.AppPath;
                    decision.MatchedArgumentRule = rule.ArgumentText;
                    decision.ArgumentMode = rule.ArgumentMode.ToString();
                    decision.ArgumentPrefix = rule.ArgumentPrefix;
                    decision.Reason = "Matched app launch allow rule.";
                    return decision;
                }

                decision.MatchedRule = rule.AppPath;
                decision.MatchedArgumentRule = rule.ArgumentText;
                decision.ArgumentMode = rule.ArgumentMode.ToString();
                decision.ArgumentPrefix = rule.ArgumentPrefix;
                decision.ArgumentsAllowed = false;
                decision.Reason = argumentDecision.Reason;
            }
        }

        decision.Allowed = false;
        decision.Reason = string.IsNullOrWhiteSpace(decision.MatchedRule)
            ? "Foreign host app launch denied: no matching allow rule."
            : decision.Reason;
        SetAppLaunchDeniedDiagnostic(decision);
        return decision;
    }

    private static void SetAppLaunchDeniedDiagnostic(ReflectionScriptAppLaunchDecision decision)
    {
        if (decision is null)
        {
            return;
        }

        decision.ErrorKind = ReflectionScriptResult.KindAppLaunch;
        decision.ErrorCode = ReflectionScriptResult.CodeAppLaunchDenied;
    }

    public bool CanAccessClrMember(DynHost host, MemberInfo member)
    {
        return CanAccessClrMember(host, member, ReflectionScriptAccessCapability.Read);
    }

    public bool CanAccessClrMember(DynHost host, MemberInfo member, ReflectionScriptAccessCapability capability)
    {
        ArgumentNullException.ThrowIfNull(member);

        if (!IsForeignHost(host))
        {
            return true;
        }

        Type declaringType = member.DeclaringType;
        if (!CanUseClrType(host, declaringType))
        {
            return false;
        }

        if (member.GetCustomAttribute<PeerInaccessibleDynAttribute>(inherit: true) is not null)
        {
            return false;
        }

        if (member.GetCustomAttribute<PeerAccessibleDynAttribute>(inherit: true) is not null)
        {
            return true;
        }

        if (TryGetAllowedCapabilities(member, out ReflectionScriptAccessCapability allowedCapabilities))
        {
            return allowedCapabilities.HasFlag(capability);
        }

        if (this.RequireExplicitClrAllowRulesForForeignHosts)
        {
            return false;
        }

        bool memberBelongsToDataClass = host?.Data is not null
            && declaringType is not null
            && declaringType.IsAssignableFrom(host.Data.GetType());

        return memberBelongsToDataClass && IsPublicSurface(member);
    }

    public bool CanAccessClrType(DynHost host, Type type, ReflectionScriptAccessCapability capability)
    {
        if (type is null)
        {
            return false;
        }

        if (!IsForeignHost(host))
        {
            return true;
        }

        if (this.RequireApprovedAssemblyForForeignClrAccess
            && !this.approvedAssemblyNames.Contains(type.Assembly.GetName().Name))
        {
            return false;
        }

        if (type.GetCustomAttribute<PeerInaccessibleDynAttribute>(inherit: true) is not null)
        {
            return false;
        }

        if (type.GetCustomAttribute<PeerAccessibleDynAttribute>(inherit: true) is not null)
        {
            return true;
        }

        if (this.clrAllowRules.TryGetValue(GetClrTypeId(type), out ReflectionScriptAccessCapability allowedCapabilities))
        {
            return allowedCapabilities.HasFlag(capability);
        }

        return !this.RequireExplicitClrAllowRulesForForeignHosts;
    }

    public ReflectionScriptTypeAccessResult GetClrTypeAccess(DynHost host, Type type)
    {
        if (type is null)
        {
            return new ReflectionScriptTypeAccessResult(false, ReflectionScriptTypeAccessReason.DeniedNullType);
        }

        if (!IsForeignHost(host))
        {
            return new ReflectionScriptTypeAccessResult(
                true,
                ReflectionScriptTypeAccessReason.AllowedLocalHost,
                ReflectionScriptAccessCapability.All);
        }

        if (this.RequireApprovedAssemblyForForeignClrAccess
            && !this.approvedAssemblyNames.Contains(type.Assembly.GetName().Name))
        {
            return new ReflectionScriptTypeAccessResult(false, ReflectionScriptTypeAccessReason.DeniedAssemblyNotApproved);
        }

        if (type.GetCustomAttribute<PeerInaccessibleDynAttribute>(inherit: true) is not null)
        {
            return new ReflectionScriptTypeAccessResult(false, ReflectionScriptTypeAccessReason.DeniedByPeerInaccessibleAttribute);
        }

        if (type.GetCustomAttribute<PeerAccessibleDynAttribute>(inherit: true) is not null)
        {
            return new ReflectionScriptTypeAccessResult(
                true,
                ReflectionScriptTypeAccessReason.AllowedByPeerAccessibleAttribute,
                ReflectionScriptAccessCapability.All);
        }

        if (TryGetClrTypeAllowedCapabilities(type, out ReflectionScriptAccessCapability explicitCapabilities)
            && explicitCapabilities != ReflectionScriptAccessCapability.None)
        {
            return new ReflectionScriptTypeAccessResult(
                true,
                ReflectionScriptTypeAccessReason.AllowedByExplicitTypeRule,
                explicitCapabilities);
        }

        ReflectionScriptAccessCapability memberCapabilities = GetAccessibleClrTypeMemberCapabilities(
            host,
            type,
            out int allowedMemberCount);
        if (allowedMemberCount > 0)
        {
            return new ReflectionScriptTypeAccessResult(
                true,
                ReflectionScriptTypeAccessReason.AllowedByAccessibleMembers,
                memberCapabilities,
                allowedMemberCount);
        }

        return new ReflectionScriptTypeAccessResult(false, ReflectionScriptTypeAccessReason.DeniedNoAccessibleMembers);
    }

    public static string GetClrMemberId(MemberInfo member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return member switch
        {
            ConstructorInfo constructor => "C:" + GetTypeName(constructor.DeclaringType) + "(" + FormatParameters(constructor.GetParameters()) + ")",
            MethodInfo method => "M:" + GetTypeName(method.DeclaringType) + "." + method.Name + "(" + FormatParameters(method.GetParameters()) + ")",
            PropertyInfo property => "P:" + GetTypeName(property.DeclaringType) + "." + property.Name,
            FieldInfo field => "F:" + GetTypeName(field.DeclaringType) + "." + field.Name,
            _ => member.MemberType + ":" + GetTypeName(member.DeclaringType) + "." + member.Name
        };
    }

    public static string GetClrTypeId(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return "T:" + GetTypeName(type);
    }

    public static string GetDynMemberId(Type dataType, string memberName)
    {
        ArgumentNullException.ThrowIfNull(dataType);
        if (string.IsNullOrWhiteSpace(memberName))
        {
            throw new ArgumentException("Member name is required.", nameof(memberName));
        }

        return "D:" + GetTypeName(dataType) + "." + memberName.Trim();
    }

    public static string GetDynExtensionMemberId(Type dataType, string memberName)
    {
        ArgumentNullException.ThrowIfNull(dataType);
        if (string.IsNullOrWhiteSpace(memberName))
        {
            throw new ArgumentException("Member name is required.", nameof(memberName));
        }

        return "E:" + GetTypeName(dataType) + "." + memberName.Trim();
    }

    private static bool HasAttribute<T>(DynAttribute[] attributes)
        where T : DynAttribute
    {
        return attributes?.Any(attribute => attribute is T) == true;
    }

    private static bool IsPublicSurface(MemberInfo member)
    {
        return member switch
        {
            FieldInfo field => field.IsPublic,
            PropertyInfo property => HasPublicAccessor(property),
            MethodInfo method => method.IsPublic,
            _ => false
        };
    }

    private static bool HasPublicAccessor(PropertyInfo property)
    {
        MethodInfo getter = property.GetGetMethod();
        MethodInfo setter = property.GetSetMethod();
        return getter?.IsPublic == true || setter?.IsPublic == true;
    }

    private bool TryGetAllowedCapabilities(MemberInfo member, out ReflectionScriptAccessCapability capabilities)
    {
        if (this.clrAllowRules.TryGetValue(GetClrMemberId(member), out capabilities))
        {
            return true;
        }

        if (member.DeclaringType is not null
            && this.clrAllowRules.TryGetValue(GetClrTypeId(member.DeclaringType), out capabilities))
        {
            return true;
        }

        capabilities = ReflectionScriptAccessCapability.None;
        return false;
    }

    private bool TryGetClrTypeAllowedCapabilities(Type type, out ReflectionScriptAccessCapability capabilities)
    {
        return this.clrAllowRules.TryGetValue(GetClrTypeId(type), out capabilities);
    }

    private ReflectionScriptAccessCapability GetAccessibleClrTypeMemberCapabilities(
        DynHost host,
        Type type,
        out int allowedMemberCount)
    {
        const BindingFlags staticFlags = BindingFlags.Public | BindingFlags.Static;
        ReflectionScriptAccessCapability capabilities = ReflectionScriptAccessCapability.None;
        allowedMemberCount = 0;

        foreach (ConstructorInfo constructor in type.GetConstructors())
        {
            if (CanAccessClrMember(host, constructor, ReflectionScriptAccessCapability.Construct))
            {
                capabilities |= ReflectionScriptAccessCapability.Construct;
                allowedMemberCount++;
            }
        }

        foreach (PropertyInfo property in type.GetProperties(staticFlags))
        {
            ReflectionScriptAccessCapability propertyCapabilities = ReflectionScriptAccessCapability.None;
            if (CanAccessClrMember(host, property, ReflectionScriptAccessCapability.StaticRead))
            {
                propertyCapabilities |= ReflectionScriptAccessCapability.StaticRead;
            }

            if (CanAccessClrMember(host, property, ReflectionScriptAccessCapability.StaticWrite))
            {
                propertyCapabilities |= ReflectionScriptAccessCapability.StaticWrite;
            }

            if (propertyCapabilities != ReflectionScriptAccessCapability.None)
            {
                capabilities |= propertyCapabilities;
                allowedMemberCount++;
            }
        }

        foreach (FieldInfo field in type.GetFields(staticFlags))
        {
            ReflectionScriptAccessCapability fieldCapabilities = ReflectionScriptAccessCapability.None;
            if (CanAccessClrMember(host, field, ReflectionScriptAccessCapability.StaticRead))
            {
                fieldCapabilities |= ReflectionScriptAccessCapability.StaticRead;
            }

            if (CanAccessClrMember(host, field, ReflectionScriptAccessCapability.StaticWrite))
            {
                fieldCapabilities |= ReflectionScriptAccessCapability.StaticWrite;
            }

            if (fieldCapabilities != ReflectionScriptAccessCapability.None)
            {
                capabilities |= fieldCapabilities;
                allowedMemberCount++;
            }
        }

        foreach (MethodInfo method in type.GetMethods(staticFlags).Where(method => !method.IsSpecialName))
        {
            if (CanAccessClrMember(host, method, ReflectionScriptAccessCapability.StaticExecute))
            {
                capabilities |= ReflectionScriptAccessCapability.StaticExecute;
                allowedMemberCount++;
            }
        }

        return capabilities;
    }

    private static void MergeCapability(
        Dictionary<string, ReflectionScriptAccessCapability> rules,
        string key,
        ReflectionScriptAccessCapability capabilities)
    {
        if (rules.TryGetValue(key, out ReflectionScriptAccessCapability existing))
        {
            rules[key] = existing | capabilities;
            return;
        }

        rules[key] = capabilities;
    }

    private static string NormalizeRuleId(string ruleId)
    {
        if (string.IsNullOrWhiteSpace(ruleId))
        {
            throw new ArgumentException("Rule id is required.", nameof(ruleId));
        }

        return ruleId.Trim();
    }

    private static string NormalizeAppLaunchRule(string appPathOrName)
    {
        string normalized = NormalizeAppLaunchInput(appPathOrName);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new ArgumentException("App launch rule is required.", nameof(appPathOrName));
        }

        return IsRootedAppPath(normalized)
            ? NormalizeRootedAppPath(normalized)
            : normalized;
    }

    private static IEnumerable<string> GetAppLaunchCandidates(string appPath)
    {
        if (string.IsNullOrWhiteSpace(appPath))
        {
            yield break;
        }

        if (IsRootedAppPath(appPath))
        {
            yield return NormalizeRootedAppPath(appPath);
        }

        string appName = GetAppLaunchName(appPath);
        if (!string.IsNullOrWhiteSpace(appName))
        {
            yield return appName;
        }
    }

    private static string NormalizeAppLaunchInput(string appPath)
    {
        if (string.IsNullOrWhiteSpace(appPath))
        {
            return "";
        }

        string expanded = Environment.ExpandEnvironmentVariables(appPath.Trim().Trim('"'));
        return IsRootedAppPath(expanded)
            ? NormalizeRootedAppPath(expanded)
            : expanded;
    }

    private static string NormalizeRootedAppPath(string appPath)
    {
        try
        {
            return Path.GetFullPath(appPath);
        }
        catch
        {
            return appPath;
        }
    }

    private static bool IsRootedAppPath(string appPath)
    {
        return !string.IsNullOrWhiteSpace(appPath) && Path.IsPathRooted(appPath);
    }

    private static string GetAppLaunchName(string appPath)
    {
        if (string.IsNullOrWhiteSpace(appPath))
        {
            return "";
        }

        try
        {
            return Path.GetFileName(appPath);
        }
        catch
        {
            return appPath;
        }
    }

    private bool TryGetDynAllowedCapabilities(
        DynHost host,
        DynMember member,
        bool isExtensionMember,
        out ReflectionScriptAccessCapability capabilities)
    {
        Dictionary<string, ReflectionScriptAccessCapability> rules = isExtensionMember
            ? this.dynExtensionAllowRules
            : this.dynAllowRules;
        Type[] candidateTypes = GetDynRuleCandidateTypes(host, member);
        foreach (Type candidateType in candidateTypes)
        {
            string key = isExtensionMember
                ? GetDynExtensionMemberId(candidateType, member.Name)
                : GetDynMemberId(candidateType, member.Name);
            if (rules.TryGetValue(key, out capabilities))
            {
                return true;
            }
        }

        capabilities = ReflectionScriptAccessCapability.None;
        return false;
    }

    private static Type[] GetDynRuleCandidateTypes(DynHost host, DynMember member)
    {
        return new[]
            {
                host?.DataType,
                host?.DefType,
                member.MyClass?.UnderlyingType
            }
            .Where(type => type is not null)
            .Distinct()
            .ToArray();
    }

    private bool CanUseClrType(DynHost host, Type type)
    {
        if (type is null)
        {
            return false;
        }

        if (!IsForeignHost(host))
        {
            return true;
        }

        if (this.RequireApprovedAssemblyForForeignClrAccess
            && !this.approvedAssemblyNames.Contains(type.Assembly.GetName().Name))
        {
            return false;
        }

        return type.GetCustomAttribute<PeerInaccessibleDynAttribute>(inherit: true) is null;
    }

    private static string FormatParameters(ParameterInfo[] parameters)
    {
        return string.Join(",", parameters.Select(parameter => GetTypeName(parameter.ParameterType)));
    }

    private static string GetTypeName(Type type)
    {
        if (type is null)
        {
            return "";
        }

        return type.FullName ?? type.Name;
    }
}

