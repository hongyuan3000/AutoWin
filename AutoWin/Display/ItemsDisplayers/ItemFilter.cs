using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AutoWin.DynType;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.ComponentModel;
using System.Windows.Data;
using System.Text.RegularExpressions;

namespace AutoWin.Display;

[Serializable]
public class ItemFilter
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    internal protected ItemsDisplayer MyDisplayer;

    [DisplayMemberDyn(DisplayName = "How To Filter", DisplayOrder = -100, Tooltip = "Short guide for common ItemFilter patterns.")]
    public string Help =>
        "Choose a column, set FilterValue, then Apply Filter. " +
        "Use simple text for contains; use & for required text, | for alternatives, and ! to exclude. " +
        "For loaded classes, filter the Item column, for example: AutoWin & !Tests. " +
        "To search multiple columns, use Add Next with relation Or, for example Key or Value. " +
        "Use Negate on the next filter for And Not or Or Not; use Xor when exactly one filter should match. " +
        "Use Clear Next to remove the chained filter. " +
        "Use * only when you need to search every visible column.";

    private string m_status = "Ready.";

    [DisplayMemberDyn(DisplayName = "Status", DisplayOrder = -90, Tooltip = "Last ItemFilter action status.")]
    public string Status => this.m_status;

[SelectMemberActionDyn("GetColumnHeaderStrs")]
    public string FullColumnHeaderStr = "*";
    public EnumFilterOps FilterOp = EnumFilterOps.Contains;
    private bool m_isEnabled = true;
    public bool Active
    {
        get => this.m_isEnabled;
        set
        {
            if (this.m_isEnabled != value)
            {
                this.m_isEnabled = value;
                if (this.MyDisplayer != null) this.MyDisplayer.Refresh();
            }
        }
    }

    [DisplayMemberDyn(DisplayName = "Not", Tooltip = "Invert this filter result. Use this with Next Relation And or Or for And Not / Or Not.")]
    public bool Negate = false;
[RunMemberActionDyn("Current", ToolTip = "Get value from selected item")]
[AutoSetMemberActionDyn("First", ToolTip = "Get value from first item", DisplayName = "Use First")]
    public object FilterValue = "";

