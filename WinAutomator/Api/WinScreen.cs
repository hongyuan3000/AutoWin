namespace WinAutomator.Api;

using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using AutoWin.Display;

/// <summary>
/// Screen capture and image matching operations intended for scripting and recorder playback.
/// </summary>
public static class WinScreen
{
    public static byte[] ImageFromBase64(string base64)
    {
        return Convert.FromBase64String(base64 ?? throw new ArgumentNullException(nameof(base64)));
    }

    public static ImageSet ImageSetFromBase64(string name, string preferredLabel, params string[] variantParts)
    {
        if (variantParts is null || variantParts.Length == 0 || variantParts.Length % 4 != 0)
        {
            throw new ArgumentException("Image set variants must be label, base64, width, height groups.", nameof(variantParts));
        }

        ImageSet set = new() { Name = name, PreferredLabel = preferredLabel };
        for (int index = 0; index < variantParts.Length; index += 4)
        {
            string label = variantParts[index];
            _ = int.TryParse(variantParts[index + 2], out int width);
            _ = int.TryParse(variantParts[index + 3], out int height);
            set.Variants.Add(new ImageVariant
            {
                Label = label,
                Image = ImageValue.FromBase64(name + "_" + label, variantParts[index + 1], width, height)
            });
        }

        return set;
    }

