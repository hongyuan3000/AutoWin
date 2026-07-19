using System.Text;
using WinAutomator.Recording;

namespace WinAutomator.Scripting;

public static class ImageAssetScriptReferenceBuilder
{
    public static ImageAssetScriptReference Build(
        RecordedImageAsset asset,
        string extensionMemberReceiverName = "host")
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (asset.ScriptStorageMode == ImageScriptStorageMode.InlineBase64)
        {
            return new ImageAssetScriptReference
            {
                Expression = "WinScreen.ImageFromBase64(\"" + asset.ToBase64() + "\")"
            };
        }

        string memberName = CreateSafeIdentifier(asset.Name);
        string receiver = string.IsNullOrWhiteSpace(extensionMemberReceiverName)
            ? "host"
            : extensionMemberReceiverName.Trim();
        return new ImageAssetScriptReference
        {
            Expression = receiver + "." + memberName,
            ExtensionMemberName = memberName
        };
    }

    public static string CreateSafeIdentifier(string? name)
    {
        string source = string.IsNullOrWhiteSpace(name) ? "ImageAsset" : name.Trim();
        StringBuilder builder = new();
        foreach (char c in source)
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        string result = builder.ToString().Trim('_');
        if (result.Length == 0)
        {
            result = "ImageAsset";
        }

        if (char.IsDigit(result[0]))
        {
            result = "Image_" + result;
        }

        return result;
    }
}
