using System;

namespace AutoWin.DynType;

[Serializable]
[AttributeUsage(
    AttributeTargets.Class
    | AttributeTargets.Struct
    | AttributeTargets.Field
    | AttributeTargets.Property
    | AttributeTargets.Method,
    AllowMultiple = false,
    Inherited = true)]
public class PeerAccessibleDynAttribute : DynAttribute
{
}

[Serializable]
[AttributeUsage(
    AttributeTargets.Class
    | AttributeTargets.Struct
    | AttributeTargets.Field
    | AttributeTargets.Property
    | AttributeTargets.Method,
    AllowMultiple = false,
    Inherited = true)]
public class PeerInaccessibleDynAttribute : DynAttribute
{
}
