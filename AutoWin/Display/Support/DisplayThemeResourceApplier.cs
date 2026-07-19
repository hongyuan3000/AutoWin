using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AutoWin.Display;

internal static class DisplayThemeResourceApplier
{
    public const string WindowBackgroundBrushKey = "AutoWin.WindowBackgroundBrush";
    public const string PanelBackgroundBrushKey = "AutoWin.PanelBackgroundBrush";
    public const string HeaderBackgroundBrushKey = "AutoWin.HeaderBackgroundBrush";
    public const string HeaderForegroundBrushKey = "AutoWin.HeaderForegroundBrush";
    public const string MemberNameForegroundBrushKey = "AutoWin.MemberNameForegroundBrush";
    public const string ValueSummaryForegroundBrushKey = "AutoWin.ValueSummaryForegroundBrush";
    public const string GridHeaderBackgroundBrushKey = "AutoWin.GridHeaderBackgroundBrush";
    public const string GridRowBackgroundBrushKey = "AutoWin.GridRowBackgroundBrush";
    public const string GridAlternatingRowBackgroundBrushKey = "AutoWin.GridAlternatingRowBackgroundBrush";
    public const string GridSelectedBackgroundBrushKey = "AutoWin.GridSelectedBackgroundBrush";
    public const string BorderBrushKey = "AutoWin.BorderBrush";
    public const string AccentBrushKey = "AutoWin.AccentBrush";
    public const string ErrorBrushKey = "AutoWin.ErrorBrush";
    public const string ControlPaddingKey = "AutoWin.ControlPadding";
    public const string GridRowHeightKey = "AutoWin.GridRowHeight";

    public static void Apply(FrameworkElement target, DisplayTheme theme)
    {
        if (target is null)
        {
            return;
        }

        theme ??= new DisplayTheme();
        target.SetValue(Control.FontFamilyProperty, new FontFamily(string.IsNullOrWhiteSpace(theme.FontFamily) ? "Segoe UI" : theme.FontFamily));
        if (theme.FontSize > 0)
        {
            target.SetValue(Control.FontSizeProperty, theme.FontSize);
        }

        target.Resources[WindowBackgroundBrushKey] = BrushFrom(theme.WindowBackground, "#F7F8FA");
        target.Resources[PanelBackgroundBrushKey] = BrushFrom(theme.PanelBackground, "#FFFFFF");
        target.Resources[HeaderBackgroundBrushKey] = BrushFrom(theme.HeaderBackground, "#F2F5F8");
        target.Resources[HeaderForegroundBrushKey] = BrushFrom(theme.HeaderForeground, "#1F2933");
        target.Resources[MemberNameForegroundBrushKey] = BrushFrom(theme.MemberNameForeground, "#0F172A");
        target.Resources[ValueSummaryForegroundBrushKey] = BrushFrom(theme.ValueSummaryForeground, "#475569");
        target.Resources[GridHeaderBackgroundBrushKey] = BrushFrom(theme.GridHeaderBackground, "#EDF2F7");
        target.Resources[GridRowBackgroundBrushKey] = BrushFrom(theme.GridRowBackground, "#FFFFFF");
        target.Resources[GridAlternatingRowBackgroundBrushKey] = BrushFrom(theme.GridAlternatingRowBackground, "#F8FAFC");
        target.Resources[GridSelectedBackgroundBrushKey] = BrushFrom(theme.GridSelectedBackground, "#D8E8FF");
        target.Resources[BorderBrushKey] = BrushFrom(theme.BorderBrush, "#CBD5E1");
        target.Resources[AccentBrushKey] = BrushFrom(theme.AccentBrush, "#2563EB");
        target.Resources[ErrorBrushKey] = BrushFrom(theme.ErrorBrush, "#B42318");
        target.Resources[ControlPaddingKey] = GetPadding(theme.Density);
        target.Resources[GridRowHeightKey] = GetGridRowHeight(theme.Density);
    }

    public static IEnumerable<TreeDisplayer> FindOpenTreeDisplayers()
    {
        if (Application.Current is null)
        {
            yield break;
        }

        foreach (Window window in Application.Current.Windows)
        {
            foreach (TreeDisplayer tree in FindVisualChildren<TreeDisplayer>(window))
            {
                yield return tree;
            }
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent)
        where T : DependencyObject
    {
        if (parent is null)
        {
            yield break;
        }

        int childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < childCount; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed)
            {
                yield return typed;
            }

            foreach (T descendant in FindVisualChildren<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static Thickness GetPadding(DisplayThemeDensity density)
    {
        return density switch
        {
            DisplayThemeDensity.Compact => new Thickness(4, 1, 4, 1),
            DisplayThemeDensity.Spacious => new Thickness(8, 4, 8, 4),
            _ => new Thickness(6, 2, 6, 2)
        };
    }

    private static double GetGridRowHeight(DisplayThemeDensity density)
    {
        return density switch
        {
            DisplayThemeDensity.Compact => 22,
            DisplayThemeDensity.Spacious => 32,
            _ => 26
        };
    }

    private static Brush BrushFrom(string colorText, string fallback)
    {
        try
        {
            object converted = ColorConverter.ConvertFromString(string.IsNullOrWhiteSpace(colorText) ? fallback : colorText);
            if (converted is Color color)
            {
                SolidColorBrush brush = new(color);
                brush.Freeze();
                return brush;
            }
        }
        catch (FormatException)
        {
        }

        return BrushFrom(fallback, "#FFFFFF");
    }
}
