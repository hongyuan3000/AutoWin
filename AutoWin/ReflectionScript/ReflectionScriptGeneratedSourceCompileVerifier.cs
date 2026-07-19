using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptGeneratedSourceCompileOptions
{
    public string DotnetPath { get; set; } = "dotnet";

    public string TargetFramework { get; set; } = "net8.0-windows10.0.17763.0";

    public string ProjectName { get; set; } = "AutoWin.GeneratedCompileCheck";

    public string Configuration { get; set; } = "Debug";

    public string TemporaryRootDirectory { get; set; }

    public string OutputDirectory { get; set; }

    public string[] ReferencePaths { get; set; } = [];

    public string[] ProjectReferencePaths { get; set; } = [];

    public string[] AdditionalSourcePaths { get; set; } = [];

    public bool KeepTemporaryDirectory { get; set; }

    public int TimeoutMilliseconds { get; set; } = 60000;
}

public sealed class ReflectionScriptGeneratedSourceCompileResult
{
    public bool Success { get; init; }

    public int ExitCode { get; init; }

    public string ProjectDirectory { get; init; } = "";

    public string ProjectPath { get; init; } = "";

    public string GeneratedSourcePath { get; init; } = "";

    public string OutputDirectory { get; init; } = "";

    public string OutputAssemblyPath { get; init; } = "";

    public string Output { get; init; } = "";

    public string ErrorOutput { get; init; } = "";

    public bool TimedOut { get; init; }

    public ReflectionScriptGeneratedSourceCompileDiagnostic[] Diagnostics { get; init; } = [];
}

public sealed class ReflectionScriptGeneratedSourceCompileDiagnostic
{
    public string FilePath { get; init; } = "";

    public int Line { get; init; }

    public int Column { get; init; }

    public string Severity { get; init; } = "";

    public string Code { get; init; } = "";

    public string Message { get; init; } = "";

    public string RawText { get; init; } = "";
}

