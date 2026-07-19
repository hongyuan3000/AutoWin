using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeSourceLookupOptions
{
    public bool SearchRecursively { get; set; } = true;
}

public sealed class ReflectionScriptPrototypeSourceLookupResult
{
    public string ScriptHash { get; init; } = "";

    public ReflectionScriptPrototypeSourceMatch[] Matches { get; init; } = [];

    public ReflectionScriptPrototypeSourceLookupIssue[] Issues { get; init; } = [];

    public bool Found => this.Matches.Length > 0;
}

public sealed class ReflectionScriptPrototypeSourceMatch
{
    public string PackageDirectory { get; init; } = "";

    public string PrototypeManifestPath { get; init; } = "";

    public string PrototypeHostId { get; init; } = "";

    public string PrototypeRecSite { get; init; } = "";

    public string RootDataType { get; init; } = "";

    public string GeneratedClass { get; init; } = "";

    public string GeneratedSourcePath { get; init; } = "";

    public string ExtensionMemberKey { get; init; } = "";

    public string LocalName { get; init; } = "";

    public string Role { get; init; } = "";

    public string GeneratedMember { get; init; } = "";

    public string ScriptHash { get; init; } = "";

    public string RecSite { get; init; } = "";

    public string ParentRecSite { get; init; } = "";

    public double ChangeRatio { get; init; }

    public string ChangeRatioText => ReflectionScriptRecSiteDisplay.FormatChangeRatio(this.ChangeRatio);

    public string ChangeKind { get; init; } = "";

    public RecSiteHistoryEntry[] RecSiteHistory { get; init; } = [];

    public string RecSiteHistoryText => ReflectionScriptRecSiteDisplay.FormatHistorySummary(this.RecSiteHistory);

    public string RecSiteText => ReflectionScriptRecSiteDisplay.FormatAttributeSummary(new RecSiteDynAttribute(
        this.RecSite,
        this.ParentRecSite,
        this.ChangeRatio,
        this.ChangeKind));

    public string ScriptPath { get; init; } = "";

    public string ScriptSource { get; init; } = "";

    public string ScriptMetadataPath { get; init; } = "";

    public ReflectionScriptPrototypePackageScriptMetadata ScriptMetadata { get; init; }
}

public sealed class ReflectionScriptPrototypeSourceLookupIssue
{
    public string Severity { get; init; } = "";

    public string Code { get; init; } = "";

    public string Path { get; init; } = "";

    public string Message { get; init; } = "";
}

public sealed class ReflectionScriptPrototypeSourceLocator
{
    private readonly ReflectionScriptPrototypePackageService packageService = new();

    public ReflectionScriptPrototypeSourceLookupResult FindByMember(
        MemberInfo member,
        string packageDirectoryOrRoot,
        ReflectionScriptPrototypeSourceLookupOptions options = null)
    {
        if (member is null)
        {
            throw new ArgumentNullException(nameof(member));
        }

        ScriptSourceDynAttribute attribute = member.GetCustomAttribute<ScriptSourceDynAttribute>(inherit: false);
        if (attribute is null)
        {
            return new ReflectionScriptPrototypeSourceLookupResult
            {
                Issues =
                [
                    new ReflectionScriptPrototypeSourceLookupIssue
                    {
                        Severity = "Error",
                        Code = "RSPL_SCRIPT_SOURCE_ATTRIBUTE_MISSING",
                        Message = "The member does not have a ScriptSourceDynAttribute."
                    }
                ]
            };
        }

        return FindByScriptHash(packageDirectoryOrRoot, attribute.ScriptHash, options);
    }

