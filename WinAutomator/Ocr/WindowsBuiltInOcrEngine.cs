namespace WinAutomator.Ocr;

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingGraphics = System.Drawing.Graphics;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using WinAutomator.Recording;

public sealed class WindowsBuiltInOcrEngine : IOcrEngine
{
    public OcrEngineKind Kind => OcrEngineKind.WindowsBuiltIn;

    public OcrResult Read(OcrRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ImageBytes is null || request.ImageBytes.Length == 0)
        {
            throw new ArgumentException("OCR needs image bytes.", nameof(request));
        }

        OcrEngine engine = CreateEngine(request.LanguageTag);
        OcrReadCandidate best = ReadCandidate(engine, request.ImageBytes, 1.0);
        if (HasText(best.Result) || !CanUpscale(best.Width, best.Height, 2.0))
        {
            return best.Result;
        }

        OcrReadCandidate scaled2 = ReadCandidate(engine, CreateScaledPng(request.ImageBytes, 2.0), 2.0);
        if (HasText(scaled2.Result) || !CanUpscale(best.Width, best.Height, 3.0))
        {
            return scaled2.Result;
        }

        return ReadCandidate(engine, CreateScaledPng(request.ImageBytes, 3.0), 3.0).Result;
    }

    private static OcrReadCandidate ReadCandidate(OcrEngine engine, byte[] imageBytes, double scale)
    {
        using SoftwareBitmap bitmap = DecodeBitmap(imageBytes);
        if (bitmap.PixelWidth > OcrEngine.MaxImageDimension || bitmap.PixelHeight > OcrEngine.MaxImageDimension)
        {
            throw new InvalidOperationException(
                "Image is too large for Windows OCR. Maximum dimension is "
                + OcrEngine.MaxImageDimension
                + " pixels.");
        }

        Windows.Media.Ocr.OcrResult result = engine.RecognizeAsync(bitmap).AsTask().GetAwaiter().GetResult();
        return new OcrReadCandidate(
            ConvertResult(result, scale),
            bitmap.PixelWidth,
            bitmap.PixelHeight);
    }

    private static OcrResult ConvertResult(Windows.Media.Ocr.OcrResult result, double scale)
    {
        return new OcrResult
        {
            Text = result.Text ?? "",
            TextBoxes = result.Lines
                .SelectMany(line => line.Words)
                .Select(word => new OcrTextBox
                {
                    Text = word.Text ?? "",
                    Bounds = new AutomationRect(
                        (int)Math.Round(word.BoundingRect.X / scale),
                        (int)Math.Round(word.BoundingRect.Y / scale),
                        (int)Math.Round(word.BoundingRect.Width / scale),
                        (int)Math.Round(word.BoundingRect.Height / scale)),
                    Confidence = 1.0
                })
                .ToList()
        };
    }

    private static bool HasText(OcrResult result)
    {
        return !string.IsNullOrWhiteSpace(result.Text) || result.TextBoxes.Any(box => !string.IsNullOrWhiteSpace(box.Text));
    }

    private static bool CanUpscale(int width, int height, double scale)
    {
        return width > 0
            && height > 0
            && width * scale <= OcrEngine.MaxImageDimension
            && height * scale <= OcrEngine.MaxImageDimension;
    }

    private static byte[] CreateScaledPng(byte[] imageBytes, double scale)
    {
        using MemoryStream input = new(imageBytes);
        using DrawingBitmap source = new(input);
        int width = Math.Max(1, (int)Math.Round(source.Width * scale));
        int height = Math.Max(1, (int)Math.Round(source.Height * scale));
        using DrawingBitmap scaled = new(width, height, PixelFormat.Format32bppArgb);
        using DrawingGraphics graphics = DrawingGraphics.FromImage(scaled);
        graphics.Clear(Color.White);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.SmoothingMode = SmoothingMode.HighQuality;
        graphics.DrawImage(source, 0, 0, width, height);
        using MemoryStream output = new();
        scaled.Save(output, ImageFormat.Png);
        return output.ToArray();
    }

    private static OcrEngine CreateEngine(string languageTag)
    {
        OcrEngine? engine = null;
        if (!string.IsNullOrWhiteSpace(languageTag))
        {
            Language language = new(languageTag);
            if (OcrEngine.IsLanguageSupported(language))
            {
                engine = OcrEngine.TryCreateFromLanguage(language);
            }
        }

        engine ??= OcrEngine.TryCreateFromUserProfileLanguages();
        return engine ?? throw new InvalidOperationException("Windows OCR is not available for the requested language.");
    }

    private static SoftwareBitmap DecodeBitmap(byte[] imageBytes)
    {
        using InMemoryRandomAccessStream stream = new();
        using DataWriter writer = new(stream.GetOutputStreamAt(0));
        writer.WriteBytes(imageBytes);
        writer.StoreAsync().AsTask().GetAwaiter().GetResult();
        writer.FlushAsync().AsTask().GetAwaiter().GetResult();
        stream.Seek(0);

        BitmapDecoder decoder = BitmapDecoder.CreateAsync(stream).AsTask().GetAwaiter().GetResult();
        return decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)
            .AsTask()
            .GetAwaiter()
            .GetResult();
    }

    private sealed record OcrReadCandidate(OcrResult Result, int Width, int Height);
}
