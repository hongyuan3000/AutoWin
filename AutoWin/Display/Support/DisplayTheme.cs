using AutoWin.DynType;
using System;
using System.Collections.Generic;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace AutoWin.Display;

[Serializable]
public enum DisplayThemeDensity
{
    Comfortable,
    Compact,
    Spacious
}

[Serializable]
public class DisplayTheme
{
    public static readonly IReadOnlyList<string> BuiltInThemeNames =
    [
        "Default",
        "Compact Workbench",
        "Soft Contrast",
        "Dark Console",
        "High Contrast"
    ];

    [DisplayMemberDyn(DisplayName = "Theme Name", DisplayOrder = 0)]
    public string Name = "Default";

    [DisplayMemberDyn(DisplayName = "Built-in Theme", DisplayOrder = 1)]
    [SelectMemberActionDyn(nameof(SelectBuiltInTheme), isSelectMethod: true, DisplayName = "Choose Theme", ToolTip = "Choose and apply one of AutoWin's built-in display themes.")]
    public string BuiltInTheme = "Default";

    [DisplayMemberDyn(DisplayName = "Font Family", DisplayOrder = 2)]
    [SelectMemberActionDyn(nameof(SelectFontFamily), isSelectMethod: true, DisplayName = "Select Font", ToolTip = "Open the system font dialog and use the selected font family.")]
    public string FontFamily = "Segoe UI";

    [DisplayMemberDyn(DisplayName = "Font Size", DisplayOrder = 3)]
    public double FontSize = 13;

    [DisplayMemberDyn(DisplayName = "Density", DisplayOrder = 4)]
    public DisplayThemeDensity Density = DisplayThemeDensity.Comfortable;

    [DisplayMemberDyn(DisplayName = "Window Background")]
    [SelectMemberActionDyn(nameof(SelectWindowBackground), isSelectMethod: true, DisplayName = "Select Color")]
    public string WindowBackground = "#F7F8FA";

    [DisplayMemberDyn(DisplayName = "Panel Background")]
    [SelectMemberActionDyn(nameof(SelectPanelBackground), isSelectMethod: true, DisplayName = "Select Color")]
    public string PanelBackground = "#FFFFFF";

    [DisplayMemberDyn(DisplayName = "Header Background")]
    [SelectMemberActionDyn(nameof(SelectHeaderBackground), isSelectMethod: true, DisplayName = "Select Color")]
    public string HeaderBackground = "#F2F5F8";

    [DisplayMemberDyn(DisplayName = "Header Foreground")]
    [SelectMemberActionDyn(nameof(SelectHeaderForeground), isSelectMethod: true, DisplayName = "Select Color")]
    public string HeaderForeground = "#1F2933";

    [DisplayMemberDyn(DisplayName = "Member Name Foreground")]
    [SelectMemberActionDyn(nameof(SelectMemberNameForeground), isSelectMethod: true, DisplayName = "Select Color")]
    public string MemberNameForeground = "#0F172A";

    [DisplayMemberDyn(DisplayName = "Value Summary Foreground")]
    [SelectMemberActionDyn(nameof(SelectValueSummaryForeground), isSelectMethod: true, DisplayName = "Select Color")]
    public string ValueSummaryForeground = "#475569";

    [DisplayMemberDyn(DisplayName = "Grid Header Background")]
    [SelectMemberActionDyn(nameof(SelectGridHeaderBackground), isSelectMethod: true, DisplayName = "Select Color")]
    public string GridHeaderBackground = "#EDF2F7";

    [DisplayMemberDyn(DisplayName = "Grid Row Background")]
    [SelectMemberActionDyn(nameof(SelectGridRowBackground), isSelectMethod: true, DisplayName = "Select Color")]
    public string GridRowBackground = "#FFFFFF";

    [DisplayMemberDyn(DisplayName = "Grid Alternating Row Background")]
    [SelectMemberActionDyn(nameof(SelectGridAlternatingRowBackground), isSelectMethod: true, DisplayName = "Select Color")]
    public string GridAlternatingRowBackground = "#F8FAFC";

    [DisplayMemberDyn(DisplayName = "Grid Selected Background")]
    [SelectMemberActionDyn(nameof(SelectGridSelectedBackground), isSelectMethod: true, DisplayName = "Select Color")]
    public string GridSelectedBackground = "#D8E8FF";

