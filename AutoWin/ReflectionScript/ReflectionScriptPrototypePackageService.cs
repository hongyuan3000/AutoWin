using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypePackageOptions
{
    public string PackageName { get; set; }

    public string Namespace { get; set; } = "AutoWin.Generated";

    public string ClassName { get; set; } = "";

    public ReflectionScriptCSharpGenerationMode GenerationMode { get; set; } = ReflectionScriptCSharpGenerationMode.InheritedClass;

    public string[] ExtensionMemberKeys { get; set; }

    public string EmLibraryRoot { get; set; }
}

public sealed class ReflectionScriptPrototypePackageResult
{
    public string PackageDirectory { get; init; } = "";

    public string PrototypeHash { get; init; } = "";

    public string PrototypeManifestPath { get; init; } = "";

    public string PrototypeSnapshotPath { get; init; } = "";

    public string GeneratedSourcePath { get; init; } = "";

    public string GeneratedManifestPath { get; init; } = "";

    public ReflectionScriptPrototypePackageMember[] Members { get; init; } = [];

    public ReflectionScriptCSharpGenerationMode GenerationMode { get; init; }

    public bool InheritsBaseType { get; init; }

    public string BaseTypeName { get; init; } = "";

    public ReflectionScriptCSharpGenerationIssue[] GenerationIssues { get; init; } = [];
}

public sealed class ReflectionScriptPrototypePackageMember
{
    public string ExtensionMemberKey { get; init; } = "";

    public string LocalName { get; init; } = "";

    public string GeneratedMemberName { get; init; } = "";

    public string Role { get; init; } = "";

    public string Kind { get; init; } = "";

    public string ScriptHash { get; init; } = "";

    public string RecSite { get; init; } = "";

    public string ParentRecSite { get; init; } = "";

    public double ChangeRatio { get; init; }

    public string ChangeKind { get; init; } = "";

    public RecSiteHistoryEntry[] RecSiteHistory { get; init; } = [];

    public string ScriptPath { get; init; } = "";

    public string ScriptMetadataPath { get; init; } = "";

    public string EmLibraryScriptPath { get; init; } = "";
}

public sealed class ReflectionScriptPrototypePackageManifest
{
    public string SchemaVersion { get; set; } = "autowin.prototype.v1";

    public string PrototypeHash { get; set; } = "";

    public string PrototypeId { get; set; } = "";

    public string PrototypeHostId { get; set; } = "";

    public string PrototypeRecSite { get; set; } = "";

    public RecSiteHistoryEntry[] PrototypeRecSiteHistory { get; set; } = [];

    public string RootDataType { get; set; } = "";

    public string GeneratedNamespace { get; set; } = "";

    public string GeneratedClass { get; set; } = "";

    public string GeneratedSourcePath { get; set; } = "";

    public string PrototypeSnapshotPath { get; set; } = "";

    public string PrototypeSnapshotHash { get; set; } = "";

    public string PrototypeSnapshotError { get; set; } = "";

    public string GenerationMode { get; set; } = "";

    public string BaseType { get; set; } = "";

    public bool InheritsBaseType { get; set; }

    public ReflectionScriptPrototypePackageManifestMember[] Members { get; set; } = [];
}

public sealed class ReflectionScriptPrototypePackageManifestMember
{
    public string ExtensionMemberKey { get; set; } = "";

    public string LocalName { get; set; } = "";

    public string Kind { get; set; } = "";

    public string ScriptHash { get; set; } = "";

    public string RecSite { get; set; } = "";

    public string ParentRecSite { get; set; } = "";

    public double ChangeRatio { get; set; }

    public string ChangeKind { get; set; } = "";

    public RecSiteHistoryEntry[] RecSiteHistory { get; set; } = [];

    public string ScriptPath { get; set; } = "";

    public string ScriptMetadataPath { get; set; } = "";

    public string EmLibraryScriptPath { get; set; } = "";

    public string IdentityRoot { get; set; } = "";

    public string IdentityFork { get; set; } = "";

    public bool IdentityIsMainFork { get; set; }

    public string Role { get; set; } = "";

    public string GeneratedMember { get; set; } = "";

    public bool WasTranslated { get; set; }

    public bool UsesRuntimeFallback { get; set; }
}

public sealed class ReflectionScriptPrototypePackageScriptMetadata
{
    public string SchemaVersion { get; set; } = "autowin.script-source.v1";

    public string ScriptHash { get; set; } = "";

    public string RecSite { get; set; } = "";

    public string ParentRecSite { get; set; } = "";

    public double ChangeRatio { get; set; }

    public string ChangeKind { get; set; } = "";

    public RecSiteHistoryEntry[] RecSiteHistory { get; set; } = [];

    public string ExtensionMemberKey { get; set; } = "";

    public string LocalName { get; set; } = "";

    public string Kind { get; set; } = "";

    public string Signature { get; set; } = "";

    public string IdentityRoot { get; set; } = "";

