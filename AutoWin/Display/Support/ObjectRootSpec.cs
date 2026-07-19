using System;

namespace AutoWin.Display;

public enum ObjectRootKind
{
    Object,
    EmptyObject,
    StaticType
}

public record class ObjectRootSpec(object Object, string ObjectName = "NoName")
{
    public Type ObjectBaseType { get; init; }
    public DisplaySettings DisplaySettings { get; init; }
    public ObjectRootKind RootKind { get; init; } = ObjectRootKind.Object;

    public static ObjectRootSpec ForStatic(Type objectBaseType, string objectName = "NoName", DisplaySettings displaySettings = null)
    {
        if (objectBaseType is null)
        {
            throw new ArgumentNullException(nameof(objectBaseType));
        }

        return new ObjectRootSpec(null, objectName)
        {
            ObjectBaseType = objectBaseType,
            DisplaySettings = displaySettings,
            RootKind = ObjectRootKind.StaticType
        };
    }

    public static ObjectRootSpec ForEmpty(Type objectBaseType = null, string objectName = "NoName", DisplaySettings displaySettings = null)
    {
        return new ObjectRootSpec(null, objectName)
        {
            ObjectBaseType = objectBaseType ?? typeof(object),
            DisplaySettings = displaySettings,
            RootKind = ObjectRootKind.EmptyObject
        };
    }

    public Type GetEffectiveBaseType()
    {
        return this.ObjectBaseType ?? this.Object?.GetType() ?? typeof(object);
    }
}
