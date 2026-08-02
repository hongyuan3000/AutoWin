namespace WinAutomator.Contracts;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

public static class ContractSuggestionService
{
    private static readonly string[] IdentifierHeaderWords =
    [
        "id", "identifier", "code", "number", "no", "zip", "postal", "account", "invoice", "phone"
    ];

    public static ContractClassDraft SuggestTable(ExtractedTable table, string className = "TableRow")
    {
        ArgumentNullException.ThrowIfNull(table);
        table.Normalize();
        ContractClassDraft draft = new()
        {
            Kind = ContractBuilderKind.Table,
            ClassName = NormalizeIdentifier(className, "TableRow")
        };
        for (int columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
        {
            string header = table.Columns[columnIndex] ?? "";
            string[] values = table.Rows
                .Select(row => columnIndex < row.Cells.Count ? row.Cells[columnIndex].Text?.Trim() ?? "" : "")
                .ToArray();
            draft.Properties.Add(InferProperty(header, values));
        }

        return draft;
    }

    public static string NormalizeIdentifier(string value, string fallback = "Value")
    {
        string[] parts = Regex.Matches(value ?? "", @"[\p{L}\p{Nd}]+")
            .Select(match => match.Value)
            .ToArray();
        StringBuilder result = new();
        foreach (string part in parts)
        {
            if (part.Length == 0)
            {
                continue;
            }

            result.Append(char.ToUpperInvariant(part[0]));
            if (part.Length > 1)
            {
                result.Append(part[1..]);
            }
        }

        string name = result.Length == 0 ? fallback : result.ToString();
        if (!char.IsLetter(name[0]) && name[0] != '_')
        {
            name = "Value" + name;
        }

        return name;
    }

    private static ContractPropertyDraft InferProperty(string header, string[] values)
    {
        string safeHeader = header ?? "";
        string[] nonEmpty = values.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        bool nullable = nonEmpty.Length != values.Length;
        string type = "string";
        string reason = nonEmpty.Length == 0 ? "No non-empty samples were available." : "Mixed or textual values.";
        string normalizedHeader = Regex.Replace(safeHeader, @"[^\p{L}\p{Nd}]+", " ").Trim();
        bool identifierHeader = normalizedHeader.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(word => IdentifierHeaderWords.Contains(word, StringComparer.OrdinalIgnoreCase));
        bool hasLeadingZero = nonEmpty.Any(value => value.Length > 1 && value[0] == '0' && value.All(char.IsDigit));
        if (!identifierHeader && !hasLeadingZero && nonEmpty.Length > 0
            && nonEmpty.All(value => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
        {
            type = "int";
            reason = "Every non-empty sample is an invariant integer.";
        }
        else if (!identifierHeader && nonEmpty.Length > 0
            && nonEmpty.All(value => TryParseDecimal(value)))
        {
            type = "decimal";
            reason = "Every non-empty sample is a decimal or currency value.";
        }
        else if (nonEmpty.Length > 0 && nonEmpty.All(TryParseBoolean))
        {
            type = "bool";
            reason = "Every non-empty sample is Boolean-like.";
        }
        else if (nonEmpty.Length > 0
            && nonEmpty.All(value => DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out _)))
        {
            type = "DateTime";
            reason = "Every non-empty sample is a date/time value in the current culture.";
        }
        else if (nonEmpty.Length > 0 && nonEmpty.All(value => Guid.TryParse(value, out _)))
        {
            type = "Guid";
            reason = "Every non-empty sample is a GUID.";
        }
        else if (identifierHeader || hasLeadingZero)
        {
            reason = identifierHeader
                ? "The header appears to identify a code or identifier, so text is safer."
                : "At least one value has a leading zero that must be preserved.";
        }

        return new ContractPropertyDraft
        {
            SourceName = safeHeader,
            PropertyName = NormalizeIdentifier(safeHeader),
            TypeName = type,
            Nullable = nullable && type != "string",
            Required = !nullable,
            Samples = string.Join(" | ", nonEmpty.Distinct(StringComparer.Ordinal).Take(4)),
            Reason = reason
        };
    }

    private static bool TryParseDecimal(string value)
        => decimal.TryParse(value, NumberStyles.Number | NumberStyles.AllowCurrencySymbol, CultureInfo.InvariantCulture, out _)
            || decimal.TryParse(value, NumberStyles.Number | NumberStyles.AllowCurrencySymbol, CultureInfo.CurrentCulture, out _);

    private static bool TryParseBoolean(string value)
        => bool.TryParse(value, out _)
            || value.Trim().ToLowerInvariant() is "yes" or "no" or "y" or "n" or "0" or "1" or "checked" or "unchecked";
}
