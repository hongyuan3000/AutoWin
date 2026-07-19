namespace WinAutomator.Api;

using System.Runtime.InteropServices;
using WinAutomator.Recording;

/// <summary>
/// Mouse operations intended for scripting and recorder playback.
/// </summary>
public static class WinMouse
{
    public static void Move(int x, int y)
    {
        SetCursorPos(x, y);
    }

    public static void LeftClick(int x, int y)
    {
        SetCursorPos(x, y);
        Click(MouseEventLeftDown, MouseEventLeftUp);
    }

    public static void RightClick(int x, int y)
    {
        SetCursorPos(x, y);
        Click(MouseEventRightDown, MouseEventRightUp);
    }

    public static void MiddleClick(int x, int y)
    {
        SetCursorPos(x, y);
        Click(MouseEventMiddleDown, MouseEventMiddleUp);
    }

    public static void DoubleClick(int x, int y)
    {
        LeftClick(x, y);
        Thread.Sleep(80);
        LeftClick(x, y);
    }

    public static void LeftDown(int x, int y)
    {
        SetCursorPos(x, y);
        MouseEvent(MouseEventLeftDown, 0, 0, 0, UIntPtr.Zero);
    }

    public static void LeftUp(int x, int y)
    {
        SetCursorPos(x, y);
        MouseEvent(MouseEventLeftUp, 0, 0, 0, UIntPtr.Zero);
    }

    public static void RightDown(int x, int y)
    {
        SetCursorPos(x, y);
        MouseEvent(MouseEventRightDown, 0, 0, 0, UIntPtr.Zero);
    }

    public static void RightUp(int x, int y)
    {
        SetCursorPos(x, y);
        MouseEvent(MouseEventRightUp, 0, 0, 0, UIntPtr.Zero);
    }

    public static void Drag(
        int startX,
        int startY,
        int endX,
        int endY,
        int speedPixelsPerSecond = 4000,
        CoordinateMode coordinateMode = CoordinateMode.Screen)
    {
        if (coordinateMode != CoordinateMode.Screen)
        {
            throw new NotSupportedException("Relative drag playback needs a resolved target window.");
        }

        MoveAndDragScreen(startX, startY, endX, endY, speedPixelsPerSecond);
    }

    private static void Click(uint down, uint up)
    {
        MouseEvent(down, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(40);
        MouseEvent(up, 0, 0, 0, UIntPtr.Zero);
    }

    private static void MoveAndDragScreen(int startX, int startY, int endX, int endY, int speedPixelsPerSecond)
    {
        SetCursorPos(startX, startY);
        MouseEvent(MouseEventLeftDown, 0, 0, 0, UIntPtr.Zero);

        double distance = Math.Sqrt(Math.Pow(endX - startX, 2) + Math.Pow(endY - startY, 2));
        int steps = Math.Max(1, (int)(distance / 10));
        int delay = Math.Max(1, (int)(10000.0 / Math.Max(1, speedPixelsPerSecond)));
        for (int i = 1; i <= steps; i++)
        {
            int x = startX + (int)Math.Round((endX - startX) * (i / (double)steps));
            int y = startY + (int)Math.Round((endY - startY) * (i / (double)steps));
            SetCursorPos(x, y);
            Thread.Sleep(delay);
        }

        MouseEvent(MouseEventLeftUp, 0, 0, 0, UIntPtr.Zero);
    }

    private const uint MouseEventLeftDown = 0x0002;
    private const uint MouseEventLeftUp = 0x0004;
    private const uint MouseEventRightDown = 0x0008;
    private const uint MouseEventRightUp = 0x0010;
    private const uint MouseEventMiddleDown = 0x0020;
    private const uint MouseEventMiddleUp = 0x0040;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll", EntryPoint = "mouse_event")]
    private static extern void MouseEvent(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
}
