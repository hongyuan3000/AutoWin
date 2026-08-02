namespace WinAutomator.UI;

using System.Collections.ObjectModel;
using System.Data;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using WinAutomator.Api;
using WinAutomator.Contracts;

public partial class ContractBuilderWindow : Window
{
    private readonly ObservableCollection<ContractPropertyDraft> simpleProperties = [];
    private readonly ObservableCollection<ContractPropertyDraft> regexProperties = [];
    private readonly ObservableCollection<ContractPropertyDraft> tableProperties = [];
    private readonly List<RegexSelection> regexSelections = [];
    private readonly string? configuredWorkspacePath;
    private ExtractedTable? extractedTable;
    private ContractBuilderKind selectedKind = ContractBuilderKind.Simple;

    public ContractBuilderWindow(string? configuredWorkspacePath = null)
    {
        this.configuredWorkspacePath = configuredWorkspacePath;
        InitializeComponent();
        this.gridSimpleProperties.ItemsSource = this.simpleProperties;
        this.gridRegexProperties.ItemsSource = this.regexProperties;
        this.gridTableProperties.ItemsSource = this.tableProperties;
        this.simpleProperties.Add(NewProperty("Name"));
        this.simpleProperties.Add(NewProperty("Value"));
        this.Loaded += (_, _) => TableSourceChanged(this, new RoutedEventArgs());
    }

