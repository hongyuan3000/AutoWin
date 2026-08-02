namespace WinAutomator.Contracts;

using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AutoWin;

public static class ContractWorkspaceService
{
    public const string ContractAssemblyName = "WinAutomator.UserContracts";

    public const string ProjectFileName = ContractAssemblyName + ".csproj";

    public const string ManifestFileName = "contract-build.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string DefaultWorkspaceDirectory
        => Path.Combine(AppSettingsStore.SettingsDirectory, "Contracts");

    public static string GetWorkspaceDirectory(string? configuredPath = null)
        => Path.GetFullPath(string.IsNullOrWhiteSpace(configuredPath)
            ? DefaultWorkspaceDirectory
            : Environment.ExpandEnvironmentVariables(configuredPath.Trim()));

    public static string EnsureWorkspace(string? configuredPath = null)
    {
        string workspace = GetWorkspaceDirectory(configuredPath);
        Directory.CreateDirectory(workspace);
        Directory.CreateDirectory(Path.Combine(workspace, "Models"));
        Directory.CreateDirectory(Path.Combine(workspace, "Services"));
        Directory.CreateDirectory(Path.Combine(workspace, "References"));
        Directory.CreateDirectory(Path.Combine(workspace, "compiled"));

        WriteIfMissing(Path.Combine(workspace, ProjectFileName), CreateProjectSource());
        WriteIfMissing(Path.Combine(workspace, ".gitignore"), "bin/\r\nobj/\r\n.build/\r\ncompiled/\r\nWinAutomator.Reference.props\r\n");
        WriteIfMissing(Path.Combine(workspace, "Models", "PhoneNumberText.cs"), CreatePhoneNumberSource());
        WriteIfMissing(Path.Combine(workspace, "Models", "EmailText.cs"), CreateEmailSource());
        WriteReferenceProps(workspace);
        return workspace;
    }

    public static ContractWorkspaceLoadResult LoadLastSuccessful(string? configuredPath = null)
    {
        string workspace;
        try
        {
            workspace = EnsureWorkspace(configuredPath);
        }
        catch (Exception ex)
        {
            return new ContractWorkspaceLoadResult
            {
                Message = "Could not initialize the contract workspace: " + ex.Message
            };
        }

        string manifestPath = Path.Combine(workspace, ManifestFileName);
        string adoptionError = TryAdoptLatestExternalBuild(workspace);
        if (!File.Exists(manifestPath))
        {
            return new ContractWorkspaceLoadResult
            {
                Success = string.IsNullOrWhiteSpace(adoptionError),
                WorkspaceDirectory = workspace,
                Message = string.IsNullOrWhiteSpace(adoptionError)
                    ? "Contract workspace is ready. Build it to make its types available."
                    : adoptionError
            };
        }

        try
        {
            ContractWorkspaceManifest manifest = JsonSerializer.Deserialize<ContractWorkspaceManifest>(
                File.ReadAllText(manifestPath),
                JsonOptions) ?? throw new InvalidOperationException("Contract build manifest is empty.");
            string assemblyPath = ResolveManifestAssemblyPath(workspace, manifest.AssemblyRelativePath);
            if (!File.Exists(assemblyPath))
            {
                return new ContractWorkspaceLoadResult
                {
                    WorkspaceDirectory = workspace,
                    HasCompiledLibrary = true,
                    AssemblyPath = assemblyPath,
                    Message = "The compiled contract library recorded in the manifest was not found."
                };
            }

            string actualHash = ComputeFileHash(assemblyPath);
            if (!string.Equals(actualHash, manifest.AssemblyHash, StringComparison.OrdinalIgnoreCase))
            {
                return new ContractWorkspaceLoadResult
                {
                    WorkspaceDirectory = workspace,
                    HasCompiledLibrary = true,
                    AssemblyPath = assemblyPath,
                    Message = "The compiled contract library hash does not match its manifest. Rebuild the workspace."
                };
            }

            Assembly? existingAssembly = FindLoadedContractAssembly();
            bool restartRequired = existingAssembly is not null
                && (!TryComputeAssemblyLocationHash(existingAssembly, out string loadedHash)
                    || !string.Equals(loadedHash, actualHash, StringComparison.OrdinalIgnoreCase));
            if (restartRequired)
            {
                return new ContractWorkspaceLoadResult
                {
                    Success = true,
                    WorkspaceDirectory = workspace,
                    HasCompiledLibrary = true,
                    RestartRequired = true,
                    AssemblyPath = assemblyPath,
                    ContractTypes = GetContractTypes(existingAssembly!),
                    Message = "A newer contract library is ready. Restart WinAutomator to load it."
                };
            }

            RuntimeAssemblyLoadResult? load = existingAssembly is null
                ? RuntimeAssemblyCatalog.TryLoadAssembly(assemblyPath)
                : null;
            Assembly? effectiveAssembly = existingAssembly ?? (load?.Success == true ? load.Assembly : null);
            if (effectiveAssembly is null)
            {
                return new ContractWorkspaceLoadResult
                {
                    WorkspaceDirectory = workspace,
                    HasCompiledLibrary = true,
                    AssemblyPath = assemblyPath,
                    Message = "Could not load the contract library: " + load?.ErrorMessage
                };
            }

            IReadOnlyList<Type> types = GetContractTypes(effectiveAssembly);
            bool sourcesChanged = !string.Equals(
                ComputeSourceHash(workspace),
                manifest.SourceHash,
                StringComparison.OrdinalIgnoreCase);
            return new ContractWorkspaceLoadResult
            {
                Success = true,
                HasCompiledLibrary = true,
                SourcesChanged = sourcesChanged,
                WorkspaceDirectory = workspace,
                AssemblyPath = assemblyPath,
                ContractTypes = types,
                Message = "Loaded " + types.Count + " contract type(s)"
                    + (sourcesChanged ? "; source changes are waiting to be built." : ".")
            };
        }
        catch (Exception ex)
        {
            return new ContractWorkspaceLoadResult
            {
                WorkspaceDirectory = workspace,
                HasCompiledLibrary = true,
                Message = "Could not load the contract workspace: " + ex.Message
            };
        }
    }

