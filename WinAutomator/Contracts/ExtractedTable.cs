namespace WinAutomator.Contracts;

using System.Globalization;

[Serializable]
public sealed class ExtractedTable
{
    public string SourceKind { get; set; } = "";

    public string SourceName { get; set; } = "";

    public string SourceLocator { get; set; } = "";

    public DateTimeOffset ExtractedAt { get; set; } = DateTimeOffset.Now;

    public List<string> Columns { get; set; } = [];

    public List<ExtractedTableRow> Rows { get; set; } = [];

    public List<string> Warnings { get; set; } = [];

    public int ColumnCount => this.Columns.Count;

    public int RowCount => this.Rows.Count;

    public string Summary => this.SourceKind + ": " + this.RowCount + " row(s) x " + this.ColumnCount + " column(s)"
        + (this.Warnings.Count == 0 ? "" : "; " + this.Warnings.Count + " warning(s)");

    public void Normalize()
    {
        this.Columns = MakeUniqueColumns(this.Columns, this.Rows.Count == 0 ? 0 : this.Rows.Max(row => row.Cells.Count));
        for (int rowIndex = 0; rowIndex < this.Rows.Count; rowIndex++)
        {
            ExtractedTableRow row = this.Rows[rowIndex];
            row.Index = rowIndex;
            row.AttachColumns(this.Columns);
            while (row.Cells.Count < this.Columns.Count)
            {
                row.Cells.Add(new ExtractedTableCell { ColumnIndex = row.Cells.Count });
            }
        }
    }

