using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypePromotionReconcileResult
{
    public string ReplacementTypeName { get; init; } = "";

    public string PackageDirectoryOrRoot { get; init; } = "";

    public ReflectionScriptPrototypePromotionReconcileEntry[] Entries { get; init; } = [];

    public int RemovedCount => this.Entries.Count(entry => entry.Action == ReflectionScriptPrototypePromotionReconcileAction.Removed);

    public int KeptCount => this.Entries.Count(entry => entry.Action == ReflectionScriptPrototypePromotionReconcileAction.Kept);

    public int IgnoredCount => this.Entries.Count(entry => entry.Action == ReflectionScriptPrototypePromotionReconcileAction.Ignored);
}

public sealed class ReflectionScriptPrototypePromotionReconcileEntry
{
    public ReflectionScriptPrototypePromotionReconcileAction Action { get; init; }

    public string ExtensionMemberKey { get; init; } = "";

    public string IdentityRoot { get; init; } = "";

    public string IdentityFork { get; init; } = "";

    public bool IsMainFork { get; init; }

    public string ScriptHash { get; init; } = "";

    public string Reason { get; init; } = "";
}

public enum ReflectionScriptPrototypePromotionReconcileAction
{
    Kept,
    Removed,
    Ignored
}

public sealed class ReflectionScriptPrototypePromotionReconciler
{
    private readonly ReflectionScriptPrototypeSourceLocator sourceLocator;

    public ReflectionScriptPrototypePromotionReconciler(ReflectionScriptPrototypeSourceLocator sourceLocator = null)
    {
        this.sourceLocator = sourceLocator ?? new ReflectionScriptPrototypeSourceLocator();
    }

    public ReflectionScriptPrototypePromotionReconcileResult Reconcile(
        DynHost host,
        Type replacementType,
        string packageDirectoryOrRoot = null)
    {
        return ReconcileCore(host, replacementType, packageDirectoryOrRoot, mutateHost: true);
    }

    public ReflectionScriptPrototypePromotionReconcileResult Preview(
        DynHost host,
        Type replacementType,
        string packageDirectoryOrRoot = null)
    {
        return ReconcileCore(host, replacementType, packageDirectoryOrRoot, mutateHost: false);
    }

    private ReflectionScriptPrototypePromotionReconcileResult ReconcileCore(
        DynHost host,
        Type replacementType,
        string packageDirectoryOrRoot,
        bool mutateHost)
    {
        if (host is null)
        {
            throw new ArgumentNullException(nameof(host));
        }

        if (replacementType is null)
        {
            throw new ArgumentNullException(nameof(replacementType));
        }

        HashSet<string> translatedHashes = FindTranslatedGeneratedHashes(replacementType, packageDirectoryOrRoot);
        List<ReflectionScriptPrototypePromotionReconcileEntry> entries = [];
        KeyValuePair<string, DynMember>[] scriptMembers = host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .Where(item => item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod)
            .ToArray();
        foreach (IGrouping<string, KeyValuePair<string, DynMember>> group in scriptMembers.GroupBy(
            item => ReflectionScriptExtensionMemberIdentity.Parse(DynHost.GetExtensionMemberLocalName(item.Key)).RootName,
            StringComparer.Ordinal))
        {
            KeyValuePair<string, DynMember>? main = group
                .Cast<KeyValuePair<string, DynMember>?>()
                .FirstOrDefault(item => ReflectionScriptExtensionMemberIdentity.Parse(DynHost.GetExtensionMemberLocalName(item.Value.Key)).IsMainFork);
            if (main is null)
            {
                foreach (KeyValuePair<string, DynMember> fork in group)
                {
                    RemoveMember(host, entries, fork, "Removed fork because its main fork is not present after promotion.", mutateHost);
                }

                continue;
            }

            string mainHash = ReflectionScriptFingerprint.GetOrCreate(main.Value.Value).CombinedFingerprintHex;
            bool mainIsCompiled = translatedHashes.Contains(mainHash);
            foreach (KeyValuePair<string, DynMember> item in group)
            {
                if (mainIsCompiled)
                {
                    RemoveMember(
                        host,
                        entries,
                        item,
                        ReflectionScriptExtensionMemberIdentity.Parse(DynHost.GetExtensionMemberLocalName(item.Key)).IsMainFork
                            ? "Removed main fork because a translated compiled member has the same script fingerprint."
                            : "Removed fork because its main fork was replaced by translated compiled code.",
                        mutateHost);
                }
                else
                {
                    KeepMember(
                        entries,
                        item,
                        translatedHashes.Count == 0
                            ? "Kept because no translated compiled script metadata was available."
                            : "Kept because no translated compiled member has the main fork fingerprint.");
                }
            }
        }

        if (mutateHost)
        {
            host.RebuildAttachedExtensionMembers();
        }

        return new ReflectionScriptPrototypePromotionReconcileResult
        {
            ReplacementTypeName = replacementType.FullName ?? replacementType.Name,
            PackageDirectoryOrRoot = packageDirectoryOrRoot ?? "",
            Entries = entries.ToArray()
        };
    }

