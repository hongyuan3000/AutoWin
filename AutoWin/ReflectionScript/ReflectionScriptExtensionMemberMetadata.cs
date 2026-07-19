using System;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[Serializable]
public sealed class ReflectionScriptDependencyDynAttribute : DynAttribute
{
    public ReflectionScriptDependencyDynAttribute(string memberName)
    {
        this.MemberName = memberName;
    }

    public string MemberName { get; }
}

[Serializable]
public sealed class ReflectionScriptSkinDependencyDynAttribute : DynAttribute
{
    public ReflectionScriptSkinDependencyDynAttribute(string skinTypeName)
    {
        this.SkinTypeName = skinTypeName;
    }

    public string SkinTypeName { get; }
}

[Serializable]
public sealed class ReflectionScriptDocumentationDynAttribute : DynAttribute
{
    public ReflectionScriptDocumentationDynAttribute(string summary, string usage = null)
    {
        this.Summary = summary;
        this.Usage = usage;
    }

    public string Summary { get; }

    public string Usage { get; }

    public string Notes { get; set; }
}

[Serializable]
public sealed class ReflectionScriptSourceDynAttribute : DynAttribute
{
    public ReflectionScriptSourceDynAttribute(string source, string sourceVersion = null)
    {
        this.Source = source;
        this.SourceVersion = sourceVersion;
    }

    public string Source { get; }

    public string SourceVersion { get; }
}

[Serializable]
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class ProtoTypeDynAttribute : DynAttribute
{
    public ProtoTypeDynAttribute(string prototypeHostId, string prototypeDataTypeName = null)
    {
        this.PrototypeHostId = prototypeHostId ?? "";
        this.PrototypeDataTypeName = prototypeDataTypeName ?? "";
    }

    public string PrototypeHostId { get; }

    public string PrototypeDataTypeName { get; }
}

[Serializable]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Method, Inherited = false)]
public sealed class ScriptSourceDynAttribute : DynAttribute
{
    public ScriptSourceDynAttribute(string scriptHash)
    {
        this.ScriptHash = scriptHash ?? "";
    }

    public string ScriptHash { get; }
}

[Serializable]
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Method, Inherited = false)]
public sealed class RecSiteDynAttribute : DynAttribute
{
    public RecSiteDynAttribute(
        string recSite,
        string parentRecSite = null,
        double changeRatio = 0,
        string changeKind = null)
    {
        this.RecSite = recSite ?? "";
        this.ParentRecSite = parentRecSite ?? "";
        this.ChangeRatio = changeRatio;
        this.ChangeKind = changeKind ?? "";
    }

    public string RecSite { get; }

    public string ParentRecSite { get; }

    public double ChangeRatio { get; }

    public string ChangeKind { get; }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class RecSiteHistoryEntry
{
    public RecSiteHistoryEntry()
    {
    }

    public RecSiteHistoryEntry(
        string recSite,
        string parentRecSite = null,
        double changeRatio = 0,
        string changeKind = null,
        DateTime? changedUtc = null)
    {
        this.RecSite = recSite ?? "";
        this.ParentRecSite = parentRecSite ?? "";
        this.ChangeRatio = changeRatio;
        this.ChangeKind = changeKind ?? "";
        this.ChangedUtc = changedUtc ?? DateTime.UtcNow;
    }

    [PeerAccessibleDyn]
    public string RecSite { get; set; } = "";

    [PeerAccessibleDyn]
    public string ParentRecSite { get; set; } = "";

    [PeerAccessibleDyn]
    public double ChangeRatio { get; set; }

    [PeerAccessibleDyn]
    public string ChangeKind { get; set; } = "";

    [PeerAccessibleDyn]
    public DateTime ChangedUtc { get; set; }
}

[Serializable]
public sealed class RecSiteHistoryDynAttribute : DynAttribute
{
    public RecSiteHistoryDynAttribute(RecSiteHistoryEntry[] entries)
    {
        this.Entries = entries ?? [];
    }

    public RecSiteHistoryEntry[] Entries { get; }
}

[Serializable]
public sealed class ReflectionScriptFingerprintDynAttribute : DynAttribute
{
    public const int SourceFingerprintLength = 32;

    public const int TotalFingerprintLength = SourceFingerprintLength;

    public ReflectionScriptFingerprintDynAttribute(
        byte[] sourceFingerprint,
        string normalizationVersion = null)
    {
        this.SourceFingerprint = NormalizeBytes(sourceFingerprint, SourceFingerprintLength);
        this.NormalizationVersion = string.IsNullOrWhiteSpace(normalizationVersion)
            ? ReflectionScriptFingerprint.DefaultNormalizationVersion
            : normalizationVersion;
    }

    public byte[] SourceFingerprint { get; }

    public string NormalizationVersion { get; }

    public byte[] CombinedFingerprint => this.SourceFingerprint;

    public string SourceFingerprintHex => Convert.ToHexString(this.SourceFingerprint);

    public string CombinedFingerprintHex => Convert.ToHexString(this.CombinedFingerprint);

    private static byte[] NormalizeBytes(byte[] bytes, int length)
    {
        byte[] normalized = new byte[length];
        if (bytes is not null)
        {
            Array.Copy(bytes, normalized, Math.Min(bytes.Length, length));
        }

        return normalized;
    }
}

[Serializable]
public sealed class ReflectionScriptExecutionBudgetDynAttribute : DynAttribute
{
    public int MaxRunTimeMilliseconds { get; set; } = 5_000;

    public int MaxInstructionCount { get; set; } = 10_000;

    public bool AllowUserPrompt { get; set; }

    public bool CapsLockSuspension { get; set; }
}

[Serializable]
public sealed class ReflectionScriptPortableDynAttribute : DynAttribute
{
}

[Serializable]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class ReflectionScriptWritableStaticDynAttribute : DynAttribute
{
}
