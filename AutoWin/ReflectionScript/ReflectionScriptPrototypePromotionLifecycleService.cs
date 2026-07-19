using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[Serializable]
public sealed class ReflectionScriptPrototypePromotionReport
{
    public string PromotionId { get; init; } = "";

    public DateTime PromotedUtc { get; init; }

    public string PackageDirectory { get; init; } = "";

    public string PrototypeHash { get; init; } = "";

    public string PrototypeRecSite { get; init; } = "";

    public string GeneratedTypeFullName { get; init; } = "";

    public string SourceTypeName { get; init; } = "";

    public string ReplacementTypeName { get; init; } = "";

    public string HostId { get; init; } = "";

    public string HostRecSite { get; init; } = "";

    public int CopiedCount { get; init; }

    public int SkippedCount { get; init; }

    public int ErrorCount { get; init; }

    public int RemovedExtensionMemberCount { get; init; }

    public int KeptExtensionMemberCount { get; init; }

    public string ReportPath { get; init; } = "";
}

public sealed class ReflectionScriptPrototypePromotionRollbackResult
{
    public bool Success { get; init; }

    public string Status { get; init; } = "";

    public string Message { get; init; } = "";

    public ReflectionScriptPrototypePromotionReport PromotionReport { get; init; }

    public ReflectionScriptPrototypeSnapshotHostLoadResult SnapshotLoadResult { get; init; }

    public string SourceTypeName { get; init; } = "";

    public string RestoredTypeName { get; init; } = "";

    public int RestoredExtensionMemberCount { get; init; }
}

public sealed class ReflectionScriptPrototypePromotionLifecycleService
{
    public const string HostPromotionReportsAttachmentKey = "ReflectionScript.PrototypePromotionReports";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public ReflectionScriptPrototypePromotionReport SavePromotionReport(
        DynHost host,
        string packageDirectory,
        Type replacementType,
        ReflectionScriptPrototypeHotSwapResult hotSwapResult,
        ReflectionScriptPrototypePromotionReconcileResult reconcileResult,
        ReflectionScriptPrototypeCandidate candidate = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(hotSwapResult);

        string fullPackageDirectory = string.IsNullOrWhiteSpace(packageDirectory)
            ? ""
            : Path.GetFullPath(packageDirectory);
        string reportPath = "";
        ReflectionScriptPrototypePackageManifest manifest = TryReadPrototypeManifest(fullPackageDirectory);
        string prototypeHash = candidate?.PrototypeHash ?? manifest?.PrototypeHash ?? "";
        string prototypeRecSite = candidate?.PrototypeRecSite ?? manifest?.PrototypeRecSite ?? "";
        string generatedTypeFullName = candidate?.GeneratedTypeFullName
            ?? replacementType?.FullName
            ?? hotSwapResult.ReplacementTypeName
            ?? "";

        if (!string.IsNullOrWhiteSpace(fullPackageDirectory) && Directory.Exists(fullPackageDirectory))
        {
            string promotionsDirectory = Path.Combine(fullPackageDirectory, "promotions");
            Directory.CreateDirectory(promotionsDirectory);
            reportPath = Path.Combine(
                promotionsDirectory,
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff", System.Globalization.CultureInfo.InvariantCulture)
                    + ".promotion.json");
        }

        ReflectionScriptPrototypePromotionReport report = new()
        {
            PromotionId = Guid.NewGuid().ToString("N"),
            PromotedUtc = DateTime.UtcNow,
            PackageDirectory = fullPackageDirectory,
            PrototypeHash = prototypeHash,
            PrototypeRecSite = prototypeRecSite,
            GeneratedTypeFullName = generatedTypeFullName,
            SourceTypeName = hotSwapResult.SourceTypeName ?? "",
            ReplacementTypeName = hotSwapResult.ReplacementTypeName ?? replacementType?.FullName ?? "",
            HostId = host.HostId.ToString(),
            HostRecSite = host.RecSiteHex,
            CopiedCount = hotSwapResult.StateCloneReport?.CopiedCount ?? 0,
            SkippedCount = hotSwapResult.StateCloneReport?.SkippedCount ?? 0,
            ErrorCount = hotSwapResult.StateCloneReport?.ErrorCount ?? 0,
            RemovedExtensionMemberCount = reconcileResult?.RemovedCount ?? 0,
            KeptExtensionMemberCount = reconcileResult?.KeptCount ?? 0,
            ReportPath = reportPath
        };

        if (!string.IsNullOrWhiteSpace(reportPath))
        {
            File.WriteAllText(reportPath, JsonSerializer.Serialize(report, JsonOptions));
        }

        AddHostReport(host, report);
        return report;
    }

    public ReflectionScriptPrototypePromotionReport[] GetHostPromotionReports(DynHost host)
    {
        if (host?.Attachments is null)
        {
            return [];
        }

        return host.Attachments.TryGetValue(HostPromotionReportsAttachmentKey, out object value)
            && value is List<ReflectionScriptPrototypePromotionReport> reports
            ? reports.ToArray()
            : [];
    }

