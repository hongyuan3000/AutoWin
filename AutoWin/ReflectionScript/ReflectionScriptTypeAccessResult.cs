using System;

namespace AutoWin.ReflectionScript;

public enum ReflectionScriptTypeAccessReason
{
    AllowedLocalHost,
    AllowedByPeerAccessibleAttribute,
    AllowedByExplicitTypeRule,
    AllowedByAccessibleMembers,
    DeniedNullType,
    DeniedAssemblyNotApproved,
    DeniedByPeerInaccessibleAttribute,
    DeniedNoAccessibleMembers
}

[Serializable]
public sealed class ReflectionScriptTypeAccessResult
{
    public ReflectionScriptTypeAccessResult(
        bool isAllowed,
        ReflectionScriptTypeAccessReason reason,
        ReflectionScriptAccessCapability allowedCapabilities = ReflectionScriptAccessCapability.None,
        int allowedMemberCount = 0)
    {
        this.IsAllowed = isAllowed;
        this.Reason = reason;
        this.AllowedCapabilities = allowedCapabilities;
        this.AllowedMemberCount = allowedMemberCount;
    }

    public bool IsAllowed { get; }

    public ReflectionScriptTypeAccessReason Reason { get; }

    public ReflectionScriptAccessCapability AllowedCapabilities { get; }

    public int AllowedMemberCount { get; }
}
