using System.Security.Cryptography;

namespace WinAutomator.Recording;

public sealed class RecordedImageAsset
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; set; } = "ImageAsset";

    public string ContentType { get; init; } = "image/png";

    public byte[] Bytes { get; init; } = [];

    public int Width { get; init; }

    public int Height { get; init; }

    public Guid? SourceStepId { get; init; }

    public string? Role { get; init; }

    public AutomationRect? SourceScreenRegion { get; init; }

    public AutomationRect? SourceTopWindowRegion { get; init; }

    public ImageScriptStorageMode ScriptStorageMode { get; set; } = ImageScriptStorageMode.ExtensionMemberProperty;

    public string Sha256Hex => Convert.ToHexString(SHA256.HashData(this.Bytes));

    public string ToBase64()
    {
        return Convert.ToBase64String(this.Bytes);
    }
}
