using System.Text.RegularExpressions;
using AutoWin.Display;
using WinAutomator.Ocr;
using WinAutomator.Recording;

namespace WinAutomator.Api;

/// <summary>
/// OCR operations intended for text-based screen targeting.
/// </summary>
public static class WinOcr
{
    public static IOcrEngine Engine { get; set; } = new WindowsBuiltInOcrEngine();

    public static OcrResult Read(OcrRequest request)
    {
        return Engine.Read(request);
    }

    public static string ReadText(
        long hwnd,
        object? image = null,
        int regionX = 0,
        int regionY = 0,
        int regionWidth = 0,
        int regionHeight = 0,
        string languageTag = "en-US")
    {
        return GetText(ReadFrame(hwnd, image, regionX, regionY, regionWidth, regionHeight, languageTag).Result);
    }

    public static string AssertText(
        long hwnd,
        string text,
        object? image = null,
        TextMatchMode matchMode = TextMatchMode.Partial,
        int regionX = 0,
        int regionY = 0,
        int regionWidth = 0,
        int regionHeight = 0,
        string languageTag = "en-US")
    {
        OcrFrame frame = ReadFrame(hwnd, image, regionX, regionY, regionWidth, regionHeight, languageTag);
        string readText = GetText(frame.Result);
        if (!HasText(frame.Result, readText, text, matchMode, out _))
        {
            throw new InvalidOperationException("OCR text '" + text + "' was not found. Read: " + Summarize(readText));
        }

        return readText;
    }

    public static bool WaitTextAppear(
        long hwnd,
        string text,
        object? image = null,
        TextMatchMode matchMode = TextMatchMode.Partial,
        int regionX = 0,
        int regionY = 0,
        int regionWidth = 0,
        int regionHeight = 0,
        int timeoutMilliseconds = 30000,
        string languageTag = "en-US")
    {
        return WaitText(
            hwnd,
            text,
            image,
            matchMode,
            regionX,
            regionY,
            regionWidth,
            regionHeight,
            timeoutMilliseconds,
            languageTag,
            shouldAppear: true);
    }

    public static bool WaitTextDisappear(
        long hwnd,
        string text,
        object? image = null,
        TextMatchMode matchMode = TextMatchMode.Partial,
        int regionX = 0,
        int regionY = 0,
        int regionWidth = 0,
        int regionHeight = 0,
        int timeoutMilliseconds = 30000,
        string languageTag = "en-US")
    {
        return WaitText(
            hwnd,
            text,
            image,
            matchMode,
            regionX,
            regionY,
            regionWidth,
            regionHeight,
            timeoutMilliseconds,
            languageTag,
            shouldAppear: false);
    }

    public static bool ClickText(
        long hwnd,
        string text,
        object? image = null,
        TextMatchMode matchMode = TextMatchMode.Partial,
        OcrClickPoint clickPoint = OcrClickPoint.Center,
        int customOffsetX = 0,
        int customOffsetY = 0,
        int regionX = 0,
        int regionY = 0,
        int regionWidth = 0,
        int regionHeight = 0,
        string languageTag = "en-US")
    {
        OcrFrame frame = ReadFrame(hwnd, image, regionX, regionY, regionWidth, regionHeight, languageTag);
        OcrTextBox? match = FindMatchingBox(frame.Result, text, matchMode);
        if (match is null)
        {
            return false;
        }

        int relativeX = clickPoint switch
        {
            OcrClickPoint.Left => match.Bounds.Left + 2,
            OcrClickPoint.Right => match.Bounds.Right - 2,
            OcrClickPoint.CustomOffset => match.Bounds.Left + customOffsetX,
            _ => match.Bounds.Left + match.Bounds.Width / 2
        };
        int relativeY = clickPoint == OcrClickPoint.CustomOffset
            ? match.Bounds.Top + customOffsetY
            : match.Bounds.Top + match.Bounds.Height / 2;
        WinMouse.LeftClick(frame.ScreenOriginX + relativeX, frame.ScreenOriginY + relativeY);
        return true;
    }

    private static bool WaitText(
        long hwnd,
        string text,
        object? image,
        TextMatchMode matchMode,
        int regionX,
        int regionY,
        int regionWidth,
        int regionHeight,
        int timeoutMilliseconds,
        string languageTag,
        bool shouldAppear)
    {
        DateTime deadline = timeoutMilliseconds <= 0
            ? DateTime.MinValue
            : DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        do
        {
            OcrFrame frame = ReadFrame(hwnd, image, regionX, regionY, regionWidth, regionHeight, languageTag);
            string readText = GetText(frame.Result);
            bool found = HasText(frame.Result, readText, text, matchMode, out _);
            if (found == shouldAppear)
            {
                return true;
            }

            if (timeoutMilliseconds <= 0)
            {
                return false;
            }

            AutoWin.AW.Sleep(250);
        }
        while (DateTime.UtcNow < deadline);

        return false;
    }

