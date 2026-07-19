namespace WinAutomator.Api;

public sealed class WindowWaitResult
{
    private WindowWaitResult(bool succeeded, WinTarget target)
    {
        this.Succeeded = succeeded;
        this.TimedOut = !succeeded;
        this.Target = target;
    }

    public bool Succeeded { get; }

    public bool TimedOut { get; }

    public WinTarget Target { get; }

    internal static WindowWaitResult Success(WinTarget target)
    {
        return new WindowWaitResult(true, target);
    }

    internal static WindowWaitResult Timeout(WinTarget target)
    {
        return new WindowWaitResult(false, target);
    }
}
