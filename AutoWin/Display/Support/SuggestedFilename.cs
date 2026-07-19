using System.IO;

namespace AutoWin.Display;

public static class SuggestedFilename
{
    public static string FromDisplayText(string text, string fallbackName = "AutoWinData")
    {
        string name = string.IsNullOrWhiteSpace(text) ? fallbackName : text.Trim();
        foreach (char invalidChar in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalidChar, '_');
        }

        name = name.Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(name) ? fallbackName : name;
    }

    public static string WithExtension(string text, string extension, string fallbackName = "AutoWinData")
    {
        string safeName = FromDisplayText(text, fallbackName);
        string normalizedExtension = extension.StartsWith('.') ? extension : "." + extension;
        return safeName.EndsWith(normalizedExtension, System.StringComparison.OrdinalIgnoreCase)
            ? safeName
            : safeName + normalizedExtension;
    }
}
