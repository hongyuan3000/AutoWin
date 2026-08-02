namespace WinAutomator.Contracts;

using System.Text;
using System.Text.RegularExpressions;

public static class TableTextParser
{
    public static ExtractedTable Parse(string text, TableTextOptions? options = null, string sourceName = "Text")
    {
        options ??= new TableTextOptions();
        text ??= "";
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
        char? delimiter = ResolveDelimiter(lines, options);
        List<List<string>> parsed = [];
        foreach (string line in lines)
        {
            if (options.SkipEmptyRows && string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            List<string> cells = delimiter.HasValue
                ? ParseDelimitedLine(line, delimiter.Value)
                : ParseWhitespaceLine(line);
            if (options.TrimCells)
            {
                cells = cells.Select(cell => cell.Trim()).ToList();
            }

            parsed.Add(cells);
            if (parsed.Count > Math.Clamp(options.MaximumRows, 1, 100000) + (options.HasHeader ? 1 : 0))
            {
                throw new InvalidOperationException("Text table exceeds the maximum row count of " + options.MaximumRows + ".");
            }
        }

        ExtractedTable table = new()
        {
            SourceKind = "Text",
            SourceName = sourceName ?? "Text",
            SourceLocator = delimiter.HasValue ? "Delimiter: " + FormatDelimiter(delimiter.Value) : "Whitespace columns"
        };
        if (parsed.Count == 0)
        {
            table.Warnings.Add("No table rows were found.");
            table.Normalize();
            return table;
        }

        int maximumColumns = parsed.Max(row => row.Count);
        int firstDataRow = 0;
        if (options.HasHeader)
        {
            table.Columns.AddRange(parsed[0]);
            firstDataRow = 1;
        }
        else
        {
            table.Columns.AddRange(Enumerable.Range(1, maximumColumns).Select(index => "Column" + index));
        }

        for (int i = firstDataRow; i < parsed.Count; i++)
        {
            table.Rows.Add(new ExtractedTableRow
            {
                SourceEvidence = "Line " + (i + 1),
                Cells = parsed[i].Select((cell, columnIndex) => new ExtractedTableCell
                {
                    ColumnIndex = columnIndex,
                    Text = cell,
                    RawText = cell,
                    SourceEvidence = "Line " + (i + 1) + ", column " + (columnIndex + 1)
                }).ToList()
            });
        }

        if (parsed.Any(row => row.Count != maximumColumns))
        {
            table.Warnings.Add("Rows have different column counts; missing cells were left empty.");
        }

        table.Normalize();
        return table;
    }

    private static char? ResolveDelimiter(string[] lines, TableTextOptions options)
    {
        return options.DelimiterMode switch
        {
            TableTextDelimiterMode.Tab => '\t',
            TableTextDelimiterMode.Comma => ',',
            TableTextDelimiterMode.Semicolon => ';',
            TableTextDelimiterMode.Pipe => '|',
            TableTextDelimiterMode.Whitespace => null,
            TableTextDelimiterMode.Custom when options.CustomDelimiter?.Length == 1 => options.CustomDelimiter[0],
            TableTextDelimiterMode.Custom => throw new InvalidOperationException("Custom table delimiter must be one character."),
            _ => DetectDelimiter(lines)
        };
    }

    private static char? DetectDelimiter(IEnumerable<string> lines)
    {
        string[] sample = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Take(20).ToArray();
        if (sample.Length == 0)
        {
            return '\t';
        }

        char[] candidates = ['\t', ',', ';', '|'];
        (char Delimiter, int Score)[] scores = candidates
            .Select(delimiter =>
            {
                int[] counts = sample.Select(line => CountDelimiterOutsideQuotes(line, delimiter)).ToArray();
                int positive = counts.Count(count => count > 0);
                int stable = counts.GroupBy(count => count).Max(group => group.Count());
                return (delimiter, positive * 100 + stable * 10 + counts.Sum());
            })
            .OrderByDescending(item => item.Item2)
            .ToArray();
        return scores[0].Score >= 110 ? scores[0].Delimiter : null;
    }

    private static int CountDelimiterOutsideQuotes(string line, char delimiter)
    {
        bool quoted = false;
        int count = 0;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (!quoted && line[i] == delimiter)
            {
                count++;
            }
        }

        return count;
    }

    private static List<string> ParseDelimitedLine(string line, char delimiter)
    {
        List<string> cells = [];
        StringBuilder current = new();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char character = line[i];
            if (character == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (!quoted && character == delimiter)
            {
                cells.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(character);
            }
        }

        if (quoted)
        {
            throw new InvalidOperationException("Text table contains an unterminated quoted value.");
        }

        cells.Add(current.ToString());
        return cells;
    }

    private static List<string> ParseWhitespaceLine(string line)
        => Regex.Split(line.Trim(), @"\s{2,}|\t+")
            .Where(cell => cell.Length > 0)
            .ToList();

    private static string FormatDelimiter(char delimiter)
        => delimiter == '\t' ? "tab" : delimiter.ToString();
}
