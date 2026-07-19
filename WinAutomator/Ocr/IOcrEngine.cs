namespace WinAutomator.Ocr;

public interface IOcrEngine
{
    OcrEngineKind Kind { get; }

    OcrResult Read(OcrRequest request);
}
