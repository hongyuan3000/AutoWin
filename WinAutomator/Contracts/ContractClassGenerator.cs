namespace WinAutomator.Contracts;

using System.IO;
using System.Text;
using System.Text.RegularExpressions;

public static class ContractClassGenerator
{
    private static readonly HashSet<string> SupportedTypes = new(StringComparer.Ordinal)
    {
        "string", "int", "decimal", "double", "bool", "DateTime", "Guid"
    };

    public static string Generate(ContractClassDraft draft)
    {
        Validate(draft);
        return draft.Kind switch
        {
            ContractBuilderKind.Regex => GenerateRegex(draft),
            ContractBuilderKind.Table => GenerateTable(draft),
            _ => GenerateSimple(draft)
        };
    }

    public static ContractSourceWriteResult WriteNewSource(
        ContractClassDraft draft,
        string? configuredWorkspacePath = null)
    {
        string workspace = ContractWorkspaceService.EnsureWorkspace(configuredWorkspacePath);
        string modelsDirectory = Path.Combine(workspace, "Models");
        Directory.CreateDirectory(modelsDirectory);
        string path = Path.Combine(modelsDirectory, draft.ClassName + ".cs");
        if (File.Exists(path))
        {
            return new ContractSourceWriteResult
            {
                FilePath = path,
                Message = "A contract source file already exists: " + path
            };
        }

        File.WriteAllText(path, Generate(draft), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return new ContractSourceWriteResult
        {
            Success = true,
            FilePath = path,
            Message = "Generated contract source: " + path
        };
    }

    private static string GenerateSimple(ContractClassDraft draft)
    {
        StringBuilder source = StartClass(draft, interfaceText: "");
        AppendProperties(source, draft.Properties.Where(property => property.Include));
        source.AppendLine("}");
        return source.ToString();
    }

    private static string GenerateRegex(ContractClassDraft draft)
    {
        StringBuilder source = StartClass(draft, "IRegexCapturedText<" + draft.ClassName + ">", "System.Text.RegularExpressions", "System.Globalization");
        source.AppendLine("    public string CapturedText { get; set; } = \"\";");
        source.AppendLine();
        AppendProperties(source, draft.Properties.Where(property => property.Include && property.PropertyName != "CapturedText"));
        source.AppendLine("    public string RegexPattern => @\"" + draft.RegexPattern.Replace("\"", "\"\"", StringComparison.Ordinal) + "\";");
        source.AppendLine();
        source.AppendLine("    public " + draft.ClassName + " Transform(Match match)");
        source.AppendLine("    {");
        source.AppendLine("        ArgumentNullException.ThrowIfNull(match);");
        source.AppendLine("        if (!match.Success) throw new ArgumentException(\"A successful regex match is required.\", nameof(match));");
        source.AppendLine("        return new " + draft.ClassName);
        source.AppendLine("        {");
        source.AppendLine("            CapturedText = match.Value,");
        foreach (ContractPropertyDraft property in draft.Properties.Where(property => property.Include && property.PropertyName != "CapturedText"))
        {
            source.AppendLine("            " + property.PropertyName + " = " + RegexConversion(property) + ",");
        }
        source.AppendLine("        };");
        source.AppendLine("    }");
        source.AppendLine("}");
        return source.ToString();
    }

    private static string GenerateTable(ContractClassDraft draft)
    {
        StringBuilder source = StartClass(draft, "ITableExtractedRow<" + draft.ClassName + ">", "System.Globalization");
        AppendProperties(source, draft.Properties.Where(property => property.Include));
        string[] required = draft.Properties.Where(property => property.Include && property.Required)
            .Select(property => property.SourceName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
        source.AppendLine("    public TableContractOptions Options => new()");
        source.AppendLine("    {");
        source.AppendLine("        RequiredColumns = [" + string.Join(", ", required.Select(Quote)) + "],");
        source.AppendLine("        Text = new TableTextOptions");
        source.AppendLine("        {");
        source.AppendLine("            DelimiterMode = TableTextDelimiterMode." + draft.TableTextOptions.DelimiterMode + ",");
        source.AppendLine("            CustomDelimiter = " + Quote(draft.TableTextOptions.CustomDelimiter) + ",");
        source.AppendLine("            HasHeader = " + draft.TableTextOptions.HasHeader.ToString().ToLowerInvariant() + ",");
        source.AppendLine("        }");
        source.AppendLine("    };");
        source.AppendLine();
        source.AppendLine("    public " + draft.ClassName + " Transform(ExtractedTableRow row)");
        source.AppendLine("    {");
        source.AppendLine("        ArgumentNullException.ThrowIfNull(row);");
        source.AppendLine("        return new " + draft.ClassName);
        source.AppendLine("        {");
        foreach (ContractPropertyDraft property in draft.Properties.Where(property => property.Include))
        {
            source.AppendLine("            " + property.PropertyName + " = " + TableConversion(property) + ",");
        }
        source.AppendLine("        };");
        source.AppendLine("    }");
        source.AppendLine("}");
        return source.ToString();
    }

    private static StringBuilder StartClass(ContractClassDraft draft, string interfaceText, params string[] additionalUsings)
    {
        StringBuilder source = new();
        source.AppendLine("namespace " + draft.Namespace + ";");
        source.AppendLine();
        source.AppendLine("using WinAutomator.Contracts;");
        foreach (string usingName in additionalUsings.Distinct(StringComparer.Ordinal))
        {
            source.AppendLine("using " + usingName + ";");
        }
        source.AppendLine();
        source.AppendLine("[Serializable]");
        source.Append("public sealed class ").Append(draft.ClassName);
        if (!string.IsNullOrWhiteSpace(interfaceText))
        {
            source.Append(" : ").Append(interfaceText);
        }
        source.AppendLine();
        source.AppendLine("{");
        return source;
    }

    private static void AppendProperties(StringBuilder source, IEnumerable<ContractPropertyDraft> properties)
    {
        foreach (ContractPropertyDraft property in properties)
        {
            string type = property.TypeName + (property.Nullable && property.TypeName != "string" ? "?" : "");
            string initializer = property.TypeName == "string" ? " = \"\";" : "";
            source.AppendLine("    public " + type + " " + property.PropertyName + " { get; set; }" + initializer);
            source.AppendLine();
        }
    }

    private static string RegexConversion(ContractPropertyDraft property)
    {
        string group = "match.Groups[" + Quote(property.SourceName) + "].Value";
        return ConvertExpression(property, group);
    }

    private static string TableConversion(ContractPropertyDraft property)
    {
        string source = Quote(property.SourceName);
        return property.TypeName switch
        {
            "int" => "row." + (property.Nullable ? "GetNullableInt32" : "GetInt32") + "(" + source + ")",
            "decimal" => "row." + (property.Nullable ? "GetNullableDecimal" : "GetDecimal") + "(" + source + ")",
            "double" => "row." + (property.Nullable ? "GetNullableDouble" : "GetDouble") + "(" + source + ")",
            "bool" => "row." + (property.Nullable ? "GetNullableBoolean" : "GetBoolean") + "(" + source + ")",
            "DateTime" => "row." + (property.Nullable ? "GetNullableDateTime" : "GetDateTime") + "(" + source + ")",
            "Guid" => "row." + (property.Nullable ? "GetNullableGuid" : "GetGuid") + "(" + source + ")",
            _ => "row.Get(" + source + ")"
        };
    }

    private static string ConvertExpression(ContractPropertyDraft property, string value)
    {
        if (property.TypeName == "string") return value;
        string parse = property.TypeName switch
        {
            "int" => "int.Parse(" + value + ", CultureInfo.InvariantCulture)",
            "decimal" => "decimal.Parse(" + value + ", NumberStyles.Number | NumberStyles.AllowCurrencySymbol, CultureInfo.InvariantCulture)",
            "double" => "double.Parse(" + value + ", NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture)",
            "bool" => "bool.Parse(" + value + ")",
            "DateTime" => "DateTime.Parse(" + value + ", CultureInfo.InvariantCulture)",
            "Guid" => "Guid.Parse(" + value + ")",
            _ => value
        };
        return property.Nullable ? "string.IsNullOrWhiteSpace(" + value + ") ? null : " + parse : parse;
    }

    private static void Validate(ContractClassDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (string.IsNullOrWhiteSpace(draft.Namespace))
        {
            throw new InvalidOperationException("C# namespace is required.");
        }
        foreach (string segment in draft.Namespace.Split('.'))
        {
            RequireIdentifier(segment, "namespace segment");
        }
        RequireIdentifier(draft.ClassName, "class name");
        ContractPropertyDraft[] properties = draft.Properties.Where(property => property.Include).ToArray();
        if (properties.Length == 0)
        {
            throw new InvalidOperationException("Add at least one included property.");
        }
        foreach (ContractPropertyDraft property in properties)
        {
            RequireIdentifier(property.PropertyName, "property name");
            if (!SupportedTypes.Contains(property.TypeName))
            {
                throw new InvalidOperationException("Unsupported generated property type: " + property.TypeName);
            }
            if (draft.Kind is ContractBuilderKind.Regex or ContractBuilderKind.Table
                && string.IsNullOrWhiteSpace(property.SourceName))
            {
                throw new InvalidOperationException("Source/group name is required for " + property.PropertyName + ".");
            }
        }
        if (properties.GroupBy(property => property.PropertyName, StringComparer.Ordinal).Any(group => group.Count() > 1))
        {
            throw new InvalidOperationException("Generated property names must be unique.");
        }
        if (draft.Kind == ContractBuilderKind.Regex)
        {
            if (string.IsNullOrWhiteSpace(draft.RegexPattern))
            {
                throw new InvalidOperationException("A regular expression pattern is required.");
            }
            Regex regex = new(draft.RegexPattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
            string[] groupNames = regex.GetGroupNames();
            string[] missing = properties.Select(property => property.SourceName)
                .Where(name => !groupNames.Contains(name, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (missing.Length > 0)
            {
                throw new InvalidOperationException("Regex does not define named group(s): " + string.Join(", ", missing));
            }
        }
    }

    private static void RequireIdentifier(string value, string description)
    {
        if (string.IsNullOrWhiteSpace(value)
            || !(char.IsLetter(value[0]) || value[0] == '_')
            || value.Skip(1).Any(character => !(char.IsLetterOrDigit(character) || character == '_')))
        {
            throw new InvalidOperationException("Invalid C# " + description + ": " + value);
        }
    }

    private static string Quote(string value)
        => "\"" + (value ?? "").Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}