    public ReflectionScriptPrototypeSourceLookupResult FindByScriptHash(
        string packageDirectoryOrRoot,
        string scriptHash,
        ReflectionScriptPrototypeSourceLookupOptions options = null)
    {
        if (string.IsNullOrWhiteSpace(packageDirectoryOrRoot))
        {
            throw new ArgumentException("Package directory, package root, or prototype manifest path is required.", nameof(packageDirectoryOrRoot));
        }

        if (string.IsNullOrWhiteSpace(scriptHash))
        {
            throw new ArgumentException("Script hash is required.", nameof(scriptHash));
        }

        options ??= new ReflectionScriptPrototypeSourceLookupOptions();
        string normalizedHash = NormalizeHash(scriptHash);
        List<ReflectionScriptPrototypeSourceMatch> matches = [];
        List<ReflectionScriptPrototypeSourceLookupIssue> issues = [];

        foreach (string manifestPath in FindPrototypeManifestPaths(packageDirectoryOrRoot, options.SearchRecursively))
        {
            ReflectionScriptPrototypePackageSnapshot snapshot;
            try
            {
                snapshot = this.packageService.LoadPackage(manifestPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                issues.Add(new ReflectionScriptPrototypeSourceLookupIssue
                {
                    Severity = "Error",
                    Code = "RSPL_PACKAGE_LOAD_ERROR",
                    Path = manifestPath,
                    Message = ex.Message
                });
                continue;
            }

            issues.AddRange((snapshot.Issues ?? []).Select(issue => new ReflectionScriptPrototypeSourceLookupIssue
            {
                Severity = issue.Severity,
                Code = issue.Code,
                Path = issue.Path,
                Message = issue.Message
            }));

            matches.AddRange(FindInSnapshot(snapshot, normalizedHash));
        }

        return new ReflectionScriptPrototypeSourceLookupResult
        {
            ScriptHash = normalizedHash,
            Matches = matches
                .OrderBy(match => match.PackageDirectory, StringComparer.OrdinalIgnoreCase)
                .ThenBy(match => match.ExtensionMemberKey, StringComparer.Ordinal)
                .ToArray(),
            Issues = issues.ToArray()
        };
    }

    public ReflectionScriptPrototypeSourceMatch[] FindInSnapshot(
        ReflectionScriptPrototypePackageSnapshot snapshot,
        string scriptHash)
    {
        if (snapshot is null)
        {
            throw new ArgumentNullException(nameof(snapshot));
        }

        string normalizedHash = NormalizeHash(scriptHash);
        return (snapshot.Scripts ?? [])
            .Where(script => string.Equals(NormalizeHash(script.ScriptHash), normalizedHash, StringComparison.OrdinalIgnoreCase))
            .Select(script => new ReflectionScriptPrototypeSourceMatch
            {
                PackageDirectory = snapshot.PackageDirectory,
                PrototypeManifestPath = snapshot.PrototypeManifestPath,
                PrototypeHostId = snapshot.PrototypeManifest?.PrototypeHostId ?? "",
                PrototypeRecSite = snapshot.PrototypeManifest?.PrototypeRecSite ?? "",
                RootDataType = snapshot.PrototypeManifest?.RootDataType ?? "",
                GeneratedClass = snapshot.PrototypeManifest?.GeneratedClass ?? "",
                GeneratedSourcePath = snapshot.GeneratedSourcePath,
                ExtensionMemberKey = script.ExtensionMemberKey,
                LocalName = script.LocalName,
                Role = script.Role,
                GeneratedMember = script.GeneratedMember,
                ScriptHash = script.ScriptHash,
                RecSite = script.RecSite,
                ParentRecSite = script.ParentRecSite,
                ChangeRatio = script.ChangeRatio,
                ChangeKind = script.ChangeKind,
                RecSiteHistory = script.RecSiteHistory,
                ScriptPath = script.ScriptPath,
                ScriptSource = script.ScriptSource,
                ScriptMetadataPath = script.ScriptMetadataPath,
                ScriptMetadata = script.ScriptMetadata
            })
            .ToArray();
    }

    private static IEnumerable<string> FindPrototypeManifestPaths(string packageDirectoryOrRoot, bool searchRecursively)
    {
        string path = Path.GetFullPath(packageDirectoryOrRoot);
        if (File.Exists(path))
        {
            yield return path;
            yield break;
        }

        if (!Directory.Exists(path))
        {
            yield break;
        }

        string directManifest = Path.Combine(path, "prototype.json");
        if (File.Exists(directManifest))
        {
            yield return directManifest;
            yield break;
        }

        if (!searchRecursively)
        {
            yield break;
        }

        foreach (string manifest in Directory.EnumerateFiles(path, "prototype.json", SearchOption.AllDirectories))
        {
            yield return manifest;
        }
    }

    private static string NormalizeHash(string scriptHash)
    {
        return (scriptHash ?? "").Trim().ToUpperInvariant();
    }
}
