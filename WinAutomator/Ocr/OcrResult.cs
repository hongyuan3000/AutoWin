namespace WinAutomator.Ocr;

public sealed class OcrResult
{
    public string Text { get; init; } = "";

    public List<OcrTextBox> TextBoxes { get; init; } = [];
}