    public static ContractWorkspaceBuildResult BuildAndLoad(
        string? configuredPath = null,
        int timeoutMilliseconds = 120000)
    {
        string workspace = EnsureWorkspace(configuredPath);
        string projectPath = Path.Combine(workspace, ProjectFileName);
        string stagingDirectory = Path.Combine(workspace, ".build", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDirectory);

        ProcessStartInfo startInfo = new("dotnet")
        {
            WorkingDirectory = workspace,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("build");
        startInfo.ArgumentList.Add(projectPath);
        startInfo.ArgumentList.Add("-nologo");
        startInfo.ArgumentList.Add("-v");
        startInfo.ArgumentList.Add("minimal");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("Release");
        startInfo.ArgumentList.Add("-o");
        startInfo.ArgumentList.Add(stagingDirectory);

        string output;
        int exitCode;
        bool timedOut;
        try
        {
            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Could not start dotnet build.");
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
            Task<string> standardError = process.StandardError.ReadToEndAsync();
            bool exited = process.WaitForExit(Math.Clamp(timeoutMilliseconds, 1000, 600000));
            timedOut = !exited;
            if (!exited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                }
            }
            else
            {
                process.WaitForExit();
            }

            output = standardOutput.GetAwaiter().GetResult()
                + standardError.GetAwaiter().GetResult();
            exitCode = exited ? process.ExitCode : -1;
        }
        catch (Exception ex)
        {
            TryDeleteDirectory(stagingDirectory);
            return new ContractWorkspaceBuildResult
            {
                WorkspaceDirectory = workspace,
                Message = "Could not build the contract workspace: " + ex.Message
            };
        }

        string stagedAssemblyPath = Path.Combine(stagingDirectory, ContractAssemblyName + ".dll");
        if (timedOut || exitCode != 0 || !File.Exists(stagedAssemblyPath))
        {
            TryDeleteDirectory(stagingDirectory);
            return new ContractWorkspaceBuildResult
            {
                WorkspaceDirectory = workspace,
                BuildOutput = output,
                Message = timedOut
                    ? "Contract workspace build timed out."
                    : "Contract workspace build failed. " + GetLastMeaningfulLine(output)
            };
        }

        string assemblyHash = ComputeFileHash(stagedAssemblyPath);
        string sourceHash = ComputeSourceHash(workspace);
        string finalDirectory = Path.Combine(workspace, "compiled", assemblyHash[..16]);
        if (Directory.Exists(finalDirectory))
        {
            TryDeleteDirectory(stagingDirectory);
        }
        else
        {
            Directory.Move(stagingDirectory, finalDirectory);
        }

        string assemblyPath = Path.Combine(finalDirectory, ContractAssemblyName + ".dll");
        Assembly? existingAssembly = FindLoadedContractAssembly();
        bool alreadyLoadedSameBuild = existingAssembly is not null
            && TryComputeAssemblyLocationHash(existingAssembly, out string loadedHash)
            && string.Equals(loadedHash, assemblyHash, StringComparison.OrdinalIgnoreCase);
        bool restartRequired = existingAssembly is not null && !alreadyLoadedSameBuild;
        RuntimeAssemblyLoadResult? loadResult = null;
        Assembly? effectiveAssembly = existingAssembly;
        if (existingAssembly is null)
        {
            loadResult = RuntimeAssemblyCatalog.TryLoadAssembly(assemblyPath);
            effectiveAssembly = loadResult.Success ? loadResult.Assembly : null;
        }

        IReadOnlyList<Type> types = effectiveAssembly is null
            ? []
            : GetContractTypes(effectiveAssembly);
        ContractWorkspaceManifest manifest = new()
        {
            BuiltAtUtc = DateTimeOffset.UtcNow,
            SourceHash = sourceHash,
            AssemblyHash = assemblyHash,
            AssemblyRelativePath = Path.GetRelativePath(workspace, assemblyPath),
            ContractTypeNames = restartRequired
                ? []
                : types.Select(type => type.FullName ?? type.Name).ToArray()
        };
        File.WriteAllText(
            Path.Combine(workspace, ManifestFileName),
            JsonSerializer.Serialize(manifest, JsonOptions));

        bool loaded = alreadyLoadedSameBuild || loadResult?.Success == true;
        string message = restartRequired
            ? "Contract library built successfully. Restart WinAutomator to load the new build."
            : loaded
                ? "Contract library built and loaded with " + types.Count + " contract type(s)."
                : "Contract library built, but could not be loaded: " + loadResult?.ErrorMessage;
        return new ContractWorkspaceBuildResult
        {
            Success = restartRequired || loaded,
            AssemblyLoaded = loaded,
            RestartRequired = restartRequired,
            WorkspaceDirectory = workspace,
            AssemblyPath = assemblyPath,
            AssemblyHash = assemblyHash,
            SourceHash = sourceHash,
            ContractTypes = types,
            BuildOutput = output,
            Message = message
        };
    }

