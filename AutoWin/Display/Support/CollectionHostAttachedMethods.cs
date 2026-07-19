using AutoWin.DynType;
using System;
using System.Collections;
using System.Linq;

namespace AutoWin.Display;

internal static class CollectionHostAttachedMethods
{
    private const string RefreshKey = "CollectionRefresh";
    private const string FilterToggleKey = "CollectionFilterToggle";
    private const string SettingsToggleKey = "CollectionSettingsToggle";
    private const string RefreshDisplayName = "Refresh";
    private const string FilterMethodName = "Filter";
    private const string SettingsMethodName = "Settings";
    private const string RefreshToolTip = "Refresh this collection view.";
    private const string FilterToolTip = "Toggle the filter node in the detail view.";
    private const string SettingsToolTip = "Toggle the display settings node in the detail view.";

    public static void Ensure(HeaderFrame frame, DynHost host)
    {
        if (host?.Data is not IList && host?.Data is not IDictionary)
        {
            return;
        }

        EnsureRefreshMethod(frame, host);
        EnsureFilterToggleMethod(frame, host);
        EnsureSettingsToggleMethod(frame, host);
    }

    public static bool IsCollectionEditorAction(DynMethod method)
    {
        string key = method?.Attributes
            .OfType<HostAttachedActionDynAttribute>()
            .FirstOrDefault()
            ?.Key;

        return key is RefreshKey or FilterToggleKey or SettingsToggleKey;
    }

    private static void EnsureRefreshMethod(HeaderFrame frame, DynHost host)
    {
        void refreshCollection()
        {
            if (frame.Editor is ItemsDisplayer itemsDisplayer)
            {
                itemsDisplayer.RefreshItemsAndCurrentDetail();
                return;
            }

            host.RaiseHostDataUpdatedEvent(host, new HostDataUpdatedEventArgs());
        }

        EnsureActionMethod(host, RefreshKey, RefreshDisplayName, RefreshDisplayName, RefreshToolTip, refreshCollection);
    }

    private static void EnsureFilterToggleMethod(HeaderFrame frame, DynHost host)
    {
        string displayText = GetItemsDisplayer(frame)?.IsFilterNodeShown == true ? "Hide Filter" : "Show Filter";

        void toggleFilter()
        {
            if (!frame.EditorMode)
            {
                frame.EditorMode = true;
            }

            if (frame.Editor is ItemsDisplayer itemsDisplayer)
            {
                itemsDisplayer.ToggleFilterNode();
                RefreshAttachedActionLabels(frame, host);
            }
        }

        EnsureActionMethod(host, FilterToggleKey, FilterMethodName, displayText, FilterToolTip, toggleFilter);
    }

    private static void EnsureSettingsToggleMethod(HeaderFrame frame, DynHost host)
    {
        string displayText = GetItemsDisplayer(frame)?.IsSettingsNodeShown == true ? "Hide Settings" : "Show Settings";

        void toggleSettings()
        {
            if (!frame.EditorMode)
            {
                frame.EditorMode = true;
            }

            if (frame.Editor is ItemsDisplayer itemsDisplayer)
            {
                itemsDisplayer.ToggleSettingsNode();
                RefreshAttachedActionLabels(frame, host);
            }
        }

        EnsureActionMethod(host, SettingsToggleKey, SettingsMethodName, displayText, SettingsToolTip, toggleSettings);
    }

    private static DelegateDynMethod EnsureActionMethod(DynHost host, string key, string methodName, string displayName, string toolTip, Action action)
    {
        DelegateDynMethod method = GetHostAttachedMethod(host, key);
        if (method is not null)
        {
            UpdateInlineMethodDisplay(method, displayName, toolTip);
            return method;
        }

        method = new(methodName, action, Array.Empty<object>())
        {
            MyClass = host.MyDataClass,
            ReturnType = typeof(void),
            Attributes =
            [
                new HostAttachedActionDynAttribute(key),
                new InlineActionDynAttribute() { DisplayName = displayName, ToolTip = toolTip }
            ]
        };
        host.AttachedMethods.Add(method);
        return method;
    }

    private static void RefreshAttachedActionLabels(HeaderFrame frame, DynHost host)
    {
        Ensure(frame, host);
        frame.RefreshMethodActions();
    }

    private static DelegateDynMethod GetHostAttachedMethod(DynHost host, string key)
    {
        return host.AttachedMethods
            .OfType<DelegateDynMethod>()
            .FirstOrDefault(m => m.Attributes.OfType<HostAttachedActionDynAttribute>().Any(a => a.Key == key));
    }

    private static void UpdateInlineMethodDisplay(DynMethod method, string displayName, string toolTip)
    {
        InlineActionDynAttribute attr = method.Attributes.OfType<InlineActionDynAttribute>().FirstOrDefault();
        if (attr is null)
        {
            return;
        }

        attr.DisplayName = displayName;
        attr.ToolTip = toolTip;
    }

    private static ItemsDisplayer GetItemsDisplayer(HeaderFrame frame)
    {
        return frame.Editor as ItemsDisplayer;
    }
}
