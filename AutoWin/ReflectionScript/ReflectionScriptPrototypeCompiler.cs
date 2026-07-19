using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeCompileOptions
{
    public ReflectionScriptGeneratedSourceCompileOptions CompileOptions { get; set; }

    public bool LoadCompiledAssembly { get; set; } = true;

    public bool WriteCompileManifest { get; set; } = true;
}

public sealed class ReflectionScriptPrototypeCompileResult
{
    public bool Success { get; init; }

    public string Status { get; init; } = "";

    public string Message { get; init; } = "";

    public ReflectionScriptPrototypePackageSnapshot PackageSnapshot { get; init; }

    public ReflectionScriptGeneratedSourceCompileResult CompileResult { get; init; }

    public RuntimeAssemblyLoadResult AssemblyLoadResult { get; init; }

    public Assembly Assembly { get; init; }

    public Type GeneratedType { get; init; }

    public string GeneratedTypeFullName { get; init; } = "";

    public string CompileManifestPath { get; init; } = "";

    public ReflectionScriptPrototypeCompileDiagnostic[] Diagnostics { get; init; } = [];
}

public sealed class ReflectionScriptPrototypeCompileDiagnostic
{
    public string Severity { get; init; } = "";

    public string Code { get; init; } = "";

    public string Message { get; init; } = "";

    public string GeneratedSourcePath { get; init; } = "";

    public int GeneratedLine { get; init; }

    public int GeneratedColumn { get; init; }

    public string ExtensionMemberKey { get; init; } = "";

    public string GeneratedMember { get; init; } = "";

    public string ScriptHash { get; init; } = "";

    public string ScriptPath { get; init; } = "";

    public string ScriptMetadataPath { get; init; } = "";

    public string ScriptSource { get; init; } = "";

    public string RawText { get; init; } = "";
}

public sealed class ReflectionScriptPrototypeCompileManifest
{
    public string SchemaVersion { get; set; } = "autowin.prototype-compile.v1";

    public string PackageDirectory { get; set; } = "";

    public string PrototypeManifestPath { get; set; } = "";

    public string PrototypeId { get; set; } = "";

    public string PrototypeHash { get; set; } = "";

    public string GeneratedTypeFullName { get; set; } = "";

    public string GeneratedSourcePath { get; set; } = "";

    public string GeneratedSourceHash { get; set; } = "";

    public string ProjectPath { get; set; } = "";

    public string OutputAssemblyPath { get; set; } = "";

    public bool CompileSucceeded { get; set; }

    public int CompileExitCode { get; set; }

    public bool AssemblyLoaded { get; set; }

    public string AssemblyLoadError { get; set; } = "";
}