    [DisplayMemberDyn(DisplayName = "Border Brush")]
    [SelectMemberActionDyn(nameof(SelectBorderBrush), isSelectMethod: true, DisplayName = "Select Color")]
    public string BorderBrush = "#CBD5E1";

    [DisplayMemberDyn(DisplayName = "Accent Brush")]
    [SelectMemberActionDyn(nameof(SelectAccentBrush), isSelectMethod: true, DisplayName = "Select Color")]
    public string AccentBrush = "#2563EB";

    [DisplayMemberDyn(DisplayName = "Error Brush")]
    [SelectMemberActionDyn(nameof(SelectErrorBrush), isSelectMethod: true, DisplayName = "Select Color")]
    public string ErrorBrush = "#B42318";

    [InlineActionDyn(DisplayName = "Apply Theme")]
    public void ApplyTheme()
    {
        DisplayThemeActions.ApplyTheme(this);
    }

    [InlineActionDyn(DisplayName = "Restore Default Theme")]
    public void RestoreDefaultTheme()
    {
        DisplayThemeActions.RestoreDefault(this);
    }

    public string SelectBuiltInTheme()
    {
        string selected = AW.SelectOne<string>("Select built-in display theme", new List<string>(BuiltInThemeNames));
        if (string.IsNullOrWhiteSpace(selected))
        {
            return this.BuiltInTheme;
        }

        ApplyBuiltInTheme(selected);
        DisplayThemeActions.ApplyTheme(this);
        return this.BuiltInTheme;
    }

    public string SelectFontFamily()
    {
        using Forms.FontDialog dialog = new();
        dialog.ShowEffects = false;
        dialog.Font = CreateDialogFont();
        if (dialog.ShowDialog() != Forms.DialogResult.OK)
        {
            return this.FontFamily;
        }

        this.FontFamily = dialog.Font.Name;
        this.FontSize = dialog.Font.Size * 96 / 72;
        DisplayThemeActions.ApplyTheme(this);
        return this.FontFamily;
    }

    public string SelectWindowBackground() => SelectColor(this.WindowBackground, value => this.WindowBackground = value);
    public string SelectPanelBackground() => SelectColor(this.PanelBackground, value => this.PanelBackground = value);
    public string SelectHeaderBackground() => SelectColor(this.HeaderBackground, value => this.HeaderBackground = value);
    public string SelectHeaderForeground() => SelectColor(this.HeaderForeground, value => this.HeaderForeground = value);
    public string SelectMemberNameForeground() => SelectColor(this.MemberNameForeground, value => this.MemberNameForeground = value);
    public string SelectValueSummaryForeground() => SelectColor(this.ValueSummaryForeground, value => this.ValueSummaryForeground = value);
    public string SelectGridHeaderBackground() => SelectColor(this.GridHeaderBackground, value => this.GridHeaderBackground = value);
    public string SelectGridRowBackground() => SelectColor(this.GridRowBackground, value => this.GridRowBackground = value);
    public string SelectGridAlternatingRowBackground() => SelectColor(this.GridAlternatingRowBackground, value => this.GridAlternatingRowBackground = value);
    public string SelectGridSelectedBackground() => SelectColor(this.GridSelectedBackground, value => this.GridSelectedBackground = value);
    public string SelectBorderBrush() => SelectColor(this.BorderBrush, value => this.BorderBrush = value);
    public string SelectAccentBrush() => SelectColor(this.AccentBrush, value => this.AccentBrush = value);
    public string SelectErrorBrush() => SelectColor(this.ErrorBrush, value => this.ErrorBrush = value);

    private Drawing.Font CreateDialogFont()
    {
        try
        {
            float pointSize = this.FontSize > 0 ? (float)(this.FontSize * 72 / 96) : 10f;
            return new Drawing.Font(string.IsNullOrWhiteSpace(this.FontFamily) ? "Segoe UI" : this.FontFamily, pointSize);
        }
        catch (ArgumentException)
        {
            return new Drawing.Font("Segoe UI", 10f);
        }
    }

    public void ApplyBuiltInTheme(string themeName)
    {
        DisplayTheme preset = CreateBuiltInTheme(themeName);
        AutoWin.SerializeExt.CopyFields(preset, this);
    }

