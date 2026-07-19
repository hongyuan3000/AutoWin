using System;

namespace AutoWin.Display;

public static class DisplayMemberOrderModeHelper
{
    public static DisplayMemberOrderMode GetNextMode(DisplayMemberOrderMode currentMode)
    {
        return currentMode switch
        {
            DisplayMemberOrderMode.DefinedOrder => DisplayMemberOrderMode.Alphabetical,
            DisplayMemberOrderMode.Alphabetical => DisplayMemberOrderMode.DefinedThenAlphabeticalRemainder,
            _ => DisplayMemberOrderMode.DefinedOrder
        };
    }

    public static string GetNextModeDisplayText(DisplayMemberOrderMode currentMode)
    {
        return GetModeDisplayText(GetNextMode(currentMode));
    }

    public static string GetNextModeToolTip(DisplayMemberOrderMode currentMode)
    {
        DisplayMemberOrderMode nextMode = GetNextMode(currentMode);
        return "Switch member ordering to " + GetModeDescription(nextMode) + ".";
    }

    public static string GetModeDisplayText(DisplayMemberOrderMode mode)
    {
        return mode switch
        {
            DisplayMemberOrderMode.DefinedOrder => "Use Defined Order",
            DisplayMemberOrderMode.Alphabetical => "Use Alphabetical",
            _ => "Use Defined+Alpha"
        };
    }

    public static string GetModeDescription(DisplayMemberOrderMode mode)
    {
        return mode switch
        {
            DisplayMemberOrderMode.DefinedOrder => "the defined display order",
            DisplayMemberOrderMode.Alphabetical => "alphabetical order",
            _ => "defined order with alphabetical remainder"
        };
    }
}