    private static IReadOnlyList<Type> GetContractTypes(Assembly assembly)
        => RuntimeAssemblyCatalog.GetLoadableTypes(assembly)
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .Where(type => type.IsPublic || type.IsNestedPublic)
            .Where(type => !type.IsGenericTypeDefinition && !type.Name.StartsWith("<", StringComparison.Ordinal))
            .Where(type => type.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static Assembly? FindLoadedContractAssembly()
        => RuntimeAssemblyCatalog.GetAssemblies().FirstOrDefault(assembly =>
            string.Equals(assembly.GetName().Name, ContractAssemblyName, StringComparison.OrdinalIgnoreCase));

    private static string TryAdoptLatestExternalBuild(string workspace)
    {
        string binDirectory = Path.Combine(workspace, "bin");
        if (!Directory.Exists(binDirectory))
        {
            return "";
        }

        try
        {
            FileInfo? candidate = Directory.EnumerateFiles(
                    binDirectory,
                    ContractAssemblyName + ".dll",
                    SearchOption.AllDirectories)
                .Select(path => new FileInfo(path))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .FirstOrDefault();
            if (candidate is null)
            {
                return "";
            }

            string manifestPath = Path.Combine(workspace, ManifestFileName);
            ContractWorkspaceManifest? existingManifest = File.Exists(manifestPath)
                ? JsonSerializer.Deserialize<ContractWorkspaceManifest>(File.ReadAllText(manifestPath), JsonOptions)
                : null;
            string candidateHash = ComputeFileHash(candidate.FullName);
            if (string.Equals(candidateHash, existingManifest?.AssemblyHash, StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }

            if (existingManifest is not null
                && candidate.LastWriteTimeUtc <= existingManifest.BuiltAtUtc.UtcDateTime)
            {
                return "";
            }

            string finalDirectory = Path.Combine(workspace, "compiled", candidateHash[..16]);
            if (!Directory.Exists(finalDirectory))
            {
                CopyDirectory(candidate.DirectoryName!, finalDirectory);
            }

            string adoptedAssemblyPath = Path.Combine(finalDirectory, ContractAssemblyName + ".dll");
            ContractWorkspaceManifest manifest = new()
            {
                BuiltAtUtc = new DateTimeOffset(candidate.LastWriteTimeUtc, TimeSpan.Zero),
                SourceHash = ComputeSourceHash(workspace),
                AssemblyHash = candidateHash,
                AssemblyRelativePath = Path.GetRelativePath(workspace, adoptedAssemblyPath)
            };
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions));
            return "";
        }
        catch (Exception ex)
        {
            return "Could not adopt the latest external contract build: " + ex.Message;
        }
    }

