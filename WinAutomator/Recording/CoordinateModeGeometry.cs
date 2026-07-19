namespace WinAutomator.Recording;

public static class CoordinateModeGeometry
{
    public static bool IsTopWindow(CoordinateMode mode)
    {
        return mode is CoordinateMode.TopWindowTopLeft
            or CoordinateMode.TopWindowTopRight
            or CoordinateMode.TopWindowBottomLeft
            or CoordinateMode.TopWindowBottomRight;
    }

    public static bool IsChildWindow(CoordinateMode mode)
    {
        return mode is CoordinateMode.ChildWindowTopLeft
            or CoordinateMode.ChildWindowTopRight
            or CoordinateMode.ChildWindowBottomLeft
            or CoordinateMode.ChildWindowBottomRight;
    }

    public static AutomationPoint EncodeFromTopLeft(
        AutomationPoint topLeftPoint,
        AutomationSize size,
        CoordinateMode mode)
    {
        return mode switch
        {
            CoordinateMode.TopWindowTopLeft or CoordinateMode.ChildWindowTopLeft => topLeftPoint,
            CoordinateMode.TopWindowTopRight or CoordinateMode.ChildWindowTopRight =>
                new AutomationPoint(size.Width - topLeftPoint.X, topLeftPoint.Y),
            CoordinateMode.TopWindowBottomLeft or CoordinateMode.ChildWindowBottomLeft =>
                new AutomationPoint(topLeftPoint.X, size.Height - topLeftPoint.Y),
            CoordinateMode.TopWindowBottomRight or CoordinateMode.ChildWindowBottomRight =>
                new AutomationPoint(size.Width - topLeftPoint.X, size.Height - topLeftPoint.Y),
            _ => topLeftPoint
        };
    }

    public static AutomationPoint ResolveToScreen(
        AutomationPoint encodedPoint,
        AutomationRect bounds,
        CoordinateMode mode)
    {
        return mode switch
        {
            CoordinateMode.TopWindowTopLeft or CoordinateMode.ChildWindowTopLeft =>
                new AutomationPoint(bounds.Left + encodedPoint.X, bounds.Top + encodedPoint.Y),
            CoordinateMode.TopWindowTopRight or CoordinateMode.ChildWindowTopRight =>
                new AutomationPoint(bounds.Right - encodedPoint.X, bounds.Top + encodedPoint.Y),
            CoordinateMode.TopWindowBottomLeft or CoordinateMode.ChildWindowBottomLeft =>
                new AutomationPoint(bounds.Left + encodedPoint.X, bounds.Bottom - encodedPoint.Y),
            CoordinateMode.TopWindowBottomRight or CoordinateMode.ChildWindowBottomRight =>
                new AutomationPoint(bounds.Right - encodedPoint.X, bounds.Bottom - encodedPoint.Y),
            CoordinateMode.Screen => encodedPoint,
            _ => throw new NotSupportedException("Coordinate mode " + mode + " cannot be resolved against window bounds.")
        };
    }
}