    private string SelectColor(string currentColor, Action<string> assign)
    {
        using Forms.ColorDialog dialog = new();
        dialog.FullOpen = true;
        dialog.Color = ParseColor(currentColor);
        if (dialog.ShowDialog() != Forms.DialogResult.OK)
        {
            return currentColor;
        }

        string selected = ToHexColor(dialog.Color);
        assign(selected);
        DisplayThemeActions.ApplyTheme(this);
        return selected;
    }

    private static Drawing.Color ParseColor(string colorText)
    {
        try
        {
            return Drawing.ColorTranslator.FromHtml(string.IsNullOrWhiteSpace(colorText) ? "#FFFFFF" : colorText);
        }
        catch (Exception)
        {
            return Drawing.Color.White;
        }
    }

    private static string ToHexColor(Drawing.Color color)
    {
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    public static DisplayTheme CreateBuiltInTheme(string themeName)
    {
        return themeName switch
        {
            "Compact Workbench" => new DisplayTheme()
            {
                Name = "Compact Workbench",
                BuiltInTheme = "Compact Workbench",
                FontFamily = "Segoe UI",
                FontSize = 12,
                Density = DisplayThemeDensity.Compact,
                WindowBackground = "#F4F6F8",
                PanelBackground = "#FFFFFF",
                HeaderBackground = "#E8EDF2",
                HeaderForeground = "#17212B",
                MemberNameForeground = "#111827",
                ValueSummaryForeground = "#3F4A56",
                GridHeaderBackground = "#E1E8EF",
                GridRowBackground = "#FFFFFF",
                GridAlternatingRowBackground = "#F7FAFC",
                GridSelectedBackground = "#C9DDF8",
                BorderBrush = "#B6C2CE",
                AccentBrush = "#215DB8",
                ErrorBrush = "#B42318"
            },
            "Soft Contrast" => new DisplayTheme()
            {
                Name = "Soft Contrast",
                BuiltInTheme = "Soft Contrast",
                FontFamily = "Segoe UI",
                FontSize = 13,
                Density = DisplayThemeDensity.Comfortable,
                WindowBackground = "#F6F7F3",
                PanelBackground = "#FFFFFF",
                HeaderBackground = "#ECE8DE",
                HeaderForeground = "#24211D",
                MemberNameForeground = "#18231F",
                ValueSummaryForeground = "#515B55",
                GridHeaderBackground = "#E4E9DF",
                GridRowBackground = "#FFFFFF",
                GridAlternatingRowBackground = "#F7FAF6",
                GridSelectedBackground = "#D5E9DE",
                BorderBrush = "#C3C9BA",
                AccentBrush = "#0F766E",
                ErrorBrush = "#B42318"
            },
            "Dark Console" => new DisplayTheme()
            {
                Name = "Dark Console",
                BuiltInTheme = "Dark Console",
                FontFamily = "Consolas",
                FontSize = 13,
                Density = DisplayThemeDensity.Comfortable,
                WindowBackground = "#171717",
                PanelBackground = "#202124",
                HeaderBackground = "#2A2C31",
                HeaderForeground = "#ECEFF3",
                MemberNameForeground = "#FAFAFA",
                ValueSummaryForeground = "#D0D4DA",
                GridHeaderBackground = "#30343A",
                GridRowBackground = "#202124",
                GridAlternatingRowBackground = "#25292E",
                GridSelectedBackground = "#245B74",
                BorderBrush = "#5C626A",
                AccentBrush = "#2D7D9A",
                ErrorBrush = "#FCA5A5"
            },
            "High Contrast" => new DisplayTheme()
            {
                Name = "High Contrast",
                BuiltInTheme = "High Contrast",
                FontFamily = "Segoe UI",
                FontSize = 14,
                Density = DisplayThemeDensity.Spacious,
                WindowBackground = "#FFFFFF",
                PanelBackground = "#FFFFFF",
                HeaderBackground = "#E5E7EB",
                HeaderForeground = "#000000",
                MemberNameForeground = "#000000",
                ValueSummaryForeground = "#1F2937",
                GridHeaderBackground = "#D1D5DB",
                GridRowBackground = "#FFFFFF",
                GridAlternatingRowBackground = "#F3F4F6",
                GridSelectedBackground = "#FDE68A",
                BorderBrush = "#111827",
                AccentBrush = "#B91C1C",
                ErrorBrush = "#991B1B"
            },
            _ => new DisplayTheme()
        };
    }
}
