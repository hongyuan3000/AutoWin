using AutoWin.DynType;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.Display;

internal static class HeaderFrameActionBuilder
{
    internal enum InlineActionSurface
    {
        Reader,
        Editor
    }

    internal record MenuMethodAction(string HeaderText, DynMethod Method, bool IsStatic);

    internal record InlineMethodAction(string DisplayText, DynMethod Method, string ToolTip, InlineActionSurface Surface);

    public static List<MenuMethodAction> BuildMenuMethodActions(DynHost host)
    {
        List<MenuMethodAction> actions = new();
        foreach (DynMethod dm in host.GetDataMethods())
        {
            actions.Add(new MenuMethodAction(dm.signature, dm, dm.IsStatic));
        }
        return actions;
    }

    public static List<InlineMethodAction> BuildInlineMethodActions(DynHost host)
    {
        List<InlineMethodAction> actions = new();

        foreach (DynMethod dm in host.GetDataMethods())
        {
            if (CollectionHostAttachedMethods.IsCollectionEditorAction(dm))
            {
                continue;
            }

            InlineActionDynAttribute attr = dm.Attributes.FirstOrDefault(a1 => a1.GetType() == typeof(InlineActionDynAttribute)) as InlineActionDynAttribute;
            if (attr is not null && (host.Data != null || dm.IsStatic))
            {
                string displayText = string.IsNullOrEmpty(attr.DisplayName) ? dm.Name : attr.DisplayName;
                string toolTip = attr.ToolTip;
                if (host.Data is DisplaySettings settings && dm.Name == nameof(DisplaySettings.CycleMemberOrderMode))
                {
                    displayText = settings.GetNextMemberOrderModeDisplayText();
                    toolTip = settings.GetNextMemberOrderModeToolTip();
                }
                else if (host.Data is DisplaySettings listSettings && dm.Name == nameof(DisplaySettings.CycleMemberOrderMode))
                {
                    displayText = listSettings.GetNextMemberOrderModeDisplayText();
                    toolTip = listSettings.GetNextMemberOrderModeToolTip();
                }

                actions.Add(new InlineMethodAction(
                    displayText,
                    dm,
                    toolTip,
                    GetInlineActionSurface(dm)));
            }
        }

        if (host.DefDp is null) return actions;

        MemberActionDynAttribute[] attrs = Array.ConvertAll(
            Array.FindAll(host.DefDp.Attributes, a1 => a1 is MemberActionDynAttribute),
            a2 => (MemberActionDynAttribute)a2);

        foreach (MemberActionDynAttribute attr in attrs)
        {
            void runMethod()
            {
                attr.run(host);
            }

            DelegateDynMethod ddm = new(attr.DisplayName, new Action(runMethod), Array.Empty<object>());
            actions.Add(new InlineMethodAction(ddm.Name, ddm, attr.ToolTip, InlineActionSurface.Reader));
        }

        foreach (DynMethod dm in host.DefDp.InLineMethods)
        {
            actions.Add(new InlineMethodAction(dm.Name, dm, null, InlineActionSurface.Reader));
        }

        return actions;
    }

    private static InlineActionSurface GetInlineActionSurface(DynMethod method)
    {
        return CollectionHostAttachedMethods.IsCollectionEditorAction(method)
            ? InlineActionSurface.Editor
            : InlineActionSurface.Reader;
    }
}