    public string IdentityFork { get; set; } = "";

    public bool IdentityIsMainFork { get; set; }

    public string Role { get; set; } = "";

    public string GeneratedMember { get; set; } = "";

    public string SourceVersion { get; set; } = "";

    public int SourceLength { get; set; }

    public string EmLibraryScriptPath { get; set; } = "";

    public bool WasTranslated { get; set; }

    public bool UsesRuntimeFallback { get; set; }
}

public sealed class ReflectionScriptPrototypePackageGeneratedManifest
{
    public string SchemaVersion { get; set; } = "autowin.generated-source.v1";

    public string PrototypeHash { get; set; } = "";

    public string PrototypeId { get; set; } = "";

    public string GeneratedNamespace { get; set; } = "";

    public string GeneratedClass { get; set; } = "";

    public string GeneratedSourcePath { get; set; } = "";

    public string ProtoTypeAttributeHostId { get; set; } = "";

    public string ProtoTypeAttributeRecSite { get; set; } = "";

    public string GenerationMode { get; set; } = "";

    public string BaseType { get; set; } = "";

    public bool InheritsBaseType { get; set; }

    public ReflectionScriptPrototypePackageGenerationIssue[] Issues { get; set; } = [];

    public ReflectionScriptPrototypePackageGeneratedMember[] Members { get; set; } = [];
}

public sealed class ReflectionScriptPrototypePackageGenerationIssue
{
    public string Code { get; set; } = "";

    public string MemberName { get; set; } = "";

    public string Message { get; set; } = "";
}

public sealed class ReflectionScriptPrototypePackageGeneratedMember
{
    public string ExtensionMemberKey { get; set; } = "";

    public string GeneratedMember { get; set; } = "";

    public string ScriptSourceAttributeHash { get; set; } = "";

    public bool WasTranslated { get; set; }

    public bool UsesRuntimeFallback { get; set; }
}

public sealed class ReflectionScriptPrototypePackageSnapshot
{
    public string PackageDirectory { get; init; } = "";

    public string PrototypeManifestPath { get; init; } = "";

    public ReflectionScriptPrototypePackageManifest PrototypeManifest { get; init; }

    public string GeneratedManifestPath { get; init; } = "";

    public ReflectionScriptPrototypePackageGeneratedManifest GeneratedManifest { get; init; }

    public string GeneratedSourcePath { get; init; } = "";

    public string GeneratedSource { get; init; } = "";

    public string PrototypeHash { get; init; } = "";

    public string PrototypeSnapshotPath { get; init; } = "";

    public string PrototypeSnapshotHash { get; init; } = "";

    public bool PrototypeSnapshotExists { get; init; }

    public string PrototypeSnapshotComputedHash { get; init; } = "";

    public bool PrototypeSnapshotHashMatches { get; init; }

    public string PrototypeSnapshotError { get; init; } = "";

    public ReflectionScriptPrototypePackageLoadedScript[] Scripts { get; init; } = [];

    public ReflectionScriptPrototypePackageLoadIssue[] Issues { get; init; } = [];

    public bool Success => this.Issues.All(issue => issue.Severity != "Error");
}

public sealed class ReflectionScriptPrototypeSnapshotHostLoadResult
{
    public bool Success { get; init; }

    public string Status { get; init; } = "";

    public string Message { get; init; } = "";

    public ReflectionScriptPrototypePackageSnapshot PackageSnapshot { get; init; }

    public DynHost Host { get; init; }
}

public sealed class ReflectionScriptPrototypePackageLoadedScript
{
    public string ExtensionMemberKey { get; init; } = "";

    public string LocalName { get; init; } = "";

    public string Kind { get; init; } = "";

    public string Role { get; init; } = "";

    public string GeneratedMember { get; init; } = "";

    public string ScriptHash { get; init; } = "";

    public string RecSite { get; init; } = "";

    public string ParentRecSite { get; init; } = "";

    public double ChangeRatio { get; init; }

    public string ChangeKind { get; init; } = "";

    public RecSiteHistoryEntry[] RecSiteHistory { get; init; } = [];

    public string ScriptPath { get; init; } = "";

    public string ScriptSource { get; init; } = "";

    public string ScriptMetadataPath { get; init; } = "";

    public string EmLibraryScriptPath { get; init; } = "";

    public ReflectionScriptPrototypePackageScriptMetadata ScriptMetadata { get; init; }

    public string IdentityRoot { get; init; } = "";

    public string IdentityFork { get; init; } = "";

    public bool IdentityIsMainFork { get; init; }

    public bool WasTranslated { get; init; }

    public bool UsesRuntimeFallback { get; init; }
}

public sealed class ReflectionScriptPrototypePackageLoadIssue
{
    public string Severity { get; init; } = "";

    public string Code { get; init; } = "";

    public string Path { get; init; } = "";

    public string Message { get; init; } = "";
}

public sealed class ReflectionScriptPrototypePackageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ReflectionScriptPrototypePackageResult SavePackage(
        DynHost host,
        string rootDirectory,
        ReflectionScriptPrototypePackageOptions options = null)
    {
        if (host is null)
        {
            throw new ArgumentNullException(nameof(host));
        }

        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            throw new ArgumentException("Root directory is required.", nameof(rootDirectory));
        }

        options ??= new ReflectionScriptPrototypePackageOptions();
        string prototypeHash = ComputePrototypeHash(host, options);
        string prototypeHashShort = prototypeHash[..12];
        string defaultClassName = CreateDefaultGeneratedClassName(host, prototypeHashShort);
        string className = string.IsNullOrWhiteSpace(options.ClassName)
            ? defaultClassName
            : options.ClassName.Trim();
        string namespaceName = options.Namespace;
        if (options.GenerationMode == ReflectionScriptCSharpGenerationMode.ExtendCurrentClass)
        {
            className = host.DataType?.Name ?? host.DefType?.Name ?? className;
            namespaceName = host.DataType?.Namespace ?? host.DefType?.Namespace ?? namespaceName;
        }

        string packageName = string.IsNullOrWhiteSpace(options.PackageName)
            ? CreateDefaultPackageName(host, prototypeHashShort)
            : options.PackageName.Trim();
        string packageDirectory = Path.Combine(rootDirectory, SanitizePathSegment(packageName));
        string scriptsDirectory = Path.Combine(packageDirectory, "scripts");
        string generatedDirectory = Path.Combine(packageDirectory, "generated");

        Directory.CreateDirectory(scriptsDirectory);
        Directory.CreateDirectory(generatedDirectory);

        string[] generatedExtensionMemberKeys = ResolveGeneratedExtensionMemberKeys(host, options.ExtensionMemberKeys);
        ReflectionScriptCSharpGenerationOptions generatorOptions = new()
        {
            Namespace = namespaceName,
            ClassName = className,
            GenerationMode = options.GenerationMode,
            ExtensionMemberKeys = generatedExtensionMemberKeys
        };
        ReflectionScriptCSharpGenerationResult generation = new ReflectionScriptCSharpGenerator().Generate(host, generatorOptions);

        string generatedFileName = SanitizePathSegment(className) + ".cs";
        string generatedSourcePath = Path.Combine(generatedDirectory, generatedFileName);
        File.WriteAllText(generatedSourcePath, generation.Source);

        Dictionary<string, ReflectionScriptCSharpGeneratedMember> generatedByKey = generation.Members
            .GroupBy(member => member.ExtensionMemberKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        List<ReflectionScriptPrototypePackageManifestMember> manifestMembers = [];
        List<ReflectionScriptPrototypePackageMember> resultMembers = [];
        foreach (KeyValuePair<string, DynMember> item in GetScriptInventoryMembers(host))
        {
            bool isGenerated = generatedByKey.TryGetValue(item.Key, out ReflectionScriptCSharpGeneratedMember generated);
            string source = GetScriptSource(item.Value);
            string scriptHash = ReflectionScriptFingerprint.GetOrCreate(item.Value).CombinedFingerprintHex;
            RecSiteDynAttribute recSite = item.Value.Attributes?.OfType<RecSiteDynAttribute>().FirstOrDefault();
            RecSiteHistoryEntry[] recSiteHistory = item.Value.Attributes?
                .OfType<RecSiteHistoryDynAttribute>()
                .FirstOrDefault()
                ?.Entries ?? [];
            string scriptFileName = scriptHash + ".rs";
            string scriptMetadataFileName = scriptHash + "." + SanitizePathSegment(item.Key) + ".meta.json";
            string scriptPath = Path.Combine(scriptsDirectory, scriptFileName);
            string scriptMetadataPath = Path.Combine(scriptsDirectory, scriptMetadataFileName);
            string emLibraryScriptPath = "";

            if (!File.Exists(scriptPath))
            {
                File.WriteAllText(scriptPath, source);
            }

            ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(item.Key);
            string role = isGenerated ? "Generated" : "Inventory";
            ReflectionScriptPrototypePackageScriptMetadata scriptMetadata = new()
            {
                ScriptHash = scriptHash,
                RecSite = recSite?.RecSite ?? "",
                ParentRecSite = recSite?.ParentRecSite ?? "",
                ChangeRatio = recSite?.ChangeRatio ?? 0,
                ChangeKind = recSite?.ChangeKind ?? "",
                RecSiteHistory = recSiteHistory,
                ExtensionMemberKey = item.Key,
                LocalName = DynHost.GetExtensionMemberLocalName(item.Key),
                Kind = GetScriptKind(item.Value),
                Signature = ReflectionScriptDynMemberFormatter.FormatSignature(item.Value, type => type.FullName ?? type.Name),
                IdentityRoot = identity.RootName,
                IdentityFork = identity.Minor,
                IdentityIsMainFork = identity.IsMainFork,
                Role = role,
                GeneratedMember = generated?.MemberName ?? "",
                SourceVersion = item.Value.Attributes?.OfType<ReflectionScriptSourceDynAttribute>().FirstOrDefault()?.SourceVersion ?? "",
                SourceLength = source.Length,
                WasTranslated = generated?.WasTranslated ?? false,
                UsesRuntimeFallback = generated?.UsesRuntimeFallback ?? false
            };

            string relativeScriptPath = ToPackageRelativePath(packageDirectory, scriptPath);
            string relativeMetadataPath = ToPackageRelativePath(packageDirectory, scriptMetadataPath);
            if (!string.IsNullOrWhiteSpace(options.EmLibraryRoot))
            {
                ReflectionScriptEmLibraryUpsertResult libraryResult =
                    new ReflectionScriptEmLibraryService().UpsertScript(
                        options.EmLibraryRoot,
                        new ReflectionScriptEmLibraryUpsertRequest
                        {
                            ScriptHash = scriptHash,
                            ScriptSource = source,
                            PrototypeHash = prototypeHash,
                            PackageDirectory = packageDirectory,
                            ExtensionMemberKey = item.Key,
                            LocalName = DynHost.GetExtensionMemberLocalName(item.Key),
                            Kind = GetScriptKind(item.Value),
                            Signature = scriptMetadata.Signature,
                            Role = role
                        });
                emLibraryScriptPath = libraryResult.ScriptPath;
                scriptMetadata.EmLibraryScriptPath = emLibraryScriptPath;
            }

            File.WriteAllText(scriptMetadataPath, JsonSerializer.Serialize(scriptMetadata, JsonOptions));
            manifestMembers.Add(new ReflectionScriptPrototypePackageManifestMember
            {
                ExtensionMemberKey = item.Key,
                LocalName = DynHost.GetExtensionMemberLocalName(item.Key),
                Kind = GetScriptKind(item.Value),
                ScriptHash = scriptHash,
                RecSite = recSite?.RecSite ?? "",
                ParentRecSite = recSite?.ParentRecSite ?? "",
                ChangeRatio = recSite?.ChangeRatio ?? 0,
                ChangeKind = recSite?.ChangeKind ?? "",
                RecSiteHistory = recSiteHistory,
                ScriptPath = relativeScriptPath,
                ScriptMetadataPath = relativeMetadataPath,
                EmLibraryScriptPath = emLibraryScriptPath,
                IdentityRoot = identity.RootName,
                IdentityFork = identity.Minor,
                IdentityIsMainFork = identity.IsMainFork,
                Role = role,
                GeneratedMember = generated?.MemberName ?? "",
                WasTranslated = generated?.WasTranslated ?? false,
                UsesRuntimeFallback = generated?.UsesRuntimeFallback ?? false
            });
            resultMembers.Add(new ReflectionScriptPrototypePackageMember
            {
                ExtensionMemberKey = item.Key,
                LocalName = DynHost.GetExtensionMemberLocalName(item.Key),
                GeneratedMemberName = generated?.MemberName ?? "",
                Role = role,
                Kind = GetScriptKind(item.Value),
                ScriptHash = scriptHash,
                RecSite = recSite?.RecSite ?? "",
                ParentRecSite = recSite?.ParentRecSite ?? "",
                ChangeRatio = recSite?.ChangeRatio ?? 0,
                ChangeKind = recSite?.ChangeKind ?? "",
                RecSiteHistory = recSiteHistory,
                ScriptPath = scriptPath,
                ScriptMetadataPath = scriptMetadataPath,
                EmLibraryScriptPath = emLibraryScriptPath
            });
        }

        string prototypeId = host.HostId.ToString("N");
        string relativeGeneratedSourcePath = ToPackageRelativePath(packageDirectory, generatedSourcePath);
        string snapshotPath = Path.Combine(packageDirectory, "prototype.snapshot.bin");
        string relativeSnapshotPath = "";
        string snapshotHash = "";
        string snapshotError = "";
        try
        {
            global::AutoWin.SerializeExt.SerializeData(snapshotPath, host);
            relativeSnapshotPath = ToPackageRelativePath(packageDirectory, snapshotPath);
            snapshotHash = ComputeFileHash(snapshotPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.Serialization.SerializationException or InvalidOperationException or NotSupportedException)
        {
            snapshotError = ex.Message;
            try
            {
                if (File.Exists(snapshotPath))
                {
                    File.Delete(snapshotPath);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        ReflectionScriptPrototypePackageManifest prototypeManifest = new()
        {
            PrototypeHash = prototypeHash,
            PrototypeId = prototypeId,
            PrototypeHostId = host.HostId.ToString(),
            PrototypeRecSite = host.RecSiteHex,
            PrototypeRecSiteHistory = host.RecSiteHistory?.ToArray() ?? [],
            RootDataType = host.DataType?.FullName ?? host.DefType?.FullName ?? typeof(object).FullName,
            GeneratedNamespace = generatorOptions.Namespace,
            GeneratedClass = className,
            GeneratedSourcePath = relativeGeneratedSourcePath,
            PrototypeSnapshotPath = relativeSnapshotPath,
            PrototypeSnapshotHash = snapshotHash,
            PrototypeSnapshotError = snapshotError,
            GenerationMode = generation.GenerationMode.ToString(),
            BaseType = generation.BaseTypeName,
            InheritsBaseType = generation.InheritsBaseType,
            Members = manifestMembers.ToArray()
        };

        ReflectionScriptPrototypePackageGeneratedManifest generatedManifest = new()
        {
            PrototypeHash = prototypeHash,
            PrototypeId = prototypeId,
            GeneratedNamespace = generatorOptions.Namespace,
            GeneratedClass = className,
            GeneratedSourcePath = relativeGeneratedSourcePath,
            ProtoTypeAttributeHostId = host.HostId.ToString(),
            ProtoTypeAttributeRecSite = host.RecSiteHex,
            GenerationMode = generation.GenerationMode.ToString(),
            BaseType = generation.BaseTypeName,
            InheritsBaseType = generation.InheritsBaseType,
            Issues = generation.Issues.Select(issue => new ReflectionScriptPrototypePackageGenerationIssue
            {
                Code = issue.Code,
                MemberName = issue.MemberName,
                Message = issue.Message
            }).ToArray(),
            Members = manifestMembers
            .Where(member => string.Equals(member.Role, "Generated", StringComparison.Ordinal))
            .Select(member => new ReflectionScriptPrototypePackageGeneratedMember
            {
                ExtensionMemberKey = member.ExtensionMemberKey,
                GeneratedMember = member.GeneratedMember,
                ScriptSourceAttributeHash = member.ScriptHash,
                WasTranslated = member.WasTranslated,
                UsesRuntimeFallback = member.UsesRuntimeFallback
            }).ToArray()
        };

        string prototypeManifestPath = Path.Combine(packageDirectory, "prototype.json");
        string generatedManifestPath = Path.Combine(generatedDirectory, "generated.manifest.json");
        File.WriteAllText(prototypeManifestPath, JsonSerializer.Serialize(prototypeManifest, JsonOptions));
        File.WriteAllText(generatedManifestPath, JsonSerializer.Serialize(generatedManifest, JsonOptions));

        return new ReflectionScriptPrototypePackageResult
        {
            PackageDirectory = packageDirectory,
            PrototypeHash = prototypeHash,
            PrototypeManifestPath = prototypeManifestPath,
            PrototypeSnapshotPath = string.IsNullOrWhiteSpace(relativeSnapshotPath) ? "" : snapshotPath,
            GeneratedSourcePath = generatedSourcePath,
            GeneratedManifestPath = generatedManifestPath,
            Members = resultMembers.ToArray(),
            GenerationMode = generation.GenerationMode,
            InheritsBaseType = generation.InheritsBaseType,
            BaseTypeName = generation.BaseTypeName,
            GenerationIssues = generation.Issues
        };
    }

    public ReflectionScriptPrototypePackageSnapshot LoadPackage(string packageDirectoryOrManifestPath)
    {
        if (string.IsNullOrWhiteSpace(packageDirectoryOrManifestPath))
        {
            throw new ArgumentException("Package directory or manifest path is required.", nameof(packageDirectoryOrManifestPath));
        }

        string prototypeManifestPath = Directory.Exists(packageDirectoryOrManifestPath)
            ? Path.Combine(packageDirectoryOrManifestPath, "prototype.json")
            : packageDirectoryOrManifestPath;
        string packageDirectory = Path.GetDirectoryName(Path.GetFullPath(prototypeManifestPath)) ?? "";
        List<ReflectionScriptPrototypePackageLoadIssue> issues = [];

        ReflectionScriptPrototypePackageManifest prototypeManifest = ReadJsonOrIssue<ReflectionScriptPrototypePackageManifest>(
            prototypeManifestPath,
            issues,
            required: true);
        if (prototypeManifest is null)
        {
            return new ReflectionScriptPrototypePackageSnapshot
            {
                PackageDirectory = packageDirectory,
                PrototypeManifestPath = prototypeManifestPath,
                Issues = issues.ToArray()
            };
        }

        string generatedSourcePath = ResolvePackagePath(packageDirectory, prototypeManifest.GeneratedSourcePath);
        string generatedSource = ReadTextOrIssue(
            generatedSourcePath,
            issues,
            required: true,
            code: "RSPP_GENERATED_SOURCE_MISSING");
        string generatedManifestPath = Path.Combine(Path.GetDirectoryName(generatedSourcePath) ?? packageDirectory, "generated.manifest.json");
        ReflectionScriptPrototypePackageGeneratedManifest generatedManifest = ReadJsonOrIssue<ReflectionScriptPrototypePackageGeneratedManifest>(
            generatedManifestPath,
            issues,
            required: false);

        List<ReflectionScriptPrototypePackageLoadedScript> scripts = [];
        foreach (ReflectionScriptPrototypePackageManifestMember member in prototypeManifest.Members ?? [])
        {
            string scriptPath = ResolvePackagePath(packageDirectory, member.ScriptPath);
            string scriptMetadataPath = ResolvePackagePath(packageDirectory, member.ScriptMetadataPath);
            string scriptSource = ReadTextOrIssue(
                scriptPath,
                issues,
                required: true,
                code: "RSPP_SCRIPT_SOURCE_MISSING");
            ReflectionScriptPrototypePackageScriptMetadata scriptMetadata = ReadJsonOrIssue<ReflectionScriptPrototypePackageScriptMetadata>(
                scriptMetadataPath,
                issues,
                required: true);

            scripts.Add(new ReflectionScriptPrototypePackageLoadedScript
            {
                ExtensionMemberKey = member.ExtensionMemberKey,
                LocalName = member.LocalName,
                Kind = member.Kind,
                Role = member.Role,
                GeneratedMember = member.GeneratedMember,
                ScriptHash = member.ScriptHash,
                RecSite = string.IsNullOrWhiteSpace(member.RecSite) ? scriptMetadata?.RecSite ?? "" : member.RecSite,
                ParentRecSite = string.IsNullOrWhiteSpace(member.ParentRecSite) ? scriptMetadata?.ParentRecSite ?? "" : member.ParentRecSite,
                ChangeRatio = member.ChangeRatio == 0 ? scriptMetadata?.ChangeRatio ?? 0 : member.ChangeRatio,
                ChangeKind = string.IsNullOrWhiteSpace(member.ChangeKind) ? scriptMetadata?.ChangeKind ?? "" : member.ChangeKind,
                RecSiteHistory = member.RecSiteHistory?.Length > 0 ? member.RecSiteHistory : scriptMetadata?.RecSiteHistory ?? [],
                ScriptPath = scriptPath,
                ScriptSource = scriptSource,
                ScriptMetadataPath = scriptMetadataPath,
                EmLibraryScriptPath = member.EmLibraryScriptPath,
                ScriptMetadata = scriptMetadata,
                IdentityRoot = member.IdentityRoot,
                IdentityFork = member.IdentityFork,
                IdentityIsMainFork = member.IdentityIsMainFork,
                WasTranslated = member.WasTranslated,
                UsesRuntimeFallback = member.UsesRuntimeFallback
            });
        }

        string prototypeSnapshotPath = string.IsNullOrWhiteSpace(prototypeManifest.PrototypeSnapshotPath)
            ? ""
            : ResolvePackagePath(packageDirectory, prototypeManifest.PrototypeSnapshotPath);
        bool prototypeSnapshotExists = !string.IsNullOrWhiteSpace(prototypeSnapshotPath) && File.Exists(prototypeSnapshotPath);
        string prototypeSnapshotComputedHash = "";
        bool prototypeSnapshotHashMatches = false;
        if (!string.IsNullOrWhiteSpace(prototypeSnapshotPath))
        {
            if (prototypeSnapshotExists)
            {
                try
                {
                    prototypeSnapshotComputedHash = ComputeFileHash(prototypeSnapshotPath);
                    prototypeSnapshotHashMatches = !string.IsNullOrWhiteSpace(prototypeManifest.PrototypeSnapshotHash)
                        && string.Equals(prototypeManifest.PrototypeSnapshotHash, prototypeSnapshotComputedHash, StringComparison.OrdinalIgnoreCase);
                    if (!prototypeSnapshotHashMatches && !string.IsNullOrWhiteSpace(prototypeManifest.PrototypeSnapshotHash))
                    {
                        AddLoadIssue(
                            issues,
                            "Warning",
                            "RSPP_PROTOTYPE_SNAPSHOT_HASH_MISMATCH",
                            prototypeSnapshotPath,
                            "Prototype snapshot hash does not match prototype.json.");
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AddLoadIssue(issues, "Warning", "RSPP_PROTOTYPE_SNAPSHOT_HASH_ERROR", prototypeSnapshotPath, ex.Message);
                }
            }
            else
            {
                AddLoadIssue(
                    issues,
                    "Warning",
                    "RSPP_PROTOTYPE_SNAPSHOT_MISSING",
                    prototypeSnapshotPath,
                    "Prototype snapshot file was not found.");
            }
        }

        return new ReflectionScriptPrototypePackageSnapshot
        {
            PackageDirectory = packageDirectory,
            PrototypeManifestPath = prototypeManifestPath,
            PrototypeManifest = prototypeManifest,
            GeneratedManifestPath = generatedManifestPath,
            GeneratedManifest = generatedManifest,
            GeneratedSourcePath = generatedSourcePath,
            GeneratedSource = generatedSource,
            PrototypeHash = prototypeManifest.PrototypeHash,
            PrototypeSnapshotPath = prototypeSnapshotPath,
            PrototypeSnapshotHash = prototypeManifest.PrototypeSnapshotHash ?? "",
            PrototypeSnapshotExists = prototypeSnapshotExists,
            PrototypeSnapshotComputedHash = prototypeSnapshotComputedHash,
            PrototypeSnapshotHashMatches = prototypeSnapshotHashMatches,
            PrototypeSnapshotError = prototypeManifest.PrototypeSnapshotError ?? "",
            Scripts = scripts.ToArray(),
            Issues = issues.ToArray()
        };
    }

    public ReflectionScriptPrototypeSnapshotHostLoadResult LoadPrototypeSnapshotHost(string packageDirectoryOrManifestPath)
    {
        ReflectionScriptPrototypePackageSnapshot snapshot = LoadPackage(packageDirectoryOrManifestPath);
        if (string.IsNullOrWhiteSpace(snapshot.PrototypeSnapshotPath))
        {
            return new ReflectionScriptPrototypeSnapshotHostLoadResult
            {
                Status = "MissingSnapshot",
                Message = string.IsNullOrWhiteSpace(snapshot.PrototypeSnapshotError)
                    ? "The prototype package does not include a serialized snapshot."
                    : snapshot.PrototypeSnapshotError,
                PackageSnapshot = snapshot
            };
        }

        if (!snapshot.PrototypeSnapshotExists)
        {
            return new ReflectionScriptPrototypeSnapshotHostLoadResult
            {
                Status = "MissingSnapshotFile",
                Message = "The prototype snapshot file was not found: " + snapshot.PrototypeSnapshotPath,
                PackageSnapshot = snapshot
            };
        }

        try
        {
            object loaded = global::AutoWin.SerializeExt.DeserializeData(snapshot.PrototypeSnapshotPath);
            if (loaded is not DynHost host)
            {
                return new ReflectionScriptPrototypeSnapshotHostLoadResult
                {
                    Status = "InvalidSnapshotType",
                    Message = "The prototype snapshot did not deserialize to a DynHost.",
                    PackageSnapshot = snapshot
                };
            }

            return new ReflectionScriptPrototypeSnapshotHostLoadResult
            {
                Success = true,
                Status = "Loaded",
                Message = "Prototype snapshot host loaded.",
                PackageSnapshot = snapshot,
                Host = host
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.Serialization.SerializationException or InvalidOperationException or NotSupportedException)
        {
            return new ReflectionScriptPrototypeSnapshotHostLoadResult
            {
                Status = "SnapshotReadError",
                Message = ex.Message,
                PackageSnapshot = snapshot
            };
        }
    }

    public string ComputePrototypeHash(DynHost host, ReflectionScriptPrototypePackageOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        options ??= new ReflectionScriptPrototypePackageOptions();
        var identity = new
        {
            RootDataType = host.DataType?.AssemblyQualifiedName ?? host.DefType?.AssemblyQualifiedName ?? typeof(object).AssemblyQualifiedName,
            GenerationMode = options.GenerationMode.ToString(),
            GeneratedExtensionMemberKeys = ResolveGeneratedExtensionMemberKeys(host, options.ExtensionMemberKeys),
            Scripts = GetScriptInventoryMembers(host)
                .Select(item => new
                {
                    Key = item.Key,
                    LocalName = DynHost.GetExtensionMemberLocalName(item.Key),
                    Kind = GetScriptKind(item.Value),
                    Signature = ReflectionScriptDynMemberFormatter.FormatSignature(item.Value, type => type.FullName ?? type.Name),
                    ScriptHash = ReflectionScriptFingerprint.GetOrCreate(item.Value).CombinedFingerprintHex,
                    SourceVersion = item.Value.Attributes?.OfType<ReflectionScriptSourceDynAttribute>().FirstOrDefault()?.SourceVersion ?? "",
                    Dependencies = item.Value.Attributes?
                        .OfType<ReflectionScriptDependencyDynAttribute>()
                        .Select(attribute => attribute.MemberName)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .OrderBy(name => name, StringComparer.Ordinal)
                        .ToArray() ?? [],
                    Documentation = item.Value.Attributes?
                        .OfType<ReflectionScriptDocumentationDynAttribute>()
                        .Select(attribute => new { attribute.Summary, attribute.Usage, attribute.Notes })
                        .FirstOrDefault(),
                    StoredValueHash = item.Value is ReflectionScriptDynProperty { IsStored: true } storedProperty
                        ? ComputeStoredValueHash(storedProperty.Value)
                        : ""
                })
                .OrderBy(item => item.Key, StringComparer.Ordinal)
                .ToArray()
        };

        string json = JsonSerializer.Serialize(identity, JsonOptions);
        return ComputeTextHash(json);
    }

    private static string[] ResolveGeneratedExtensionMemberKeys(DynHost host, string[] selectedKeys)
    {
        if (selectedKeys is not null)
        {
            return selectedKeys
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }

        return GetScriptInventoryMembers(host)
            .Where(item => ReflectionScriptExtensionMemberIdentity.Parse(item.Key).IsMainFork)
            .Select(item => item.Key)
            .ToArray();
    }

    private static IEnumerable<KeyValuePair<string, DynMember>> GetScriptInventoryMembers(DynHost host)
    {
        return host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .Where(item => item.Value is ReflectionScriptDynProperty or ReflectionScriptDynMethod)
            .OrderBy(item => item.Key, StringComparer.Ordinal);
    }

    private static string GetScriptSource(DynMember member)
    {
        return member switch
        {
            ReflectionScriptDynProperty property => property.IsStored ? "" : property.Source,
            ReflectionScriptDynMethod method => method.Source,
            _ => ""
        };
    }

    private static string GetScriptKind(DynMember member)
    {
        return member switch
        {
            ReflectionScriptDynProperty property when property.IsStored => "stored-property",
            ReflectionScriptDynProperty => "property",
            ReflectionScriptDynMethod => "method",
            _ => "member"
        };
    }

    private static string ToPackageRelativePath(string packageDirectory, string path)
    {
        return Path.GetRelativePath(packageDirectory, path).Replace('\\', '/');
    }

    private static string ResolvePackagePath(string packageDirectory, string packagePath)
    {
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            return "";
        }

        return Path.IsPathRooted(packagePath)
            ? packagePath
            : Path.Combine(packageDirectory, packagePath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static T ReadJsonOrIssue<T>(
        string path,
        List<ReflectionScriptPrototypePackageLoadIssue> issues,
        bool required)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            if (required)
            {
                AddLoadIssue(issues, "Error", "RSPP_JSON_MISSING", path, "Required JSON file was not found.");
            }
            else
            {
                AddLoadIssue(issues, "Warning", "RSPP_JSON_MISSING", path, "Optional JSON file was not found.");
            }

            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            AddLoadIssue(issues, required ? "Error" : "Warning", "RSPP_JSON_READ_ERROR", path, ex.Message);
            return default;
        }
    }

    private static string ReadTextOrIssue(
        string path,
        List<ReflectionScriptPrototypePackageLoadIssue> issues,
        bool required,
        string code)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            AddLoadIssue(
                issues,
                required ? "Error" : "Warning",
                code,
                path,
                required ? "Required text file was not found." : "Optional text file was not found.");
            return "";
        }

        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddLoadIssue(issues, required ? "Error" : "Warning", code, path, ex.Message);
            return "";
        }
    }

    private static void AddLoadIssue(
        List<ReflectionScriptPrototypePackageLoadIssue> issues,
        string severity,
        string code,
        string path,
        string message)
    {
        issues.Add(new ReflectionScriptPrototypePackageLoadIssue
        {
            Severity = severity,
            Code = code,
            Path = path ?? "",
            Message = message ?? ""
        });
    }

    private static string CreateDefaultGeneratedClassName(DynHost host, string prototypeHashShort)
    {
        string baseName = host.DataType?.Name ?? host.DefType?.Name ?? "Prototype";
        return SanitizeCSharpIdentifier(baseName, "Prototype") + "__" + prototypeHashShort;
    }

    private static string CreateDefaultPackageName(DynHost host, string prototypeHashShort)
    {
        string baseName = host.DataType?.Name ?? host.DefType?.Name ?? "Prototype";
        return SanitizePathSegment(SanitizeCSharpIdentifier(baseName, "Prototype") + "__" + prototypeHashShort);
    }

    private static string ComputeStoredValueHash(object value)
    {
        if (value is null)
        {
            return "null";
        }

        try
        {
            return ComputeBytesHash(global::AutoWin.SerializeExt.SerializeData(value));
        }
        catch (Exception ex) when (ex is System.Runtime.Serialization.SerializationException or InvalidOperationException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            string text = value.GetType().AssemblyQualifiedName + "|" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            return ComputeTextHash(text);
        }
    }

    private static string ComputeFileHash(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static string ComputeBytesHash(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes ?? [])).ToLowerInvariant();
    }

    private static string ComputeTextHash(string text)
    {
        return ComputeBytesHash(Encoding.UTF8.GetBytes(text ?? ""));
    }

    private static string SanitizeCSharpIdentifier(string value, string fallback)
    {
        string text = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        StringBuilder builder = new();
        foreach (char c in text)
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        if (builder.Length == 0 || (!char.IsLetter(builder[0]) && builder[0] != '_'))
        {
            builder.Insert(0, '_');
        }

        return builder.ToString();
    }

    private static string SanitizePathSegment(string value)
    {
        string text = string.IsNullOrWhiteSpace(value) ? "Prototype" : value.Trim();
        char[] invalid = Path.GetInvalidFileNameChars();
        string sanitized = new(text.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        sanitized = sanitized.Trim('.', ' ');
        return string.IsNullOrWhiteSpace(sanitized) ? "Prototype" : sanitized;
    }
}