    public ReflectionScriptPrototypePromotionReport[] LoadPackagePromotionReports(string packageDirectoryOrManifestPath)
    {
        if (string.IsNullOrWhiteSpace(packageDirectoryOrManifestPath))
        {
            return [];
        }

        string packageDirectory = Directory.Exists(packageDirectoryOrManifestPath)
            ? Path.GetFullPath(packageDirectoryOrManifestPath)
            : Path.GetDirectoryName(Path.GetFullPath(packageDirectoryOrManifestPath)) ?? "";
        string promotionsDirectory = Path.Combine(packageDirectory, "promotions");
        if (!Directory.Exists(promotionsDirectory))
        {
            return [];
        }

        List<ReflectionScriptPrototypePromotionReport> reports = [];
        foreach (string path in Directory.EnumerateFiles(promotionsDirectory, "*.promotion.json"))
        {
            try
            {
                ReflectionScriptPrototypePromotionReport report =
                    JsonSerializer.Deserialize<ReflectionScriptPrototypePromotionReport>(File.ReadAllText(path));
                if (report is not null)
                {
                    reports.Add(report);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Ignore corrupt report files; package inspection can still proceed.
            }
        }

        return reports
            .OrderBy(report => report.PromotedUtc)
            .ToArray();
    }

    public ReflectionScriptPrototypePromotionRollbackResult RollbackLatestPromotion(DynHost host)
    {
        ReflectionScriptPrototypePromotionReport report = GetHostPromotionReports(host)
            .Where(item => !string.IsNullOrWhiteSpace(item.PackageDirectory))
            .OrderByDescending(item => item.PromotedUtc)
            .FirstOrDefault();
        return Rollback(host, report);
    }

    public ReflectionScriptPrototypePromotionRollbackResult Rollback(
        DynHost host,
        ReflectionScriptPrototypePromotionReport report)
    {
        if (host is null)
        {
            return Failure("HostMissing", "Target host is required.", report);
        }

        if (report is null || string.IsNullOrWhiteSpace(report.PackageDirectory))
        {
            return Failure("ReportMissing", "No promotion report with a package directory was found on this host.", report);
        }

        ReflectionScriptPrototypeSnapshotHostLoadResult load =
            new ReflectionScriptPrototypePackageService().LoadPrototypeSnapshotHost(report.PackageDirectory);
        if (!load.Success)
        {
            return new ReflectionScriptPrototypePromotionRollbackResult
            {
                Status = load.Status,
                Message = load.Message,
                PromotionReport = report,
                SnapshotLoadResult = load
            };
        }

        string sourceTypeName = FormatTypeName(host.Data?.GetType());
        host.Data = load.Host.Data;
        if (host.ParentHost is null && host.Data is not null)
        {
            host.MyDefClass = DynClass.GetClass(host.Data.GetType());
        }

        host.ExtensionMembers.Clear();
        foreach (KeyValuePair<string, DynMember> item in load.Host.ExtensionMembers)
        {
            host.ExtensionMembers[item.Key] = item.Value;
        }

        host.RecSiteHistory.Clear();
        foreach (RecSiteHistoryEntry entry in load.Host.RecSiteHistory ?? [])
        {
            host.RecSiteHistory.Add(entry);
        }

        host.SetRecSite(load.Host.RecSite, report.HostRecSite, 1, "PromotionRollback");
        host.RebuildAttachedExtensionMembers();
        return new ReflectionScriptPrototypePromotionRollbackResult
        {
            Success = true,
            Status = "RolledBack",
            Message = "Prototype promotion was rolled back from the saved package snapshot.",
            PromotionReport = report,
            SnapshotLoadResult = load,
            SourceTypeName = sourceTypeName,
            RestoredTypeName = FormatTypeName(host.Data?.GetType()),
            RestoredExtensionMemberCount = host.ExtensionMembers.Count
        };
    }

    private static void AddHostReport(DynHost host, ReflectionScriptPrototypePromotionReport report)
    {
        if (!host.Attachments.TryGetValue(HostPromotionReportsAttachmentKey, out object value)
            || value is not List<ReflectionScriptPrototypePromotionReport> reports)
        {
            reports = [];
            host.Attachments[HostPromotionReportsAttachmentKey] = reports;
        }

        reports.Add(report);
        const int limit = 64;
        if (reports.Count > limit)
        {
            reports.RemoveRange(0, reports.Count - limit);
        }
    }

    private static ReflectionScriptPrototypePackageManifest TryReadPrototypeManifest(string packageDirectory)
    {
        if (string.IsNullOrWhiteSpace(packageDirectory))
        {
            return null;
        }

        string path = Path.Combine(packageDirectory, "prototype.json");
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ReflectionScriptPrototypePackageManifest>(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static ReflectionScriptPrototypePromotionRollbackResult Failure(
        string status,
        string message,
        ReflectionScriptPrototypePromotionReport report)
    {
        return new ReflectionScriptPrototypePromotionRollbackResult
        {
            Status = status ?? "",
            Message = message ?? "",
            PromotionReport = report
        };
    }

    private static string FormatTypeName(Type type)
    {
        return type?.FullName ?? type?.Name ?? "";
    }
}
