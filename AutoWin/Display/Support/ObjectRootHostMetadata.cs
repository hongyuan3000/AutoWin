using AutoWin.DynType;

namespace AutoWin.Display;

public static class ObjectRootHostMetadata
{
    public static ObjectRootKind GetRootKind(DynHost host)
    {
        if (host?.Attachments.TryGetValue(ObjectRootHostFactory.RootKindAttachmentKey, out object kind) == true
            && kind is ObjectRootKind rootKind)
        {
            return rootKind;
        }

        return ObjectRootKind.Object;
    }

    public static bool IsStaticTypeRoot(DynHost host)
    {
        return host?.ParentHost is null && GetRootKind(host) == ObjectRootKind.StaticType;
    }

    public static void SetRootKind(DynHost host, ObjectRootKind rootKind)
    {
        if (host is null) return;
        host.Attachments[ObjectRootHostFactory.RootKindAttachmentKey] = rootKind;
    }
}
