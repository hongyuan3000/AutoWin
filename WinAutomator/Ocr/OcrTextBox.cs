using WinAutomator.Recording;

namespace WinAutomator.Ocr;

public sealed class OcrTextBox
{
    public string Text { get; init; } = "";

    public AutomationRect Bounds { get; init; }

    public double Confidence { get; init; }
}
