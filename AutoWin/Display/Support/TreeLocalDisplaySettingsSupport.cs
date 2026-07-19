using System.Linq;
using AutoWin.DynType;

namespace AutoWin.Display;

public static class TreeLocalDisplaySettingsSupport
{
    public const string LocalSettingsPropertyName = "LocalDisplaySettings";

    public static bool HasLocalOverride(DynHost host)
    {
        return DisplaySettingsResolver.TryGetLocalSettings(host, out _);
    }

    public static DisplaySettings GetOrCreateLocalOverride(DynHost host, DisplaySettings fallbackSettings)
    {
        if (host is null)
        {
            return null;
        }

        if (DisplaySettingsResolver.TryGetLocalSettings(host, out DisplaySettings existing))
        {
            EnsureAttachedProperties(host, fallbackSettings);
            EnsureLocalSettingsProperty(host);
            return existing;
        }

        DisplaySettings effectiveSettings = DisplaySettingsResolver.GetEffectiveSettings(host.ParentHost, fallbackSettings) ?? fallbackSettings ?? new DisplaySettings();
        DisplaySettings localSettings = new();
        SerializeExt.CopyFields(effectiveSettings, localSettings);
        DisplaySettingsMetadata.ConfigureAsLocalOverride(localSettings, host, fallbackSettings?.MyDisplayer ?? effectiveSettings.MyDisplayer);
        host.Attachments[DisplaySettingsResolver.LocalSettingsAttachmentKey] = localSettings;
        EnsureAttachedProperties(host, fallbackSettings);
        EnsureLocalSettingsProperty(host);
        return localSettings;
    }

    public static void RemoveLocalOverride(DynHost host)
    {
        if (host is null)
        {
            return;
        }

        host.Attachments.Remove(DisplaySettingsResolver.LocalSettingsAttachmentKey);
        DynProperty property = host.AttachedProperties.FirstOrDefault(p => p.Name == LocalSettingsPropertyName);
        if (property is not null)
        {
            host.AttachedProperties.Remove(property);
        }
    }

    public static void EnsureAttachedProperties(DynHost host, DisplaySettings fallbackSettings)
    {
        _ = fallbackSettings;
    }

    private static void EnsureLocalSettingsProperty(DynHost host)
    {
        if (host.AttachedProperties.Any(p => p.Name == LocalSettingsPropertyName))
        {
            return;
        }

        DelegateDynProperty property = new(
            LocalSettingsPropertyName,
            _ => host.Attachments.TryGetValue(DisplaySettingsResolver.LocalSettingsAttachmentKey, out object value) ? value : null,
            (_, value) => host.Attachments[DisplaySettingsResolver.LocalSettingsAttachmentKey] = value,
            System.Array.Empty<object>(),
            typeof(DisplaySettings));
        property.Attributes =
        [
            new DisplayMemberDynAttribute
            {
                DisplayName = "Local Display Settings",
                Tooltip = "Optional node-local override for tree display settings."
            }
        ];
        host.AttachedProperties.Add(property);
    }
}
