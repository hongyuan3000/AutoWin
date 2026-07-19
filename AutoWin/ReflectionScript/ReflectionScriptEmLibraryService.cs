using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptEmLibraryUpsertRequest
{
    public string ScriptHash { get; init; } = "";

    public string ScriptSource { get; init; } = "";

    public string PrototypeHash { get; init; } = "";

    public string PackageDirectory { get; init; } = "";

    public string ExtensionMemberKey { get; init; } = "";

    public string LocalName { get; init; } = "";

    public string Kind { get; init; } = "";

    public string Signature { get; init; } = "";

    public string Role { get; init; } = "";
}

public sealed class ReflectionScriptEmLibraryUpsertResult
{
    public string LibraryRoot { get; init; } = "";

    public string ScriptHash { get; init; } = "";

    public string ScriptPath { get; init; } = "";

    public string IndexPath { get; init; } = "";
}

public sealed class ReflectionScriptEmLibraryIndex
{
    public string SchemaVersion { get; set; } = "autowin.em-library.v1";

    public ReflectionScriptEmLibraryEntry[] Entries { get; set; } = [];
}

public sealed class ReflectionScriptEmLibraryEntry
{
    public string ScriptHash { get; set; } = "";

    public string ScriptPath { get; set; } = "";

    public int SourceLength { get; set; }

    public DateTime FirstSeenUtc { get; set; }

    public DateTime LastSeenUtc { get; set; }

    public ReflectionScriptEmLibraryReference[] References { get; set; } = [];
}

public sealed class ReflectionScriptEmLibraryReference
{
    public string PrototypeHash { get; set; } = "";

    public string PackageDirectory { get; set; } = "";

    public string ExtensionMemberKey { get; set; } = "";

    public string LocalName { get; set; } = "";

    public string Kind { get; set; } = "";

    public string Signature { get; set; } = "";

    public string Role { get; set; } = "";
}

public sealed class ReflectionScriptEmLibraryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ReflectionScriptEmLibraryUpsertResult UpsertScript(
        string libraryRoot,
        ReflectionScriptEmLibraryUpsertRequest request)
    {
        if (string.IsNullOrWhiteSpace(libraryRoot))
        {
            throw new ArgumentException("EM library root is required.", nameof(libraryRoot));
        }

        if (string.IsNullOrWhiteSpace(request?.ScriptHash))
        {
            throw new ArgumentException("Script hash is required.", nameof(request));
        }

        string normalizedHash = request.ScriptHash.Trim().ToUpperInvariant();
        string root = Path.GetFullPath(libraryRoot);
        string bucket = normalizedHash[..Math.Min(2, normalizedHash.Length)].ToLowerInvariant();
        string scriptDirectory = Path.Combine(root, "scripts", bucket);
        Directory.CreateDirectory(scriptDirectory);
        string scriptPath = Path.Combine(scriptDirectory, normalizedHash + ".rs");
        if (!File.Exists(scriptPath))
        {
            File.WriteAllText(scriptPath, request.ScriptSource ?? "");
        }

        string indexPath = Path.Combine(root, "index.json");
        ReflectionScriptEmLibraryIndex index = LoadIndexFile(indexPath);
        List<ReflectionScriptEmLibraryEntry> entries = index.Entries?.ToList() ?? [];
        ReflectionScriptEmLibraryEntry entry = entries.FirstOrDefault(item =>
            string.Equals(item.ScriptHash, normalizedHash, StringComparison.OrdinalIgnoreCase));
        DateTime now = DateTime.UtcNow;
        if (entry is null)
        {
            entry = new ReflectionScriptEmLibraryEntry
            {
                ScriptHash = normalizedHash,
                ScriptPath = ToLibraryRelativePath(root, scriptPath),
                SourceLength = (request.ScriptSource ?? "").Length,
                FirstSeenUtc = now
            };
            entries.Add(entry);
        }

        entry.LastSeenUtc = now;
        List<ReflectionScriptEmLibraryReference> references = entry.References?.ToList() ?? [];
        if (!references.Any(item =>
            string.Equals(item.PrototypeHash, request.PrototypeHash, StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.PackageDirectory, request.PackageDirectory, StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.ExtensionMemberKey, request.ExtensionMemberKey, StringComparison.Ordinal)))
        {
            references.Add(new ReflectionScriptEmLibraryReference
            {
                PrototypeHash = request.PrototypeHash ?? "",
                PackageDirectory = request.PackageDirectory ?? "",
                ExtensionMemberKey = request.ExtensionMemberKey ?? "",
                LocalName = request.LocalName ?? "",
                Kind = request.Kind ?? "",
                Signature = request.Signature ?? "",
                Role = request.Role ?? ""
            });
        }

        entry.References = references
            .OrderBy(item => item.PrototypeHash, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.ExtensionMemberKey, StringComparer.Ordinal)
            .ToArray();
        index.Entries = entries
            .OrderBy(item => item.ScriptHash, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Directory.CreateDirectory(root);
        File.WriteAllText(indexPath, JsonSerializer.Serialize(index, JsonOptions));

        return new ReflectionScriptEmLibraryUpsertResult
        {
            LibraryRoot = root,
            ScriptHash = normalizedHash,
            ScriptPath = scriptPath,
            IndexPath = indexPath
        };
    }

    public ReflectionScriptEmLibraryIndex LoadIndex(string libraryRoot)
    {
        string indexPath = Path.Combine(Path.GetFullPath(libraryRoot), "index.json");
        return LoadIndexFile(indexPath);
    }

    private static ReflectionScriptEmLibraryIndex LoadIndexFile(string indexPath)
    {
        if (string.IsNullOrWhiteSpace(indexPath) || !File.Exists(indexPath))
        {
            return new ReflectionScriptEmLibraryIndex();
        }

        try
        {
            return NormalizeIndex(JsonSerializer.Deserialize<ReflectionScriptEmLibraryIndex>(File.ReadAllText(indexPath), JsonOptions)
                ?? new ReflectionScriptEmLibraryIndex());
        }
        catch (JsonException)
        {
            return new ReflectionScriptEmLibraryIndex();
        }
    }

    private static ReflectionScriptEmLibraryIndex NormalizeIndex(ReflectionScriptEmLibraryIndex index)
    {
        index ??= new ReflectionScriptEmLibraryIndex();
        index.SchemaVersion = string.IsNullOrWhiteSpace(index.SchemaVersion)
            ? "autowin.em-library.v1"
            : index.SchemaVersion;
        index.Entries = (index.Entries ?? [])
            .Where(entry => !string.IsNullOrWhiteSpace(entry?.ScriptHash))
            .Select(entry =>
            {
                entry.ScriptHash ??= "";
                entry.ScriptPath ??= "";
                entry.References = (entry.References ?? [])
                    .Select(reference =>
                    {
                        reference.PrototypeHash ??= "";
                        reference.PackageDirectory ??= "";
                        reference.ExtensionMemberKey ??= "";
                        reference.LocalName ??= "";
                        reference.Kind ??= "";
                        reference.Signature ??= "";
                        reference.Role ??= "";
                        return reference;
                    })
                    .ToArray();
                return entry;
            })
            .ToArray();
        return index;
    }

    private static string ToLibraryRelativePath(string libraryRoot, string path)
    {
        return Path.GetRelativePath(libraryRoot, path).Replace('\\', '/');
    }
}