    private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        Directory.CreateDirectory(destinationDirectory);
        foreach (string file in Directory.EnumerateFiles(sourceDirectory))
        {
            File.Copy(file, Path.Combine(destinationDirectory, Path.GetFileName(file)), overwrite: true);
        }

        foreach (string childDirectory in Directory.EnumerateDirectories(sourceDirectory))
        {
            CopyDirectory(
                childDirectory,
                Path.Combine(destinationDirectory, Path.GetFileName(childDirectory)));
        }
    }

    private static string ResolveManifestAssemblyPath(string workspace, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
        {
            throw new InvalidOperationException("Contract build manifest contains an invalid assembly path.");
        }

        string fullPath = Path.GetFullPath(Path.Combine(workspace, relativePath));
        string rootPrefix = Path.GetFullPath(workspace).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Contract build manifest points outside the contract workspace.");
        }

        return fullPath;
    }

    private static void WriteReferenceProps(string workspace)
    {
        string winAutomatorPath = typeof(IRegexCapturedText).Assembly.Location;
        string autoWinPath = typeof(RuntimeAssemblyCatalog).Assembly.Location;
        string source = """
            <Project>
              <ItemGroup>
                <Reference Include="WinAutomator">
                  <HintPath>WIN_AUTOMATOR_PATH</HintPath>
                  <Private>false</Private>
                </Reference>
                <Reference Include="AutoWin">
                  <HintPath>AUTO_WIN_PATH</HintPath>
                  <Private>false</Private>
                </Reference>
              </ItemGroup>
            </Project>
            """
            .Replace("WIN_AUTOMATOR_PATH", EscapeXml(winAutomatorPath), StringComparison.Ordinal)
            .Replace("AUTO_WIN_PATH", EscapeXml(autoWinPath), StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(workspace, "WinAutomator.Reference.props"), source);
    }

    private static string CreateProjectSource() => """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net8.0-windows10.0.17763.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <AssemblyName>WinAutomator.UserContracts</AssemblyName>
            <RootNamespace>WinAutomator.UserContracts</RootNamespace>
          </PropertyGroup>
          <Import Project="WinAutomator.Reference.props" />
        </Project>
        """;

    private static string CreatePhoneNumberSource() => """
        namespace WinAutomator.UserContracts;

        using System.Text.RegularExpressions;
        using WinAutomator.Contracts;

        [Serializable]
        public sealed class PhoneNumberText : IRegexCapturedText<PhoneNumberText>
        {
            public string CapturedText { get; set; } = "";

            public string AreaCode { get; set; } = "";

            public string Exchange { get; set; } = "";

            public string SubscriberNumber { get; set; } = "";

            public string NormalizedText { get; set; } = "";

            public string RegexPattern => @"(?<!\d)(?:\+?1[\s.-]?)?\(?(?<area>\d{3})\)?[\s.-]?(?<exchange>\d{3})[\s.-]?(?<line>\d{4})(?!\d)";

            public PhoneNumberText Transform(Match match)
            {
                ArgumentNullException.ThrowIfNull(match);
                if (!match.Success)
                {
                    throw new ArgumentException("A successful phone-number match is required.", nameof(match));
                }

                string area = match.Groups["area"].Value;
                string exchange = match.Groups["exchange"].Value;
                string line = match.Groups["line"].Value;
                return new PhoneNumberText
                {
                    CapturedText = match.Value,
                    AreaCode = area,
                    Exchange = exchange,
                    SubscriberNumber = line,
                    NormalizedText = "+1" + area + exchange + line
                };
            }

            public override string ToString() => NormalizedText;
        }
        """;

    private static string CreateEmailSource() => """
        namespace WinAutomator.UserContracts;

        using System.Text.RegularExpressions;
        using WinAutomator.Contracts;

        [Serializable]
        public sealed class EmailText : IRegexCapturedText<EmailText>
        {
            public string CapturedText { get; set; } = "";

            public string LocalPart { get; set; } = "";

            public string Domain { get; set; } = "";

            public string NormalizedText { get; set; } = "";

            public string RegexPattern => @"(?<![A-Za-z0-9.!#$%&'*+/=?^_`{|}~-])(?<local>[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+)@(?<domain>[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?)+)";

            public EmailText Transform(Match match)
            {
                ArgumentNullException.ThrowIfNull(match);
                if (!match.Success)
                {
                    throw new ArgumentException("A successful email match is required.", nameof(match));
                }

                string local = match.Groups["local"].Value;
                string domain = match.Groups["domain"].Value.ToLowerInvariant();
                return new EmailText
                {
                    CapturedText = match.Value,
                    LocalPart = local,
                    Domain = domain,
                    NormalizedText = local + "@" + domain
                };
            }

            public override string ToString() => NormalizedText;
        }
        """;

    private static string ComputeSourceHash(string workspace)
    {
        string[] files = Directory.EnumerateFiles(workspace, "*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            .Where(path => !IsUnderDirectory(workspace, path, ".build")
                && !IsUnderDirectory(workspace, path, "compiled")
                && !IsUnderDirectory(workspace, path, "bin")
                && !IsUnderDirectory(workspace, path, "obj"))
            .OrderBy(path => Path.GetRelativePath(workspace, path), StringComparer.OrdinalIgnoreCase)
            .ToArray();
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string file in files)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(workspace, file).Replace('\\', '/')));
            hash.AppendData([0]);
            hash.AppendData(File.ReadAllBytes(file));
            hash.AppendData([0]);
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static bool IsUnderDirectory(string workspace, string path, string directoryName)
    {
        string relative = Path.GetRelativePath(workspace, path);
        return relative.StartsWith(directoryName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static string ComputeFileHash(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static bool TryComputeAssemblyLocationHash(Assembly assembly, out string hash)
    {
        hash = "";
        try
        {
            if (string.IsNullOrWhiteSpace(assembly.Location) || !File.Exists(assembly.Location))
            {
                return false;
            }

            hash = ComputeFileHash(assembly.Location);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void WriteIfMissing(string path, string content)
    {
        if (!File.Exists(path))
        {
            File.WriteAllText(path, content);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string GetLastMeaningfulLine(string output)
        => output.Replace("\r", "", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault() ?? "See build output for details.";

    private static string EscapeXml(string value)
        => SecurityElement.Escape(value ?? "") ?? "";
}
