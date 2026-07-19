using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows;
using System.Windows.Media;

namespace AutoWin.Display;

internal static class ItemsDisplayerColumnHelper
{
    public static DataGridColumn CreateDataGridColumn(string fullHeaderStr, Type columnDataType, string memberPath, bool isReadOnly)
    {
        ColumnBindingPathInfo info = new(fullHeaderStr, memberPath, columnDataType);
        Binding binding = new Binding(info.WpfPath);
        DataGridColumnHeader header = new() { Content = info.EscapedDisplayStr, Tag = info, ToolTip = fullHeaderStr };
        if (isReadOnly) binding.Mode = BindingMode.OneWay;
        if (columnDataType == typeof(bool))
        {
            return new DataGridCheckBoxColumn() { Header = header, Binding = binding };
        }
        if (columnDataType.IsEnum)
        {
            return new DataGridComboBoxColumn() { Header = header, SelectedItemBinding = binding, ItemsSource = Enum.GetValues(columnDataType) };
        }
        binding.Converter = DisplayStringConverter.SharedInstance;
        DataGridTextColumn column = new() { Header = header, Binding = binding };
        ApplyCompactTextCellStyle(column);
        if (fullHeaderStr == "ExtraInfo")
        {
            column.Width = new DataGridLength(220);
        }
        return column;
    }

    private static void ApplyCompactTextCellStyle(DataGridTextColumn column)
    {
        Style style = new(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        style.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap));
        style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding("Text")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.Self)
        }));
        column.ElementStyle = style;
    }

    public static void AddSubColumns(ItemsDisplayer displayer, DataGridColumn col)
    {
        HashSet<string> existedFullHeaderStrs = new();
        foreach (DataGridColumn col2 in displayer.dgItems.Columns)
        {
            DataGridColumnHeader header2 = (DataGridColumnHeader)col2.Header;
            ColumnBindingPathInfo info2 = (ColumnBindingPathInfo)header2.Tag;
            existedFullHeaderStrs.Add(info2.FullHeaderStr);
        }
        DataGridColumnHeader header = (DataGridColumnHeader)col.Header;
        ColumnBindingPathInfo info = (ColumnBindingPathInfo)header.Tag;
        int index = displayer.dgItems.Columns.IndexOf(col);
        DynClass colDataClass = DynClass.GetClass(info.ColumnDataType);
        List<DynProperty> dps = new(colDataClass.Properties);
        dps = DynMemberDisplayOrderService.PreparePropertiesForDisplay(info.ColumnDataType, dps, displayer.DisplaySettings.MemberOrderMode);
        dps.RemoveAll(dp => dp.IsNotDisplayed());
        foreach (DynProperty dp1 in dps)
        {
            if (dp1.Params.Length == 0 && (displayer.DisplaySettings.ShowStaticMembers || dp1.IsStatic == false))
            {
                string fullHeaderStr = info.FullHeaderStr + "." + dp1.Name;
                if (!existedFullHeaderStrs.Contains(fullHeaderStr))
                {
                    DataGridColumn col1 = CreateDataGridColumn(fullHeaderStr, dp1.ReturnType, info.MemberPath + "." + dp1.Name, !dp1.canWrite);
                    index += 1;
                    displayer.dgItems.Columns.Insert(index, col1);
                }
            }
        }
    }
}
