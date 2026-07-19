namespace AutoWin.Display;

public static class DisplayThemeActions
{
    public static void ApplyTheme(DisplayTheme theme)
    {
        if (theme is null)
        {
            return;
        }

        foreach (TreeDisplayer tree in DisplayThemeResourceApplier.FindOpenTreeDisplayers())
        {
            if (ReferenceEquals(tree.DisplaySettings.Theme, theme))
            {
                tree.ApplySettings();
            }
        }
    }

    public static void RestoreDefault(DisplayTheme theme)
    {
        if (theme is null)
        {
            return;
        }

        DisplayTheme defaults = new();
        AutoWin.SerializeExt.CopyFields(defaults, theme);
        ApplyTheme(theme);
    }
}