    private HashSet<string> FindTranslatedGeneratedHashes(Type replacementType, string packageDirectoryOrRoot)
    {
        HashSet<string> hashes = [];
        foreach (MemberInfo member in replacementType.GetMembers(BindingFlags.Public | BindingFlags.Instance))
        {
            if (member.MemberType is not (MemberTypes.Method or MemberTypes.Property))
            {
                continue;
            }

            ScriptSourceDynAttribute attribute = member.GetCustomAttribute<ScriptSourceDynAttribute>(inherit: false);
            if (attribute is null || string.IsNullOrWhiteSpace(attribute.ScriptHash))
            {
                continue;
            }

            string hash = attribute.ScriptHash.Trim().ToUpperInvariant();
            if (IsTranslatedGeneratedMember(packageDirectoryOrRoot, hash, member.Name))
            {
                hashes.Add(hash);
            }
        }

        return hashes;
    }

    private bool IsTranslatedGeneratedMember(string packageDirectoryOrRoot, string hash, string generatedMemberName)
    {
        if (string.IsNullOrWhiteSpace(packageDirectoryOrRoot))
        {
            return false;
        }

        try
        {
            ReflectionScriptPrototypeSourceLookupResult lookup = this.sourceLocator.FindByScriptHash(packageDirectoryOrRoot, hash);
            return lookup.Matches.Any(match =>
                string.Equals(match.GeneratedMember, generatedMemberName, StringComparison.Ordinal)
                && match.ScriptMetadata?.WasTranslated == true
                && match.ScriptMetadata?.UsesRuntimeFallback != true);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void RemoveMember(
        DynHost host,
        List<ReflectionScriptPrototypePromotionReconcileEntry> entries,
        KeyValuePair<string, DynMember> item,
        string reason,
        bool mutateHost)
    {
        AddEntry(entries, ReflectionScriptPrototypePromotionReconcileAction.Removed, item, reason);
        if (mutateHost)
        {
            host.RemoveExtensionMember(item.Key);
        }
    }

    private static void KeepMember(
        List<ReflectionScriptPrototypePromotionReconcileEntry> entries,
        KeyValuePair<string, DynMember> item,
        string reason)
    {
        AddEntry(entries, ReflectionScriptPrototypePromotionReconcileAction.Kept, item, reason);
    }

    private static void AddEntry(
        List<ReflectionScriptPrototypePromotionReconcileEntry> entries,
        ReflectionScriptPrototypePromotionReconcileAction action,
        KeyValuePair<string, DynMember> item,
        string reason)
    {
        ReflectionScriptExtensionMemberIdentity identity =
            ReflectionScriptExtensionMemberIdentity.Parse(DynHost.GetExtensionMemberLocalName(item.Key));
        entries.Add(new ReflectionScriptPrototypePromotionReconcileEntry
        {
            Action = action,
            ExtensionMemberKey = item.Key,
            IdentityRoot = identity.RootName,
            IdentityFork = identity.Minor,
            IsMainFork = identity.IsMainFork,
            ScriptHash = ReflectionScriptFingerprint.GetOrCreate(item.Value).CombinedFingerprintHex,
            Reason = reason ?? ""
        });
    }
}