public sealed class ReflectionScriptGeneratedSourceCompileVerifier
{
    public ReflectionScriptGeneratedSourceCompileResult VerifySource(
        string source,
        ReflectionScriptGeneratedSourceCompileOptions options = null)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException("Generated source is required.", nameof(source));
        }

        options ??= new ReflectionScriptGeneratedSourceCompileOptions();
        string projectDirectory = CreateProjectDirectory(options);
        string sourcePath = Path.Combine(projectDirectory, "GeneratedPrototype.cs");
        File.WriteAllText(sourcePath, source);
        return VerifyProject(projectDirectory, sourcePath, options);
    }

    public ReflectionScriptGeneratedSourceCompileResult VerifySourceFile(
        string sourcePath,
        ReflectionScriptGeneratedSourceCompileOptions options = null)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            throw new ArgumentException("Generated source path is required.", nameof(sourcePath));
        }

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Generated source file was not found.", sourcePath);
        }

        options ??= new ReflectionScriptGeneratedSourceCompileOptions();
        string projectDirectory = CreateProjectDirectory(options);
        string copiedSourcePath = Path.Combine(projectDirectory, Path.GetFileName(sourcePath));
        File.Copy(sourcePath, copiedSourcePath, overwrite: true);
        return VerifyProject(projectDirectory, copiedSourcePath, options);
    }

    private static ReflectionScriptGeneratedSourceCompileResult VerifyProject(
        string projectDirectory,
        string generatedSourcePath,
        ReflectionScriptGeneratedSourceCompileOptions options)
    {
        string projectName = SanitizeProjectName(options.ProjectName);
        string projectPath = Path.Combine(projectDirectory, projectName + ".csproj");
        File.WriteAllText(projectPath, CreateProjectFile(generatedSourcePath, options));
        string outputDirectory = string.IsNullOrWhiteSpace(options.OutputDirectory)
            ? Path.Combine(projectDirectory, "bin", string.IsNullOrWhiteSpace(options.Configuration) ? "Debug" : options.Configuration)
            : Path.GetFullPath(options.OutputDirectory);
        Directory.CreateDirectory(outputDirectory);
        ProcessStartInfo startInfo = new(
            options.DotnetPath,
            "build \"" + projectPath + "\" -nologo -v minimal -c \"" + (string.IsNullOrWhiteSpace(options.Configuration) ? "Debug" : options.Configuration) + "\" -o \"" + outputDirectory + "\"")
        {
            WorkingDirectory = projectDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using Process process = Process.Start(startInfo);
        StringBuilder output = new();
        StringBuilder error = new();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                output.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                error.AppendLine(e.Data);
            }
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        bool exited = process.WaitForExit(options.TimeoutMilliseconds);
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

        string outputText = output.ToString();
        string errorText = error.ToString();
        ReflectionScriptGeneratedSourceCompileResult result = new()
        {
            Success = exited && process.ExitCode == 0,
            ExitCode = exited ? process.ExitCode : -1,
            ProjectDirectory = projectDirectory,
            ProjectPath = projectPath,
            GeneratedSourcePath = generatedSourcePath,
            OutputDirectory = outputDirectory,
            OutputAssemblyPath = Path.Combine(outputDirectory, projectName + ".dll"),
            Output = outputText,
            ErrorOutput = errorText,
            Diagnostics = ParseDiagnostics(outputText + Environment.NewLine + errorText),
            TimedOut = !exited
        };

        if (!options.KeepTemporaryDirectory && Directory.Exists(projectDirectory))
        {
            try
            {
                Directory.Delete(projectDirectory, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return result;
    }

    private static string CreateProjectDirectory(ReflectionScriptGeneratedSourceCompileOptions options)
    {
        string root = string.IsNullOrWhiteSpace(options.TemporaryRootDirectory)
            ? Path.Combine(Path.GetTempPath(), "AutoWin.GeneratedCompileChecks")
            : options.TemporaryRootDirectory;
        string projectDirectory = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(projectDirectory);
        return projectDirectory;
    }

    private static string CreateProjectFile(
        string generatedSourcePath,
        ReflectionScriptGeneratedSourceCompileOptions options)
    {
        StringBuilder text = new();
        text.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk\">");
        text.AppendLine("  <PropertyGroup>");
        text.AppendLine("    <TargetFramework>" + EscapeXml(options.TargetFramework) + "</TargetFramework>");
        text.AppendLine("    <ImplicitUsings>enable</ImplicitUsings>");
        text.AppendLine("    <Nullable>enable</Nullable>");
        text.AppendLine("    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>");
        text.AppendLine("  </PropertyGroup>");
        text.AppendLine("  <ItemGroup>");
        text.AppendLine("    <Compile Include=\"" + EscapeXml(generatedSourcePath) + "\" />");
        foreach (string sourcePath in options.AdditionalSourcePaths ?? [])
        {
            if (!string.IsNullOrWhiteSpace(sourcePath))
            {
                text.AppendLine("    <Compile Include=\"" + EscapeXml(sourcePath) + "\" />");
            }
        }

        text.AppendLine("  </ItemGroup>");
        string[] referencePaths = (options.ReferencePaths ?? [])
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (referencePaths.Length > 0)
        {
            text.AppendLine("  <ItemGroup>");
            foreach (string referencePath in referencePaths)
            {
                text.AppendLine("    <Reference Include=\"" + EscapeXml(Path.GetFileNameWithoutExtension(referencePath)) + "\">");
                text.AppendLine("      <HintPath>" + EscapeXml(referencePath) + "</HintPath>");
                text.AppendLine("    </Reference>");
            }

            text.AppendLine("  </ItemGroup>");
        }

        string[] projectReferencePaths = (options.ProjectReferencePaths ?? [])
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (projectReferencePaths.Length > 0)
        {
            text.AppendLine("  <ItemGroup>");
            foreach (string projectReferencePath in projectReferencePaths)
            {
                text.AppendLine("    <ProjectReference Include=\"" + EscapeXml(projectReferencePath) + "\" />");
            }

            text.AppendLine("  </ItemGroup>");
        }

        text.AppendLine("</Project>");
        return text.ToString();
    }

    private static string SanitizeProjectName(string value)
    {
        string text = string.IsNullOrWhiteSpace(value) ? "AutoWin.GeneratedCompileCheck" : value.Trim();
        char[] invalid = Path.GetInvalidFileNameChars();
        string sanitized = new(text.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "AutoWin.GeneratedCompileCheck" : sanitized;
    }

    private static ReflectionScriptGeneratedSourceCompileDiagnostic[] ParseDiagnostics(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        Regex regex = new(
            @"^(?<file>.+?)\((?<line>\d+),(?<column>\d+)\):\s+(?<severity>error|warning)\s+(?<code>[A-Z]+\d+):\s+(?<message>.*?)(?:\s+\[[^\]]+\])?$",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);
        return regex.Matches(text)
            .Cast<Match>()
            .Select(match => new ReflectionScriptGeneratedSourceCompileDiagnostic
            {
                FilePath = match.Groups["file"].Value.Trim(),
                Line = int.TryParse(match.Groups["line"].Value, out int line) ? line : 0,
                Column = int.TryParse(match.Groups["column"].Value, out int column) ? column : 0,
                Severity = match.Groups["severity"].Value.Trim(),
                Code = match.Groups["code"].Value.Trim(),
                Message = match.Groups["message"].Value.Trim(),
                RawText = match.Value.Trim()
            })
            .ToArray();
    }

    private static string EscapeXml(string value)
    {
        return SecurityElement.Escape(value ?? "") ?? "";
    }
}
