using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace WinAutomator.Recording;

public static class ScreenCaptureService
{
    public static byte[] CapturePng(AutomationRect screenRegion)
    {
        AutomationRect normalized = Normalize(screenRegion);
        if (normalized.Width <= 0 || normalized.Height <= 0)
        {
            throw new ArgumentException("Screen capture region must have positive width and height.", nameof(screenRegion));
        }

        using Bitmap bitmap = new(normalized.Width, normalized.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(normalized.X, normalized.Y, 0, 0, new Size(normalized.Width, normalized.Height));
        using MemoryStream stream = new();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    public static AutomationRect CreateRegion(AutomationPoint firstPoint, AutomationPoint secondPoint)
    {
        int left = Math.Min(firstPoint.X, secondPoint.X);
        int top = Math.Min(firstPoint.Y, secondPoint.Y);
        int right = Math.Max(firstPoint.X, secondPoint.X);
        int bottom = Math.Max(firstPoint.Y, secondPoint.Y);
        return new AutomationRect(left, top, right - left, bottom - top);
    }

    public static AutomationRect ToTopWindowRegion(AutomationRect screenRegion, RecordedWindowSnapshot? topWindow)
    {
        if (topWindow is null)
        {
            return screenRegion;
        }

        return new AutomationRect(
            screenRegion.X - topWindow.Bounds.X,
            screenRegion.Y - topWindow.Bounds.Y,
            screenRegion.Width,
            screenRegion.Height);
    }

    private static AutomationRect Normalize(AutomationRect region)
    {
        int left = Math.Min(region.Left, region.Right);
        int top = Math.Min(region.Top, region.Bottom);
        int right = Math.Max(region.Left, region.Right);
        int bottom = Math.Max(region.Top, region.Bottom);
        return new AutomationRect(left, top, right - left, bottom - top);
    }
}
