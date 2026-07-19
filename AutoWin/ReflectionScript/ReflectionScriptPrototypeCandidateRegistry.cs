using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeCandidate
{
    public string DisplayName => string.IsNullOrWhiteSpace(this.GeneratedTypeFullName)
        ? this.PackageName
        : this.GeneratedTypeFullName;

    public string PackageName { get; init; } = "";

    public string PackageDirectory { get; init; } = "";

    public string PrototypeManifestPath { get; init; } = "";

    public string CompileManifestPath { get; init; } = "";

    public string PrototypeHash { get; init; } = "";

    public string PrototypeHashShort => string.IsNullOrWhiteSpace(this.PrototypeHash)
        ? ""
        : this.PrototypeHash[..Math.Min(12, this.PrototypeHash.Length)];

    public string PrototypeRecSite { get; init; } = "";

    public string PrototypeRecSiteShort => ReflectionScriptRecSiteDisplay.ShortHex(this.PrototypeRecSite);

    public int PrototypeRecSiteHistoryCount => this.PrototypeRecSiteHistory?.Length ?? 0;

    public string PrototypeLineageText
    {
        get
        {
            string hash = string.IsNullOrWhiteSpace(this.PrototypeHashShort)
                ? "hash: none"
                : "hash: " + this.PrototypeHashShort;
            string recSite = string.IsNullOrWhiteSpace(this.PrototypeRecSiteShort)
                ? "recsite: none"
                : "recsite: " + this.PrototypeRecSiteShort;
            return hash + " | " + recSite + " | history: " + this.PrototypeRecSiteHistoryCount;
        }
    }

    [System.ComponentModel.Browsable(false)]
    public RecSiteHistoryEntry[] PrototypeRecSiteHistory { get; init; } = [];

    [System.ComponentModel.Browsable(false)]
    public string PrototypeRecSiteHistoryText => ReflectionScriptRecSiteDisplay.FormatHistorySummary(this.PrototypeRecSiteHistory);

    public string PrototypeRelation { get; init; } = "";

    public string RootDataType { get; init; } = "";

    public string BaseType { get; init; } = "";

    public string GeneratedTypeFullName { get; init; } = "";

    public string OutputAssemblyPath { get; init; } = "";

    public string GeneratedSourcePath { get; init; } = "";

    public string PrototypeSnapshotPath { get; init; } = "";

    public string PrototypeSnapshotHash { get; init; } = "";

    public string GenerationMode { get; init; } = "";

    public DateTime CompiledAtUtc { get; init; }

    public int MemberCount { get; init; }

    public int RuntimeFallbackCount { get; init; }

    public bool CompileSucceeded { get; init; }

    public bool AssemblyFileExists { get; init; }

    public bool CanPromote { get; init; }

    public string CompatibilityText { get; init; } = "";
}

public sealed class ReflectionScriptPrototypeCandidateLoadResult
{
    public bool Success { get; init; }

    public string ErrorMessage { get; init; } = "";

    public RuntimeAssemblyLoadResult AssemblyLoadResult { get; init; }

    public Type GeneratedType { get; init; }
}

public sealed class ReflectionScriptPrototypeCandidateDeleteResult
{
    public bool Success { get; init; }

    public string Status { get; init; } = "";

    public string Message { get; init; } = "";

    public string PackageDirectory { get; init; } = "";

    public string PrototypeHash { get; init; } = "";
}

public sealed class ReflectionScriptPrototypeCandidateDeleteOptions
{
    public string PrototypeHashPrefix { get; init; } = "";

    public string PrototypeRecSitePrefix { get; init; } = "";

    public DateTime? CompiledBeforeUtc { get; init; }

    public bool KeepNewestForPrototypeHash { get; init; }
}

