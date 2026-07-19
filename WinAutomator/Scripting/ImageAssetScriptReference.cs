namespace WinAutomator.Scripting;

public sealed class ImageAssetScriptReference
{
    public string Expression { get; init; } = "";

    public string? ExtensionMemberName { get; init; }

    public bool IsInlineBase64 => this.ExtensionMemberName is null;
}
