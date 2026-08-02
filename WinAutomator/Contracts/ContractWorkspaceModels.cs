namespace WinAutomator.Contracts;

public sealed class ContractWorkspaceLoadResult
{
    public bool Success { get; init; }

    public bool HasCompiledLibrary { get; init; }

    public bool SourcesChanged { get; init; }

    public bool RestartRequired { get; init; }

    public string WorkspaceDirectory { get; init; } = "";

    public string AssemblyPath { get; init; } = "";

    public string Message { get; init; } = "";

    public IReadOnlyList<Type> ContractTypes { get; init; } = [];
}

public sealed class ContractWorkspaceBuildResult
{
    public bool Success { get; init; }

    public bool AssemblyLoaded { get; init; }

    public bool RestartRequired { get; init; }

    public string WorkspaceDirectory { get; init; } = "";

    public string AssemblyPath { get; init; } = "";

    public string AssemblyHash { get; init; } = "";

    public string SourceHash { get; init; } = "";

    public string Message { get; init; } = "";

    public string BuildOutput { get; init; } = "";

    public IReadOnlyList<Type> ContractTypes { get; init; } = [];
}

internal sealed class ContractWorkspaceManifest
{
    public string SchemaVersion { get; set; } = "winautomator.contract-workspace.v1";

    public DateTimeOffset BuiltAtUtc { get; set; }

    public string SourceHash { get; set; } = "";

    public string AssemblyHash { get; set; } = "";

    public string AssemblyRelativePath { get; set; } = "";

    public string[] ContractTypeNames { get; set; } = [];
}
