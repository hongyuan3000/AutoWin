using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace AutoWin.Display;

internal static class HeaderFrameListSummaryHelper
{
    public static void UpdateButton(Button button, DynHost host)
    {
        button.Visibility = Visibility.Collapsed;
        button.Tag = null;
        if (host?.Data == null || !host.Data.GetType().IsGenericType || !typeof(List<>).IsAssignableFrom(host.Data.GetType().GetGenericTypeDefinition()))
        {
            return;
        }

        Type itemType = host.Data.GetType().GetGenericArguments()[0];
        MethodInfo parseMethod = itemType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(IFormatProvider) }, null);
        if (parseMethod != null)
        {
            button.Visibility = Visibility.Visible;
            button.Tag = parseMethod;
            button.Content = BuildCommaSeparatedList((IList)host.Data);
            return;
        }

        if (host.Data.GetType() == typeof(List<string>))
        {
            button.Visibility = Visibility.Visible;
            button.Content = string.Join(",", (List<string>)host.Data);
        }
    }

    public static bool TryEdit(Button button, DynHost host)
    {
        if (host?.Data == null)
        {
            return false;
        }

        if (host.Data.GetType() == typeof(List<string>))
        {
            return TryEditStringList((List<string>)host.Data);
        }

        return TryEditParsableList(button, host);
    }

    private static bool TryEditStringList(List<string> data)
    {
        string input = AW.PromptText("Edit new line separated strings", string.Join("\n", data));
        if (input == null)
        {
            return false;
        }

        string[] arr = Regex.Split(input.Trim(), @"\r\n|\n|\r");
        data.Clear();
        data.AddRange(arr);
        return true;
    }

    private static bool TryEditParsableList(Button button, DynHost host)
    {
        string input = AW.PromptText("Edit comma separated values", button.Content.ToString());
        if (input == null)
        {
            return false;
        }

        IList list = (IList)Activator.CreateInstance(host.Data.GetType());
        MethodInfo parseMethod = (MethodInfo)button.Tag;
        foreach (var part in input.Split(','))
        {
            string trimmed = part.Trim();
            object value = parseMethod.Invoke(null, new object[] { trimmed, CultureInfo.InvariantCulture });
            list.Add(value);
        }

        IList targetList = (IList)host.Data;
        targetList.Clear();
        foreach (var item in list)
        {
            targetList.Add(item);
        }
        return true;
    }

    private static string BuildCommaSeparatedList(IList list)
    {
        List<string> items = new();
        foreach (var item in list)
        {
            items.Add(item.ToString());
        }
        return string.Join(",", items);
    }
}