    private void ContractKind_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, this.tabsKind))
        {
            return;
        }

        if (this.tabsKind.SelectedIndex is >= 0 and <= 2)
        {
            this.selectedKind = (ContractBuilderKind)this.tabsKind.SelectedIndex;
            this.txtStatus.Text = this.selectedKind switch
            {
                ContractBuilderKind.Simple => "Define public properties for a source-independent data model.",
                ContractBuilderKind.Regex => "Select fields in representative text or enter a .NET regex with named groups.",
                _ => "Acquire a sample table, review inferred mappings, then generate a reusable row contract."
            };
        }
    }

    private void AddProperty_Click(object sender, RoutedEventArgs e)
    {
        CommitGridEdits();
        this.simpleProperties.Add(NewProperty("Property" + (this.simpleProperties.Count + 1)));
        this.gridSimpleProperties.SelectedIndex = this.simpleProperties.Count - 1;
    }

    private void RemoveProperty_Click(object sender, RoutedEventArgs e)
    {
        if (this.gridSimpleProperties.SelectedItem is ContractPropertyDraft property)
        {
            this.simpleProperties.Remove(property);
        }
    }

    private void DefineRegexGroup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string sample = this.txtRegexSample.Text ?? "";
            int start = this.txtRegexSample.SelectionStart;
            int length = this.txtRegexSample.SelectionLength;
            if (length <= 0 || start < 0 || start + length > sample.Length)
            {
                throw new InvalidOperationException("Select the representative value in the sample text first.");
            }

            string groupName = ContractSuggestionService.NormalizeIdentifier(this.txtRegexGroupName.Text?.Trim() ?? "", "Field");
            if (this.regexSelections.Any(item => RangesOverlap(start, length, item.Start, item.Length)))
            {
                throw new InvalidOperationException("The selected field overlaps a field that is already defined.");
            }

            if (this.regexSelections.Any(item => string.Equals(item.Name, groupName, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("A visual field with that name is already defined.");
            }

            string typeName = GetComboText(this.comboRegexGroupType, "string");
            this.regexSelections.Add(new RegexSelection(start, length, groupName, typeName));
            this.regexProperties.Add(new ContractPropertyDraft
            {
                SourceName = groupName,
                PropertyName = groupName,
                TypeName = typeName,
                Nullable = false,
                Required = true,
                Samples = sample.Substring(start, length)
            });
            this.txtRegexPattern.Text = BuildVisualRegex(sample, this.regexSelections);
            this.txtRegexGroupName.Text = "Field" + (this.regexSelections.Count + 1);
            TestRegex();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void TestRegex_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            TestRegex();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void TestRegex()
    {
        string pattern = this.txtRegexPattern.Text ?? "";
        if (string.IsNullOrWhiteSpace(pattern))
        {
            throw new InvalidOperationException("Enter a .NET regular expression or define fields from the sample.");
        }

        Regex regex = new(pattern, RegexOptions.Multiline, TimeSpan.FromSeconds(2));
        string[] groups = regex.GetGroupNames().Where(name => !int.TryParse(name, out _)).ToArray();
        foreach (string group in groups)
        {
            if (!this.regexProperties.Any(property => string.Equals(property.SourceName, group, StringComparison.Ordinal)))
            {
                this.regexProperties.Add(new ContractPropertyDraft
                {
                    SourceName = group,
                    PropertyName = ContractSuggestionService.NormalizeIdentifier(group),
                    TypeName = "string",
                    Required = true
                });
            }
        }

        MatchCollection matches = regex.Matches(this.txtRegexSample.Text ?? "");
        StringBuilder report = new();
        report.AppendLine($"{matches.Count} match(es). Generated contracts support both first match and TransformAll.");
        foreach (Match match in matches.Cast<Match>().Take(20))
        {
            report.AppendLine();
            report.AppendLine($"Match {match.Index}: {match.Value}");
            foreach (string group in groups)
            {
                report.AppendLine($"  {group} = {match.Groups[group].Value}");
            }
        }

        if (matches.Count > 20)
        {
            report.AppendLine($"... {matches.Count - 20} more match(es)");
        }

        this.txtRegexResults.Text = report.ToString();
        this.txtStatus.Text = $"Regex is valid and found {matches.Count} match(es). Review property types before generating.";
    }

    private void ClearRegexGroups_Click(object sender, RoutedEventArgs e)
    {
        this.regexSelections.Clear();
        this.regexProperties.Clear();
        this.txtRegexPattern.Clear();
        this.txtRegexResults.Text = "Visual field definitions cleared. The sample text was preserved.";
        this.txtStatus.Text = "Select fields again or enter a regex directly.";
    }

    private void TableSourceChanged(object sender, RoutedEventArgs e)
    {
        if (this.panelTextSource is null || this.panelWebSource is null)
        {
            return;
        }

        bool web = this.radioTableWeb.IsChecked == true;
        this.panelWebSource.Visibility = web ? Visibility.Visible : Visibility.Collapsed;
        this.panelTextSource.Visibility = web ? Visibility.Collapsed : Visibility.Visible;
        if (web)
        {
            RefreshBrowsers();
        }
    }

    private void ReadTableClipboard_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                throw new InvalidOperationException("The clipboard does not contain text.");
            }

            this.txtTableText.Text = Clipboard.GetText();
            ParseTableText();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ParseTableText_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ParseTableText();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ParseTableText()
    {
        TableTextOptions options = ReadTableTextOptions();
        ApplyTable(WinTable.ReadText(this.txtTableText.Text ?? "", options, "Contract Builder text sample"));
    }

    private void BrowserSelectionChanged(object sender, SelectionChangedEventArgs e)
        => RefreshTabs();

    private void RefreshBrowserTabs_Click(object sender, RoutedEventArgs e)
        => RefreshBrowsers();

    private void ExtractWebTable_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (this.comboTabs.SelectedItem is not BrowserTabItem selected)
            {
                throw new InvalidOperationException("Choose a connected browser tab first.");
            }

            string selector = this.txtTableSelector.Text?.Trim() ?? "";
            if (selector.Length == 0)
            {
                throw new InvalidOperationException("Enter a CSS selector for the table or ARIA grid.");
            }

            ApplyTable(WinTable.ReadWeb(selected.Tab, selector));
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void RefreshBrowsers()
    {
        try
        {
            ChromiumBrowser? previous = (this.comboBrowsers.SelectedItem as BrowserItem)?.Browser;
            List<BrowserItem> items = WinChromium.GetConnectedBrowsers()
                .Select(browser => new BrowserItem(browser))
                .ToList();
            this.comboBrowsers.ItemsSource = items;
            this.comboBrowsers.SelectedItem = items.FirstOrDefault(item => ReferenceEquals(item.Browser, previous)) ?? items.FirstOrDefault();
            RefreshTabs();
            this.txtStatus.Text = items.Count == 0
                ? "No managed Chromium connection was found. Start or connect Edge/Chrome through WinAutomator, then refresh."
                : $"Found {items.Count} managed Chromium connection(s). Choose a tab and CSS selector.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void RefreshTabs()
    {
        try
        {
            if (this.comboBrowsers.SelectedItem is not BrowserItem browser)
            {
                this.comboTabs.ItemsSource = null;
                return;
            }

            List<BrowserTabItem> tabs = browser.Browser.GetTabs()
                .Where(tab => !string.IsNullOrWhiteSpace(tab.Url))
                .Select(tab => new BrowserTabItem(tab))
                .ToList();
            this.comboTabs.ItemsSource = tabs;
            this.comboTabs.SelectedItem = tabs.FirstOrDefault(tab => tab.Tab.IsActive()) ?? tabs.FirstOrDefault();
        }
        catch (Exception ex)
        {
            this.comboTabs.ItemsSource = null;
            this.txtStatus.Text = "Could not enumerate browser tabs: " + ex.Message;
        }
    }

    private void ApplyTable(ExtractedTable table)
    {
        table.Normalize();
        this.extractedTable = table;
        string suggestedName = string.Equals(this.txtClassName.Text, "NewContract", StringComparison.Ordinal)
            ? "TableRow"
            : this.txtClassName.Text;
        ContractClassDraft suggestion = ContractSuggestionService.SuggestTable(table, suggestedName);
        if (string.Equals(this.txtClassName.Text, "NewContract", StringComparison.Ordinal))
        {
            this.txtClassName.Text = suggestion.ClassName;
        }

        this.tableProperties.Clear();
        foreach (ContractPropertyDraft property in suggestion.Properties)
        {
            this.tableProperties.Add(property);
        }

        DataTable data = new();
        foreach (string column in table.Columns)
        {
            data.Columns.Add(column, typeof(string));
        }
        foreach (ExtractedTableRow row in table.Rows.Take(500))
        {
            DataRow dataRow = data.NewRow();
            for (int column = 0; column < table.Columns.Count; column++)
            {
                dataRow[column] = column < row.Cells.Count ? row.Cells[column].Text : "";
            }
            data.Rows.Add(dataRow);
        }
        this.gridTablePreview.ItemsSource = data.DefaultView;

        string warnings = table.Warnings.Count == 0 ? "" : " " + string.Join(" ", table.Warnings);
        this.txtStatus.Text = table.Summary + warnings + " Review inferred property types before generating.";
    }

    private void PreviewCode_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ContractClassDraft draft = CreateDraft();
            this.txtGeneratedCode.Text = ContractClassGenerator.Generate(draft);
            this.tabsKind.SelectedIndex = 3;
            this.txtStatus.Text = "Code preview generated. Return to the source tab to revise mappings, or generate the source file.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void GenerateSource_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ContractClassDraft draft = CreateDraft();
            this.txtGeneratedCode.Text = ContractClassGenerator.Generate(draft);
            ContractSourceWriteResult result = ContractClassGenerator.WriteNewSource(draft, this.configuredWorkspacePath);
            this.txtStatus.Text = result.Message;
            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Source not replaced", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void BuildAndLoad_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.txtStatus.Text = "Building the global contract library...";
            ContractWorkspaceBuildResult result = ContractWorkspaceService.BuildAndLoad(this.configuredWorkspacePath);
            this.txtStatus.Text = result.Message;
            if (!result.Success)
            {
                MessageBox.Show(this, result.Message + Environment.NewLine + Environment.NewLine + result.BuildOutput,
                    "Contract build failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else if (result.RestartRequired)
            {
                MessageBox.Show(this, result.Message, "Restart required", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void OpenWorkspace_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string workspace = ContractWorkspaceService.EnsureWorkspace(this.configuredWorkspacePath);
            Process.Start(new ProcessStartInfo { FileName = workspace, UseShellExecute = true });
            this.txtStatus.Text = "Opened " + workspace;
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private ContractClassDraft CreateDraft()
    {
        CommitGridEdits();
        IReadOnlyCollection<ContractPropertyDraft> source = this.selectedKind switch
        {
            ContractBuilderKind.Regex => this.regexProperties,
            ContractBuilderKind.Table => this.tableProperties,
            _ => this.simpleProperties
        };
        if (this.selectedKind == ContractBuilderKind.Table && this.extractedTable is null)
        {
            throw new InvalidOperationException("Acquire a representative table before generating a table contract.");
        }

        return new ContractClassDraft
        {
            Kind = this.selectedKind,
            Namespace = this.txtNamespace.Text?.Trim() ?? "",
            ClassName = this.txtClassName.Text?.Trim() ?? "",
            RegexPattern = this.txtRegexPattern.Text ?? "",
            TableTextOptions = ReadTableTextOptions(),
            Properties = source.Select(CloneProperty).ToList()
        };
    }

    private TableTextOptions ReadTableTextOptions()
    {
        string modeText = GetComboText(this.comboDelimiter, "Automatic");
        return new TableTextOptions
        {
            DelimiterMode = Enum.TryParse(modeText, ignoreCase: true, out TableTextDelimiterMode mode)
                ? mode
                : TableTextDelimiterMode.Automatic,
            HasHeader = this.chkTableHeader.IsChecked == true
        };
    }

    private void CommitGridEdits()
    {
        foreach (DataGrid grid in new[] { this.gridSimpleProperties, this.gridRegexProperties, this.gridTableProperties })
        {
            _ = grid.CommitEdit(DataGridEditingUnit.Cell, true);
            _ = grid.CommitEdit(DataGridEditingUnit.Row, true);
        }
    }

    private void ShowError(Exception exception)
    {
        this.txtStatus.Text = exception.Message;
        MessageBox.Show(this, exception.Message, "Contract Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static ContractPropertyDraft NewProperty(string name) => new()
    {
        PropertyName = name,
        SourceName = name,
        TypeName = "string",
        Required = true
    };

    private static ContractPropertyDraft CloneProperty(ContractPropertyDraft source) => new()
    {
        Include = source.Include,
        SourceName = source.SourceName,
        PropertyName = source.PropertyName,
        TypeName = source.TypeName,
        Nullable = source.Nullable,
        Required = source.Required,
        Samples = source.Samples,
        Reason = source.Reason
    };

    private static string GetComboText(ComboBox combo, string fallback)
        => (combo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? combo.Text ?? fallback;

    private static bool RangesOverlap(int firstStart, int firstLength, int secondStart, int secondLength)
        => firstStart < secondStart + secondLength && secondStart < firstStart + firstLength;

    private static string BuildVisualRegex(string sample, IEnumerable<RegexSelection> selections)
    {
        StringBuilder pattern = new();
        int position = 0;
        foreach (RegexSelection selection in selections.OrderBy(item => item.Start))
        {
            pattern.Append(EscapeLiteral(sample[position..selection.Start]));
            pattern.Append("(?<").Append(selection.Name).Append('>').Append(PatternForType(selection.TypeName)).Append(')');
            position = selection.Start + selection.Length;
        }
        pattern.Append(EscapeLiteral(sample[position..]));
        return pattern.ToString();
    }

    private static string EscapeLiteral(string value)
        => Regex.Escape(value).Replace(@"\ ", @"\s+", StringComparison.Ordinal);

    private static string PatternForType(string typeName) => typeName switch
    {
        "int" => @"[-+]?\d+",
        "decimal" or "double" => @"[-+]?(?:\d[\d,]*)(?:\.\d+)?",
        "bool" => @"(?:true|false)",
        "Guid" => @"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}",
        _ => @".+?"
    };

    private sealed record RegexSelection(int Start, int Length, string Name, string TypeName);

    private sealed record BrowserItem(ChromiumBrowser Browser)
    {
        public string DisplayName => $"{this.Browser.Kind} ({this.Browser.Host}:{this.Browser.Port})";
    }

    private sealed record BrowserTabItem(ChromiumTab Tab)
    {
        public string DisplayName => string.IsNullOrWhiteSpace(this.Tab.Title) ? this.Tab.Url : this.Tab.Title;
    }
}