    public static FindImageResult FindImage(
        long hwnd,
        byte[] imageBytes,
        ImageSearchPriority priority = ImageSearchPriority.TopThenLeft,
        int startX = 0,
        int startY = 0,
        int searchWidth = 0,
        int searchHeight = 0,
        int timeoutMilliseconds = 0)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);
        return FindImages(
            hwnd,
            [(null, imageBytes)],
            priority,
            startX,
            startY,
            searchWidth,
            searchHeight,
            timeoutMilliseconds);
    }

    public static FindImageResult FindImage(
        long hwnd,
        ImageValue image,
        ImageSearchPriority priority = ImageSearchPriority.TopThenLeft,
        int startX = 0,
        int startY = 0,
        int searchWidth = 0,
        int searchHeight = 0,
        int timeoutMilliseconds = 0)
    {
        ArgumentNullException.ThrowIfNull(image);
        return FindImages(
            hwnd,
            [(image.Name, image.Bytes)],
            priority,
            startX,
            startY,
            searchWidth,
            searchHeight,
            timeoutMilliseconds);
    }

    public static FindImageResult FindImage(
        long hwnd,
        ImageSet imageSet,
        ImageSearchPriority priority = ImageSearchPriority.TopThenLeft,
        int startX = 0,
        int startY = 0,
        int searchWidth = 0,
        int searchHeight = 0,
        int timeoutMilliseconds = 0)
    {
        ArgumentNullException.ThrowIfNull(imageSet);
        List<(string? Label, byte[] Bytes)> images = imageSet.GetSearchOrder()
            .Select(variant => ((string?)variant.Label, variant.Image.Bytes))
            .ToList();
        return FindImages(
            hwnd,
            images,
            priority,
            startX,
            startY,
            searchWidth,
            searchHeight,
            timeoutMilliseconds);
    }

    public static bool WaitForImageDisappear(
        long hwnd,
        byte[] imageBytes,
        ImageSearchPriority priority = ImageSearchPriority.TopThenLeft,
        int startX = 0,
        int startY = 0,
        int searchWidth = 0,
        int searchHeight = 0,
        int timeoutMilliseconds = 30000)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);
        return WaitForImagesToDisappear(
            hwnd,
            [(null, imageBytes)],
            priority,
            startX,
            startY,
            searchWidth,
            searchHeight,
            timeoutMilliseconds);
    }

    public static bool WaitForImageDisappear(
        long hwnd,
        ImageValue image,
        ImageSearchPriority priority = ImageSearchPriority.TopThenLeft,
        int startX = 0,
        int startY = 0,
        int searchWidth = 0,
        int searchHeight = 0,
        int timeoutMilliseconds = 30000)
    {
        ArgumentNullException.ThrowIfNull(image);
        return WaitForImagesToDisappear(
            hwnd,
            [(image.Name, image.Bytes)],
            priority,
            startX,
            startY,
            searchWidth,
            searchHeight,
            timeoutMilliseconds);
    }

    public static bool WaitForImageDisappear(
        long hwnd,
        ImageSet imageSet,
        ImageSearchPriority priority = ImageSearchPriority.TopThenLeft,
        int startX = 0,
        int startY = 0,
        int searchWidth = 0,
        int searchHeight = 0,
        int timeoutMilliseconds = 30000)
    {
        ArgumentNullException.ThrowIfNull(imageSet);
        return WaitForImagesToDisappear(
            hwnd,
            imageSet.GetSearchOrder()
                .Select(variant => ((string?)variant.Label, variant.Image.Bytes))
                .ToList(),
            priority,
            startX,
            startY,
            searchWidth,
            searchHeight,
            timeoutMilliseconds);
    }

    private static FindImageResult FindImages(
        long hwnd,
        IReadOnlyList<(string? Label, byte[] Bytes)> images,
        ImageSearchPriority priority,
        int startX,
        int startY,
        int searchWidth,
        int searchHeight,
        int timeoutMilliseconds)
    {
        if (images.Count == 0)
        {
            return FindImageResult.NotFound;
        }

        using PreparedImageCollection prepared = new(images);
        DateTime deadline = timeoutMilliseconds <= 0
            ? DateTime.MinValue
            : DateTime.Now.AddMilliseconds(timeoutMilliseconds);
        do
        {
            FindImageResult result = FindPreparedImageOnce(
                hwnd,
                prepared,
                priority,
                startX,
                startY,
                searchWidth,
                searchHeight);
            if (result.Found)
            {
                return result;
            }

            if (timeoutMilliseconds <= 0)
            {
                return FindImageResult.NotFound;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.Now < deadline);

        return FindImageResult.NotFound;
    }

    private static bool WaitForImagesToDisappear(
        long hwnd,
        IReadOnlyList<(string? Label, byte[] Bytes)> images,
        ImageSearchPriority priority,
        int startX,
        int startY,
        int searchWidth,
        int searchHeight,
        int timeoutMilliseconds)
    {
        if (images.Count == 0)
        {
            return true;
        }

        using PreparedImageCollection prepared = new(images);
        DateTime deadline = timeoutMilliseconds <= 0
            ? DateTime.MinValue
            : DateTime.Now.AddMilliseconds(timeoutMilliseconds);
        do
        {
            if (!FindPreparedImageOnce(
                    hwnd,
                    prepared,
                    priority,
                    startX,
                    startY,
                    searchWidth,
                    searchHeight).Found)
            {
                return true;
            }

            if (timeoutMilliseconds <= 0)
            {
                return false;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.Now < deadline);

        return !FindPreparedImageOnce(
            hwnd,
            prepared,
            priority,
            startX,
            startY,
            searchWidth,
            searchHeight).Found;
    }

    private static FindImageResult FindPreparedImageOnce(
        long hwnd,
        PreparedImageCollection prepared,
        ImageSearchPriority priority,
        int startX,
        int startY,
        int searchWidth,
        int searchHeight)
    {
        Rectangle searchRect = GetSearchRect(hwnd, startX, startY, searchWidth, searchHeight);
        if (searchRect.Width <= 0 || searchRect.Height <= 0)
        {
            return FindImageResult.NotFound;
        }

        using Bitmap haystack = CaptureScreen(searchRect);
        for (int index = 0; index < prepared.Images.Count; index++)
        {
            PreparedImage image = prepared.Images[index];
            if (searchRect.Width < image.Bitmap.Width || searchRect.Height < image.Bitmap.Height)
            {
                continue;
            }

            FindImageResult result = FindImageByPriority(
                haystack,
                image.Bitmap,
                image.Probe,
                priority,
                startX,
                startY);
            if (result.Found)
            {
                return result with
                {
                    MatchedVariantIndex = index,
                    MatchedVariantLabel = image.Label
                };
            }
        }

        return FindImageResult.NotFound;
    }

    private static Rectangle GetSearchRect(long window, int startX, int startY, int searchWidth, int searchHeight)
    {
        if (window == 0)
        {
            Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? Rectangle.Empty;
            return BuildSearchRect(bounds.X, bounds.Y, bounds.Width, bounds.Height, startX, startY, searchWidth, searchHeight);
        }

        if (!GetWindowRect(new IntPtr(window), out NativeRect rect))
        {
            return Rectangle.Empty;
        }

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        return BuildSearchRect(rect.Left, rect.Top, width, height, startX, startY, searchWidth, searchHeight);
    }

    private static Rectangle BuildSearchRect(
        int originX,
        int originY,
        int fullWidth,
        int fullHeight,
        int startX,
        int startY,
        int searchWidth,
        int searchHeight)
    {
        int width = searchWidth > 0 ? searchWidth : fullWidth - startX;
        int height = searchHeight > 0 ? searchHeight : fullHeight - startY;
        return new Rectangle(originX + startX, originY + startY, Math.Max(0, width), Math.Max(0, height));
    }

    private static Bitmap CaptureScreen(Rectangle region)
    {
        Bitmap bitmap = new(region.Width, region.Height, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(region.Left, region.Top, 0, 0, region.Size);
        return bitmap;
    }

    private static IEnumerable<int> CreateRange(int min, int max, bool ascending)
    {
        if (ascending)
        {
            for (int i = min; i <= max; i++)
            {
                yield return i;
            }

            yield break;
        }

        for (int i = max; i >= min; i--)
        {
            yield return i;
        }
    }

    private static FindImageResult FindImageByPriority(
        Bitmap haystack,
        Bitmap needle,
        ImageMatchProbe probe,
        ImageSearchPriority priority,
        int offsetX,
        int offsetY)
    {
        int maxX = haystack.Width - needle.Width;
        int maxY = haystack.Height - needle.Height;
        bool primaryIsVertical = priority is ImageSearchPriority.TopThenLeft
            or ImageSearchPriority.TopThenRight
            or ImageSearchPriority.BottomThenLeft
            or ImageSearchPriority.BottomThenRight;
        IEnumerable<int> primaryRange = primaryIsVertical
            ? CreateRange(0, maxY, IsPrimaryAscending(priority))
            : CreateRange(0, maxX, IsPrimaryAscending(priority));
        IEnumerable<int> secondaryRange = primaryIsVertical
            ? CreateRange(0, maxX, IsSecondaryAscending(priority))
            : CreateRange(0, maxY, IsSecondaryAscending(priority));

        foreach (int primary in primaryRange)
        {
            foreach (int secondary in secondaryRange)
            {
                int x = primaryIsVertical ? secondary : primary;
                int y = primaryIsVertical ? primary : secondary;
                if (probe.Matches(haystack, x, y) && ImageMatchesAt(haystack, needle, x, y))
                {
                    return new FindImageResult(true, offsetX + x, offsetY + y);
                }
            }
        }

        return FindImageResult.NotFound;
    }

    private static bool IsPrimaryAscending(ImageSearchPriority priority)
    {
        return priority is ImageSearchPriority.TopThenLeft
            or ImageSearchPriority.TopThenRight
            or ImageSearchPriority.LeftThenTop
            or ImageSearchPriority.LeftThenBottom;
    }

    private static bool IsSecondaryAscending(ImageSearchPriority priority)
    {
        return priority is ImageSearchPriority.TopThenLeft
            or ImageSearchPriority.BottomThenLeft
            or ImageSearchPriority.LeftThenTop
            or ImageSearchPriority.RightThenTop;
    }

    private static bool ImageMatchesAt(Bitmap haystack, Bitmap needle, int x, int y)
    {
        for (int iy = 0; iy < needle.Height; iy++)
        {
            for (int ix = 0; ix < needle.Width; ix++)
            {
                if (haystack.GetPixel(x + ix, y + iy) != needle.GetPixel(ix, iy))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private sealed class PreparedImageCollection : IDisposable
    {
        public PreparedImageCollection(IReadOnlyList<(string? Label, byte[] Bytes)> images)
        {
            foreach ((string? label, byte[] bytes) in images)
            {
                this.Images.Add(new PreparedImage(label, bytes));
            }
        }

        public List<PreparedImage> Images { get; } = [];

        public void Dispose()
        {
            foreach (PreparedImage image in this.Images)
            {
                image.Dispose();
            }
        }
    }

    private sealed class PreparedImage : IDisposable
    {
        public PreparedImage(string? label, byte[] bytes)
        {
            using MemoryStream stream = new(bytes ?? throw new ArgumentNullException(nameof(bytes)), writable: false);
            using Bitmap decoded = new(stream);
            this.Bitmap = new Bitmap(decoded);
            this.Probe = ImageMatchProbe.Create(this.Bitmap);
            this.Label = label;
        }

        public string? Label { get; }

        public Bitmap Bitmap { get; }

        public ImageMatchProbe Probe { get; }

        public void Dispose() => this.Bitmap.Dispose();
    }

    private sealed class ImageMatchProbe
    {
        private ImageMatchProbe(List<(int X, int Y, Color Color)> pixels)
        {
            this.Pixels = pixels;
        }

        private List<(int X, int Y, Color Color)> Pixels { get; }

        public static ImageMatchProbe Create(Bitmap needle)
        {
            List<(int X, int Y, Color Color)> pixels = [];
            AddIfMissing(pixels, 0, 0, needle.GetPixel(0, 0));
            AddFirstHorizontalEdge(pixels, needle, forward: true);
            AddFirstHorizontalEdge(pixels, needle, forward: false);
            AddIfMissing(pixels, needle.Width - 1, needle.Height - 1, needle.GetPixel(needle.Width - 1, needle.Height - 1));
            return new ImageMatchProbe(pixels);
        }

        public bool Matches(Bitmap haystack, int x, int y)
        {
            foreach ((int px, int py, Color color) in this.Pixels)
            {
                if (haystack.GetPixel(x + px, y + py) != color)
                {
                    return false;
                }
            }

            return true;
        }

        private static void AddFirstHorizontalEdge(List<(int X, int Y, Color Color)> pixels, Bitmap needle, bool forward)
        {
            int start = forward ? 0 : needle.Width - 2;
            int end = forward ? needle.Width - 1 : -1;
            int step = forward ? 1 : -1;
            for (int x = start; x != end; x += step)
            {
                for (int y = 0; y < needle.Height; y++)
                {
                    if (needle.GetPixel(x, y) != needle.GetPixel(x + 1, y))
                    {
                        AddIfMissing(pixels, x, y, needle.GetPixel(x, y));
                        AddIfMissing(pixels, x + 1, y, needle.GetPixel(x + 1, y));
                        return;
                    }
                }
            }
        }

        private static void AddIfMissing(List<(int X, int Y, Color Color)> pixels, int x, int y, Color color)
        {
            if (!pixels.Any(pixel => pixel.X == x && pixel.Y == y))
            {
                pixels.Add((x, y, color));
            }
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativeRect
    {
        public readonly int Left;
        public readonly int Top;
        public readonly int Right;
        public readonly int Bottom;
    }
}

public enum ImageSearchPriority
{
    TopThenLeft,
    TopThenRight,
    BottomThenLeft,
    BottomThenRight,
    LeftThenTop,
    LeftThenBottom,
    RightThenTop,
    RightThenBottom
}

public sealed record FindImageResult(bool Found, int X, int Y)
{
    public int MatchedVariantIndex { get; init; } = -1;

    public string? MatchedVariantLabel { get; init; }

    public static FindImageResult NotFound { get; } = new(false, -1, -1);
}
