using AutoWin.DynType;

namespace AutoWin.Display;

public static class DisplaySettingsMetadata
{
    public static void ConfigureAsTreeDefault(DisplaySettings settings, TreeDisplayer tree)
    {
        if (settings is null)
        {
            return;
        }

        settings.Scope = DisplaySettingsScope.TreeDefault;
        settings.OwnerHost = null;
        settings.MyDisplayer = tree;
    }

    public static void ConfigureAsStandalone(DisplaySettings settings, object displayer)
    {
        if (settings is null)
        {
            return;
        }

        settings.Scope = DisplaySettingsScope.Standalone;
        settings.OwnerHost = null;
        settings.MyDisplayer = displayer;
    }

    public static void ConfigureAsLocalOverride(DisplaySettings settings, DynHost ownerHost, object displayer)
    {
        if (settings is null)
        {
            return;
        }

        settings.Scope = DisplaySettingsScope.LocalOverride;
        settings.OwnerHost = ownerHost;
        settings.MyDisplayer = displayer;
    }

    public static string GetScopeDisplayText(DisplaySettingsScope scope)
    {
        return scope switch
        {
            DisplaySettingsScope.TreeDefault => "Tree Default",
            DisplaySettingsScope.Inherited => "Inherited",
            DisplaySettingsScope.LocalOverride => "Local Override",
            DisplaySettingsScope.Standalone => "Standalone",
            _ => "Unknown"
        };
    }

    public static string GetSettingsContext(DisplaySettings settings)
    {
        if (settings is null)
        {
            return string.Empty;
        }

        return settings.Scope switch
        {
            DisplaySettingsScope.TreeDefault => "Tree default settings.",
            DisplaySettingsScope.LocalOverride => "Local override for the current node.",
            DisplaySettingsScope.Inherited => "Inherited from an ancestor node.",
            DisplaySettingsScope.Standalone => "Standalone settings object.",
            _ => string.Empty
        };
    }

    public static string GetEffectiveScopeDisplayText(DynHost host, DisplaySettings fallbackSettings)
    {
        if (host is null)
        {
            return GetScopeDisplayText(DisplaySettingsScope.Standalone);
        }

        if (DisplaySettingsResolver.TryGetLocalSettings(host, out _))
        {
            return GetScopeDisplayText(DisplaySettingsScope.LocalOverride);
        }

        if (TryGetNearestAncestorOverride(host.ParentHost, out _))
        {
            return GetScopeDisplayText(DisplaySettingsScope.Inherited);
        }

        return GetScopeDisplayText(DisplaySettingsScope.TreeDefault);
    }

    public static string GetEffectiveSourceDescription(DynHost host, DisplaySettings fallbackSettings)
    {
        if (host is null)
        {
            return "No owning host.";
        }

        if (DisplaySettingsResolver.TryGetLocalSettings(host, out _))
        {
            return "Current node local override.";
        }

        if (TryGetNearestAncestorOverride(host.ParentHost, out DynHost ancestorHost))
        {
            return ancestorHost?.DefDp?.Name is string name && !string.IsNullOrWhiteSpace(name)
                ? $"Inherited from parent branch '{name}'."
                : "Inherited from a parent node local override.";
        }

        _ = fallbackSettings;
        return "Using tree default settings.";
    }

    public static string GetEffectiveContextLine(DynHost host, DisplaySettings fallbackSettings)
    {
        if (host is null)
        {
            return "Display settings: standalone";
        }

        if (DisplaySettingsResolver.TryGetLocalSettings(host, out _))
        {
            return "Display settings: local override";
        }

        if (TryGetNearestAncestorOverride(host.ParentHost, out DynHost ancestorHost))
        {
            return ancestorHost?.DefDp?.Name is string name && !string.IsNullOrWhiteSpace(name)
                ? $"Display settings: inherited from parent branch '{name}'"
                : "Display settings: inherited from parent local override";
        }

        _ = fallbackSettings;
        return "Display settings: tree default";
    }

    private static bool TryGetNearestAncestorOverride(DynHost host, out DynHost ownerHost)
    {
        for (DynHost current = host; current is not null; current = current.ParentHost)
        {
            if (DisplaySettingsResolver.TryGetLocalSettings(current, out _))
            {
                ownerHost = current;
                return true;
            }
        }

        ownerHost = null;
        return false;
    }
}