    public void RequireColumns(params string[] columnNames)
    {
        string[] missing = (columnNames ?? [])
            .Where(name => !this.Columns.Any(column => string.Equals(column, name, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException("Table is missing required column(s): " + string.Join(", ", missing));
        }
    }

    private static List<string> MakeUniqueColumns(IEnumerable<string> columns, int minimumCount)
    {
        List<string> result = [];
        Dictionary<string, int> counts = new(StringComparer.OrdinalIgnoreCase);
        int index = 0;
        foreach (string source in columns ?? [])
        {
            index++;
            string name = string.IsNullOrWhiteSpace(source) ? "Column" + index : source.Trim();
            counts.TryGetValue(name, out int count);
            count++;
            counts[name] = count;
            result.Add(count == 1 ? name : name + " " + count);
        }

        while (result.Count < minimumCount)
        {
            result.Add("Column" + (result.Count + 1));
        }

        return result;
    }
}

[Serializable]
public sealed class ExtractedTableRow
{
    [NonSerialized]
    private IReadOnlyList<string>? columns;

    public int Index { get; set; }

    public string SourceEvidence { get; set; } = "";

    public List<ExtractedTableCell> Cells { get; set; } = [];

    public string Get(string columnName)
    {
        int index = FindColumn(columnName);
        return index >= 0 && index < this.Cells.Count ? this.Cells[index].Text : "";
    }

    public string GetAny(params string[] columnNames)
    {
        foreach (string name in columnNames ?? [])
        {
            int index = FindColumn(name);
            if (index >= 0 && index < this.Cells.Count)
            {
                return this.Cells[index].Text;
            }
        }

        return "";
    }

    public int GetInt32(string columnName, string cultureName = "")
        => int.Parse(RequireValue(columnName), NumberStyles.Integer, ResolveCulture(cultureName));

    public int? GetNullableInt32(string columnName, string cultureName = "")
        => string.IsNullOrWhiteSpace(Get(columnName)) ? null : GetInt32(columnName, cultureName);

    public decimal GetDecimal(string columnName, string cultureName = "")
    {
        string value = RequireValue(columnName);
        NumberStyles styles = NumberStyles.Number | NumberStyles.AllowCurrencySymbol;
        if (!string.IsNullOrWhiteSpace(cultureName))
        {
            return decimal.Parse(value, styles, ResolveCulture(cultureName));
        }

        foreach (CultureInfo culture in DefaultParsingCultures())
        {
            if (decimal.TryParse(value, styles, culture, out decimal parsed))
            {
                return parsed;
            }
        }

        throw new FormatException("Value '" + value + "' in column '" + columnName + "' is not a decimal or currency value.");
    }

    public decimal? GetNullableDecimal(string columnName, string cultureName = "")
        => string.IsNullOrWhiteSpace(Get(columnName)) ? null : GetDecimal(columnName, cultureName);

    public double GetDouble(string columnName, string cultureName = "")
        => double.Parse(RequireValue(columnName), NumberStyles.Float | NumberStyles.AllowThousands, ResolveCulture(cultureName));

    public double? GetNullableDouble(string columnName, string cultureName = "")
        => string.IsNullOrWhiteSpace(Get(columnName)) ? null : GetDouble(columnName, cultureName);

    public DateTime GetDateTime(string columnName, string cultureName = "")
    {
        string value = RequireValue(columnName);
        if (!string.IsNullOrWhiteSpace(cultureName))
        {
            return DateTime.Parse(value, ResolveCulture(cultureName), DateTimeStyles.AllowWhiteSpaces);
        }

        foreach (CultureInfo culture in DefaultParsingCultures())
        {
            if (DateTime.TryParse(value, culture, DateTimeStyles.AllowWhiteSpaces, out DateTime parsed))
            {
                return parsed;
            }
        }

        throw new FormatException("Value '" + value + "' in column '" + columnName + "' is not a date/time value.");
    }

    public DateTime? GetNullableDateTime(string columnName, string cultureName = "")
        => string.IsNullOrWhiteSpace(Get(columnName)) ? null : GetDateTime(columnName, cultureName);

    public bool GetBoolean(string columnName)
    {
        string value = RequireValue(columnName).Trim();
        if (bool.TryParse(value, out bool parsed))
        {
            return parsed;
        }

        return value.ToLowerInvariant() switch
        {
            "yes" or "y" or "1" or "checked" => true,
            "no" or "n" or "0" or "unchecked" => false,
            _ => throw new FormatException("Value '" + value + "' is not a Boolean.")
        };
    }

    public bool? GetNullableBoolean(string columnName)
        => string.IsNullOrWhiteSpace(Get(columnName)) ? null : GetBoolean(columnName);

    public Guid GetGuid(string columnName) => Guid.Parse(RequireValue(columnName));

    public Guid? GetNullableGuid(string columnName)
        => string.IsNullOrWhiteSpace(Get(columnName)) ? null : GetGuid(columnName);

    internal void AttachColumns(IReadOnlyList<string> attachedColumns)
    {
        this.columns = attachedColumns;
        for (int i = 0; i < this.Cells.Count; i++)
        {
            this.Cells[i].ColumnIndex = i;
            this.Cells[i].ColumnName = i < attachedColumns.Count ? attachedColumns[i] : "Column" + (i + 1);
        }
    }

    private int FindColumn(string columnName)
    {
        if (this.columns is null)
        {
            this.columns = this.Cells.Select(cell => cell.ColumnName).ToArray();
        }

        for (int i = 0; i < this.columns.Count; i++)
        {
            if (string.Equals(this.columns[i], columnName?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private string RequireValue(string columnName)
    {
        string value = Get(columnName);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException("Column '" + columnName + "' is empty in table row " + (this.Index + 1) + ".");
        }

        return value.Trim();
    }

    private static CultureInfo ResolveCulture(string cultureName)
        => string.IsNullOrWhiteSpace(cultureName)
            ? CultureInfo.InvariantCulture
            : CultureInfo.GetCultureInfo(cultureName.Trim());

    private static IEnumerable<CultureInfo> DefaultParsingCultures()
    {
        yield return CultureInfo.InvariantCulture;
        if (!Equals(CultureInfo.CurrentCulture, CultureInfo.InvariantCulture))
        {
            yield return CultureInfo.CurrentCulture;
        }
        if (!string.Equals(CultureInfo.CurrentCulture.Name, "en-US", StringComparison.OrdinalIgnoreCase))
        {
            yield return CultureInfo.GetCultureInfo("en-US");
        }
    }
}

[Serializable]
public sealed class ExtractedTableCell
{
    public int ColumnIndex { get; set; }

    public string ColumnName { get; set; } = "";

    public string Text { get; set; } = "";

    public string RawText { get; set; } = "";

    public string SourceEvidence { get; set; } = "";

    public double? Confidence { get; set; }
}

public enum TableTextDelimiterMode
{
    Automatic,
    Tab,
    Comma,
    Semicolon,
    Pipe,
    Whitespace,
    Custom
}

[Serializable]
public sealed class TableTextOptions
{
    public TableTextDelimiterMode DelimiterMode { get; set; } = TableTextDelimiterMode.Automatic;

    public string CustomDelimiter { get; set; } = "";

    public bool HasHeader { get; set; } = true;

    public bool TrimCells { get; set; } = true;

    public bool SkipEmptyRows { get; set; } = true;

    public int MaximumRows { get; set; } = 10000;
}

[Serializable]
public sealed class TableContractOptions
{
    public TableTextOptions Text { get; set; } = new();

    public string[] RequiredColumns { get; set; } = [];
}
