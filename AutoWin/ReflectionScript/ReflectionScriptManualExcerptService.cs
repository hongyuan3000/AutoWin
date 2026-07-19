using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptManualExcerptService
{
    private static readonly string[] DefaultSectionNames =
    [
        "Runtime Context",
        "Statements",
        "Expressions",
        "Member Access",
        "Type Literals And Constructors",
        "Method Calls",
        "Control Flow",
        "Error Handling",
        "Local Functions",
        "Extension Members",
        "EM Metadata",
        "Dependencies",
        "Editor Diagnostics",
        "Demo EM Examples",
        "EM Inspection",
        "Goal Statements",
        "Access Policy",
        "Peer Share",
        "AI Guidance",
        "Current Limitations"
    ];

    private readonly string manualPath;

    public ReflectionScriptManualExcerptService(string manualPath = null)
    {
        this.manualPath = manualPath;
    }

    public string BuildExcerpt()
    {
        if (!TryReadManual(out string manualText, out _))
        {
            return "## ReflectionScript Manual Excerpt\r\nManual file not found. See AutoWin/ReflectionScript/ReflectionScriptManual.md.";
        }

        IReadOnlyDictionary<string, string> sections = ParseSections(manualText);
        StringBuilder text = new();
        text.AppendLine("## ReflectionScript Manual Excerpt");
        text.AppendLine("Source: ReflectionScriptManual.md");
        text.AppendLine("This excerpt is included so AI and humans use the same current ReflectionScript reference.");
        text.AppendLine();

        foreach (string sectionName in DefaultSectionNames)
        {
            if (sections.TryGetValue(sectionName, out string sectionText))
            {
                text.AppendLine(sectionText.TrimEnd());
                text.AppendLine();
            }
        }

        return text.ToString().TrimEnd();
    }

    public bool TryGetManualPath(out string path)
    {
        foreach (string candidate in GetCandidatePaths())
        {
            if (File.Exists(candidate))
            {
                path = candidate;
                return true;
            }
        }

        path = null;
        return false;
    }

    private bool TryReadManual(out string manualText, out string path)
    {
        if (TryGetManualPath(out path))
        {
            manualText = File.ReadAllText(path);
            return true;
        }

        manualText = null;
        return false;
    }

    private IEnumerable<string> GetCandidatePaths()
    {
        if (!string.IsNullOrWhiteSpace(this.manualPath))
        {
            yield return this.manualPath;
        }

        string baseDirectory = AppContext.BaseDirectory;
        yield return Path.Combine(baseDirectory, "ReflectionScript", "ReflectionScriptManual.md");
        yield return Path.Combine(baseDirectory, "ReflectionScriptManual.md");

        DirectoryInfo directory = new(baseDirectory);
        while (directory is not null)
        {
            yield return Path.Combine(directory.FullName, "AutoWin", "ReflectionScript", "ReflectionScriptManual.md");
            yield return Path.Combine(directory.FullName, "ReflectionScript", "ReflectionScriptManual.md");
            directory = directory.Parent;
        }
    }

    private static IReadOnlyDictionary<string, string> ParseSections(string manualText)
    {
        Dictionary<string, string> sections = new(StringComparer.OrdinalIgnoreCase);
        string[] lines = manualText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        string currentName = null;
        StringBuilder currentText = null;

        foreach (string line in lines)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                SaveCurrent();
                currentName = line["## ".Length..].Trim();
                currentText = new StringBuilder();
                currentText.AppendLine(line);
                continue;
            }

            currentText?.AppendLine(line);
        }

        SaveCurrent();
        return sections;

        void SaveCurrent()
        {
            if (!string.IsNullOrWhiteSpace(currentName) && currentText is not null)
            {
                sections[currentName] = currentText.ToString();
            }
        }
    }
}
