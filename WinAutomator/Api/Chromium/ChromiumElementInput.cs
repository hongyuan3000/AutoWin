namespace WinAutomator.Api;

public sealed class ChromiumElementInput
{
    internal ChromiumElementInput(ChromiumElement element)
    {
        this.Element = element ?? throw new ArgumentNullException(nameof(element));
    }

    public ChromiumElement Element { get; }

    public void Click(int timeoutMilliseconds = 10000)
        => ClickButton("left", 1, timeoutMilliseconds);

    public void DoubleClick(int timeoutMilliseconds = 10000)
    {
        ChromiumInputPoint point = this.Element.GetInputPoint(timeoutMilliseconds);
        ChromiumTabInput input = GetInput();
        input.Move(point.X, point.Y);
        input.MouseDown(point.X, point.Y, "left", 1, 1);
        input.MouseUp(point.X, point.Y, "left", 1);
        input.MouseDown(point.X, point.Y, "left", 1, 2);
        input.MouseUp(point.X, point.Y, "left", 2);
    }

    public void RightClick(int timeoutMilliseconds = 10000)
        => ClickButton("right", 2, timeoutMilliseconds);

    public void Hover(int timeoutMilliseconds = 10000)
    {
        ChromiumInputPoint point = this.Element.GetInputPoint(timeoutMilliseconds);
        GetInput().Move(point.X, point.Y);
    }

    public void TypeText(string text, bool clickFirst = true, int timeoutMilliseconds = 10000)
    {
        if (clickFirst)
        {
            Click(timeoutMilliseconds);
        }
        else
        {
            this.Element.Focus();
        }
        GetInput().TypeText(text);
    }

    public void PressKey(string key, bool focusFirst = true, int timeoutMilliseconds = 10000)
    {
        if (focusFirst)
        {
            this.Element.Focus();
            _ = this.Element.GetInputPoint(timeoutMilliseconds);
        }
        GetInput().PressKey(key);
    }

    public void SendShortcut(string shortcut, bool focusFirst = true, int timeoutMilliseconds = 10000)
    {
        if (focusFirst)
        {
            this.Element.Focus();
            _ = this.Element.GetInputPoint(timeoutMilliseconds);
        }
        GetInput().SendShortcut(shortcut);
    }

    public void Scroll(double deltaX, double deltaY, int timeoutMilliseconds = 10000)
    {
        ChromiumInputPoint point = this.Element.GetInputPoint(timeoutMilliseconds);
        GetInput().ScrollAt(point.X, point.Y, deltaX, deltaY);
    }

    public void DragTo(
        ChromiumElement destination,
        int durationMilliseconds = 500,
        int steps = 20,
        int timeoutMilliseconds = 10000)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!ReferenceEquals(destination.Tab, this.Element.Tab))
        {
            throw new ArgumentException("Drag source and destination must belong to the same tab.", nameof(destination));
        }

        ChromiumInputPoint start = this.Element.GetInputPoint(timeoutMilliseconds);
        ChromiumInputPoint end = destination.GetInputPoint(timeoutMilliseconds);
        ChromiumTabInput input = GetInput();
        int count = Math.Clamp(steps, 1, 200);
        int delay = Math.Max(0, durationMilliseconds) / count;
        input.Move(start.X, start.Y);
        input.MouseDown(start.X, start.Y, "left", 1, 1);
        for (int index = 1; index <= count; index++)
        {
            double progress = (double)index / count;
            input.Move(
                start.X + ((end.X - start.X) * progress),
                start.Y + ((end.Y - start.Y) * progress),
                buttons: 1);
            if (delay > 0)
            {
                AutoWin.AW.Sleep(delay);
            }
        }
        input.MouseUp(end.X, end.Y, "left", 1);
    }

    private void ClickButton(string button, int buttons, int timeoutMilliseconds)
    {
        ChromiumInputPoint point = this.Element.GetInputPoint(timeoutMilliseconds);
        ChromiumTabInput input = GetInput();
        input.Move(point.X, point.Y);
        input.MouseDown(point.X, point.Y, button, buttons, 1);
        input.MouseUp(point.X, point.Y, button, 1);
    }

    private ChromiumTabInput GetInput()
        => this.Element.FrameContext?.Input ?? this.Element.Tab.Input;
}
