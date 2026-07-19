using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberPeerShareResult
{
    [PeerAccessibleDyn]
    public int ImportedCount { get; set; }

    [PeerAccessibleDyn]
    public int CompatibilityOverrideCount { get; set; }

    [PeerAccessibleDyn]
    public int SkippedIncompatibleDataTypeCount { get; set; }

    [PeerAccessibleDyn]
    public int SkippedPrivateConflictCount { get; set; }

    [PeerAccessibleDyn]
    public int SkippedIncompatibleConflictCount { get; set; }

    [PeerAccessibleDyn]
    public int SkippedNullCount { get; set; }

    [PeerAccessibleDyn]
    public int SkippedNonScriptCount { get; set; }

    [PeerAccessibleDyn]
    public int SkippedSafetyCount { get; set; }

    [PeerAccessibleDyn]
    public string SafetyStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetySummary { get; set; } = "";

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerShareResultItem[] Items { get; set; } = [];
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberPeerShareResultItem
{
    [PeerAccessibleDyn]
    public string Name { get; set; } = "";

    [PeerAccessibleDyn]
    public string LocalName { get; set; } = "";

    [PeerAccessibleDyn]
    public string IdentityText { get; set; } = "";

    [PeerAccessibleDyn]
    public string IdentityRootName { get; set; } = "";

    [PeerAccessibleDyn]
    public string IdentityForkName { get; set; } = "";

    [PeerAccessibleDyn]
    public bool IdentityIsMainFork { get; set; }

    [PeerAccessibleDyn]
    public string ScriptFingerprintShort { get; set; } = "";

    [PeerAccessibleDyn]
    public string ScriptFingerprintHex { get; set; } = "";

    [PeerAccessibleDyn]
    public string SourceFingerprintHex { get; set; } = "";

    [PeerAccessibleDyn]
    public string Kind { get; set; } = "";

    [PeerAccessibleDyn]
    public string Signature { get; set; } = "";

    [PeerAccessibleDyn]
    public string ReturnTypeName { get; set; } = "";

    [PeerAccessibleDyn]
    public string ParameterText { get; set; } = "";

    [PeerAccessibleDyn]
    public string DefaultParameterText { get; set; } = "";

    [PeerAccessibleDyn]
    public string ActionText { get; set; } = "";

    [PeerAccessibleDyn]
    public bool CanImport { get; set; }

    [PeerAccessibleDyn]
    public bool Selected { get; set; }

    [PeerAccessibleDyn]
    public bool Imported { get; set; }

    [PeerAccessibleDyn]
    public bool Skipped { get; set; }

    [PeerAccessibleDyn]
    public bool CompatibilityOverride { get; set; }

    [PeerAccessibleDyn]
    public string ErrorKind { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorCode { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorMember { get; set; } = "";

    [PeerAccessibleDyn]
    public string Message { get; set; } = "";

    [PeerAccessibleDyn]
    public string DependencyStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string[] DependencyGraftingNotes { get; set; } = [];

    [PeerAccessibleDyn]
    public string DependencyGraftingText { get; set; } = "";

    [PeerAccessibleDyn]
    public string CompatibilityStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetySummary { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemLocation { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemUsage { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public bool HasSource { get; set; }

    [PeerAccessibleDyn]
    public int SourceLength { get; set; }

    [PeerAccessibleDyn]
    public string Report { get; set; } = "";
}

public enum ReflectionScriptExtensionMemberPeerShareImportAction
{
    New,
    Replace,
    SkipDuplicate,
    SkipIncompatibleDataType,
    BlockedDependency,
    SkipSafety,
    SkipPrivateConflict,
    SkipIncompatibleConflict,
    SkipNonScript,
    Invalid
}

public sealed class ReflectionScriptExtensionMemberPeerSharePreviewItem : INotifyPropertyChanged
{
    private bool isSelected;

    public event PropertyChangedEventHandler PropertyChanged;

    public string Key { get; set; }

    public string IdentityText { get; set; } = "";

    public string IdentityRootName { get; set; } = "";

    public string IdentityForkName { get; set; } = "";

    public bool IdentityIsMainFork { get; set; }

    public string ScriptFingerprintShort { get; set; } = "";

    public string ScriptFingerprintHex { get; set; } = "";

    public string SourceFingerprintHex { get; set; } = "";

    public DynMember Member { get; set; }

    public ReflectionScriptExtensionMemberPeerShareImportAction Action { get; set; }

    public string ActionText => FormatActionText(this.Action);

    public bool CanImport { get; set; }

    public bool IsSelected
    {
        get => this.isSelected;
        set
        {
            if (this.isSelected == value)
            {
                return;
            }

            this.isSelected = value;
            OnPropertyChanged();
        }
    }

    public string Kind { get; set; }

    public string Signature { get; set; }

    public string ReturnTypeName { get; set; }

    public string ParameterText { get; set; }

    public string DefaultParameterText { get; set; }

    public string[] Dependencies { get; set; } = [];

    public bool CanPeerShare { get; set; }

    public string DependencyStatus { get; set; }

    public string[] DependencyGraftingNotes { get; set; } = [];

    public string DependencyGraftingText { get; set; } = "";

    public string Source { get; set; }

    public bool HasSource { get; set; }

    public int SourceLength { get; set; }

    public string Message { get; set; }

    public string DiagnosticKind { get; set; }

    public string DiagnosticCode { get; set; }

    public string DiagnosticMember { get; set; }

    public string Report { get; set; }

    public string SafetyStatus { get; set; } = "";

    public string SafetySummary { get; set; } = "";

    public string SafetyProblemLocation { get; set; } = "";

    public int SafetyProblemLine { get; set; }

    public int SafetyProblemColumn { get; set; }

    public string SafetyProblemUsage { get; set; } = "";

    public string SafetyProblemMessage { get; set; } = "";

    public static string FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction action)
    {
        return action switch
        {
            ReflectionScriptExtensionMemberPeerShareImportAction.New => "new",
            ReflectionScriptExtensionMemberPeerShareImportAction.Replace => "replace",
            ReflectionScriptExtensionMemberPeerShareImportAction.SkipDuplicate => "skip duplicate",
            ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType => "skip incompatible data type",
            ReflectionScriptExtensionMemberPeerShareImportAction.BlockedDependency => "blocked dependency",
            ReflectionScriptExtensionMemberPeerShareImportAction.SkipSafety => "skip safety",
            ReflectionScriptExtensionMemberPeerShareImportAction.SkipPrivateConflict => "skip private conflict",
            ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleConflict => "skip incompatible conflict",
            ReflectionScriptExtensionMemberPeerShareImportAction.SkipNonScript => "skip non-script",
            ReflectionScriptExtensionMemberPeerShareImportAction.Invalid => "invalid",
            _ => action.ToString()
        };
    }

    private void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class ReflectionScriptExtensionMemberPeerShareDocument
{
    public int SchemaVersion { get; set; } = 1;

    public List<ReflectionScriptExtensionMemberPeerShareItem> Members { get; set; } = [];
}

public sealed class ReflectionScriptExtensionMemberPeerShareItem
{
    public string Key { get; set; }

    public string MemberBase64 { get; set; }
}

public sealed class ReflectionScriptExtensionMemberPeerShareService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public IReadOnlyDictionary<string, DynMember> ExportPublicExtensionMembers(
        DynHost sourceHost,
        ReflectionScriptAccessPolicy accessPolicy = null)
    {
        ArgumentNullException.ThrowIfNull(sourceHost);
        accessPolicy = ResolvePolicy(sourceHost, accessPolicy);

        return sourceHost.ExtensionMembers
            .Where(item => accessPolicy.CanAccess(
                sourceHost,
                item.Value,
                ReflectionScriptAccessCapability.PeerShare,
                isExtensionMember: true))
            .Where(item => IsReflectionScriptMember(item.Value))
            .ToDictionary(
                item => item.Key,
                item => global::AutoWin.SerializeExt.DeepClone(item.Value),
                StringComparer.Ordinal);
    }

    public int ImportPublicExtensionMembers(
        DynHost targetHost,
        IEnumerable<KeyValuePair<string, DynMember>> exportedMembers,
        ReflectionScriptAccessPolicy targetAccessPolicy = null,
        bool replacePublicExisting = true)
    {
        ArgumentNullException.ThrowIfNull(targetHost);
        ArgumentNullException.ThrowIfNull(exportedMembers);
        targetAccessPolicy = ResolvePolicy(targetHost, targetAccessPolicy);
        KeyValuePair<string, DynMember>[] memberArray = exportedMembers.ToArray();
        return ImportPublicExtensionMembersDetailed(
            targetHost,
            memberArray,
            targetAccessPolicy,
            replacePublicExisting).ImportedCount;
    }

    public (int ImportedToFirst, int ImportedToSecond) PeerSharePublicExtensionMembers(
        DynHost firstHost,
        DynHost secondHost,
        ReflectionScriptAccessPolicy firstPolicy = null,
        ReflectionScriptAccessPolicy secondPolicy = null,
        bool replacePublicExisting = true)
    {
        IReadOnlyDictionary<string, DynMember> firstExport = ExportPublicExtensionMembers(firstHost, firstPolicy);
        IReadOnlyDictionary<string, DynMember> secondExport = ExportPublicExtensionMembers(secondHost, secondPolicy);
        int importedToFirst = ImportPublicExtensionMembers(firstHost, secondExport, firstPolicy, replacePublicExisting);
        int importedToSecond = ImportPublicExtensionMembers(secondHost, firstExport, secondPolicy, replacePublicExisting);
        return (importedToFirst, importedToSecond);
    }

    public IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> PreviewPeerShareImport(
        DynHost targetHost,
        DynHost sourceHost,
        ReflectionScriptAccessPolicy sourceAccessPolicy = null,
        ReflectionScriptAccessPolicy targetAccessPolicy = null,
        bool replacePublicExisting = true)
    {
        ArgumentNullException.ThrowIfNull(targetHost);
        ArgumentNullException.ThrowIfNull(sourceHost);

        IReadOnlyDictionary<string, DynMember> exportedMembers = ExportPublicExtensionMembers(sourceHost, sourceAccessPolicy);
        return PreviewImportExtensionMembers(targetHost, exportedMembers, targetAccessPolicy, replacePublicExisting);
    }

    public (
        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> ImportToFirst,
        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> ImportToSecond) PreviewPeerShareExchange(
            DynHost firstHost,
            DynHost secondHost,
            ReflectionScriptAccessPolicy firstPolicy = null,
            ReflectionScriptAccessPolicy secondPolicy = null,
            bool replacePublicExisting = true)
    {
        ArgumentNullException.ThrowIfNull(firstHost);
        ArgumentNullException.ThrowIfNull(secondHost);

        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> importToFirst = PreviewPeerShareImport(
            firstHost,
            secondHost,
            secondPolicy,
            firstPolicy,
            replacePublicExisting);
        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> importToSecond = PreviewPeerShareImport(
            secondHost,
            firstHost,
            firstPolicy,
            secondPolicy,
            replacePublicExisting);
        return (importToFirst, importToSecond);
    }

    public ReflectionScriptExtensionMemberPeerShareResult ImportSelectedPeerShareItems(
        DynHost targetHost,
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems,
        ReflectionScriptAccessPolicy targetAccessPolicy = null,
        bool replacePublicExisting = true)
    {
        ArgumentNullException.ThrowIfNull(targetHost);
        ArgumentNullException.ThrowIfNull(previewItems);

        targetAccessPolicy = ResolvePolicy(targetHost, targetAccessPolicy);
        return ImportPreviewItemsDetailed(
            targetHost,
            previewItems,
            targetAccessPolicy,
            replacePublicExisting,
            allowIncompatibleDataType: false);
    }

    private static ReflectionScriptAccessPolicy ResolvePolicy(DynHost host, ReflectionScriptAccessPolicy accessPolicy)
    {
        if (accessPolicy is not null)
        {
            return accessPolicy;
        }

        return ReflectionScriptAccessPolicy.TryGetHostAccessPolicy(host, out ReflectionScriptAccessPolicy attachedPolicy)
            ? attachedPolicy
            : new ReflectionScriptAccessPolicy();
    }

    public string ExportPublicExtensionMembersJson(
        DynHost sourceHost,
        ReflectionScriptAccessPolicy accessPolicy = null)
    {
        IReadOnlyDictionary<string, DynMember> members = ExportPublicExtensionMembers(sourceHost, accessPolicy);
        ReflectionScriptExtensionMemberPeerShareDocument document = new()
        {
            Members = members
                .OrderBy(item => item.Key, StringComparer.Ordinal)
                .Select(item => new ReflectionScriptExtensionMemberPeerShareItem
                {
                    Key = item.Key,
                    MemberBase64 = global::AutoWin.SerializeExt.EncodeDataBase64(item.Value)
                })
                .ToList()
        };

        return JsonSerializer.Serialize(document, JsonOptions);
    }

    public ReflectionScriptExtensionMemberPeerShareResult ImportPublicExtensionMembersJson(
        DynHost targetHost,
        string json,
        ReflectionScriptAccessPolicy targetAccessPolicy = null,
        bool replacePublicExisting = true)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Extension member peer-share JSON is empty.", nameof(json));
        }

        ReflectionScriptExtensionMemberPeerShareDocument document = DeserializeDocument(json);

        List<KeyValuePair<string, DynMember>> members = (document.Members ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item?.Key))
            .Select(item => new KeyValuePair<string, DynMember>(
                item.Key,
                global::AutoWin.SerializeExt.DecodeDataBase64(item.MemberBase64) as DynMember))
            .ToList();

        return ImportPublicExtensionMembersDetailed(targetHost, members, targetAccessPolicy, replacePublicExisting);
    }

    public IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> PreviewImportExtensionMembersJson(
        DynHost targetHost,
        string json,
        ReflectionScriptAccessPolicy targetAccessPolicy = null,
        bool replacePublicExisting = true)
    {
        ArgumentNullException.ThrowIfNull(targetHost);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Extension member peer-share JSON is empty.", nameof(json));
        }

        targetAccessPolicy = ResolvePolicy(targetHost, targetAccessPolicy);
        ReflectionScriptExtensionMemberPeerShareDocument document = DeserializeDocument(json);
        List<KeyValuePair<string, DynMember>> decodedMembers = [];
        List<ReflectionScriptExtensionMemberPeerSharePreviewItem> invalidRows = [];

        foreach (ReflectionScriptExtensionMemberPeerShareItem item in document.Members ?? [])
        {
            string key = item?.Key ?? "";
            if (string.IsNullOrWhiteSpace(key))
            {
                invalidRows.Add(CreateInvalidPreview(key, "Missing extension member key."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.MemberBase64))
            {
                invalidRows.Add(CreateInvalidPreview(key, "Missing extension member data."));
                continue;
            }

            DynMember member;
            try
            {
                member = global::AutoWin.SerializeExt.DecodeDataBase64(item.MemberBase64) as DynMember;
            }
            catch (Exception ex)
            {
                invalidRows.Add(CreateInvalidPreview(key, ex.Message));
                continue;
            }

            decodedMembers.Add(new KeyValuePair<string, DynMember>(key, member));
        }

        return CreateSortedPreview(
            targetHost,
            decodedMembers,
            invalidRows,
            targetAccessPolicy,
            replacePublicExisting);
    }

    public IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> PreviewImportExtensionMembers(
        DynHost targetHost,
        IEnumerable<KeyValuePair<string, DynMember>> exportedMembers,
        ReflectionScriptAccessPolicy targetAccessPolicy = null,
        bool replacePublicExisting = true)
    {
        ArgumentNullException.ThrowIfNull(targetHost);
        ArgumentNullException.ThrowIfNull(exportedMembers);
        targetAccessPolicy = ResolvePolicy(targetHost, targetAccessPolicy);

        List<KeyValuePair<string, DynMember>> members = [];
        List<ReflectionScriptExtensionMemberPeerSharePreviewItem> invalidRows = [];
        foreach (KeyValuePair<string, DynMember> item in exportedMembers)
        {
            if (string.IsNullOrWhiteSpace(item.Key))
            {
                invalidRows.Add(CreateInvalidPreview(item.Key, "Missing extension member key."));
                continue;
            }

            members.Add(item);
        }

        return CreateSortedPreview(targetHost, members, invalidRows, targetAccessPolicy, replacePublicExisting);
    }

    public string CreateImportPreviewReport(IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems)
    {
        ArgumentNullException.ThrowIfNull(previewItems);
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items = previewItems.ToArray();
        StringBuilder report = new();
        int importable = items.Count(item => item.CanImport);
        int selected = items.Count(item => item.CanImport && item.IsSelected);

        report.AppendLine("ReflectionScript EM import preview");
        report.AppendLine("Total EMs: " + items.Length);
        report.AppendLine("Selected/importable: " + selected + "/" + importable);
        report.AppendLine("New: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.New));
        report.AppendLine("Replace: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.Replace));
        report.AppendLine("Duplicate skipped: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipDuplicate));
        report.AppendLine("Incompatible data type: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType));
        report.AppendLine("Blocked dependency: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.BlockedDependency));
        report.AppendLine("Safety blocked: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipSafety));
        report.AppendLine("Private conflict: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipPrivateConflict));
        report.AppendLine("Incompatible conflict: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleConflict));
        report.AppendLine("Non-script skipped: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipNonScript));
        report.AppendLine("Invalid: " + CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.Invalid));
        report.AppendLine("Safety denied: " + items.Count(item => string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Denied.ToString(), StringComparison.Ordinal)));
        report.AppendLine("Safety unknown: " + items.Count(item => string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Unknown.ToString(), StringComparison.Ordinal)));

        string[] graftingNotes = items
            .SelectMany(item => item.DependencyGraftingNotes?.Length > 0
                ? item.DependencyGraftingNotes
                : string.IsNullOrWhiteSpace(item.DependencyGraftingText) ? Array.Empty<string>() : [item.DependencyGraftingText])
            .Distinct(StringComparer.Ordinal)
            .OrderBy(note => note, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (graftingNotes.Length > 0)
        {
            report.AppendLine();
            report.AppendLine("Dependency grafting:");
            foreach (string note in graftingNotes)
            {
                report.AppendLine("- " + note);
            }
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem[] blockedItems = items
            .Where(item => !item.CanImport)
            .OrderBy(item => item.ActionText, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (blockedItems.Length > 0)
        {
            report.AppendLine();
            report.AppendLine("Blocked rows:");
            foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in blockedItems)
            {
                string reason = !string.IsNullOrWhiteSpace(item.Message)
                    ? item.Message
                    : item.DependencyStatus;
                string signatureText = string.IsNullOrWhiteSpace(item.Signature)
                    ? ""
                    : " | " + item.Signature;
                string identityText = string.IsNullOrWhiteSpace(item.IdentityText)
                    ? ""
                    : " | identity: " + item.IdentityText;
                string defaultText = string.IsNullOrWhiteSpace(item.DefaultParameterText)
                    ? ""
                    : " | defaults: " + item.DefaultParameterText;
                string safetyText = FormatSafetyReportSuffix(item);
                report.AppendLine("- " + item.Key + " [" + item.ActionText + "]: " + reason + identityText + signatureText + defaultText + safetyText);
            }
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem[] importableItems = items
            .Where(item => item.CanImport)
            .OrderBy(item => item.ActionText, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (importableItems.Length > 0)
        {
            report.AppendLine();
            report.AppendLine("Importable rows:");
            foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in importableItems)
            {
                string dependencyText = item.Dependencies?.Length > 0
                    ? " deps: " + string.Join(", ", item.Dependencies)
                    : "";
                string defaultText = string.IsNullOrWhiteSpace(item.DefaultParameterText)
                    ? ""
                    : " defaults: " + item.DefaultParameterText;
                string identityText = string.IsNullOrWhiteSpace(item.IdentityText)
                    ? ""
                    : " identity: " + item.IdentityText;
                string safetyText = FormatSafetyReportSuffix(item);
                report.AppendLine("- " + item.Key + " [" + item.ActionText + "] " + item.Signature + identityText + defaultText + dependencyText + safetyText);
            }
        }

        return report.ToString().TrimEnd();
    }

    public string CreateSafetyPreviewReport(IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems)
    {
        ArgumentNullException.ThrowIfNull(previewItems);
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items = previewItems.ToArray();
        StringBuilder report = new();
        report.AppendLine("ReflectionScript EM safety preview");
        report.AppendLine("Total EMs: " + items.Length);
        report.AppendLine("Allowed: " + items.Count(item => string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Allowed.ToString(), StringComparison.Ordinal)));
        report.AppendLine("Denied: " + items.Count(item => string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Denied.ToString(), StringComparison.Ordinal)));
        report.AppendLine("Unknown: " + items.Count(item => string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Unknown.ToString(), StringComparison.Ordinal)));

        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in items
            .OrderBy(item => FormatSafetySortKey(item), StringComparer.Ordinal)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
        {
            report.AppendLine(FormatSafetyPreviewLine(item));
        }

        return report.ToString().TrimEnd();
    }

    public ReflectionScriptExtensionMemberPeerShareResult ImportPublicExtensionMembersDetailed(
        DynHost targetHost,
        IEnumerable<KeyValuePair<string, DynMember>> exportedMembers,
        ReflectionScriptAccessPolicy targetAccessPolicy = null,
        bool replacePublicExisting = true,
        bool allowIncompatibleDataType = false)
    {
        ArgumentNullException.ThrowIfNull(targetHost);
        ArgumentNullException.ThrowIfNull(exportedMembers);
        targetAccessPolicy = ResolvePolicy(targetHost, targetAccessPolicy);
        IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems = PreviewImportExtensionMembers(
            targetHost,
            exportedMembers,
            targetAccessPolicy,
            replacePublicExisting);
        return ImportPreviewItemsDetailed(
            targetHost,
            previewItems,
            targetAccessPolicy,
            replacePublicExisting,
            allowIncompatibleDataType);
    }

    private static ReflectionScriptExtensionMemberPeerShareResult ImportPreviewItemsDetailed(
        DynHost targetHost,
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems,
        ReflectionScriptAccessPolicy targetAccessPolicy,
        bool replacePublicExisting,
        bool allowIncompatibleDataType)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items = (previewItems ?? []).ToArray();
        ReflectionScriptExtensionMemberPeerShareResult result = new()
        {
            Items = items.Select(CreateResultItem).ToArray()
        };
        ApplyPreviewSafetyToResult(result, items);

        KeyValuePair<string, DynMember>[] candidateMembers = items
            .Where(item => ShouldAttemptImport(item, allowIncompatibleDataType))
            .Select(item => new KeyValuePair<string, DynMember>(item.Key, item.Member))
            .ToArray();
        ReflectionScriptResult dependencyResult = ValidateImportMembersForImport(
            targetHost,
            candidateMembers,
            targetAccessPolicy,
            replacePublicExisting,
            allowIncompatibleDataType);
        if (!dependencyResult.Success)
        {
            foreach (ReflectionScriptExtensionMemberPeerShareResultItem row in result.Items.Where(row => IsSelectedForImport(row, allowIncompatibleDataType)))
            {
                MarkSkipped(row, dependencyResult);
                IncrementSkippedCount(result, row);
            }

            return result;
        }

        if (ShouldEnforceSafety(targetHost, targetAccessPolicy) && candidateMembers.Length > 0)
        {
            ReflectionScriptSafetyResult safety = ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
                targetHost,
                candidateMembers,
                targetAccessPolicy);
            result.SafetyStatus = safety.Status;
            result.SafetySummary = safety.Summary;
            ApplySafetyStatus(result, safety);
            if (!safety.Allowed)
            {
                foreach (ReflectionScriptExtensionMemberPeerShareResultItem row in result.Items.Where(row => IsSelectedForImport(row, allowIncompatibleDataType)))
                {
                    MarkSkipped(row, CreateSafetyError(row, safety));
                    row.SafetyStatus = GetMemberSafetyStatus(row, safety).ToString();
                    row.SafetySummary = safety.Summary;
                    result.SkippedSafetyCount++;
                }

                return result;
            }
        }

        Dictionary<string, ReflectionScriptExtensionMemberPeerShareResultItem> rowsByName = result.Items
            .GroupBy(row => row.Name ?? "", StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in items)
        {
            ReflectionScriptExtensionMemberPeerShareResultItem row = rowsByName.TryGetValue(item.Key ?? "", out ReflectionScriptExtensionMemberPeerShareResultItem found)
                ? found
                : CreateResultItem(item);
            if (!ShouldAttemptImport(item, allowIncompatibleDataType))
            {
                row.Skipped = true;
                IncrementSkippedCount(result, row);
                continue;
            }

            if (!DynHost.CanStoreExtensionMember(item.Member, out string issue))
            {
                row.Message = issue;
                row.ErrorKind = ReflectionScriptResult.KindExtensionMember;
                row.ErrorCode = ReflectionScriptResult.CodeExtensionMemberImportInvalid;
                row.ErrorMember = item.Key ?? "";
                row.Skipped = true;
                IncrementSkippedCount(result, row);
                continue;
            }

            if (targetHost.ExtensionMembers.TryGetValue(item.Key, out DynMember existing))
            {
                if (!replacePublicExisting
                    || !targetAccessPolicy.CanAccess(targetHost, existing, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true))
                {
                    MarkSkipped(row, ReflectionScriptResult.ExtensionMemberDependencyError(
                        ReflectionScriptResult.CodeExtensionMemberImportPrivateConflict,
                        item.Key,
                        "Target already has a private or non-replaceable extension member with this key."));
                    row.ActionText = ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.SkipPrivateConflict);
                    IncrementSkippedCount(result, row);
                    continue;
                }

                if (!AreMembersCompatibleForReplace(existing, item.Member, out string compatibilityIssue))
                {
                    MarkSkipped(row, ReflectionScriptResult.ExtensionMemberDependencyError(
                        ReflectionScriptResult.CodeExtensionMemberImportIncompatibleConflict,
                        item.Key,
                        compatibilityIssue));
                    row.ActionText = ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleConflict);
                    IncrementSkippedCount(result, row);
                    continue;
                }

                targetHost.RemoveExtensionMember(item.Key);
            }

            targetHost.AddExtensionMember(
                DynHost.GetExtensionMemberHostPath(item.Key),
                global::AutoWin.SerializeExt.DeepClone(item.Member));
            row.Imported = true;
            row.Skipped = false;
            row.CompatibilityOverride = allowIncompatibleDataType
                && item.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType;
            row.ErrorKind = "";
            row.ErrorCode = "";
            row.ErrorMember = "";
            result.ImportedCount++;
            if (row.CompatibilityOverride)
            {
                result.CompatibilityOverrideCount++;
            }
        }

        return result;
    }

    private static bool ShouldAttemptImport(
        ReflectionScriptExtensionMemberPeerSharePreviewItem item,
        bool allowIncompatibleDataType)
    {
        if (item?.Member is null)
        {
            return false;
        }

        if (item.CanImport && item.IsSelected)
        {
            return true;
        }

        return allowIncompatibleDataType
            && item.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType;
    }

    private static bool ShouldEnforceSafety(
        DynHost targetHost,
        ReflectionScriptAccessPolicy targetAccessPolicy)
    {
        return targetAccessPolicy?.RequireSafeReflectionScriptForForeignExtensionMembers == true
            && ReflectionScriptAccessPolicy.IsForeignHost(targetHost);
    }

    private static void ApplySafetyStatus(
        ReflectionScriptExtensionMemberPeerShareResult result,
        ReflectionScriptSafetyResult safety)
    {
        if (result?.Items is null || safety is null)
        {
            return;
        }

        foreach (ReflectionScriptExtensionMemberPeerShareResultItem row in result.Items)
        {
            ReflectionScriptSafetyStatus status = GetMemberSafetyStatus(row, safety);
            row.SafetyStatus = status.ToString();
            row.SafetySummary = safety.Summary;
            ReflectionScriptSafetyItem problem = safety.Items?
                .Where(item => IsSafetyItemForRow(item, row))
                .FirstOrDefault(item => item.Status is ReflectionScriptSafetyStatus.Denied or ReflectionScriptSafetyStatus.Unknown);
            if (problem is not null)
            {
                row.SafetyProblemLocation = problem.SourceLocation ?? "";
                row.SafetyProblemUsage = problem.Usage ?? "";
                row.SafetyProblemMessage = problem.Message ?? "";
            }
        }
    }

    private static void ApplyPreviewSafetyToResult(
        ReflectionScriptExtensionMemberPeerShareResult result,
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items)
    {
        if (result is null || items is null)
        {
            return;
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem[] safetyItems = items
            .Where(item => !string.IsNullOrWhiteSpace(item.SafetyStatus))
            .ToArray();
        if (safetyItems.Length == 0)
        {
            return;
        }

        result.SafetyStatus = safetyItems.Any(item => string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Denied.ToString(), StringComparison.Ordinal))
            ? ReflectionScriptSafetyStatus.Denied.ToString()
            : safetyItems.Any(item => string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Unknown.ToString(), StringComparison.Ordinal))
                ? ReflectionScriptSafetyStatus.Unknown.ToString()
                : ReflectionScriptSafetyStatus.Allowed.ToString();
        result.SafetySummary = safetyItems
            .Select(item => item.SafetySummary)
            .FirstOrDefault(summary => !string.IsNullOrWhiteSpace(summary)) ?? "";
    }

    private static ReflectionScriptSafetyStatus GetMemberSafetyStatus(
        ReflectionScriptExtensionMemberPeerShareResultItem row,
        ReflectionScriptSafetyResult safety)
    {
        if (row is null || safety?.Items is null)
        {
            return ReflectionScriptSafetyStatus.Unknown;
        }

        ReflectionScriptSafetyItem[] relatedItems = safety.Items
            .Where(item => IsSafetyItemForRow(item, row))
            .ToArray();
        if (relatedItems.Any(item => item.Status == ReflectionScriptSafetyStatus.Denied))
        {
            return ReflectionScriptSafetyStatus.Denied;
        }

        if (relatedItems.Any(item => item.Status == ReflectionScriptSafetyStatus.Unknown))
        {
            return ReflectionScriptSafetyStatus.Unknown;
        }

        return relatedItems.Length == 0 && !safety.Allowed
            ? ReflectionScriptSafetyStatus.Unknown
            : ReflectionScriptSafetyStatus.Allowed;
    }

    private static ReflectionScriptSafetyStatus GetSafetyStatus(
        ReflectionScriptSafetyItem[] relatedItems,
        ReflectionScriptSafetyResult safety)
    {
        relatedItems ??= [];
        if (relatedItems.Any(item => item.Status == ReflectionScriptSafetyStatus.Denied))
        {
            return ReflectionScriptSafetyStatus.Denied;
        }

        if (relatedItems.Any(item => item.Status == ReflectionScriptSafetyStatus.Unknown))
        {
            return ReflectionScriptSafetyStatus.Unknown;
        }

        return relatedItems.Length == 0 && safety?.Allowed == false
            ? ReflectionScriptSafetyStatus.Unknown
            : ReflectionScriptSafetyStatus.Allowed;
    }

    private static IEnumerable<ReflectionScriptSafetyItem> GetRelatedSafetyItems(
        ReflectionScriptExtensionMemberPeerSharePreviewItem item,
        ReflectionScriptSafetyResult safety)
    {
        if (item is null || safety?.Items is null)
        {
            return [];
        }

        return safety.Items.Where(safetyItem => IsSafetyItemForPreview(safetyItem, item));
    }

    private static bool IsSafetyItemForRow(
        ReflectionScriptSafetyItem item,
        ReflectionScriptExtensionMemberPeerShareResultItem row)
    {
        return string.Equals(item.SourceMemberName, row.Name, StringComparison.Ordinal)
            || string.Equals(item.SourceMemberName, row.LocalName, StringComparison.Ordinal)
            || string.Equals(item.Target, row.Name, StringComparison.Ordinal)
            || string.Equals(item.Target, row.LocalName, StringComparison.Ordinal);
    }

    private static bool IsSafetyItemForPreview(
        ReflectionScriptSafetyItem item,
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview)
    {
        string key = preview?.Key ?? "";
        string localName = DynHost.GetExtensionMemberLocalName(key);
        return string.Equals(item.SourceMemberName, key, StringComparison.Ordinal)
            || string.Equals(item.SourceMemberName, localName, StringComparison.Ordinal)
            || string.Equals(item.Target, key, StringComparison.Ordinal)
            || string.Equals(item.Target, localName, StringComparison.Ordinal);
    }

    private static string CreatePreviewSafetyMessage(
        ReflectionScriptExtensionMemberPeerSharePreviewItem item,
        ReflectionScriptSafetyStatus status)
    {
        string location = string.IsNullOrWhiteSpace(item.SafetyProblemLocation)
            ? ""
            : " at " + item.SafetyProblemLocation;
        string usage = string.IsNullOrWhiteSpace(item.SafetyProblemUsage)
            ? ""
            : " usage '" + item.SafetyProblemUsage + "'";
        string reason = string.IsNullOrWhiteSpace(item.SafetyProblemMessage)
            ? item.SafetySummary
            : item.SafetyProblemMessage;
        return "ReflectionScript safety " + status.ToString().ToLowerInvariant() + location + usage + ": " + reason;
    }

    private static ReflectionScriptResult CreateSafetyError(
        ReflectionScriptExtensionMemberPeerShareResultItem row,
        ReflectionScriptSafetyResult safety)
    {
        ReflectionScriptSafetyStatus status = GetMemberSafetyStatus(row, safety);
        string code = status == ReflectionScriptSafetyStatus.Denied
            ? ReflectionScriptResult.CodeExtensionMemberSafetyDenied
            : ReflectionScriptResult.CodeExtensionMemberSafetyUnknown;
        string message = "ReflectionScript safety check "
            + status.ToString().ToLowerInvariant()
            + " for "
            + (string.IsNullOrWhiteSpace(row?.LocalName) ? row?.Name ?? "" : row.LocalName)
            + ": "
            + safety?.Summary;
        return ReflectionScriptResult.FromError(
            message,
            errorKind: ReflectionScriptResult.KindPolicy,
            errorCode: code,
            errorMember: row?.LocalName ?? row?.Name ?? "");
    }

    private static bool IsSelectedForImport(
        ReflectionScriptExtensionMemberPeerShareResultItem row,
        bool allowIncompatibleDataType)
    {
        return row.Selected && row.CanImport
            || allowIncompatibleDataType
                && string.Equals(row.ActionText, ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType), StringComparison.Ordinal);
    }

    private static ReflectionScriptExtensionMemberPeerShareResultItem CreateResultItem(
        ReflectionScriptExtensionMemberPeerSharePreviewItem item)
    {
        item ??= new ReflectionScriptExtensionMemberPeerSharePreviewItem
        {
            Action = ReflectionScriptExtensionMemberPeerShareImportAction.Invalid
        };

        bool skipped = !item.CanImport || !item.IsSelected;
        bool hasError = skipped;
        return new ReflectionScriptExtensionMemberPeerShareResultItem
        {
            Name = item.Key ?? "",
            LocalName = DynHost.GetExtensionMemberLocalName(item.Key ?? ""),
            IdentityText = item.IdentityText ?? "",
            IdentityRootName = item.IdentityRootName ?? "",
            IdentityForkName = item.IdentityForkName ?? "",
            IdentityIsMainFork = item.IdentityIsMainFork,
            ScriptFingerprintShort = item.ScriptFingerprintShort ?? "",
            ScriptFingerprintHex = item.ScriptFingerprintHex ?? "",
            SourceFingerprintHex = item.SourceFingerprintHex ?? "",
            Kind = item.Kind ?? "",
            Signature = item.Signature ?? "",
            ReturnTypeName = item.ReturnTypeName ?? "",
            ParameterText = item.ParameterText ?? "",
            DefaultParameterText = item.DefaultParameterText ?? "",
            ActionText = item.ActionText ?? "",
            CanImport = item.CanImport,
            Selected = item.IsSelected,
            Imported = false,
            Skipped = skipped,
            CompatibilityOverride = false,
            ErrorKind = hasError ? item.DiagnosticKind ?? "" : "",
            ErrorCode = hasError ? item.DiagnosticCode ?? "" : "",
            ErrorMember = hasError ? item.DiagnosticMember ?? "" : "",
            Message = item.Message ?? "",
            DependencyStatus = item.DependencyStatus ?? "",
            DependencyGraftingNotes = item.DependencyGraftingNotes ?? [],
            DependencyGraftingText = item.DependencyGraftingText ?? "",
            CompatibilityStatus = CreateCompatibilityStatus(item),
            SafetyStatus = item.SafetyStatus ?? "",
            SafetySummary = item.SafetySummary ?? "",
            SafetyProblemLocation = item.SafetyProblemLocation ?? "",
            SafetyProblemUsage = item.SafetyProblemUsage ?? "",
            SafetyProblemMessage = item.SafetyProblemMessage ?? "",
            HasSource = item.HasSource,
            SourceLength = item.SourceLength,
            Report = item.Report ?? ""
        };
    }

    private static string CreateCompatibilityStatus(ReflectionScriptExtensionMemberPeerSharePreviewItem item)
    {
        if (item is null)
        {
            return "invalid";
        }

        if (item.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType)
        {
            return "blocked by data type";
        }

        return item.CanImport ? "importable" : item.ActionText ?? "";
    }

    private static string FormatSafetyReportSuffix(ReflectionScriptExtensionMemberPeerSharePreviewItem item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.SafetyStatus))
        {
            return "";
        }

        string location = string.IsNullOrWhiteSpace(item.SafetyProblemLocation)
            ? ""
            : " at " + item.SafetyProblemLocation;
        string usage = string.IsNullOrWhiteSpace(item.SafetyProblemUsage)
            ? ""
            : " usage='" + item.SafetyProblemUsage + "'";
        string message = string.IsNullOrWhiteSpace(item.SafetyProblemMessage)
            ? ""
            : " " + item.SafetyProblemMessage;
        return " | safety: " + item.SafetyStatus + location + usage + message;
    }

    private static string FormatSafetyPreviewLine(ReflectionScriptExtensionMemberPeerSharePreviewItem item)
    {
        item ??= new ReflectionScriptExtensionMemberPeerSharePreviewItem();
        string status = string.IsNullOrWhiteSpace(item.SafetyStatus) ? "n/a" : item.SafetyStatus;
        string location = string.IsNullOrWhiteSpace(item.SafetyProblemLocation)
            ? ""
            : " at " + item.SafetyProblemLocation;
        string usage = string.IsNullOrWhiteSpace(item.SafetyProblemUsage)
            ? ""
            : " usage='" + item.SafetyProblemUsage + "'";
        string message = string.IsNullOrWhiteSpace(item.SafetyProblemMessage)
            ? ""
            : " - " + item.SafetyProblemMessage;
        return "- " + (item.Key ?? "") + " [" + status + "]" + location + usage + message;
    }

    private static void ApplyPreviewRowReports(IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> items)
    {
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in items ?? [])
        {
            item.Report = CreatePreviewRowReport(item);
        }
    }

    private static string CreatePreviewRowReport(ReflectionScriptExtensionMemberPeerSharePreviewItem item)
    {
        item ??= new ReflectionScriptExtensionMemberPeerSharePreviewItem();
        string key = item.Key ?? "";
        string localName = string.IsNullOrWhiteSpace(key)
            ? ""
            : DynHost.GetExtensionMemberLocalName(key);
        List<string> parts =
        [
            "name=" + key,
            "localName=" + localName,
            "identity=" + (item.IdentityText ?? ""),
            "fingerprint=" + (item.ScriptFingerprintShort ?? ""),
            "kind=" + (item.Kind ?? ""),
            "action=" + (item.ActionText ?? ""),
            "canImport=" + item.CanImport,
            "selected=" + item.IsSelected,
            "compatibility=" + CreateCompatibilityStatus(item),
            "dependency=" + (item.DependencyStatus ?? ""),
            "grafting=" + (item.DependencyGraftingText ?? ""),
            "safety=" + (string.IsNullOrWhiteSpace(item.SafetyStatus) ? "n/a" : item.SafetyStatus),
            "sourceLength=" + item.SourceLength
        ];
        if (!string.IsNullOrWhiteSpace(item.Signature))
        {
            parts.Add("signature=" + item.Signature);
        }

        if (!string.IsNullOrWhiteSpace(item.DefaultParameterText))
        {
            parts.Add("defaults=" + item.DefaultParameterText);
        }

        if (!string.IsNullOrWhiteSpace(item.Message))
        {
            parts.Add("message=" + item.Message);
        }

        if (!string.IsNullOrWhiteSpace(item.SafetyProblemLocation))
        {
            parts.Add("safetyLocation=" + item.SafetyProblemLocation);
        }

        if (!string.IsNullOrWhiteSpace(item.SafetyProblemUsage))
        {
            parts.Add("safetyUsage=" + item.SafetyProblemUsage);
        }

        return string.Join(" | ", parts);
    }

    private static string FormatSafetySortKey(ReflectionScriptExtensionMemberPeerSharePreviewItem item)
    {
        return item?.SafetyStatus switch
        {
            nameof(ReflectionScriptSafetyStatus.Denied) => "0",
            nameof(ReflectionScriptSafetyStatus.Unknown) => "1",
            nameof(ReflectionScriptSafetyStatus.Allowed) => "2",
            _ => "3"
        };
    }

    private static void MarkSkipped(
        ReflectionScriptExtensionMemberPeerShareResultItem row,
        ReflectionScriptResult error)
    {
        row.Skipped = true;
        row.ErrorKind = error?.ErrorKind ?? "";
        row.ErrorCode = error?.ErrorCode ?? "";
        row.ErrorMember = error?.ErrorMember ?? "";
        row.Message = error?.ErrorMessage ?? row.Message;
    }

    private static void IncrementSkippedCount(
        ReflectionScriptExtensionMemberPeerShareResult result,
        ReflectionScriptExtensionMemberPeerShareResultItem row)
    {
        if (row is null)
        {
            return;
        }

        switch (row.ErrorCode)
        {
            case ReflectionScriptResult.CodeExtensionMemberSafetyDenied:
            case ReflectionScriptResult.CodeExtensionMemberSafetyUnknown:
                result.SkippedSafetyCount++;
                return;
            case ReflectionScriptResult.CodeExtensionMemberImportNonScript:
                result.SkippedNonScriptCount++;
                return;
            case ReflectionScriptResult.CodeExtensionMemberImportIncompatibleDataType:
                result.SkippedIncompatibleDataTypeCount++;
                return;
            case ReflectionScriptResult.CodeExtensionMemberImportPrivateConflict:
                result.SkippedPrivateConflictCount++;
                return;
            case ReflectionScriptResult.CodeExtensionMemberImportIncompatibleConflict:
                result.SkippedIncompatibleConflictCount++;
                return;
        }

        if (string.Equals(row.ActionText, ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.SkipNonScript), StringComparison.Ordinal))
        {
            result.SkippedNonScriptCount++;
            return;
        }

        if (string.Equals(row.ActionText, ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType), StringComparison.Ordinal))
        {
            result.SkippedIncompatibleDataTypeCount++;
            return;
        }

        if (string.Equals(row.ActionText, ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.SkipPrivateConflict), StringComparison.Ordinal))
        {
            result.SkippedPrivateConflictCount++;
            return;
        }

        if (string.Equals(row.ActionText, ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleConflict), StringComparison.Ordinal))
        {
            result.SkippedIncompatibleConflictCount++;
            return;
        }

        if (string.Equals(row.ActionText, ReflectionScriptExtensionMemberPeerSharePreviewItem.FormatActionText(ReflectionScriptExtensionMemberPeerShareImportAction.Invalid), StringComparison.Ordinal))
        {
            result.SkippedNullCount++;
        }
    }

    private static ReflectionScriptExtensionMemberPeerShareDocument DeserializeDocument(string json)
    {
        ReflectionScriptExtensionMemberPeerShareDocument document = JsonSerializer.Deserialize<ReflectionScriptExtensionMemberPeerShareDocument>(json, JsonOptions)
            ?? throw new InvalidOperationException("Extension member peer-share JSON did not contain a document.");
        if (document.SchemaVersion != 1)
        {
            throw new InvalidOperationException("Unsupported ReflectionScript EM peer-share JSON schema version: " + document.SchemaVersion);
        }

        return document;
    }

    private static int CountAction(
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> items,
        ReflectionScriptExtensionMemberPeerShareImportAction action)
    {
        return items.Count(item => item.Action == action);
    }

    private static IReadOnlyList<ReflectionScriptExtensionMemberPeerSharePreviewItem> CreateSortedPreview(
        DynHost targetHost,
        IEnumerable<KeyValuePair<string, DynMember>> exportedMembers,
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> invalidRows,
        ReflectionScriptAccessPolicy targetAccessPolicy,
        bool replacePublicExisting)
    {
        List<ReflectionScriptExtensionMemberPeerSharePreviewItem> preview = [];
        preview.AddRange(invalidRows ?? []);
        foreach (KeyValuePair<string, DynMember> item in exportedMembers ?? [])
        {
            preview.Add(CreatePreviewItem(targetHost, item, targetAccessPolicy, replacePublicExisting));
        }

        ApplyDependencyStatus(targetHost, preview);
        ApplySafetyStatusToPreview(targetHost, preview, targetAccessPolicy);
        ApplyPreviewRowReports(preview);

        return preview
            .OrderBy(item => item.CanImport ? 0 : 1)
            .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static ReflectionScriptExtensionMemberPeerSharePreviewItem CreatePreviewItem(
        DynHost targetHost,
        KeyValuePair<string, DynMember> item,
        ReflectionScriptAccessPolicy targetAccessPolicy,
        bool replacePublicExisting)
    {
        if (item.Value is null)
        {
            string message = string.IsNullOrWhiteSpace(item.Key)
                ? "Decoded extension member is not a DynMember."
                : "Extension member data is missing or unavailable for '" + item.Key + "'.";
            return CreateInvalidPreview(item.Key, message);
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem preview = new()
        {
            Key = item.Key,
            Member = item.Value,
            Kind = FormatKind(item.Value),
            Signature = FormatSignature(item.Value),
            ReturnTypeName = item.Value.ReturnType?.FullName ?? "object",
            ParameterText = FormatParameterText(item.Value),
            DefaultParameterText = FormatDefaultParameterText(item.Value),
            Dependencies = GetDependencies(item.Value).ToArray(),
            CanPeerShare = targetAccessPolicy.CanAccess(
                targetHost,
                item.Value,
                ReflectionScriptAccessCapability.PeerShare,
                isExtensionMember: true),
            DependencyStatus = IsReflectionScriptMember(item.Value) ? "pending" : "n/a",
            Source = GetSource(item.Value)
        };
        ApplyIdentity(preview, item.Key);
        ApplyFingerprint(preview, item.Value);
        preview.HasSource = !string.IsNullOrWhiteSpace(preview.Source);
        preview.SourceLength = preview.Source?.Length ?? 0;

        string localName = DynHost.GetExtensionMemberLocalName(item.Key ?? "");
        if (!ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(localName, out string nameIssue))
        {
            preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.Invalid;
            preview.Message = "Invalid member identity name: " + nameIssue;
            SetDiagnostic(
                preview,
                ReflectionScriptResult.KindExtensionMember,
                ReflectionScriptResult.CodeExtensionMemberImportInvalid,
                item.Key);
            return preview;
        }

        if (!IsReflectionScriptMember(item.Value))
        {
            preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.SkipNonScript;
            preview.Message = "Only ReflectionScriptDynProperty and ReflectionScriptDynMethod can be imported through EM code exchange.";
            SetDiagnostic(
                preview,
                ReflectionScriptResult.KindExtensionMember,
                ReflectionScriptResult.CodeExtensionMemberImportNonScript,
                item.Key);
            return preview;
        }

        if (!DynHost.CanStoreExtensionMember(item.Value, out string issue))
        {
            preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.Invalid;
            preview.Message = issue;
            SetDiagnostic(
                preview,
                ReflectionScriptResult.KindExtensionMember,
                ReflectionScriptResult.CodeExtensionMemberImportInvalid,
                item.Key);
            return preview;
        }

        if (!IsCompatibleWithTargetDataType(targetHost, item.Value, out string dataTypeIssue))
        {
            preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType;
            preview.Message = dataTypeIssue;
            SetDiagnostic(
                preview,
                ReflectionScriptResult.KindExtensionMember,
                ReflectionScriptResult.CodeExtensionMemberImportIncompatibleDataType,
                item.Key);
            return preview;
        }

        ImportNamePlan namePlan = CreateImportNamePlan(targetHost, item.Key, item.Value);
        if (namePlan.IsDuplicate)
        {
            preview.Key = namePlan.TargetKey;
            preview.Member = RenameReflectionScriptMember(item.Value, namePlan.TargetLocalName);
            ApplyIdentity(preview, preview.Key);
            ApplyFingerprint(preview, preview.Member);
            preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.SkipDuplicate;
            preview.Message = "Target already has this EM signature and script fingerprint: " + namePlan.ExistingDuplicateKey + ".";
            preview.CanImport = false;
            preview.IsSelected = false;
            return preview;
        }

        if (!string.Equals(namePlan.TargetKey, item.Key, StringComparison.Ordinal))
        {
            preview.Key = namePlan.TargetKey;
            preview.Member = RenameReflectionScriptMember(item.Value, namePlan.TargetLocalName);
            preview.Signature = FormatSignature(preview.Member);
            preview.Dependencies = GetDependencies(preview.Member).ToArray();
            preview.Source = GetSource(preview.Member);
            ApplyIdentity(preview, preview.Key);
            ApplyFingerprint(preview, preview.Member);
        }

        if (targetHost.ExtensionMembers.TryGetValue(preview.Key, out DynMember existing))
        {
            if (!replacePublicExisting
                || !targetAccessPolicy.CanAccess(targetHost, existing, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true))
            {
                preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.SkipPrivateConflict;
                preview.Message = "Target already has a private or non-replaceable extension member with this key.";
                SetDiagnostic(
                    preview,
                    ReflectionScriptResult.KindExtensionMember,
                    ReflectionScriptResult.CodeExtensionMemberImportPrivateConflict,
                    preview.Key);
                return preview;
            }

            if (!AreMembersCompatibleForReplace(existing, preview.Member, out string compatibilityIssue))
            {
                preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleConflict;
                preview.Message = compatibilityIssue;
                SetDiagnostic(
                    preview,
                    ReflectionScriptResult.KindExtensionMember,
                    ReflectionScriptResult.CodeExtensionMemberImportIncompatibleConflict,
                    preview.Key);
                return preview;
            }

            preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.Replace;
        }
        else
        {
            preview.Action = ReflectionScriptExtensionMemberPeerShareImportAction.New;
        }

        preview.CanImport = true;
        preview.IsSelected = true;
        return preview;
    }

    public ReflectionScriptResult ValidateImportSelection(
        DynHost targetHost,
        IEnumerable<KeyValuePair<string, DynMember>> selectedMembers)
    {
        ArgumentNullException.ThrowIfNull(targetHost);
        ArgumentNullException.ThrowIfNull(selectedMembers);

        KeyValuePair<string, DynMember>[] memberArray = selectedMembers
            .Where(item => !string.IsNullOrWhiteSpace(item.Key) && item.Value is not null)
            .Where(item => IsReflectionScriptMember(item.Value))
            .ToArray();
        if (memberArray.Length == 0)
        {
            return ReflectionScriptResult.FromValue(null);
        }

        return ReflectionScriptDependencyValidator.Default.ValidateMembers(targetHost, memberArray);
    }

    private static void ApplyDependencyStatus(
        DynHost targetHost,
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items = previewItems.ToArray();
        KeyValuePair<string, DynMember>[] importableMembers = items
            .Where(item => item.CanImport && item.Member is not null)
            .Select(item => new KeyValuePair<string, DynMember>(item.Key, item.Member))
            .ToArray();

        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in items)
        {
            if (!IsReflectionScriptMember(item.Member))
            {
                item.DependencyStatus = "n/a";
                continue;
            }

            ReflectionScriptResult dependencyResult = ReflectionScriptDependencyValidator.Default.ValidateMembers(
                targetHost,
                importableMembers,
                item.Key);
            item.DependencyStatus = dependencyResult.Success ? "OK" : dependencyResult.ErrorMessage;

            if (item.CanImport && !dependencyResult.Success)
            {
                item.Action = ReflectionScriptExtensionMemberPeerShareImportAction.BlockedDependency;
                item.CanImport = false;
                item.IsSelected = false;
                item.Message = dependencyResult.ErrorMessage;
                SetDiagnostic(item, dependencyResult.ErrorKind, dependencyResult.ErrorCode, dependencyResult.ErrorMember);
            }
        }
    }

    private static void ApplySafetyStatusToPreview(
        DynHost targetHost,
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems,
        ReflectionScriptAccessPolicy targetAccessPolicy)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items = previewItems?.ToArray() ?? [];
        KeyValuePair<string, DynMember>[] scriptMembers = items
            .Where(item => IsReflectionScriptMember(item.Member))
            .Select(item => new KeyValuePair<string, DynMember>(item.Key ?? "", item.Member))
            .Where(item => !string.IsNullOrWhiteSpace(item.Key))
            .ToArray();
        if (scriptMembers.Length == 0)
        {
            return;
        }

        ReflectionScriptSafetyResult safety = ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
            targetHost,
            scriptMembers,
            targetAccessPolicy);
        bool enforceSafety = ShouldEnforceSafety(targetHost, targetAccessPolicy);
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in items.Where(item => IsReflectionScriptMember(item.Member)))
        {
            ReflectionScriptSafetyItem[] relatedItems = GetRelatedSafetyItems(item, safety).ToArray();
            ReflectionScriptSafetyStatus status = GetSafetyStatus(relatedItems, safety);
            item.SafetyStatus = status.ToString();
            item.SafetySummary = safety.Summary;
            ReflectionScriptSafetyItem problem = relatedItems.FirstOrDefault(safetyItem =>
                safetyItem.Status is ReflectionScriptSafetyStatus.Denied or ReflectionScriptSafetyStatus.Unknown);
            if (problem is not null)
            {
                item.SafetyProblemLocation = problem.SourceLocation ?? "";
                item.SafetyProblemLine = problem.Line;
                item.SafetyProblemColumn = problem.Column;
                item.SafetyProblemUsage = problem.Usage ?? "";
                item.SafetyProblemMessage = problem.Message ?? "";
            }

            if (enforceSafety && status != ReflectionScriptSafetyStatus.Allowed)
            {
                item.Action = ReflectionScriptExtensionMemberPeerShareImportAction.SkipSafety;
                item.CanImport = false;
                item.IsSelected = false;
                item.Message = CreatePreviewSafetyMessage(item, status);
                SetDiagnostic(
                    item,
                    ReflectionScriptResult.KindPolicy,
                    status == ReflectionScriptSafetyStatus.Denied
                        ? ReflectionScriptResult.CodeExtensionMemberSafetyDenied
                        : ReflectionScriptResult.CodeExtensionMemberSafetyUnknown,
                    DynHost.GetExtensionMemberLocalName(item.Key ?? ""));
            }
        }
    }

    private static ReflectionScriptResult ValidateImportMembersForImport(
        DynHost targetHost,
        IEnumerable<KeyValuePair<string, DynMember>> selectedMembers,
        ReflectionScriptAccessPolicy targetAccessPolicy,
        bool replacePublicExisting,
        bool allowIncompatibleDataType = false)
    {
        KeyValuePair<string, DynMember>[] importedMembers = selectedMembers
            .Where(item => !string.IsNullOrWhiteSpace(item.Key) && item.Value is not null)
            .Where(item => IsReflectionScriptMember(item.Value))
            .Where(item => ShouldImportMember(targetHost, item, targetAccessPolicy, replacePublicExisting, allowIncompatibleDataType))
            .ToArray();

        return ReflectionScriptDependencyValidator.Default.ValidateMembers(targetHost, importedMembers);
    }

    private static bool ShouldImportMember(
        DynHost targetHost,
        KeyValuePair<string, DynMember> item,
        ReflectionScriptAccessPolicy targetAccessPolicy,
        bool replacePublicExisting,
        bool allowIncompatibleDataType = false)
    {
        if (!DynHost.CanStoreExtensionMember(item.Value, out _))
        {
            return false;
        }

        if (!allowIncompatibleDataType && !IsCompatibleWithTargetDataType(targetHost, item.Value, out _))
        {
            return false;
        }

        return !targetHost.ExtensionMembers.TryGetValue(item.Key, out DynMember existing)
            || (replacePublicExisting
                && targetAccessPolicy.CanAccess(targetHost, existing, ReflectionScriptAccessCapability.PeerShare, isExtensionMember: true)
                && AreMembersCompatibleForReplace(existing, item.Value, out _));
    }

    private static ReflectionScriptExtensionMemberPeerSharePreviewItem CreateInvalidPreview(string key, string message)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview = new()
        {
            Key = key,
            Action = ReflectionScriptExtensionMemberPeerShareImportAction.Invalid,
            Kind = "invalid",
            Signature = "",
            DependencyStatus = "n/a",
            Message = message,
            DiagnosticKind = ReflectionScriptResult.KindExtensionMember,
            DiagnosticCode = ReflectionScriptResult.CodeExtensionMemberImportInvalid,
            DiagnosticMember = key
        };
        ApplyIdentity(preview, key);
        return preview;
    }

    private static void ApplyFingerprint(ReflectionScriptExtensionMemberPeerSharePreviewItem item, DynMember member)
    {
        if (item is null || member is null || !IsReflectionScriptMember(member))
        {
            if (item is not null)
            {
                item.ScriptFingerprintShort = "";
                item.ScriptFingerprintHex = "";
                item.SourceFingerprintHex = "";
            }

            return;
        }

        ReflectionScriptFingerprintDynAttribute fingerprint = ReflectionScriptFingerprint.GetOrCreate(member);
        item.ScriptFingerprintShort = ReflectionScriptFingerprint.FormatShort(member);
        item.ScriptFingerprintHex = fingerprint.CombinedFingerprintHex;
        item.SourceFingerprintHex = fingerprint.SourceFingerprintHex;
    }

    private static void ApplyIdentity(ReflectionScriptExtensionMemberPeerSharePreviewItem item, string key)
    {
        if (item is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            item.IdentityRootName = "";
            item.IdentityForkName = "";
            item.IdentityIsMainFork = true;
            item.IdentityText = "";
            return;
        }

        string localName = DynHost.GetExtensionMemberLocalName(key);
        if (!ReflectionScriptExtensionMemberIdentity.TryParse(localName, out ReflectionScriptExtensionMemberIdentity identity, out _))
        {
            item.IdentityRootName = "";
            item.IdentityForkName = "";
            item.IdentityIsMainFork = true;
            item.IdentityText = "";
            return;
        }

        item.IdentityRootName = identity.RootName;
        item.IdentityForkName = identity.Minor;
        item.IdentityIsMainFork = identity.IsMainFork;
        item.IdentityText = "root=" + identity.RootName
            + ", fork=" + (identity.IsMainFork ? "(main)" : identity.Minor);
    }

    private static void SetDiagnostic(
        ReflectionScriptExtensionMemberPeerSharePreviewItem item,
        string kind,
        string code,
        string memberName)
    {
        if (item is null)
        {
            return;
        }

        item.DiagnosticKind = kind ?? "";
        item.DiagnosticCode = code ?? "";
        item.DiagnosticMember = memberName ?? "";
    }

    private static ImportNamePlan CreateImportNamePlan(DynHost targetHost, string incomingKey, DynMember incomingMember)
    {
        string hostPath = DynHost.GetExtensionMemberHostPath(incomingKey);
        string localName = DynHost.GetExtensionMemberLocalName(incomingKey);
        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(localName);
        string rootName = string.IsNullOrWhiteSpace(identity.RootName) ? localName : identity.RootName;
        string signatureKey = CreateSignatureGroupKey(localName, incomingMember);
        KeyValuePair<string, DynMember>[] sameSignatureMembers = (targetHost?.ExtensionMembers ?? new Dictionary<string, DynMember>())
            .Where(item => string.Equals(DynHost.GetExtensionMemberHostPath(item.Key), hostPath, StringComparison.Ordinal))
            .Where(item => IsReflectionScriptMember(item.Value))
            .Where(item => string.Equals(
                CreateSignatureGroupKey(DynHost.GetExtensionMemberLocalName(item.Key), item.Value),
                signatureKey,
                StringComparison.Ordinal))
            .ToArray();

        KeyValuePair<string, DynMember> duplicate = sameSignatureMembers.FirstOrDefault(item =>
            ReflectionScriptFingerprint.SameFingerprint(item.Value, incomingMember));
        if (duplicate.Value is not null)
        {
            return new ImportNamePlan(
                duplicate.Key,
                DynHost.GetExtensionMemberLocalName(duplicate.Key),
                true,
                duplicate.Key);
        }

        string targetLocalName;
        if (sameSignatureMembers.Length == 0)
        {
            targetLocalName = localName;
        }
        else if (identity.HasMinorPart
            && !targetHost.ExtensionMembers.ContainsKey(DynHost.BuildExtensionMemberKey(hostPath, localName)))
        {
            targetLocalName = localName;
        }
        else
        {
            targetLocalName = CreateAvailableForkName(targetHost, hostPath, rootName);
        }

        string targetKey = DynHost.BuildExtensionMemberKey(hostPath, targetLocalName);

        return new ImportNamePlan(targetKey, targetLocalName, false, "");
    }

    private static string CreateAvailableForkName(DynHost targetHost, string hostPath, string rootName)
    {
        for (int i = 1; i < 10_000; i++)
        {
            string candidate = rootName + ReflectionScriptExtensionMemberIdentity.MinorSeparator + "import" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (targetHost?.ExtensionMembers.ContainsKey(DynHost.BuildExtensionMemberKey(hostPath, candidate)) != true)
            {
                return candidate;
            }
        }

        return rootName + ReflectionScriptExtensionMemberIdentity.MinorSeparator + Guid.NewGuid().ToString("N")[..8];
    }

    private static string CreateSignatureGroupKey(string localName, DynMember member)
    {
        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(localName ?? "");
        string kind = member is DynMethod ? "M" : "P";
        string returnType = (member?.ReturnType ?? typeof(object)).FullName ?? "object";
        string parameterTypes = string.Join(",", (member?.Params ?? [])
            .Select(parameter => (parameter.ParamType ?? typeof(object)).FullName ?? "object"));
        return identity.RootName + "|" + kind + "|" + returnType + "|" + parameterTypes;
    }

    private static DynMember RenameReflectionScriptMember(DynMember member, string localName)
    {
        if (member is ReflectionScriptDynMethod method)
        {
            ReflectionScriptDynMethod renamed = new(
                localName,
                method.MyClass?.UnderlyingType ?? typeof(object),
                method.ReturnType ?? typeof(object),
                method.Params?.ToArray() ?? [],
                method.Source,
                EnsureFingerprintAttribute(method.Attributes, method.Source));
            renamed.IsStatic = method.IsStatic;
            renamed.ArgDefaultValues = method.ArgDefaultValues?.ToArray();
            renamed.ParamAttributes = CloneParamAttributes(method.ParamAttributes);
            return renamed;
        }

        if (member is ReflectionScriptDynProperty property)
        {
            ReflectionScriptDynProperty renamed = property.IsStored
                ? ReflectionScriptDynProperty.CreateStored(
                    localName,
                    property.MyClass?.UnderlyingType ?? typeof(object),
                    property.ReturnType ?? typeof(object),
                    property.Value,
                    EnsureFingerprintAttribute(property.Attributes, ""))
                : new ReflectionScriptDynProperty(
                    localName,
                    property.MyClass?.UnderlyingType ?? typeof(object),
                    property.ReturnType ?? typeof(object),
                    property.Source,
                    EnsureFingerprintAttribute(property.Attributes, property.Source));
            renamed.IsStatic = property.IsStatic;
            renamed.ArgDefaultValues = property.ArgDefaultValues?.ToArray();
            renamed.ParamAttributes = CloneParamAttributes(property.ParamAttributes);
            return renamed;
        }

        return member;
    }

    private static DynAttribute[] EnsureFingerprintAttribute(DynAttribute[] attributes, string source)
    {
        DynAttribute[] existing = attributes ?? [];
        if (existing.Any(attribute => attribute is ReflectionScriptFingerprintDynAttribute))
        {
            return existing;
        }

        return existing.Append(ReflectionScriptFingerprint.Create(source)).ToArray();
    }

    private static SortedList<string, List<DynAttribute>> CloneParamAttributes(SortedList<string, List<DynAttribute>> source)
    {
        SortedList<string, List<DynAttribute>> clone = new();
        if (source is null)
        {
            return clone;
        }

        foreach (KeyValuePair<string, List<DynAttribute>> item in source)
        {
            clone[item.Key] = item.Value?.ToList() ?? [];
        }

        return clone;
    }

    private static string FormatKind(DynMember member)
    {
        return member switch
        {
            ReflectionScriptDynProperty => "script property",
            ReflectionScriptDynMethod => "script method",
            DynProperty => "property",
            DynMethod => "method",
            _ => member.GetType().Name
        };
    }

    private static string FormatSignature(DynMember member)
    {
        return ReflectionScriptDynMemberFormatter.FormatSignature(
            member,
            type => type?.Name ?? "object");
    }

    private static string FormatParameterText(DynMember member)
    {
        return ReflectionScriptDynMemberFormatter.FormatParameterText(
            member,
            type => type?.Name ?? "object");
    }

    private static string FormatDefaultParameterText(DynMember member)
    {
        return ReflectionScriptDynMemberFormatter.FormatDefaultParameterText(
            member,
            type => type?.Name ?? "object");
    }

    private static IEnumerable<string> GetDependencies(DynMember member)
    {
        if (member?.Attributes is null)
        {
            return [];
        }

        return member.Attributes
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Select(attribute => attribute.MemberName)
            .Where(dependency => !string.IsNullOrWhiteSpace(dependency))
            .Select(dependency => dependency.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(dependency => dependency, StringComparer.OrdinalIgnoreCase);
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

    private static bool IsReflectionScriptMember(DynMember member)
    {
        return member is ReflectionScriptDynProperty or ReflectionScriptDynMethod;
    }

    private static bool IsCompatibleWithTargetDataType(DynHost targetHost, DynMember member, out string issue)
    {
        issue = null;
        if (member?.Attributes?.Any(attribute => attribute is ReflectionScriptPortableDynAttribute) == true)
        {
            return true;
        }

        Type requiredType = member?.MyClass?.UnderlyingType;
        if (requiredType is null || requiredType == typeof(object))
        {
            return true;
        }

        Type targetType = targetHost?.DataType ?? typeof(object);
        if (requiredType.IsAssignableFrom(targetType))
        {
            return true;
        }

        issue = "Incoming EM requires data type "
            + FormatTypeName(requiredType)
            + " but target host data type is "
            + FormatTypeName(targetType)
            + ". Receive it into the receptor for pass-down, or mark the EM with ReflectionScriptPortableDynAttribute if it does not depend on this.";
        return false;
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? type?.Name ?? "object";
    }

    private static bool AreMembersCompatibleForReplace(DynMember existing, DynMember incoming, out string issue)
    {
        issue = null;
        if (existing is null || incoming is null)
        {
            issue = "Cannot compare a missing extension member.";
            return false;
        }

        if ((existing is DynProperty) != (incoming is DynProperty)
            || (existing is DynMethod) != (incoming is DynMethod))
        {
            issue = "Target already has an extension member with this key but a different member kind.";
            return false;
        }

        if (!SameType(existing.ReturnType, incoming.ReturnType))
        {
            issue = "Target already has an extension member with this key but a different return type.";
            return false;
        }

        (string ParamName, Type ParamType)[] existingParams = existing.Params ?? [];
        (string ParamName, Type ParamType)[] incomingParams = incoming.Params ?? [];
        if (existingParams.Length != incomingParams.Length)
        {
            issue = "Target already has an extension member with this key but a different parameter count.";
            return false;
        }

        for (int i = 0; i < existingParams.Length; i++)
        {
            if (!string.Equals(existingParams[i].ParamName ?? "", incomingParams[i].ParamName ?? "", StringComparison.Ordinal))
            {
                issue = "Target already has an extension member with this key but a different parameter name.";
                return false;
            }

            if (!SameType(existingParams[i].ParamType, incomingParams[i].ParamType))
            {
                issue = "Target already has an extension member with this key but a different parameter type.";
                return false;
            }
        }

        return true;
    }

    private static bool SameType(Type first, Type second)
    {
        return (first ?? typeof(object)) == (second ?? typeof(object));
    }

    private sealed record ImportNamePlan(
        string TargetKey,
        string TargetLocalName,
        bool IsDuplicate,
        string ExistingDuplicateKey);
}

