using AutoWin.DynType;
using System;
using System.IO;
using System.Linq;

namespace AutoWin.Display;

public static class SerializedRootHostFactory
{
    public const string SerializationFilenamePropertyName = "SerializationFilename";

    public static DynHost CreateFromFile(string filename)
    {
        object data = SerializeExt.DeserializeData(filename);
        if (data is DynHost host)
        {
            return PrepareLoadedHost(host, filename);
        }

        return Create(data, filename);
    }

    public static DynHost Create(object data, string filename)
    {
        string hostName = Path.GetFileNameWithoutExtension(filename);
        DynHost host = new(data, typeof(object));
        host.DefDp = new NameDynProperty(hostName, typeof(object));
        host.AttachedProperties.Add(new AttachedValueDynProperty(SerializationFilenamePropertyName, filename));
        return host;
    }

    private static DynHost PrepareLoadedHost(DynHost host, string filename)
    {
        host.ParentHost = null;
        if (host.DefDp is null)
        {
            string hostName = Path.GetFileNameWithoutExtension(filename);
            host.DefDp = new NameDynProperty(hostName, host.DefType);
        }

        host.RebuildAttachedExtensionMembers();
        SetSerializationFilename(host, filename);
        return host;
    }

    public static object GetSerializationFilename(DynHost host)
    {
        DynProperty property = host.AttachedProperties.FirstOrDefault(dp => dp.Name == SerializationFilenamePropertyName);
        return property?.GetValue(host) ?? "";
    }

    public static void SetSerializationFilename(DynHost host, string filename)
    {
        DynProperty property = host.AttachedProperties.FirstOrDefault(dp => dp.Name == SerializationFilenamePropertyName);
        if (property is null)
        {
            host.AttachedProperties.Add(new AttachedValueDynProperty(SerializationFilenamePropertyName, filename));
            return;
        }

        property.SetValue(host, filename);
    }
}