public sealed class ReflectionScriptPrototypeCompiler
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ReflectionScriptPrototypeCompileResult CompilePackage(
        string packageDirectoryOrManifestPath,
        ReflectionScriptPrototypeCompileOptions options = null)
    {
        options ??= new ReflectionScriptPrototypeCompileOptions();
        ReflectionScriptPrototypePackageSnapshot snapshot =
            new ReflectionScriptPrototypePackageService().LoadPackage(packageDirectoryOrManifestPath);
        if (!snapshot.Success)
        {
            return new ReflectionScriptPrototypeCompileResult
            {
                Success = false,
                Status = "RS_PROTOTYPE_PACKAGE_INVALID",
                Message = string.Join(Environment.NewLine, snapshot.Issues.Select(issue => issue.Code + ": " + issue.Message)),
                PackageSnapshot = snapshot
            };
        }

        if (snapshot.PrototypeManifest is null || snapshot.GeneratedManifest is null)
        {
            return new ReflectionScriptPrototypeCompileResult
            {
                Success = false,
                Status = "RS_PROTOTYPE_MANIFEST_MISSING",
                Message = "Prototype package manifests could not be loaded.",
                PackageSnapshot = snapshot
            };
        }

        if (string.IsNullOrWhiteSpace(snapshot.GeneratedSourcePath) || !File.Exists(snapshot.GeneratedSourcePath))
        {
            return new ReflectionScriptPrototypeCompileResult
            {
                Success = false,
                Status = "RS_PROTOTYPE_SOURCE_MISSING",
                Message = "Generated source file was not found.",
                PackageSnapshot = snapshot
            };
        }

        string generatedTypeFullName = CreateGeneratedTypeFullName(snapshot.GeneratedManifest);
        ReflectionScriptGeneratedSourceCompileOptions compileOptions = CreateCompileOptions(snapshot, options.CompileOptions);
        ReflectionScriptGeneratedSourceCompileResult compileResult =
            new ReflectionScriptGeneratedSourceCompileVerifier().VerifySourceFile(snapshot.GeneratedSourcePath, compileOptions);
        ReflectionScriptPrototypeCompileDiagnostic[] diagnostics = MapDiagnostics(snapshot, compileResult);
        if (!compileResult.Success)
        {
            string compileManifestPath = options.WriteCompileManifest
                ? WriteCompileManifest(snapshot, compileResult, generatedTypeFullName, null)
                : "";
            return new ReflectionScriptPrototypeCompileResult
            {
                Success = false,
                Status = compileResult.TimedOut ? "RS_PROTOTYPE_COMPILE_TIMEOUT" : "RS_PROTOTYPE_COMPILE_FAILED",
                Message = compileResult.Output + Environment.NewLine + compileResult.ErrorOutput,
                PackageSnapshot = snapshot,
                CompileResult = compileResult,
                Diagnostics = diagnostics,
                GeneratedTypeFullName = generatedTypeFullName,
                CompileManifestPath = compileManifestPath
            };
        }

        RuntimeAssemblyLoadResult loadResult = null;
        Assembly assembly = null;
        Type generatedType = null;
        if (options.LoadCompiledAssembly)
        {
            loadResult = RuntimeAssemblyCatalog.TryLoadAssembly(compileResult.OutputAssemblyPath);
            if (!loadResult.Success)
            {
                string compileManifestPath = options.WriteCompileManifest
                    ? WriteCompileManifest(snapshot, compileResult, generatedTypeFullName, loadResult)
                    : "";
                return new ReflectionScriptPrototypeCompileResult
                {
                    Success = false,
                    Status = "RS_PROTOTYPE_ASSEMBLY_LOAD_FAILED",
                    Message = loadResult.ErrorMessage,
                    PackageSnapshot = snapshot,
                    CompileResult = compileResult,
                    Diagnostics = diagnostics,
                    AssemblyLoadResult = loadResult,
                    GeneratedTypeFullName = generatedTypeFullName,
                    CompileManifestPath = compileManifestPath
                };
            }

            assembly = loadResult.Assembly;
            generatedType = assembly.GetType(generatedTypeFullName, throwOnError: false)
                ?? RuntimeAssemblyCatalog.FindType(generatedTypeFullName);
            if (generatedType is null)
            {
                string compileManifestPath = options.WriteCompileManifest
                    ? WriteCompileManifest(snapshot, compileResult, generatedTypeFullName, loadResult)
                    : "";
                return new ReflectionScriptPrototypeCompileResult
                {
                    Success = false,
                    Status = "RS_PROTOTYPE_GENERATED_TYPE_MISSING",
                    Message = "Compiled assembly did not contain generated type: " + generatedTypeFullName,
                    PackageSnapshot = snapshot,
                    CompileResult = compileResult,
                    Diagnostics = diagnostics,
                    AssemblyLoadResult = loadResult,
                    Assembly = assembly,
                    GeneratedTypeFullName = generatedTypeFullName,
                    CompileManifestPath = compileManifestPath
                };
            }
        }

        string manifestPath = options.WriteCompileManifest
            ? WriteCompileManifest(snapshot, compileResult, generatedTypeFullName, loadResult)
            : "";
        return new ReflectionScriptPrototypeCompileResult
        {
            Success = true,
            Status = "Compiled",
            Message = options.LoadCompiledAssembly
                ? "Compiled and loaded generated prototype type: " + generatedTypeFullName
                : "Compiled generated prototype type: " + generatedTypeFullName,
            PackageSnapshot = snapshot,
            CompileResult = compileResult,
            Diagnostics = diagnostics,
            AssemblyLoadResult = loadResult,
            Assembly = assembly,
            GeneratedType = generatedType,
            GeneratedTypeFullName = generatedTypeFullName,
            CompileManifestPath = manifestPath
        };
    }

    private static ReflectionScriptGeneratedSourceCompileOptions CreateCompileOptions(
        ReflectionScriptPrototypePackageSnapshot snapshot,
        ReflectionScriptGeneratedSourceCompileOptions requested)
    {
        requested ??= new ReflectionScriptGeneratedSourceCompileOptions();
        string sourceHash = CreateSourceHash(snapshot.GeneratedSource);
        string identityHash = string.IsNullOrWhiteSpace(snapshot.PrototypeHash)
            ? sourceHash
            : snapshot.PrototypeHash;
        string projectName = string.IsNullOrWhiteSpace(requested.ProjectName)
            || string.Equals(requested.ProjectName, "AutoWin.GeneratedCompileCheck", StringComparison.Ordinal)
                ? "AutoWin.Generated." + SanitizeFileName(snapshot.GeneratedManifest.GeneratedClass) + "." + identityHash[..16]
                : requested.ProjectName;

        string outputDirectory = string.IsNullOrWhiteSpace(requested.OutputDirectory)
            ? Path.Combine(snapshot.PackageDirectory, "compiled", identityHash[..16])
            : requested.OutputDirectory;

        HashSet<string> referencePaths = new(StringComparer.OrdinalIgnoreCase);
        foreach (string referencePath in requested.ReferencePaths ?? [])
        {
            AddReference(referencePaths, referencePath);
        }

        AddReference(referencePaths, typeof(ReflectionScriptRuntime).Assembly.Location);
        if (RuntimeAssemblyCatalog.FindType(snapshot.PrototypeManifest.RootDataType) is Type rootType)
        {
            AddReference(referencePaths, rootType.Assembly.Location);
        }

        return new ReflectionScriptGeneratedSourceCompileOptions
        {
            DotnetPath = requested.DotnetPath,
            TargetFramework = requested.TargetFramework,
            ProjectName = projectName,
            Configuration = string.IsNullOrWhiteSpace(requested.Configuration) ? "Release" : requested.Configuration,
            TemporaryRootDirectory = requested.TemporaryRootDirectory,
            OutputDirectory = outputDirectory,
            ReferencePaths = referencePaths.ToArray(),
            ProjectReferencePaths = requested.ProjectReferencePaths ?? [],
            AdditionalSourcePaths = requested.AdditionalSourcePaths ?? [],
            KeepTemporaryDirectory = requested.KeepTemporaryDirectory,
            TimeoutMilliseconds = requested.TimeoutMilliseconds
        };
    }

    private static string WriteCompileManifest(
        ReflectionScriptPrototypePackageSnapshot snapshot,
        ReflectionScriptGeneratedSourceCompileResult compileResult,
        string generatedTypeFullName,
        RuntimeAssemblyLoadResult loadResult)
    {
        string compiledRoot = Path.Combine(snapshot.PackageDirectory, "compiled");
        Directory.CreateDirectory(compiledRoot);
        string manifestPath = Path.Combine(compiledRoot, "compile.manifest.json");
        ReflectionScriptPrototypeCompileManifest manifest = new()
        {
            PackageDirectory = snapshot.PackageDirectory,
            PrototypeManifestPath = snapshot.PrototypeManifestPath,
            PrototypeId = snapshot.PrototypeManifest?.PrototypeId ?? "",
            PrototypeHash = snapshot.PrototypeHash,
            GeneratedTypeFullName = generatedTypeFullName,
            GeneratedSourcePath = snapshot.GeneratedSourcePath,
            GeneratedSourceHash = CreateSourceHash(snapshot.GeneratedSource),
            ProjectPath = compileResult?.ProjectPath ?? "",
            OutputAssemblyPath = compileResult?.OutputAssemblyPath ?? "",
            CompileSucceeded = compileResult?.Success == true,
            CompileExitCode = compileResult?.ExitCode ?? -1,
            AssemblyLoaded = loadResult?.Success == true,
            AssemblyLoadError = loadResult?.ErrorMessage ?? ""
        };
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions));
        return manifestPath;
    }

    private static ReflectionScriptPrototypeCompileDiagnostic[] MapDiagnostics(
        ReflectionScriptPrototypePackageSnapshot snapshot,
        ReflectionScriptGeneratedSourceCompileResult compileResult)
    {
        if (compileResult?.Diagnostics is null || compileResult.Diagnostics.Length == 0)
        {
            return [];
        }

        GeneratedMemberLineMap[] map = BuildGeneratedMemberLineMap(snapshot);
        return compileResult.Diagnostics.Select(diagnostic =>
        {
            GeneratedMemberLineMap mapped = map
                .Where(item => item.Line <= diagnostic.Line)
                .OrderByDescending(item => item.Line)
                .FirstOrDefault();
            ReflectionScriptPrototypePackageLoadedScript script = mapped is null
                ? null
                : (snapshot.Scripts ?? []).FirstOrDefault(item =>
                    string.Equals(item.ScriptHash, mapped.ScriptHash, StringComparison.OrdinalIgnoreCase)
                    && (string.IsNullOrWhiteSpace(mapped.GeneratedMember)
                        || string.Equals(item.GeneratedMember, mapped.GeneratedMember, StringComparison.Ordinal)));

            return new ReflectionScriptPrototypeCompileDiagnostic
            {
                Severity = diagnostic.Severity,
                Code = diagnostic.Code,
                Message = diagnostic.Message,
                GeneratedSourcePath = string.IsNullOrWhiteSpace(diagnostic.FilePath)
                    ? snapshot.GeneratedSourcePath
                    : diagnostic.FilePath,
                GeneratedLine = diagnostic.Line,
                GeneratedColumn = diagnostic.Column,
                ExtensionMemberKey = script?.ExtensionMemberKey ?? "",
                GeneratedMember = script?.GeneratedMember ?? mapped?.GeneratedMember ?? "",
                ScriptHash = script?.ScriptHash ?? mapped?.ScriptHash ?? "",
                ScriptPath = script?.ScriptPath ?? "",
                ScriptMetadataPath = script?.ScriptMetadataPath ?? "",
                ScriptSource = script?.ScriptSource ?? "",
                RawText = diagnostic.RawText
            };
        }).ToArray();
    }

    private static GeneratedMemberLineMap[] BuildGeneratedMemberLineMap(ReflectionScriptPrototypePackageSnapshot snapshot)
    {
        if (string.IsNullOrEmpty(snapshot?.GeneratedSource))
        {
            return [];
        }

        string[] lines = snapshot.GeneratedSource.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        List<GeneratedMemberLineMap> maps = [];
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int marker = line.IndexOf("ScriptSourceDyn(", StringComparison.Ordinal);
            if (marker < 0)
            {
                continue;
            }

            string hash = ExtractQuotedValue(line);
            if (string.IsNullOrWhiteSpace(hash))
            {
                continue;
            }

            string generatedMember = (snapshot.Scripts ?? [])
                .FirstOrDefault(script => string.Equals(script.ScriptHash, hash, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(script.GeneratedMember))
                ?.GeneratedMember ?? "";
            maps.Add(new GeneratedMemberLineMap
            {
                Line = i + 1,
                ScriptHash = hash,
                GeneratedMember = generatedMember
            });
        }

        return maps.ToArray();
    }

    private static string ExtractQuotedValue(string line)
    {
        int first = line.IndexOf('"');
        if (first < 0)
        {
            return "";
        }

        int second = line.IndexOf('"', first + 1);
        return second > first ? line[(first + 1)..second] : "";
    }

    private static string CreateGeneratedTypeFullName(ReflectionScriptPrototypePackageGeneratedManifest manifest)
    {
        string className = manifest?.GeneratedClass ?? "";
        string ns = manifest?.GeneratedNamespace ?? "";
        return string.IsNullOrWhiteSpace(ns) ? className : ns + "." + className;
    }

    private static string CreateSourceHash(string source)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(source ?? ""));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static void AddReference(HashSet<string> referencePaths, string referencePath)
    {
        if (!string.IsNullOrWhiteSpace(referencePath) && File.Exists(referencePath))
        {
            referencePaths.Add(Path.GetFullPath(referencePath));
        }
    }

    private static string SanitizeFileName(string value)
    {
        string text = string.IsNullOrWhiteSpace(value) ? "Prototype" : value.Trim();
        char[] invalid = Path.GetInvalidFileNameChars();
        string sanitized = new(text.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "Prototype" : sanitized;
    }

    private sealed class GeneratedMemberLineMap
    {
        public int Line { get; init; }

        public string ScriptHash { get; init; } = "";

        public string GeneratedMember { get; init; } = "";
    }
}
