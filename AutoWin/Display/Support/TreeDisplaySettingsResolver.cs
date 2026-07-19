using AutoWin.DynType;

namespace AutoWin.Display;

public static class DisplaySettingsResolver
{
    public const string LocalSettingsAttachmentKey = "DisplaySettings";

    public static DisplaySettings GetEffectiveSettings(NodeDisplayer node)
    {
        if (node is null)
        {
            return null;
        }

        var branch = node.GetTreeBranch();
        return GetEffectiveSettings(node.Host, branch.MyTree?.DisplaySettings);
    }

    public static DisplaySettings GetEffectiveSettings(HeaderFrame header)
    {
        if (header is null)
        {
            return null;
        }

        NodeDisplayer node = header.MyNode;
        if (node is null)
        {
            return header.GetStandaloneDisplaySettings();
        }

        return GetEffectiveSettings(node);
    }

    public static DisplaySettings GetEffectiveSettings(DynHost host, DisplaySettings fallbackSettings)
    {
        for (DynHost current = host; current is not null; current = current.ParentHost)
        {
            if (TryGetLocalSettings(current, out DisplaySettings localSettings))
            {
                DisplaySettingsMetadata.ConfigureAsLocalOverride(localSettings, current, fallbackSettings?.MyDisplayer);
                return localSettings;
            }
        }

        return fallbackSettings;
    }

    public static bool TryGetLocalSettings(DynHost host, out DisplaySettings settings)
    {
        settings = null;
        if (host?.Attachments is null)
        {
            return false;
        }

        if (host.Attachments.TryGetValue(LocalSettingsAttachmentKey, out object attachment) && attachment is DisplaySettings treeSettings)
        {
            settings = treeSettings;
            return true;
        }

        return false;
    }
}
