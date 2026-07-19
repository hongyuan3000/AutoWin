using WinAutomator.Recording;

namespace WinAutomator.Ocr;

public sealed class OcrTarget
{
    public string Text { get; set; } = "";

    public TextMatchMode MatchMode { get; set; } = TextMatchMode.Partial;

    public OcrRegionMode RegionMode { get; set; } = OcrRegionMode.TopWindow;

    public AutomationRect? Region { get; set; }

    public OcrClickPoint ClickPoint { get; set; } = OcrClickPoint.Center;

    public AutomationPoint CustomClickOffset { get; set; }

    public double MinimumConfidence { get; set; } = 0.6;

    public int TimeoutMilliseconds { get; set; } = 30000;

    public string LanguageTag { get; set; } = "en-US";
}