    private static OcrFrame ReadFrame(
        long hwnd,
        object? image,
        int regionX,
        int regionY,
        int regionWidth,
        int regionHeight,
        string languageTag)
    {
        AutomationRect windowBounds = hwnd == 0 ? AutomationRect.Empty : WinWindow.GetBounds(hwnd);
        bool useLiveRegion = regionWidth > 0 && regionHeight > 0;
        byte[] bytes;
        int screenOriginX;
        int screenOriginY;
        if (useLiveRegion)
        {
            screenOriginX = (hwnd == 0 ? 0 : windowBounds.X) + regionX;
            screenOriginY = (hwnd == 0 ? 0 : windowBounds.Y) + regionY;
            bytes = ScreenCaptureService.CapturePng(new AutomationRect(
                screenOriginX,
                screenOriginY,
                regionWidth,
                regionHeight));
        }
        else if (image is not null)
        {
            bytes = GetImageBytes(image);
            screenOriginX = hwnd == 0 ? 0 : windowBounds.X;
            screenOriginY = hwnd == 0 ? 0 : windowBounds.Y;
        }
        else
        {
            if (hwnd == 0 || windowBounds.Width <= 0 || windowBounds.Height <= 0)
            {
                throw new InvalidOperationException("OCR needs an image or a valid target window.");
            }

            bytes = ScreenCaptureService.CapturePng(windowBounds);
            screenOriginX = windowBounds.X;
            screenOriginY = windowBounds.Y;
        }

        OcrResult result = Read(new OcrRequest
        {
            ImageBytes = bytes,
            LanguageTag = string.IsNullOrWhiteSpace(languageTag) ? "en-US" : languageTag,
            RegionMode = useLiveRegion ? OcrRegionMode.CustomRegion : OcrRegionMode.ImageAnchorRegion,
            Region = useLiveRegion
                ? new AutomationRect(regionX, regionY, regionWidth, regionHeight)
                : null
        });
        return new OcrFrame(result, screenOriginX, screenOriginY);
    }

    private static byte[] GetImageBytes(object image)
    {
        return image switch
        {
            byte[] bytes when bytes.Length > 0 => bytes,
            ImageValue value when value.Bytes.Length > 0 => value.Bytes,
            ImageSet set when set.Preferred.Bytes.Length > 0 => set.Preferred.Bytes,
            _ => throw new ArgumentException(
                "OCR image must be byte[], ImageValue, or ImageSet with encoded image bytes.",
                nameof(image))
        };
    }

    private static string GetText(OcrResult result)
    {
        string text = result.Text?.Trim() ?? "";
        return string.IsNullOrWhiteSpace(text) && result.TextBoxes.Count > 0
            ? string.Join(" ", result.TextBoxes.Select(box => box.Text)).Trim()
            : text;
    }

    private static bool HasText(
        OcrResult result,
        string readText,
        string target,
        TextMatchMode matchMode,
        out OcrTextBox? match)
    {
        if (TextMatches(readText, target, matchMode))
        {
            match = FindMatchingBox(result, target, matchMode)
                ?? UnionTextBoxes(readText, result.TextBoxes);
            return true;
        }

        match = FindMatchingBox(result, target, matchMode);
        return match is not null;
    }

    private static OcrTextBox? FindMatchingBox(OcrResult result, string target, TextMatchMode matchMode)
    {
        foreach (OcrTextBox box in result.TextBoxes)
        {
            if (TextMatches(box.Text, target, matchMode))
            {
                return box;
            }
        }

        int maxWords = Math.Min(12, result.TextBoxes.Count);
        for (int start = 0; start < result.TextBoxes.Count; start++)
        {
            for (int count = 2; count <= maxWords && start + count <= result.TextBoxes.Count; count++)
            {
                List<OcrTextBox> boxes = result.TextBoxes.Skip(start).Take(count).ToList();
                string phrase = string.Join(" ", boxes.Select(box => box.Text));
                if (TextMatches(phrase, target, matchMode))
                {
                    return UnionTextBoxes(phrase, boxes);
                }
            }
        }

        return null;
    }

    private static OcrTextBox? UnionTextBoxes(string text, IReadOnlyList<OcrTextBox> boxes)
    {
        if (boxes.Count == 0)
        {
            return null;
        }

        int left = boxes.Min(box => box.Bounds.Left);
        int top = boxes.Min(box => box.Bounds.Top);
        int right = boxes.Max(box => box.Bounds.Right);
        int bottom = boxes.Max(box => box.Bounds.Bottom);
        return new OcrTextBox
        {
            Text = text,
            Bounds = new AutomationRect(left, top, right - left, bottom - top),
            Confidence = boxes.Min(box => box.Confidence)
        };
    }

    private static bool TextMatches(string candidate, string pattern, TextMatchMode mode)
    {
        if (mode == TextMatchMode.Ignore)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        return mode switch
        {
            TextMatchMode.Exact => string.Equals(candidate.Trim(), pattern.Trim(), StringComparison.OrdinalIgnoreCase),
            TextMatchMode.StartsWith => candidate.Trim().StartsWith(pattern.Trim(), StringComparison.OrdinalIgnoreCase),
            TextMatchMode.RegularExpression => Regex.IsMatch(candidate, pattern, RegexOptions.IgnoreCase),
            _ => candidate.Contains(pattern, StringComparison.OrdinalIgnoreCase)
        };
    }

    private static string Summarize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "(no text)";
        }

        string oneLine = text.ReplaceLineEndings(" ");
        return oneLine.Length <= 160 ? oneLine : oneLine[..160] + "...";
    }

    private sealed record OcrFrame(OcrResult Result, int ScreenOriginX, int ScreenOriginY);
}
