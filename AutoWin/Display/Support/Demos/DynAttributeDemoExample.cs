using System;
using AutoWin.DynType;

namespace AutoWin.Display.Support.Demos;

[Serializable]
[DisplayTypeDyn(OriginalOrder = true)]
public class DynAttributeDemoExample
{
    [DisplayMemberDyn(DisplayName = "Feature", DisplayOrder = 0, Tooltip = "Attribute or related AutoWin feature demonstrated by the row.")]
    public string Attribute { get; set; }

    [DisplayMemberDyn(DisplayName = "Where To Look", DisplayOrder = 1, Tooltip = "The demo object, member, or action to inspect.")]
    public string WhereToLook { get; set; }

    [DisplayMemberDyn(DisplayName = "What To Try", DisplayOrder = 2, Tooltip = "The behavior this example is intended to show.")]
    public string WhatItShows { get; set; }

    public override string ToString()
    {
        return this.Attribute + ": " + this.WhereToLook;
    }
}