public sealed class ReflectionScriptPrototypeCandidateRegistry
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public IReadOnlyList<ReflectionScriptPrototypeCandidate> ListCandidates(string packageRoot)
    {
        return ListCandidatesForHost(null, packageRoot);
    }

    public IReadOnlyList<ReflectionScriptPrototypeCandidate> ListCandidatesForHost(DynHost host, string packageRoot)
    {
        if (string.IsNullOrWhiteSpace(packageRoot) || !Directory.Exists(packageRoot))
        {
            return [];
        }

        string currentPrototypeHash = ComputeCurrentPrototypeHash(host);
        HashSet<string> currentRecSiteLineage = GetHostRecSiteLineage(host);
        List<ReflectionScriptPrototypeCandidate> candidates = [];
        foreach (string prototypeManifestPath in Directory.EnumerateFiles(packageRoot, "prototype.json", SearchOption.AllDirectories))
        {
            ReflectionScriptPrototypeCandidate candidate = TryReadCandidate(
                host,
                prototypeManifestPath,
                currentPrototypeHash,
                currentRecSiteLineage);
            if (candidate is not null)
            {
                candidates.Add(candidate);
            }
        }

        return candidates
            .OrderByDescending(candidate => candidate.CanPromote)
            .ThenByDescending(candidate => candidate.CompiledAtUtc)
            .ThenBy(candidate => candidate.RootDataType, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.GeneratedTypeFullName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.PrototypeHash, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public ReflectionScriptPrototypeCandidate ReadCandidateForPackage(DynHost host, string packageDirectoryOrManifestPath)
    {
        if (string.IsNullOrWhiteSpace(packageDirectoryOrManifestPath))
        {
            return null;
        }

        string prototypeManifestPath = Directory.Exists(packageDirectoryOrManifestPath)
            ? Path.Combine(packageDirectoryOrManifestPath, "prototype.json")
            : packageDirectoryOrManifestPath;
        return TryReadCandidate(
            host,
            prototypeManifestPath,
            ComputeCurrentPrototypeHash(host),
            GetHostRecSiteLineage(host));
    }

    public ReflectionScriptPrototypeCandidateLoadResult LoadGeneratedType(ReflectionScriptPrototypeCandidate candidate)
    {
        if (candidate is null)
        {
            return new ReflectionScriptPrototypeCandidateLoadResult
            {
                ErrorMessage = "Prototype candidate is required."
            };
        }

        if (string.IsNullOrWhiteSpace(candidate.OutputAssemblyPath) || !File.Exists(candidate.OutputAssemblyPath))
        {
            return new ReflectionScriptPrototypeCandidateLoadResult
            {
                ErrorMessage = "Compiled assembly file was not found: " + candidate.OutputAssemblyPath
            };
        }

        RuntimeAssemblyLoadResult loadResult = RuntimeAssemblyCatalog.TryLoadAssembly(candidate.OutputAssemblyPath);
        if (!loadResult.Success)
        {
            return new ReflectionScriptPrototypeCandidateLoadResult
            {
                AssemblyLoadResult = loadResult,
                ErrorMessage = loadResult.ErrorMessage
            };
        }

        Type generatedType = loadResult.Assembly.GetType(candidate.GeneratedTypeFullName, throwOnError: false)
            ?? RuntimeAssemblyCatalog.FindType(candidate.GeneratedTypeFullName);
        return generatedType is null
            ? new ReflectionScriptPrototypeCandidateLoadResult
            {
                AssemblyLoadResult = loadResult,
                ErrorMessage = "Generated type was not found in compiled assembly: " + candidate.GeneratedTypeFullName
            }
            : new ReflectionScriptPrototypeCandidateLoadResult
            {
                Success = true,
                AssemblyLoadResult = loadResult,
                GeneratedType = generatedType
        };
    }

    public ReflectionScriptPrototypeCandidateDeleteResult DeleteCandidatePackage(
        ReflectionScriptPrototypeCandidate candidate,
        string packageRoot,
        ReflectionScriptPrototypeCandidateDeleteOptions options = null)
    {
        if (candidate is null)
        {
            return DeleteFailure("RSPC_DELETE_CANDIDATE_REQUIRED", "Prototype candidate is required.", "", "");
        }

        string packageDirectory = Path.GetFullPath(candidate.PackageDirectory ?? "");
        string root = Path.GetFullPath(string.IsNullOrWhiteSpace(packageRoot) ? "." : packageRoot);
        if (!Directory.Exists(root))
        {
            return DeleteFailure("RSPC_DELETE_ROOT_MISSING", "Prototype package root was not found: " + root, packageDirectory, candidate.PrototypeHash);
        }

        if (!Directory.Exists(packageDirectory))
        {
            return DeleteFailure("RSPC_DELETE_PACKAGE_MISSING", "Prototype candidate package was not found: " + packageDirectory, packageDirectory, candidate.PrototypeHash);
        }

        string relativePath = Path.GetRelativePath(root, packageDirectory);
        if (string.IsNullOrWhiteSpace(relativePath)
            || relativePath == "."
            || relativePath.StartsWith("..", StringComparison.Ordinal)
            || Path.IsPathRooted(relativePath))
        {
            return DeleteFailure(
                "RSPC_DELETE_PACKAGE_OUTSIDE_ROOT",
                "Prototype candidate package is not inside the selected package root.",
                packageDirectory,
                candidate.PrototypeHash);
        }

        if (!CanDeleteCandidate(candidate, options, out string filterMessage))
        {
            return DeleteFailure(
                "RSPC_DELETE_FILTERED",
                filterMessage,
                packageDirectory,
                candidate.PrototypeHash);
        }

        string prototypeManifestPath = Path.Combine(packageDirectory, "prototype.json");
        string compileManifestPath = Path.Combine(packageDirectory, "compiled", "compile.manifest.json");
        if (!File.Exists(prototypeManifestPath) || !File.Exists(compileManifestPath))
        {
            return DeleteFailure(
                "RSPC_DELETE_NOT_COMPILED_PACKAGE",
                "Refusing to delete a folder that is not a compiled prototype package.",
                packageDirectory,
                candidate.PrototypeHash);
        }

        try
        {
            Directory.Delete(packageDirectory, recursive: true);
            return new ReflectionScriptPrototypeCandidateDeleteResult
            {
                Success = true,
                Status = "Deleted",
                Message = "Prototype candidate package deleted.",
                PackageDirectory = packageDirectory,
                PrototypeHash = candidate.PrototypeHash ?? ""
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return DeleteFailure("RSPC_DELETE_FAILED", ex.Message, packageDirectory, candidate.PrototypeHash);
        }
    }

    public ReflectionScriptPrototypeCandidate[] FilterDeleteCandidates(
        IEnumerable<ReflectionScriptPrototypeCandidate> candidates,
        ReflectionScriptPrototypeCandidateDeleteOptions options)
    {
        IEnumerable<ReflectionScriptPrototypeCandidate> query = candidates ?? [];
        options ??= new ReflectionScriptPrototypeCandidateDeleteOptions();
        if (!string.IsNullOrWhiteSpace(options.PrototypeHashPrefix))
        {
            string prefix = options.PrototypeHashPrefix.Trim();
            query = query.Where(candidate => (candidate.PrototypeHash ?? "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(options.PrototypeRecSitePrefix))
        {
            string prefix = options.PrototypeRecSitePrefix.Trim();
            query = query.Where(candidate => (candidate.PrototypeRecSite ?? "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }

        if (options.KeepNewestForPrototypeHash)
        {
            query = query
                .GroupBy(candidate => candidate.PrototypeHash ?? "", StringComparer.OrdinalIgnoreCase)
                .SelectMany(group =>
                {
                    ReflectionScriptPrototypeCandidate newest = group
                        .OrderByDescending(candidate => candidate.CompiledAtUtc)
                        .FirstOrDefault();
                    return group.Where(candidate => !ReferenceEquals(candidate, newest));
                });
        }

        if (options.CompiledBeforeUtc.HasValue)
        {
            DateTime threshold = options.CompiledBeforeUtc.Value;
            query = query.Where(candidate => candidate.CompiledAtUtc < threshold);
        }

        return query.ToArray();
    }

    private static ReflectionScriptPrototypeCandidate TryReadCandidate(
        DynHost host,
        string prototypeManifestPath,
        string currentPrototypeHash,
        HashSet<string> currentRecSiteLineage)
    {
        try
        {
            ReflectionScriptPrototypePackageManifest prototypeManifest =
                JsonSerializer.Deserialize<ReflectionScriptPrototypePackageManifest>(File.ReadAllText(prototypeManifestPath), JsonOptions);
            if (prototypeManifest is null)
            {
                return null;
            }

            string packageDirectory = Path.GetDirectoryName(Path.GetFullPath(prototypeManifestPath)) ?? "";
            string compileManifestPath = Path.Combine(packageDirectory, "compiled", "compile.manifest.json");
            if (!File.Exists(compileManifestPath))
            {
                return null;
            }

            ReflectionScriptPrototypeCompileManifest compileManifest =
                JsonSerializer.Deserialize<ReflectionScriptPrototypeCompileManifest>(File.ReadAllText(compileManifestPath), JsonOptions);
            if (compileManifest is null)
            {
                return null;
            }

            string assemblyPath = ResolvePackagePath(packageDirectory, compileManifest.OutputAssemblyPath);
            bool assemblyExists = File.Exists(assemblyPath);
            bool canPromote = IsCompatibleWithHost(host, prototypeManifest, compileManifest, assemblyExists, out string compatibilityText);
            string prototypeHash = string.IsNullOrWhiteSpace(prototypeManifest.PrototypeHash)
                ? compileManifest.PrototypeHash ?? ""
                : prototypeManifest.PrototypeHash;
            string prototypeRecSite = prototypeManifest.PrototypeRecSite ?? "";
            return new ReflectionScriptPrototypeCandidate
            {
                PackageName = Path.GetFileName(packageDirectory),
                PackageDirectory = packageDirectory,
                PrototypeManifestPath = prototypeManifestPath,
                CompileManifestPath = compileManifestPath,
                PrototypeHash = prototypeHash,
                PrototypeRecSite = prototypeRecSite,
                PrototypeRecSiteHistory = prototypeManifest.PrototypeRecSiteHistory ?? [],
                PrototypeRelation = ClassifyPrototypeRelation(
                    host,
                    currentPrototypeHash,
                    currentRecSiteLineage,
                    prototypeHash,
                    prototypeRecSite,
                    prototypeManifest.PrototypeRecSiteHistory),
                RootDataType = prototypeManifest.RootDataType ?? "",
                BaseType = prototypeManifest.BaseType ?? "",
                GeneratedTypeFullName = compileManifest.GeneratedTypeFullName ?? "",
                OutputAssemblyPath = assemblyPath,
                GeneratedSourcePath = ResolvePackagePath(packageDirectory, prototypeManifest.GeneratedSourcePath),
                PrototypeSnapshotPath = ResolvePackagePath(packageDirectory, prototypeManifest.PrototypeSnapshotPath),
                PrototypeSnapshotHash = prototypeManifest.PrototypeSnapshotHash ?? "",
                GenerationMode = prototypeManifest.GenerationMode ?? "",
                CompiledAtUtc = File.GetLastWriteTimeUtc(compileManifestPath),
                MemberCount = prototypeManifest.Members?.Length ?? 0,
                RuntimeFallbackCount = prototypeManifest.Members?.Count(member => member.UsesRuntimeFallback) ?? 0,
                CompileSucceeded = compileManifest.CompileSucceeded,
                AssemblyFileExists = assemblyExists,
                CanPromote = canPromote,
                CompatibilityText = compatibilityText
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    private static string ComputeCurrentPrototypeHash(DynHost host)
    {
        if (host is null)
        {
            return "";
        }

        try
        {
            return new ReflectionScriptPrototypePackageService().ComputePrototypeHash(
                host,
                new ReflectionScriptPrototypePackageOptions
                {
                    GenerationMode = ReflectionScriptCSharpGenerationMode.InheritedClass
                });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return "";
        }
    }

    private static HashSet<string> GetHostRecSiteLineage(DynHost host)
    {
        HashSet<string> lineage = new(StringComparer.OrdinalIgnoreCase);
        if (host is null)
        {
            return lineage;
        }

        if (!string.IsNullOrWhiteSpace(host.RecSiteHex))
        {
            lineage.Add(host.RecSiteHex);
        }

        foreach (RecSiteHistoryEntry entry in host.RecSiteHistory ?? [])
        {
            if (!string.IsNullOrWhiteSpace(entry.RecSite))
            {
                lineage.Add(entry.RecSite);
            }
        }

        return lineage;
    }

    private static string ClassifyPrototypeRelation(
        DynHost host,
        string currentPrototypeHash,
        HashSet<string> currentRecSiteLineage,
        string prototypeHash,
        string prototypeRecSite,
        RecSiteHistoryEntry[] prototypeHistory)
    {
        if (host is null)
        {
            return "not checked";
        }

        if (!string.IsNullOrWhiteSpace(currentPrototypeHash)
            && string.Equals(currentPrototypeHash, prototypeHash, StringComparison.OrdinalIgnoreCase))
        {
            return "same hash";
        }

        if (!string.IsNullOrWhiteSpace(host.RecSiteHex)
            && string.Equals(host.RecSiteHex, prototypeRecSite, StringComparison.OrdinalIgnoreCase))
        {
            return "same lineage";
        }

        if (currentRecSiteLineage is { Count: > 0 })
        {
            foreach (RecSiteHistoryEntry entry in prototypeHistory ?? [])
            {
                if (!string.IsNullOrWhiteSpace(entry.RecSite)
                    && currentRecSiteLineage.Contains(entry.RecSite))
                {
                    return "related lineage";
                }
            }

            if (!string.IsNullOrWhiteSpace(prototypeRecSite)
                && currentRecSiteLineage.Contains(prototypeRecSite))
            {
                return "related lineage";
            }
        }

        return "unrelated";
    }

    private static bool IsCompatibleWithHost(
        DynHost host,
        ReflectionScriptPrototypePackageManifest prototypeManifest,
        ReflectionScriptPrototypeCompileManifest compileManifest,
        bool assemblyExists,
        out string compatibilityText)
    {
        if (!assemblyExists)
        {
            compatibilityText = "compiled assembly missing";
            return false;
        }

        if (compileManifest?.CompileSucceeded != true)
        {
            compatibilityText = "compile did not succeed";
            return false;
        }

        if (host is null)
        {
            compatibilityText = "not checked";
            return true;
        }

        Type hostType = host.DefType;
        if (hostType is null || hostType == typeof(object))
        {
            compatibilityText = "root/object host";
            return true;
        }

        Type rootType = RuntimeAssemblyCatalog.FindType(prototypeManifest.RootDataType)
            ?? RuntimeAssemblyCatalog.FindType(prototypeManifest.BaseType);
        if (rootType is null)
        {
            compatibilityText = "prototype base type not loaded";
            return false;
        }

        if (!hostType.IsAssignableFrom(rootType) && !rootType.IsAssignableFrom(hostType))
        {
            compatibilityText = "different base type";
            return false;
        }

        compatibilityText = "compatible";
        return true;
    }

    private static bool CanDeleteCandidate(
        ReflectionScriptPrototypeCandidate candidate,
        ReflectionScriptPrototypeCandidateDeleteOptions options,
        out string message)
    {
        message = "";
        options ??= new ReflectionScriptPrototypeCandidateDeleteOptions();
        if (!string.IsNullOrWhiteSpace(options.PrototypeHashPrefix)
            && !(candidate.PrototypeHash ?? "").StartsWith(options.PrototypeHashPrefix.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            message = "Prototype hash does not match prune filter: " + options.PrototypeHashPrefix.Trim();
            return false;
        }

        if (options.CompiledBeforeUtc.HasValue
            && candidate.CompiledAtUtc >= options.CompiledBeforeUtc.Value)
        {
            message = "Candidate is newer than the prune age filter.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(options.PrototypeRecSitePrefix)
            && !(candidate.PrototypeRecSite ?? "").StartsWith(options.PrototypeRecSitePrefix.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            message = "Prototype recsite does not match prune filter: " + options.PrototypeRecSitePrefix.Trim();
            return false;
        }

        return true;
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

    private static ReflectionScriptPrototypeCandidateDeleteResult DeleteFailure(
        string status,
        string message,
        string packageDirectory,
        string prototypeHash)
    {
        return new ReflectionScriptPrototypeCandidateDeleteResult
        {
            Status = status ?? "",
            Message = message ?? "",
            PackageDirectory = packageDirectory ?? "",
            PrototypeHash = prototypeHash ?? ""
        };
    }
}
