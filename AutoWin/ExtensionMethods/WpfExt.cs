using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace AutoWin.ExtensionMethods;

public static class WpfExt
{
    public static T FindLogicalAncestor<T>(this DependencyObject current) where T : DependencyObject
    {
        DependencyObject parent1 = LogicalTreeHelper.GetParent(current);
        while (parent1 is not null && !typeof(T).IsAssignableFrom(parent1.GetType()))
        {
            parent1 = LogicalTreeHelper.GetParent(parent1);
        }
        return parent1 as T;
    }
    public static T FindVisualAncestor<T>(this DependencyObject current) where T : DependencyObject
    {
        DependencyObject parent1 = VisualTreeHelper.GetParent(current);
        while (parent1 is not null && !typeof(T).IsAssignableFrom(parent1.GetType()))
        {
            parent1 = VisualTreeHelper.GetParent(parent1);
        }
        return parent1 as T;
    }

    public static List<T> FindVisualChildren<T>(this DependencyObject depObj) where T : DependencyObject
    {
        List<DependencyObject> all = new List<DependencyObject>();
        rFindVisualChildren(all, depObj);
        List<T> results = new List<T>();
        foreach (var child1 in all)
        {
            if (child1.GetType() == typeof(T))
                results.Add((T)child1);
        }
        return results;
    }

    public static List<(string, Type, object)> GetNamedContents(this DependencyObject depObj)
    {
        List<(string, Type, object)> list1 = new();
        var textboxes = depObj.FindVisualChildren<TextBox>();
        foreach (var textbox in textboxes)
        {
            if (textbox.Name != null) list1.Add((textbox.Name, textbox.GetType(), textbox.Text));
        }
        var checkboxes = depObj.FindVisualChildren<CheckBox>();
        foreach (var checkbox in checkboxes)
        {
            if (checkbox.Name != null) list1.Add((checkbox.Name, checkbox.GetType(), checkbox.IsChecked));
        }
        var radioButtons = depObj.FindVisualChildren<RadioButton>();
        foreach (var radioButton in radioButtons)
        {
            if (radioButton.Name != null) list1.Add((radioButton.Name, radioButton.GetType(), radioButton.IsChecked));
        }
        var richtextBoxes = depObj.FindVisualChildren<RichTextBox>();
        foreach (var richTextBox in richtextBoxes)
        {
            if (richTextBox.Name != null)
            {
                list1.Add((richTextBox.Name, richTextBox.GetType(), richTextBox.Document));
            }
        }
        return list1;
    }
    public static void SetNamedContents(this DependencyObject depObj, List<(string, Type, object)> namedContents)
    {
        var textboxes = depObj.FindVisualChildren<TextBox>();
        foreach (var textbox in textboxes)
        {
            if (textbox.Name != null)
            {
                var content1 = namedContents.FirstOrDefault(c => c.Item1 == textbox.Name && c.Item2 == typeof(TextBox));
                if (content1.Item2 != null)
                {
                    textbox.Text = (string)content1.Item3;
                }
            }
        }
        var checkboxes = depObj.FindVisualChildren<CheckBox>();
        foreach (var checkbox in checkboxes)
        {
            if (checkbox.Name != null)
            {
                var content1 = namedContents.FirstOrDefault(c => c.Item1 == checkbox.Name && c.Item2 == typeof(CheckBox));
                if (content1.Item2 != null)
                {
                    checkbox.IsChecked = (bool?)content1.Item3;
                }
            }
        }
        var radioButtons = depObj.FindVisualChildren<RadioButton>();
        foreach (var radioButton in radioButtons)
        {
            if (radioButton.Name != null)
            {
                var content1 = namedContents.FirstOrDefault(c => c.Item1 == radioButton.Name && c.Item2 == typeof(RadioButton));
                if (content1.Item2 != null)
                {
                    radioButton.IsChecked = (bool?)content1.Item3;
                }
            }
        }
        var richtextBoxes = depObj.FindVisualChildren<RichTextBox>();
        foreach (var richTextBox in richtextBoxes)
        {
            if (richTextBox.Name != null)
            {
                var content1 = namedContents.FirstOrDefault(c => c.Item1 == richTextBox.Name && c.Item2 == typeof(RadioButton));
                if (content1.Item2 != null)
                {
                    richTextBox.Document = (System.Windows.Documents.FlowDocument)content1.Item3;
                }
            }
        }
    }

    private static void rFindVisualChildren(List<DependencyObject> list1, DependencyObject depObj)
    {
        List<DependencyObject> children = new List<DependencyObject>();
        for (int i = 0; i <= VisualTreeHelper.GetChildrenCount(depObj) - 1; i++)
            children.Add(VisualTreeHelper.GetChild(depObj, i));
        list1.AddRange(children);
        foreach (var child in children)
            rFindVisualChildren(list1, child);
    }

    public static List<DataGridRow> GetRows(this DataGrid dataGrid)
    {
        var items = dataGrid.ItemContainerGenerator.Items;
        var rows = items.OfType<DataGridRow>().ToList();
        return rows;
    }
    public static bool IsEditing(this DataGrid dataGrid)
    {
        return dataGrid.GetRows().Exists(r => r.IsEditing);
    }
    public static void ClearSort(this DataGrid grid)
    {
        var view = CollectionViewSource.GetDefaultView(grid.ItemsSource);
        view?.SortDescriptions.Clear();

        foreach (var column in grid.Columns)
        {
            column.SortDirection = null;
        }
    }

}
