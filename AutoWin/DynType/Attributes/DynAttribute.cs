using System;

namespace AutoWin.DynType;

// DynAttribute can be used like an attribute. But it can also be added to DynProperty, DynMethod directly by code.
// DynAttribute can use non-constant values. However, dynAttribute values must be serializable.
[Serializable]
public abstract class DynAttribute : Attribute
{
}
