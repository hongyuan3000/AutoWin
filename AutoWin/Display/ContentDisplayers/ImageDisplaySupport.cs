using System;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrawingImage = System.Drawing.Image;
using WpfImage = System.Windows.Controls.Image;

namespace AutoWin.Display;

internal static class ImageDisplaySupport
{
    public static bool SupportsType(Type type)
    {
        return type == typeof(ImageValue)
            || typeof(WpfImage).IsAssignableFrom(type)
            || typeof(ImageSource).IsAssignableFrom(type)
            || typeof(DrawingImage).IsAssignableFrom(type);
    }

    public static ImageDisplayPreview CreatePreview(object value)
    {
        try
        {
            return value switch
            {
                ImageValue imageValue => CreateImageValuePreview(imageValue),
                WpfImage imageControl => CreateImageSourcePreview(
                    imageControl.Source,
                    imageControl.GetType().Name + (imageControl.Source is null ? " (no Source)" : " Source")),
                ImageSource imageSource => CreateImageSourcePreview(imageSource, imageSource.GetType().Name),
                DrawingImage drawingImage => CreateDrawingImagePreview(drawingImage),
                null => ImageDisplayPreview.Empty("No image"),
                _ => ImageDisplayPreview.Empty("Unsupported image type: " + value.GetType().FullName)
            };
        }
        catch (Exception ex)
        {
            return ImageDisplayPreview.Empty("Could not display image: " + ex.Message);
        }
    }

    public static BitmapSource Decode(ImageValue value)
    {
        if (value?.Bytes is null || value.Bytes.Length == 0)
        {
            return null;
        }

        using MemoryStream stream = new(value.Bytes, writable: false);
        BitmapImage bitmap = new();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static ImageDisplayPreview CreateImageValuePreview(ImageValue value)
    {
        BitmapSource source = Decode(value);
        return new ImageDisplayPreview(
            source,
            value?.ToString() ?? "No image",
            value?.Width > 0 ? value.Width : source?.PixelWidth ?? 0,
            value?.Height > 0 ? value.Height : source?.PixelHeight ?? 0);
    }

    private static ImageDisplayPreview CreateImageSourcePreview(ImageSource source, string label)
    {
        if (source is null)
        {
            return ImageDisplayPreview.Empty(label);
        }

        int width = source is BitmapSource bitmap ? bitmap.PixelWidth : ToDimension(source.Width);
        int height = source is BitmapSource bitmapSource ? bitmapSource.PixelHeight : ToDimension(source.Height);
        return new ImageDisplayPreview(source, label + " (" + width + " x " + height + ")", width, height);
    }

    private static ImageDisplayPreview CreateDrawingImagePreview(DrawingImage value)
    {
        using MemoryStream stream = new();
        value.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        stream.Position = 0;

        BitmapImage bitmap = new();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();

        string metadata = value.GetType().Name + " (" + value.Width + " x " + value.Height + ")";
        return new ImageDisplayPreview(bitmap, metadata, value.Width, value.Height);
    }

    private static int ToDimension(double value)
    {
        return double.IsFinite(value) && value > 0 ? (int)Math.Round(value) : 0;
    }
}

internal sealed record ImageDisplayPreview(ImageSource Source, string Metadata, int Width, int Height)
{
    public static ImageDisplayPreview Empty(string metadata) => new(null, metadata, 0, 0);
}