[RunMemberActionDyn("AddNextFilter", "Add Next", ToolTip = "Create one chained filter after this filter.")]
[RunMemberActionDyn("ClearNextFilter", "Clear Next", ToolTip = "Remove the chained filter after this filter.")]
    public ItemFilter NextFilter;

    [DisplayMemberDyn(DisplayName = "Next Relation", Tooltip = "How this filter combines with NextFilter: And, Or, or Xor.")]
    public EnumNextFilterRelations NextFilterRelation;

    [NonSerialized]
    private List<ColumnBindingPathInfo> m_filterColumns;
    [NonSerialized]
    private Regex m_regex;
    [NonSerialized]
    private List<ContainsFilterToken> m_containsTokens;
    [NonSerialized]
    private Dictionary<DynHost, Dictionary<string, object>> m_memberValueCache;
    [NonSerialized]
    private Dictionary<Type, object> m_convertedFilterValues;
    [NonSerialized]
    private HashSet<Type> m_failedConversionTypes;
    [NonSerialized]
    private IReadOnlyList<ColumnBindingPathInfo> m_availableColumns;
    [NonSerialized]
    private bool m_hasOwnFilterCriteria;
    [NonSerialized]
    private string m_filterValueText;

    internal bool HasFilterCriteria()
    {
        if (!this.Active)
        {
            return false;
        }

        if (HasOwnFilterCriteria())
        {
            return true;
        }

        return this.NextFilter?.HasFilterCriteria() == true;
    }

    private bool HasOwnFilterCriteria()
    {
        if (this.Negate)
        {
            return true;
        }

        return this.FilterOp switch
        {
            EnumFilterOps.PassAll => false,
            EnumFilterOps.Contains => !IsBlankFilterValue(),
            EnumFilterOps.RegExMatch => !IsBlankFilterValue(),
            EnumFilterOps.EqualTo => true,
            EnumFilterOps.LessThan => true,
            EnumFilterOps.GreaterThan => true,
            _ => true,
        };
    }

    private bool IsBlankFilterValue()
    {
        return this.FilterValue is null || string.IsNullOrWhiteSpace(this.FilterValue.ToString());
    }

    protected List<string> GetColumnHeaderStrs()
    {
        List<string> headerStrs = new();
        headerStrs.Add("*");
        foreach (DataGridColumn col in this.MyDisplayer.dgItems.Columns)
        {
            if (TryGetColumnInfo(col, out ColumnBindingPathInfo info))
            {
                headerStrs.Add(info.FullHeaderStr);
            }
        }
        return headerStrs;
    }

    public ItemFilter(ItemsDisplayer myDisplayer)
    {
        this.MyDisplayer = myDisplayer;
    }

    internal bool PreferColumn(string fullColumnHeaderStr)
    {
        if (this.FullColumnHeaderStr != "*")
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(fullColumnHeaderStr))
        {
            return false;
        }

        if (!GetColumnHeaderStrs().Contains(fullColumnHeaderStr))
        {
            return false;
        }

        this.FullColumnHeaderStr = fullColumnHeaderStr;
        return true;
    }

    [InlineActionDyn(DisplayName = "Apply Filter", ToolTip = "Apply this filter to the current list.")]
    public void ApplyFilter()
    {
        SetStatus("Filter applied.");
        this.m_isEnabled = true;
        if (this.MyDisplayer != null) this.MyDisplayer.Refresh();
    }

    [InlineActionDyn(DisplayName = "Reset Filter", ToolTip = "Clear this filter and remove the chained next filter.")]
    public void ResetFilter()
    {
        this.FullColumnHeaderStr = "*";
        this.FilterOp = EnumFilterOps.Contains;
        this.m_isEnabled = true;
        this.Negate = false;
        this.FilterValue = "";
        this.NextFilter = null;
        this.NextFilterRelation = EnumNextFilterRelations.And;
        SetStatus("Filter reset.");
        ResetPreparedState();
        if (this.MyDisplayer != null) this.MyDisplayer.Refresh();
        RefreshFilterDisplay();
    }

    internal void Prepare()
    {
        using IDisposable measure = PerformanceTrace.Measure($"Prepare item filter: {this.MyDisplayer?.GetType().Name}");
        Prepare(
            new Dictionary<DynHost, Dictionary<string, object>>(),
            GetAvailableColumns());
    }

    private void Prepare(
        Dictionary<DynHost, Dictionary<string, object>> memberValueCache,
        IReadOnlyList<ColumnBindingPathInfo> availableColumns)
    {
        this.m_memberValueCache = memberValueCache;
        this.m_convertedFilterValues = new();
        this.m_failedConversionTypes = new();
        this.m_availableColumns = availableColumns;
        this.m_hasOwnFilterCriteria = HasOwnFilterCriteria();
        this.m_filterValueText = this.FilterValue?.ToString() ?? "";
        if (this.m_hasOwnFilterCriteria)
        {
            this.m_filterColumns = GetMatchingColumns(availableColumns);
            PrepareContainsFilter();
            PrepareRegex();
        }
        else
        {
            this.m_filterColumns = new();
            this.m_containsTokens = null;
            this.m_regex = null;
        }

        if (this.NextFilter is not null)
        {
            this.NextFilter.MyDisplayer = this.MyDisplayer;
            this.NextFilter.Prepare(memberValueCache, availableColumns);
        }
    }

    private List<ColumnBindingPathInfo> GetAvailableColumns()
    {
        List<ColumnBindingPathInfo> columns = new();
        if (this.MyDisplayer is null)
        {
            return columns;
        }

        foreach (DataGridColumn col in this.MyDisplayer.dgItems.Columns)
        {
            if (!TryGetColumnInfo(col, out ColumnBindingPathInfo info))
            {
                continue;
            }

            columns.Add(info);
        }

        return columns;
    }

    private List<ColumnBindingPathInfo> GetMatchingColumns(IReadOnlyList<ColumnBindingPathInfo> availableColumns)
    {
        List<ColumnBindingPathInfo> columns = new();
        foreach (ColumnBindingPathInfo info in availableColumns)
        {
            if (this.FullColumnHeaderStr == "*" || this.FullColumnHeaderStr == info.FullHeaderStr)
            {
                columns.Add(info);
                if (this.FullColumnHeaderStr != "*")
                {
                    break;
                }
            }
        }

        return columns;
    }

    private static bool TryGetColumnInfo(DataGridColumn col, out ColumnBindingPathInfo info)
    {
        info = null;
        if (col?.Header is not DataGridColumnHeader header)
        {
            return false;
        }

        info = header.Tag as ColumnBindingPathInfo;
        return info is not null;
    }

    private void PrepareRegex()
    {
        this.m_regex = null;
        if (this.FilterOp != EnumFilterOps.RegExMatch || this.FilterValue is null)
        {
            return;
        }

        string regexPattern = this.m_filterValueText;
        if (string.IsNullOrEmpty(regexPattern))
        {
            return;
        }

        try
        {
            this.m_regex = new Regex(regexPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        }
        catch (ArgumentException)
        {
            this.m_regex = null;
        }
    }

    private void PrepareContainsFilter()
    {
        this.m_containsTokens = null;
        if (this.FilterOp != EnumFilterOps.Contains || this.FilterValue is null)
        {
            return;
        }

        this.m_containsTokens = ParseContainsFilter(this.m_filterValueText);
    }


    //[InLineMethodDyn]
    private void AddNextFilter()
    {
        if (this.NextFilter is null)
        {
            this.NextFilter = new(this.MyDisplayer);
            SetStatus("Next filter added.");
        }
        else
        {
            SetStatus("Next filter already exists.");
        }
    }

    private void ResetPreparedState()
    {
        this.m_filterColumns = null;
        this.m_regex = null;
        this.m_containsTokens = null;
        this.m_memberValueCache = null;
        this.m_convertedFilterValues = null;
        this.m_failedConversionTypes = null;
        this.m_availableColumns = null;
        this.m_hasOwnFilterCriteria = false;
        this.m_filterValueText = null;
    }

    private void ClearNextFilter()
    {
        this.NextFilter = null;
        SetStatus("Next filter cleared.");
    }

    //[InLineMethodDyn(Tooltip ="Apply Filter on list.")]
    //public void Apply()
    //{
    //    this.IsDisabled = false;
    //    this.MyDisplayer.Refresh();
    //}

    //[InLineMethodDyn(ToolTip ="Set filtered value to current selected")]
    private void Current()
    {
        if (!TryGetSelectedItem(out object selectedItem))
        {
            return;
        }

        if (!TryGetSelectedColumnInfo(out ColumnBindingPathInfo info2))
        {
            return;
        }

        if (TryReadColumnValue(selectedItem, info2, out object value))
        {
            this.FilterValue = value;
            SetStatus($"Filter value set from selected {info2.FullHeaderStr}.");
            RefreshFilterDisplay();
        }
    }

    private void RefreshFilterDisplay()
    {
        this.MyDisplayer?.tdDetail?.Nodes.ReDisplayRootData(this);
    }

    private object First()
    {
        if (!TryGetFirstItem(out object firstItem))
        {
            return null;
        }

        if (!TryGetSelectedColumnInfo(out ColumnBindingPathInfo info2))
        {
            return null;
        }

        if (TryReadColumnValue(firstItem, info2, out object value))
        {
            SetStatus($"Filter value read from first {info2.FullHeaderStr}.");
            RefreshFilterDisplay();
            return value;
        }

        return null;
    }

    private void SetStatus(string status)
    {
        this.m_status = string.IsNullOrWhiteSpace(status) ? "Ready." : status;
    }

    private bool TryGetSelectedItem(out object selectedItem)
    {
        selectedItem = null;
        if (this.MyDisplayer?.dgItems is null)
        {
            SetStatus("Filter is not attached to a list.");
            RefreshFilterDisplay();
            return false;
        }

        selectedItem = this.MyDisplayer.dgItems.SelectedItem;
        if (selectedItem is null)
        {
            SetStatus("No selected item.");
            RefreshFilterDisplay();
            return false;
        }

        return true;
    }

    private bool TryGetFirstItem(out object firstItem)
    {
        firstItem = null;
        if (this.MyDisplayer?.dgItems is null)
        {
            SetStatus("Filter is not attached to a list.");
            RefreshFilterDisplay();
            return false;
        }

        if (this.MyDisplayer.dgItems.Items.Count == 0)
        {
            SetStatus("No items.");
            RefreshFilterDisplay();
            return false;
        }

        firstItem = this.MyDisplayer.dgItems.Items[0];
        return true;
    }

    private bool TryGetSelectedColumnInfo(out ColumnBindingPathInfo info)
    {
        info = null;
        if (this.MyDisplayer?.dgItems is null)
        {
            SetStatus("Filter is not attached to a list.");
            RefreshFilterDisplay();
            return false;
        }

        if (string.IsNullOrWhiteSpace(this.FullColumnHeaderStr) || this.FullColumnHeaderStr == "*")
        {
            SetStatus("Choose one column before using this action.");
            RefreshFilterDisplay();
            return false;
        }

        foreach (DataGridColumn col in this.MyDisplayer.dgItems.Columns)
        {
            if (!TryGetColumnInfo(col, out ColumnBindingPathInfo columnInfo))
            {
                continue;
            }

            if (this.FullColumnHeaderStr == columnInfo.FullHeaderStr)
            {
                info = columnInfo;
                return true;
            }
        }

        SetStatus($"Column not found: {this.FullColumnHeaderStr}.");
        RefreshFilterDisplay();
        return false;
    }

    private bool TryReadColumnValue(object item, ColumnBindingPathInfo info, out object value)
    {
        value = null;
        try
        {
            value = MemberPath.GetMemberPathValue(item, typeof(DynHost), info.MemberPath, null);
            return true;
        }
        catch (Exception ex)
        {
            SetStatus($"Could not read {info.FullHeaderStr}: {ex.Message}");
            RefreshFilterDisplay();
            return false;
        }
    }


    private bool filterItem(object item1)
    {
        bool passedFilter = false;
        switch (this.FilterOp)
        {
            case EnumFilterOps.PassAll:
                passedFilter = true;
                break;
            case EnumFilterOps.Contains:
                if (this.FilterValue == null)
                {
                    passedFilter = true;
                }
                else
                {
                    passedFilter = item1 != null && MatchesContainsFilter(item1.ToString());
                }
                break;
            case EnumFilterOps.EqualTo:
                if (item1 == null)
                {
                    passedFilter = this.FilterValue == null;
                }
                else
                {
                    if (TryGetConvertedFilterValue(item1.GetType(), out object item2))
                    {
                        passedFilter = object.Equals(item1, item2);
                    }

                    passedFilter |= string.Equals(item1.ToString(), this.m_filterValueText ?? "", StringComparison.OrdinalIgnoreCase);
                }
                break;
            case EnumFilterOps.RegExMatch:
                if (this.FilterValue is null)
                {
                    passedFilter = false;
                }
                else
                {
                    try
                    {
                        passedFilter = this.m_regex?.IsMatch(item1?.ToString() ?? "") == true;
                    }
                    catch (RegexMatchTimeoutException)
                    {
                        passedFilter = false;
                    }
                }

                break;
            case EnumFilterOps.LessThan:
                if (item1 == null)
                {
                    passedFilter = false;
                }
                else
                {
                    if (item1 is IComparable)
                    {
                        if (TryGetConvertedFilterValue(item1.GetType(), out object item2))
                        {
                            passedFilter = ((IComparable)item1).CompareTo(item2) < 0;
                            break;
                        }
                    }
                    passedFilter = string.CompareOrdinal(item1.ToString(), this.m_filterValueText ?? "") < 0;
                }
                break;
            case EnumFilterOps.GreaterThan:
                if (item1 == null)
                {
                    passedFilter = false;
                }
                else
                {
                    if (item1 is IComparable)
                    {
                        if (TryGetConvertedFilterValue(item1.GetType(), out object item2))
                        {
                            passedFilter = ((IComparable)item1).CompareTo(item2) > 0;
                            break;
                        }
                    }
                    passedFilter = string.CompareOrdinal(item1.ToString(), this.m_filterValueText ?? "") > 0;
                }
                break;
            default:
                return false;
        }
        return passedFilter;
    }

    private bool TryGetConvertedFilterValue(Type targetType, out object convertedValue)
    {
        convertedValue = null;
        this.m_convertedFilterValues ??= new();
        this.m_failedConversionTypes ??= new();
        if (this.m_failedConversionTypes.Contains(targetType))
        {
            return false;
        }

        if (this.m_convertedFilterValues.TryGetValue(targetType, out convertedValue))
        {
            return true;
        }

        try
        {
            convertedValue = Microsoft.VisualBasic.Conversion.CTypeDynamic(this.FilterValue, targetType);
            this.m_convertedFilterValues[targetType] = convertedValue;
            return true;
        }
        catch (Exception)
        {
            this.m_failedConversionTypes.Add(targetType);
            return false;
        }
    }

    private bool MatchesContainsFilter(string input)
    {
        if (this.m_containsTokens is null)
        {
            this.m_containsTokens = ParseContainsFilter(this.m_filterValueText);
        }

        if (this.m_containsTokens.Count == 0)
        {
            return true;
        }

        if (this.m_containsTokens.Count == 1)
        {
            ContainsFilterToken token = this.m_containsTokens[0];
            bool contains = (input ?? "").IndexOf(token.Text, StringComparison.OrdinalIgnoreCase) >= 0;
            return token.Negate ? !contains : contains;
        }

        string normalizedInput = input ?? "";
        bool result = true;
        bool sawToken = false;
        foreach (ContainsFilterToken token in this.m_containsTokens)
        {
            bool contains = normalizedInput.IndexOf(token.Text, StringComparison.OrdinalIgnoreCase) >= 0;
            bool value = token.Negate ? !contains : contains;
            if (token.Relation == '|')
            {
                result |= value;
            }
            else
            {
                result &= value;
            }
            sawToken = true;
        }

        return sawToken ? result : true;
    }

    private static List<ContainsFilterToken> ParseContainsFilter(string filter)
    {
        List<ContainsFilterToken> tokens = new();
        if (string.IsNullOrWhiteSpace(filter))
        {
            return tokens;
        }

        int index = 0;
        while (index < filter.Length)
        {
            char relation = '&';
            bool negate = false;
            SkipWhitespace(filter, ref index);
            if (index < filter.Length && (filter[index] == '&' || filter[index] == '|'))
            {
                relation = filter[index];
                index++;
                SkipWhitespace(filter, ref index);
            }

            if (index < filter.Length && filter[index] == '!')
            {
                negate = true;
                index++;
            }

            int start = index;
            while (index < filter.Length && filter[index] != '&' && filter[index] != '|')
            {
                index++;
            }

            string token = filter[start..index].Trim();
            if (string.IsNullOrWhiteSpace(token))
            {
                continue;
            }

            tokens.Add(new ContainsFilterToken(relation, negate, token));
        }

        return tokens;
    }

    private static void SkipWhitespace(string value, ref int index)
    {
        while (index < value.Length && char.IsWhiteSpace(value[index]))
        {
            index++;
        }
    }

    public bool IsFilterOk(DynHost host)
    {
        if (!this.Active) return true;
        if (host is null) return false;
        if (this.m_filterColumns is null)
        {
            Prepare();
        }

        bool passedFilter = this.m_hasOwnFilterCriteria ? IsOwnFilterOk(host) : GetNextFilterNeutralValue();
        if (this.NextFilter is not null)
        {
            switch (this.NextFilterRelation)
            {
                case EnumNextFilterRelations.And:
                    if (!passedFilter) break;
                    passedFilter &= this.NextFilter.IsFilterOk(host);
                    break;
                case EnumNextFilterRelations.Or:
                    if (passedFilter) break;
                    passedFilter |= this.NextFilter.IsFilterOk(host);
                    break;
                case EnumNextFilterRelations.Xor:
                    passedFilter ^= this.NextFilter.IsFilterOk(host);
                    break;
                default:
                    break;
            }
        }
        return passedFilter;
    }

    private bool IsOwnFilterOk(DynHost host)
    {
        bool passedFilter = false;
        foreach (ColumnBindingPathInfo info1 in this.m_filterColumns)
        {
            object item1 = GetCachedMemberPathValue(host, info1);
            passedFilter = filterItem(item1);
            if (passedFilter || this.FullColumnHeaderStr != "*") break;
        }

        if (this.Negate) passedFilter = !passedFilter;
        return passedFilter;
    }

    private bool GetNextFilterNeutralValue()
    {
        return this.NextFilterRelation switch
        {
            EnumNextFilterRelations.Or => false,
            EnumNextFilterRelations.Xor => false,
            _ => true,
        };
    }

    private object GetCachedMemberPathValue(DynHost host, ColumnBindingPathInfo info)
    {
        this.m_memberValueCache ??= new();
        if (!this.m_memberValueCache.TryGetValue(host, out Dictionary<string, object> hostValues))
        {
            hostValues = new();
            this.m_memberValueCache[host] = hostValues;
        }

        string memberPath = info?.MemberPath ?? "";
        if (!hostValues.TryGetValue(memberPath, out object value))
        {
            value = MemberPath.GetMemberPathValue(host, typeof(DynHost), memberPath, null);
            hostValues[memberPath] = value;
        }

        return value;
    }

    public override string ToString()
    {
        if (this.Active)
        {
            return base.ToString();
        }
        else
        {
            return base.ToString() + "(inactive)";
        }

    }

    private readonly struct ContainsFilterToken
    {
        public ContainsFilterToken(char relation, bool negate, string text)
        {
            this.Relation = relation;
            this.Negate = negate;
            this.Text = text;
        }

        public char Relation { get; }
        public bool Negate { get; }
        public string Text { get; }
    }
}

[Serializable]
public enum EnumFilterOps
{
    Contains,
    EqualTo,
    RegExMatch,
    LessThan,
    GreaterThan,
    PassAll,
}
[Serializable]
public enum EnumNextFilterRelations
{
    And,
    Or,
    Xor
}
