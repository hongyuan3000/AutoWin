using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace AutoWin.Display;

internal static class ItemsDisplayerColumnActionHelper
{
    public static bool TryHandleColumnHeaderClick(ItemsDisplayer displayer, ContextMenu contextMenu, MenuItem mi)
    {
        DataGridColumnHeader header1 = contextMenu.PlacementTarget as DataGridColumnHeader;
        DataGridColumn col1 = displayer.dgItems.Columns.FirstOrDefault(c => c.Header == header1);
        ColumnBindingPathInfo info1 = (ColumnBindingPathInfo)((DataGridColumnHeader)col1.Header).Tag;

        switch (mi.Name)
        {
            case "cmiColViewExpand":
                ItemsDisplayerColumnHelper.AddSubColumns(displayer, col1);
                return true;
            case "cmiColViewCollapseChildren":
                CollapseChildColumns(displayer, col1, info1);
                return true;
            case "cmiColViewDelete":
                displayer.dgItems.Columns.Remove(col1);
                return true;
            case "cmiColClearSortings":
                ClearSortings(displayer);
                return true;
            case "cmiColBatchValue":
                HandleBatchValue(displayer, info1);
                return true;
            default:
                return false;
        }
    }

    private static void CollapseChildColumns(ItemsDisplayer displayer, DataGridColumn col1, ColumnBindingPathInfo info1)
    {
        for (int i = displayer.dgItems.Columns.Count - 1; i >= 0; i--)
        {
            DataGridColumn col2 = displayer.dgItems.Columns[i];
            if (col2 != col1)
            {
                ColumnBindingPathInfo info2 = (ColumnBindingPathInfo)((DataGridColumnHeader)col2.Header).Tag;
                if (info2.FullHeaderStr.StartsWith(info1.FullHeaderStr))
                {
                    displayer.dgItems.Columns.RemoveAt(i);
                }
            }
        }
    }

    private static void ClearSortings(ItemsDisplayer displayer)
    {
        ICollectionView view = CollectionViewSource.GetDefaultView(displayer.dgItems.ItemsSource);
        if (view != null)
        {
            view.SortDescriptions.Clear();
        }
        foreach (DataGridColumn col2 in displayer.dgItems.Columns)
        {
            col2.SortDirection = null;
        }
        displayer.dgItems.Items.Refresh();
    }

    private static void HandleBatchValue(ItemsDisplayer displayer, ColumnBindingPathInfo info1)
    {
        if (displayer.dgItems.Items.Count == 0) return;
        DynHost item = displayer.dgItems.SelectedItem as DynHost;
        if (item is null) item = displayer.dgItems.Items[0] as DynHost;
        WinTreeDisplayer win1 = new();
        object value1 = MemberPath.GetMemberPathValue(item, typeof(DynHost), info1.MemberPath);
        win1.MainDisplayer.Nodes.AddRootData(value1, info1.ColumnDataType, info1.DisplayStr);
        win1.AddButtons(["Get all", "Get selected", "Set all", "Set selected", "Cancel"]);
        if (!win1.ShowDialog().GetValueOrDefault()) return;

        try
        {
            if (win1.Reply == "Get all")
            {
                IList list1 = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(info1.ColumnDataType));
                foreach (DynHost host1 in displayer.ItemHosts)
                {
                    list1.Add(MemberPath.GetMemberPathValue(host1, typeof(DynHost), info1.MemberPath));
                }
                WinListDisplayer win2 = new(list1, null, "From " + info1.DisplayStr, "values");
                win2.Show();
            }
            else if (win1.Reply == "Get selected")
            {
                IList list1 = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(info1.ColumnDataType));
                foreach (DynHost host1 in displayer.dgItems.SelectedItems)
                {
                    list1.Add(MemberPath.GetMemberPathValue(host1, typeof(DynHost), info1.MemberPath));
                }
                WinListDisplayer win2 = new(list1, null, "From " + info1.DisplayStr, "values");
                win2.Show();
            }
            else if (win1.Reply == "Set all")
            {
                object value2 = win1.MainDisplayer.Nodes[0].Host.Data;
                foreach (DynHost host1 in displayer.ItemHosts)
                {
                    MemberPath.SetMemberPathValue(host1, typeof(DynHost), info1.MemberPath, value2, Array.Empty<object>());
                }
                displayer.RefreshItemsAndCurrentDetail();
            }
            else if (win1.Reply == "Set selected")
            {
                object value2 = win1.MainDisplayer.Nodes[0].Host.Data;
                foreach (DynHost host1 in displayer.dgItems.SelectedItems)
                {
                    MemberPath.SetMemberPathValue(host1, typeof(DynHost), info1.MemberPath, value2, Array.Empty<object>());
                }
                displayer.RefreshItemsAndCurrentDetail();
            }
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }
}
