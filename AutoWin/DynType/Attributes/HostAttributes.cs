using System;

namespace AutoWin.DynType;

[Serializable]
public class HostAttachedActionDynAttribute : DynAttribute
{
    public string Key;

    public HostAttachedActionDynAttribute(string key)
    {
        this.Key = key;
    }
}

[Serializable]
public class ProjectedExtensionMemberDynAttribute : DynAttribute
{
}

[Serializable]
public class ProjectedSkinMemberDynAttribute : DynAttribute
{
    public ProjectedSkinMemberDynAttribute(string skinTypeName)
    {
        this.SkinTypeName = skinTypeName;
    }

    public string SkinTypeName { get; }
}
