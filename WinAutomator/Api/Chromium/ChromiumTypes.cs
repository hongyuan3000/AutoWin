namespace WinAutomator.Api;

public enum ChromiumBrowserKind
{
    Edge,
    Chrome
}

public enum ChromiumSelectorKind
{
    Css,
    XPath,
    Text,
    Accessibility
}

public enum ChromiumDomScopeKind
{
    Frame,
    ShadowRoot
}

public sealed class ChromiumWaitResult
{
    public bool Succeeded { get; init; }

    public int ElapsedMilliseconds { get; init; }

    public string Message { get; init; } = "";

    public ChromiumElement? Element { get; init; }
}

public sealed class ChromiumNavigationResult
{
    public bool Succeeded { get; init; }

    public string Url { get; init; } = "";

    public string? ErrorText { get; init; }

    public int ElapsedMilliseconds { get; init; }
}

public sealed class ChromiumDownloadResult
{
    public bool Succeeded { get; init; }

    public string? FilePath { get; init; }

    public int ElapsedMilliseconds { get; init; }

    public string Message { get; init; } = "";

    public FileTarget? File => this.Succeeded && !string.IsNullOrWhiteSpace(this.FilePath)
        ? WinFiles.Target(this.FilePath, FileTargetKind.File)
        : null;
}
