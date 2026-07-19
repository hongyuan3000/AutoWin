using WinAutomator.Recording;

namespace WinAutomator.Ocr;

public sealed class OcrRequest
{
    public OcrRegionMode RegionMode { get; set; } = OcrRegionMode.TopWindow;

    public AutomationRect? Region { get; set; }

    public string LanguageTag { get; set; } = "en-US";

    public byte[]? ImageBytes { get; set; }
}
