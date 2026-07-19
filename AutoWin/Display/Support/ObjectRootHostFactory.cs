using System;
using AutoWin.DynType;

namespace AutoWin.Display;

public static class ObjectRootHostFactory
{
    public const string RootKindAttachmentKey = "ObjectRootKind";

    public static DynHost Create(ObjectRootSpec rootSpec)
    {
        if (rootSpec is null)
        {
            throw new ArgumentNullException(nameof(rootSpec));
        }

        Type defType = rootSpec.GetEffectiveBaseType();
        DynHost host = new(rootSpec.Object, defType);
        host.DefDp = new NameDynProperty(rootSpec.ObjectName, defType);
        host.Attachments[RootKindAttachmentKey] = rootSpec.RootKind;

        if (rootSpec.DisplaySettings is not null)
        {
            DisplaySettings localSettings = new();
            SerializeExt.CopyFields(rootSpec.DisplaySettings, localSettings);
            DisplaySettingsMetadata.ConfigureAsLocalOverride(localSettings, host, null);
            host.Attachments[DisplaySettingsResolver.LocalSettingsAttachmentKey] = localSettings;
        }

        return host;
    }
}
