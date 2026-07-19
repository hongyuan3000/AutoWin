using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptAccessPolicyDocument
{
    public int SchemaVersion { get; set; } = 1;

    public string Mode { get; set; } = "local";

    public bool RequireExplicitClrAllowRulesForForeignHosts { get; set; }

    public bool RequireExplicitDynAllowRulesForForeignHosts { get; set; }

    public bool RequireApprovedAssemblyForForeignClrAccess { get; set; }

    public bool RequireSafeReflectionScriptForForeignExtensionMembers { get; set; }

    public ReflectionScriptForeignHelperAccess ForeignHelperAccess { get; set; } = ReflectionScriptForeignHelperAccess.Standard;

    public List<string> ApprovedAssemblies { get; set; } = [];

    public SortedDictionary<string, string> ClrAllowRules { get; set; } = new(StringComparer.Ordinal);

    public SortedDictionary<string, string> DynAllowRules { get; set; } = new(StringComparer.Ordinal);

    public SortedDictionary<string, string> DynExtensionAllowRules { get; set; } = new(StringComparer.Ordinal);

    public List<string> AppLaunchAllowRules { get; set; } = [];

    public List<ReflectionScriptAppLaunchRuleDocument> AppLaunchRules { get; set; } = [];
}

public sealed class ReflectionScriptAppLaunchRuleDocument
{
    public string AppPath { get; set; } = "";

    public ReflectionScriptAppLaunchArgumentMode ArgumentMode { get; set; } = ReflectionScriptAppLaunchArgumentMode.AnyArguments;

    public string ArgumentPrefix { get; set; } = "";
}

public static class ReflectionScriptAccessPolicyJson
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Export(DynHost host, ReflectionScriptAccessPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(policy);
        return JsonSerializer.Serialize(CreateDocument(host, policy), JsonOptions);
    }

    public static ReflectionScriptAccessPolicy ImportAndAttach(DynHost host, string json)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Policy JSON is empty.", nameof(json));
        }

        ReflectionScriptAccessPolicyDocument document = JsonSerializer.Deserialize<ReflectionScriptAccessPolicyDocument>(json, JsonOptions)
            ?? throw new InvalidOperationException("Policy JSON did not contain a policy document.");
        if (document.SchemaVersion != 1)
        {
            throw new InvalidOperationException("Unsupported ReflectionScript policy JSON schema version: " + document.SchemaVersion);
        }

        ReflectionScriptAccessPolicy policy = CreatePolicy(document);
        ApplyMode(host, document.Mode);
        ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, policy);
        return policy;
    }

    private static ReflectionScriptAccessPolicyDocument CreateDocument(DynHost host, ReflectionScriptAccessPolicy policy)
    {
        return new ReflectionScriptAccessPolicyDocument
        {
            Mode = ReflectionScriptAccessPolicy.IsForeignHost(host) ? "foreign" : "local",
            RequireExplicitClrAllowRulesForForeignHosts = policy.RequireExplicitClrAllowRulesForForeignHosts,
            RequireExplicitDynAllowRulesForForeignHosts = policy.RequireExplicitDynAllowRulesForForeignHosts,
            RequireApprovedAssemblyForForeignClrAccess = policy.RequireApprovedAssemblyForForeignClrAccess,
            RequireSafeReflectionScriptForForeignExtensionMembers = policy.RequireSafeReflectionScriptForForeignExtensionMembers,
            ForeignHelperAccess = policy.ForeignHelperAccess,
            ApprovedAssemblies = policy.ApprovedAssemblyNames
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList(),
            ClrAllowRules = ToDocumentRules(policy.ClrAllowRules),
            DynAllowRules = ToDocumentRules(policy.DynAllowRules),
            DynExtensionAllowRules = ToDocumentRules(policy.DynExtensionAllowRules),
            AppLaunchRules = policy.AppLaunchRules
                .OrderBy(rule => rule.AppPath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(rule => rule.ArgumentMode)
                .ThenBy(rule => rule.ArgumentPrefix, StringComparer.Ordinal)
                .Select(rule => new ReflectionScriptAppLaunchRuleDocument
                {
                    AppPath = rule.AppPath,
                    ArgumentMode = rule.ArgumentMode,
                    ArgumentPrefix = rule.ArgumentPrefix
                })
                .ToList()
        };
    }

    private static ReflectionScriptAccessPolicy CreatePolicy(ReflectionScriptAccessPolicyDocument document)
    {
        ReflectionScriptAccessPolicy policy = new()
        {
            RequireExplicitClrAllowRulesForForeignHosts = document.RequireExplicitClrAllowRulesForForeignHosts,
            RequireExplicitDynAllowRulesForForeignHosts = document.RequireExplicitDynAllowRulesForForeignHosts,
            RequireApprovedAssemblyForForeignClrAccess = document.RequireApprovedAssemblyForForeignClrAccess,
            RequireSafeReflectionScriptForForeignExtensionMembers = document.RequireSafeReflectionScriptForForeignExtensionMembers,
            ForeignHelperAccess = document.ForeignHelperAccess
        };

        foreach (string assemblyName in document.ApprovedAssemblies ?? [])
        {
            policy.ApproveAssemblyName(assemblyName);
        }

        AddRules(document.ClrAllowRules, policy.AllowClrRule);
        AddRules(document.DynAllowRules, policy.AllowDynRule);
        AddRules(document.DynExtensionAllowRules, policy.AllowDynExtensionRule);
        foreach (string rule in document.AppLaunchAllowRules ?? [])
        {
            policy.AllowAppLaunch(rule);
        }

        foreach (ReflectionScriptAppLaunchRuleDocument rule in document.AppLaunchRules ?? [])
        {
            policy.AllowAppLaunch(rule.AppPath, rule.ArgumentMode, rule.ArgumentPrefix);
        }

        return policy;
    }

    private static SortedDictionary<string, string> ToDocumentRules(IReadOnlyDictionary<string, ReflectionScriptAccessCapability> rules)
    {
        SortedDictionary<string, string> result = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, ReflectionScriptAccessCapability> rule in rules.OrderBy(rule => rule.Key, StringComparer.Ordinal))
        {
            result[rule.Key] = rule.Value.ToString();
        }

        return result;
    }

    private static void AddRules(
        IReadOnlyDictionary<string, string> rules,
        Action<string, ReflectionScriptAccessCapability> addRule)
    {
        if (rules is null)
        {
            return;
        }

        foreach (KeyValuePair<string, string> rule in rules)
        {
            if (!Enum.TryParse(rule.Value, ignoreCase: true, out ReflectionScriptAccessCapability capabilities))
            {
                throw new InvalidOperationException("Invalid access capability '" + rule.Value + "' for rule " + rule.Key + ".");
            }

            addRule(rule.Key, capabilities);
        }
    }

    private static void ApplyMode(DynHost host, string mode)
    {
        mode = mode?.Trim();
        if (string.Equals(mode, "foreign", StringComparison.OrdinalIgnoreCase))
        {
            ReflectionScriptAccessPolicy.SetForeignHost(host);
            return;
        }

        if (string.IsNullOrWhiteSpace(mode) || string.Equals(mode, "local", StringComparison.OrdinalIgnoreCase))
        {
            ReflectionScriptAccessPolicy.SetForeignHost(host, isForeign: false);
            return;
        }

        throw new InvalidOperationException("Unknown ReflectionScript policy mode: " + mode);
    }
}

