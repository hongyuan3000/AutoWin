namespace WinAutomator.Api;

/// <summary>
/// Wait operations intended for generated automation scripts.
/// </summary>
public static class WinWait
{
    public static void Milliseconds(int milliseconds)
    {
        if (milliseconds <= 0)
        {
            return;
        }

        AutoWin.AW.Sleep(milliseconds);
    }
}
