using AutoWin.DynType;
using System.Windows;

namespace AutoWin.Display;

public static class DisplaySettingsActions
{
    public static void ApplySettings(DisplaySettings settings)
    {
        if (settings is null || settings.MyDisplayer == null)
        {
            return;
        }

        settings.Theme ??= new DisplayTheme();

        if (settings.MyDisplayer is TreeDisplayer treeDisplayer)
        {
            DisplayThemeResourceApplier.Apply(treeDisplayer, settings.Theme);
            treeDisplayer.ApplySettings();
        }
        else if (settings.MyDisplayer is NodeDisplayer nodeDisplayer)
        {
            FrameworkElement target = nodeDisplayer.GetTreeBranch().MyTree;
            target ??= nodeDisplayer;
            DisplayThemeResourceApplier.Apply(target, settings.Theme);
            nodeDisplayer.MyFrame.ApplySettings();
        }
        else if (settings.MyDisplayer is ItemsDisplayer itemsDisplayer)
        {
            FrameworkElement target = itemsDisplayer.MyFrame;
            target ??= itemsDisplayer;
            DisplayThemeResourceApplier.Apply(target, settings.Theme);
            itemsDisplayer.DisplayPreservingSelection();
        }
    }

    public static void RestoreDefault(DisplaySettings settings)
    {
        if (settings is null)
        {
            return;
        }

        object currentDisplayer = settings.MyDisplayer;
        DisplaySettings defaults = new();
        SerializeExt.CopyFields(defaults, settings);
        settings.MyDisplayer = currentDisplayer;
    }

    public static void CycleMemberOrderMode(DisplaySettings settings)
    {
        if (settings is null)
        {
            return;
        }

        settings.MemberOrderMode = settings.GetNextMemberOrderMode();
        ApplySettings(settings);
    }

    public static void ResetToInherited(DisplaySettings settings)
    {
        if (settings is null || settings.Scope != DisplaySettingsScope.LocalOverride || settings.OwnerHost is null)
        {
            return;
        }

        DynHost ownerHost = settings.OwnerHost;
        TreeLocalDisplaySettingsSupport.RemoveLocalOverride(ownerHost);
        ApplySettings(settings);
    }
}
