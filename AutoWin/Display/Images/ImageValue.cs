using System;
using System.Security.Cryptography;

namespace AutoWin.Display;

[Serializable]
public sealed class ImageValue
{
    public string Name { get; set; } = "Image";

    public string ContentType { get; set; } = "image/png";

    public byte[] Bytes { get; set; } = [];

    public int Width { get; set; }

    public int Height { get; set; }

    public string Sha256Hex => Convert.ToHexString(SHA256.HashData(this.Bytes ?? []));

    public static ImageValue FromBase64(
        string name,
        string base64,
        int width = 0,
        int height = 0,
        string contentType = "image/png")
    {
        return new ImageValue
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Image" : name.Trim(),
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "image/png" : contentType.Trim(),
            Bytes = Convert.FromBase64String(base64 ?? throw new ArgumentNullException(nameof(base64))),
            Width = width,
            Height = height
        };
    }

    public override string ToString()
    {
        return this.Name + " (" + this.Width + " x " + this.Height + ", " + FormatByteCount(this.Bytes?.LongLength ?? 0) + ")";
    }

    private static string FormatByteCount(long bytes)
    {
        return bytes < 1024
            ? bytes + " B"
            : bytes < 1024 * 1024
                ? (bytes / 1024d).ToString("0.#") + " KB"
                : (bytes / (1024d * 1024d)).ToString("0.#") + " MB";
    }
}
